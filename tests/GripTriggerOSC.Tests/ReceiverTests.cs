using System.Net;

namespace GripTriggerOSC.Tests;

public class ReceiverTests
{
    static readonly IPEndPoint EndPoint = new(IPAddress.Loopback, 9000);
    static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    readonly List<string> _sent = [];
    readonly Receiver _receiver;
    bool _sendSucceeds = true;

    public ReceiverTests()
    {
        _receiver = new Receiver(EndPoint, (_, packet) =>
        {
            if (!_sendSucceeds)
                return false;
            int address = Array.FindIndex(Buttons.Addresses, a =>
                packet.AsSpan().SequenceEqual(OscPacket.EncodeBool(a, true)) ||
                packet.AsSpan().SequenceEqual(OscPacket.EncodeBool(a, false)));
            _sent.Add($"{address}{(char)packet[^3]}");
            return true;
        });
        // Most tests use only the first address set, which keeps the results easy to read.
        _receiver.SetSubscriptions(Only(0, 1, 2, 3));
    }

    static bool[] Only(params int[] addresses) =>
        Enumerable.Range(0, Buttons.Addresses.Length).Select(i => addresses.Contains(i)).ToArray();

    string[] TakeSent()
    {
        var result = _sent.ToArray();
        _sent.Clear();
        return result;
    }

    [Fact]
    public void SendsCurrentStateOnFirstUpdate()
    {
        _receiver.Update([false, true, false, false]);

        Assert.Equal(["0F", "1T", "2F", "3F"], TakeSent());
    }

    [Fact]
    public void SendsBothAddressSetsTogether()
    {
        _receiver.SetSubscriptions(Only(0, 1, 2, 3, 4, 5, 6, 7));
        _receiver.Update([false, false, false, false]);
        TakeSent();

        _receiver.Update([false, true, false, false]);
        Assert.Equal(["1T", "5T"], TakeSent());

        _receiver.ReleaseAll();
        Assert.Equal(["0F", "1F", "2F", "3F", "4F", "5F", "6F", "7F"], TakeSent());
    }

    [Fact]
    public void SendsOnlyChangesAndOnlyOnce()
    {
        _receiver.Update([false, false, false, false]);
        TakeSent();

        _receiver.Update([true, false, false, false]);
        _receiver.Update([true, false, false, false]);
        Assert.Equal(["0T"], TakeSent());

        _receiver.Update([false, false, false, true]);
        Assert.Equal(["0F", "3T"], TakeSent());
    }

    [Fact]
    public void SendsOnlySubscribedAddresses()
    {
        _receiver.SetSubscriptions(Only(6));
        _receiver.Update([true, true, true, true]);
        _receiver.ReleaseAll();

        Assert.Equal(["6T", "6F"], TakeSent());
    }

    [Fact]
    public void NewSubscriptionReceivesCurrentStateOfThatAddressOnly()
    {
        _receiver.SetSubscriptions(Only(0));
        _receiver.Update([true, true, false, false]);
        TakeSent();

        _receiver.SetSubscriptions(Only(0, 1));
        _receiver.Update([true, true, false, false]);

        Assert.Equal(["1T"], TakeSent());
    }

    [Fact]
    public void ResubscribingSendsStateAgain()
    {
        _receiver.SetSubscriptions(Only(0));
        _receiver.Update([true, false, false, false]);
        _receiver.SetSubscriptions(Only());
        _receiver.SetSubscriptions(Only(0));
        _receiver.Update([true, false, false, false]);

        Assert.Equal(["0T", "0T"], TakeSent());
    }

    [Fact]
    public void ResyncsOneSecondAndFourSecondsAfterAvatarChange()
    {
        bool[] states = [true, false, false, false];
        _receiver.Update(states);
        TakeSent();
        _receiver.ScheduleResync(Start);

        _receiver.RunScheduledResync(Start.AddSeconds(0.9), states);
        Assert.Empty(TakeSent());
        _receiver.RunScheduledResync(Start.AddSeconds(1), states);
        Assert.Equal(["0T", "1F", "2F", "3F"], TakeSent());
        _receiver.RunScheduledResync(Start.AddSeconds(3.9), states);
        Assert.Empty(TakeSent());
        _receiver.RunScheduledResync(Start.AddSeconds(4), states);
        Assert.Equal(["0T", "1F", "2F", "3F"], TakeSent());
        _receiver.RunScheduledResync(Start.AddSeconds(60), states);
        Assert.Empty(TakeSent());
    }

    [Fact]
    public void ResendsAfterEndPointChanges()
    {
        bool[] states = [false, false, false, false];
        _receiver.Update(states);
        TakeSent();

        _receiver.SetEndPoint(new IPEndPoint(IPAddress.Loopback, 9000));
        _receiver.Update(states);
        Assert.Empty(TakeSent());

        _receiver.SetEndPoint(new IPEndPoint(IPAddress.Loopback, 9001));
        _receiver.Update(states);
        Assert.Equal(4, TakeSent().Length);
    }

    [Fact]
    public void RetriesFailedSends()
    {
        _sendSucceeds = false;
        _receiver.Update([true, false, false, false]);
        _sendSucceeds = true;
        _receiver.Update([true, false, false, false]);

        Assert.Equal(["0T", "1F", "2F", "3F"], TakeSent());
    }

    [Fact]
    public void ReleaseAllSendsFalseForEverything()
    {
        _receiver.Update([true, true, false, false]);
        TakeSent();
        _receiver.ReleaseAll();

        Assert.Equal(["0F", "1F", "2F", "3F"], TakeSent());
    }
}
