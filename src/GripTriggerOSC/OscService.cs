using System.Net;
using System.Net.Sockets;

namespace GripTriggerOSC;

/// <summary>Combines OSC sending, the OSCQuery service and mDNS, and shuts them down in the right order.</summary>
sealed class OscService : IDisposable
{
    public static readonly IPEndPoint DefaultVrChat = new(IPAddress.Loopback, 9000);

    readonly CancellationTokenSource _stop = new();
    readonly OscRouter _router;
    readonly OscQueryServer _server;
    readonly MdnsService? _mdns;

    public OscService(IPEndPoint vrChatFallback)
    {
        // The random suffix avoids a name clash when another computer on the network also runs this program.
        var name = $"GripTriggerOSC-{Random.Shared.Next(0x1000000):X6}";
        _router = new OscRouter(vrChatFallback);
        _server = new OscQueryServer(name, _router.GetStates, _router.OnAvatarChanged);
        try
        {
            _mdns = new MdnsService(name, _server.HttpPort, _server.OscPort, _router.AddService);
        }
        catch (SocketException e)
        {
            Log.Write($"無法使用 mDNS（{e.Message}），只會送到 VRChat 預設位置 {vrChatFallback}。");
        }
        _ = _router.RunAsync(_stop.Token);
        Name = name;
    }

    public string Name { get; }
    public int HttpPort => _server.HttpPort;

    public void SetStates(bool[] states) => _router.SetStates(states);

    public void Dispose()
    {
        // Release all buttons first, so slow or failing cleanup cannot affect it.
        _router.Stop();
        _stop.Cancel();
        _mdns?.Dispose();
        _server.Dispose();
        _router.Dispose();
    }
}
