using System.Net;
using System.Text.Json;
using Makaretu.Dns;

namespace GripTriggerOSC.Tests;

public class OscQueryTests
{
    static readonly IPEndPoint Http = new(IPAddress.Loopback, 1234);

    static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    /// <summary>Puts the contents under /avatar/parameters/CtrlInput.</summary>
    static JsonElement TreeWith(string ctrlInputContents) => Json(
        """{"CONTENTS":{"avatar":{"ACCESS":3,"CONTENTS":{"parameters":{"ACCESS":3,"CONTENTS":{"CtrlInput":{"ACCESS":3,"CONTENTS":"""
        + ctrlInputContents + "}}}}}}}");

    [Theory]
    [InlineData("""{"LeftTriggerClick":{"ACCESS":2}}""", true)]
    [InlineData("""{"LeftTriggerClick":{"ACCESS":3,"TYPE":"T"}}""", true)]
    [InlineData("""{"LeftTriggerClick":{"TYPE":"T"}}""", true)]
    [InlineData("""{"LeftTriggerClick":{"ACCESS":1}}""", false)]
    [InlineData("""{"LeftTriggerClick":{"ACCESS":0}}""", false)]
    [InlineData("""{"LeftTriggerClick":{"ACCESS":"2"}}""", false)]
    [InlineData("""{"LeftTriggerClick":null}""", false)]
    [InlineData("""{"lefttriggerclick":{"ACCESS":3}}""", false)] // OSC addresses are case-sensitive
    [InlineData("{}", false)]
    public void SubscriptionRequiresWritableNode(string contents, bool expected)
    {
        Assert.Equal([expected, false, false, false, false, false, false, false], OscQueryClient.ReadSubscriptions(TreeWith(contents)));
    }

    [Fact]
    public void SubscribesOnlyToPublishedAddresses()
    {
        var tree = TreeWith("""{"LeftGripClick":{"ACCESS":3},"RightGripClick":{"ACCESS":2},"Other":{"ACCESS":3}}""");

        Assert.Equal([false, true, false, true, false, false, false, false], OscQueryClient.ReadSubscriptions(tree));
    }

    [Fact]
    public void SubscribesToSecondAddressSetSeparately()
    {
        var tree = Json("""{"CONTENTS":{"CtrlInput":{"CONTENTS":{"LeftGripClick":{"ACCESS":2},"RightGripClick":{"ACCESS":1}}}}}""");

        Assert.Equal([false, false, false, false, false, true, false, false], OscQueryClient.ReadSubscriptions(tree));
    }

    [Theory]
    [InlineData("""{"CONTENTS":{"avatar":{"ACCESS":3}}}""")]
    [InlineData("""{"CONTENTS":{"avatar":{"ACCESS":2,"CONTENTS":{"parameters":{"ACCESS":2}}}}}""")]
    [InlineData("""{"CONTENTS":{"CtrlInput":{"ACCESS":2}}}""")]
    [InlineData("""{"CONTENTS":{}}""")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void PublishingOnlyParentIsNotSubscription(string tree)
    {
        Assert.DoesNotContain(true, OscQueryClient.ReadSubscriptions(Json(tree)));
    }

    [Theory]
    [InlineData("""{"OSC_IP":"127.0.0.1","OSC_PORT":9000}""", "127.0.0.1:9000")]
    [InlineData("""{"OSC_PORT":9000}""", "127.0.0.1:9000")]
    [InlineData("{}", "127.0.0.1:1234")]
    [InlineData("""{"OSC_IP":"0.0.0.0","OSC_PORT":9000}""", "127.0.0.1:9000")]
    [InlineData("""{"OSC_IP":"203.0.113.7","OSC_PORT":9000}""", "127.0.0.1:9000")] // Must never send to another computer
    public void ReadsOscEndPoint(string hostInfo, string expected)
    {
        Assert.Equal(IPEndPoint.Parse(expected), OscQueryClient.ReadOscEndPoint(Json(hostInfo), Http));
    }

    [Theory]
    [InlineData("""{"OSC_PORT":0}""")]
    [InlineData("""{"OSC_PORT":70000}""")]
    [InlineData("""{"OSC_PORT":"9000"}""")]
    [InlineData("[]")]
    public void RejectsInvalidHostInfo(string hostInfo)
    {
        Assert.Throws<JsonException>(() => OscQueryClient.ReadOscEndPoint(Json(hostInfo), Http));
    }

    [Theory]
    [InlineData("""{"VALUE":["avtr_1"]}""", "avtr_1")]
    [InlineData("""{"VALUE":"avtr_1"}""", "avtr_1")]
    [InlineData("""{"VALUE":[""]}""", null)]
    [InlineData("""{"VALUE":[]}""", null)]
    [InlineData("""{"VALUE":[{}]}""", null)]
    [InlineData("{}", null)]
    public void ReadsAvatarId(string node, string? expected)
    {
        Assert.Equal(expected, OscQueryClient.ReadAvatarId(Json(node)));
    }

    [Fact]
    public void ReadsServicesFromMdnsRecords()
    {
        var profile = new ServiceProfile("VRChat-Client-ABC123", "_oscjson._tcp", 5555, [IPAddress.Loopback]);
        var other = new ServiceProfile("Printer", "_http._tcp", 80, [IPAddress.Loopback]);

        var services = MdnsService.ReadServices([.. profile.Resources, .. other.Resources]);

        Assert.Equal([("VRChat-Client-ABC123", new IPEndPoint(IPAddress.Loopback, 5555))], services);
    }

    [Fact]
    public void NeverUsesAddressOfAnotherComputer()
    {
        var profile = new ServiceProfile("Remote", "_oscjson._tcp", 5555, [IPAddress.Parse("203.0.113.7")]);

        var (_, endPoint) = Assert.Single(MdnsService.ReadServices(profile.Resources));

        Assert.Equal(IPAddress.Loopback, endPoint.Address);
    }

    [Theory]
    [InlineData("/?HOST_INFO", "200 OK")]
    [InlineData("/avatar/change", "200 OK")]
    [InlineData("/avatar/change?TYPE", "200 OK")]
    [InlineData("/avatar?VALUE", "204 No Content")]
    [InlineData("/avatar/missing", "404 Not Found")]
    [InlineData("/missing?VALUE", "404 Not Found")]
    public void ServerReturnsExpectedStatus(string target, string expected)
    {
        using var server = new OscQueryServer("test", () => [true, false, false, false], _ => { });

        Assert.Equal(expected, server.Respond($"GET {target} HTTP/1.1").Status);
    }

    [Fact]
    public void ServerPublishesOutputsAsReadOnlyWithCurrentValue()
    {
        using var server = new OscQueryServer("test", () => [true, false, false, false], _ => { });

        for (int i = 0; i < Buttons.Addresses.Length; i++)
        {
            var node = server.Respond($"GET {Buttons.Addresses[i]} HTTP/1.1").Body!;
            Assert.Equal(1, (int)node["ACCESS"]!);
            Assert.Equal(i is 0 or 4, (bool)node["VALUE"]![0]!);
        }
        Assert.Equal(2, (int)server.Respond("GET /avatar/change?ACCESS HTTP/1.1").Body!["ACCESS"]!);

        // Our own nodes are read-only, so nobody (including another instance) can mistake them for subscriptions.
        var tree = Json(server.Respond("GET / HTTP/1.1").Body!.ToJsonString());
        Assert.DoesNotContain(true, OscQueryClient.ReadSubscriptions(tree));
    }
}
