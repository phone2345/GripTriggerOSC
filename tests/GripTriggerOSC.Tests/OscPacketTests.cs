using System.Text;

namespace GripTriggerOSC.Tests;

public class OscPacketTests
{
    [Theory]
    [InlineData("/abc", true, "/abc\0\0\0\0,T\0\0")] // A length that is already a multiple of 4 still gets 4 zero bytes
    [InlineData("/ab", false, "/ab\0,F\0\0")]
    [InlineData("/avatar/parameters/CtrlInput/LeftGripClick", true,
        "/avatar/parameters/CtrlInput/LeftGripClick\0\0,T\0\0")]
    public void EncodesBoolAsTypeTagOnly(string address, bool value, string expected)
    {
        var packet = OscPacket.EncodeBool(address, value);

        Assert.Equal(Encoding.ASCII.GetBytes(expected), packet);
        Assert.Equal(0, packet.Length % 4);
    }

    [Fact]
    public void UsesRequiredAddresses()
    {
        Assert.Equal(
        [
            "/avatar/parameters/CtrlInput/LeftTriggerClick",
            "/avatar/parameters/CtrlInput/LeftGripClick",
            "/avatar/parameters/CtrlInput/RightTriggerClick",
            "/avatar/parameters/CtrlInput/RightGripClick",
            "/CtrlInput/LeftTriggerClick",
            "/CtrlInput/LeftGripClick",
            "/CtrlInput/RightTriggerClick",
            "/CtrlInput/RightGripClick",
        ], Buttons.Addresses);
    }

    [Fact]
    public void DecodesAvatarChange()
    {
        var packet = "/avatar/change\0\0,s\0\0avtr_1\0\0"u8;

        Assert.Equal([("/avatar/change", "avtr_1")], OscPacket.Decode(packet));
    }

    [Fact]
    public void DecodesMessagesInsideBundle()
    {
        var packet = "#bundle\0\0\0\0\0\0\0\0\u0001\0\0\0\u0008/a\0\0,T\0\0\0\0\0\u001c/avatar/change\0\0,s\0\0avtr_1\0\0"u8;

        Assert.Equal([("/a", null), ("/avatar/change", "avtr_1")], OscPacket.Decode(packet));
    }

    [Fact]
    public void IgnoresMalformedPackets()
    {
        Assert.Empty(OscPacket.Decode([]));
        Assert.Empty(OscPacket.Decode("/no-terminator"u8));
        Assert.Empty(OscPacket.Decode("hello\0\0\0"u8));
        Assert.Empty(OscPacket.Decode("#bundle\0"u8));
        Assert.Empty(OscPacket.Decode("#bundle\0\0\0\0\0\0\0\0\u0001\0\0\0\u00ff/a\0\0"u8));
    }
}
