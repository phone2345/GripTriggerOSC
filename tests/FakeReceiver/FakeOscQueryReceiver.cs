using System.Net;
using System.Net.Sockets;
using System.Text;
using Makaretu.Dns;

/// <summary>A fake OSCQuery program: advertises itself over mDNS, serves a fixed node tree and records the OSC packets it receives.</summary>
sealed class FakeOscQueryReceiver : IDisposable
{
    public record Packet(DateTime Time, string Address, bool Value);

    readonly HttpListener _http = new();
    readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    readonly MulticastService _mdns = new();
    readonly ServiceDiscovery _discovery;
    readonly List<Packet> _packets = [];
    readonly string _treeJson;

    public FakeOscQueryReceiver(string name, string treeJson)
    {
        Name = name;
        _treeJson = treeJson;
        int httpPort = FindFreePort();
        _http.Prefixes.Add($"http://127.0.0.1:{httpPort}/");
        _http.Start();
        _ = ServeAsync();
        _ = ReceiveAsync();

        _discovery = new ServiceDiscovery(_mdns);
        _discovery.Advertise(new ServiceProfile(name, "_oscjson._tcp", (ushort)httpPort, [IPAddress.Loopback]));
        _mdns.Start();
    }

    public string Name { get; }

    /// <summary>When false, every HTTP request fails, which simulates the program being offline.</summary>
    public volatile bool Online = true;

    /// <summary>Content of the /avatar/change node; used only by the fake VRChat.</summary>
    public volatile string AvatarId = "avtr_first";

    public volatile string? Malformed;

    public Packet[] Packets
    {
        get { lock (_packets) return [.. _packets]; }
    }

    public Packet[] PacketsSince(DateTime time) => Packets.Where(p => p.Time >= time).ToArray();

    public void Dispose()
    {
        _discovery.Dispose();
        _mdns.Dispose();
        _http.Close();
        _udp.Dispose();
    }

    async Task ServeAsync()
    {
        while (_http.IsListening)
        {
            HttpListenerContext context;
            try { context = await _http.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }

            string? body = !Online ? null
                : context.Request.Url!.Query == "?HOST_INFO"
                    ? $$"""{"NAME":"{{Name}}","OSC_IP":"127.0.0.1","OSC_PORT":{{((IPEndPoint)_udp.Client.LocalEndPoint!).Port}},"OSC_TRANSPORT":"UDP"}"""
                : context.Request.Url.AbsolutePath == "/avatar/change"
                    ? $$"""{"FULL_PATH":"/avatar/change","ACCESS":3,"TYPE":"s","VALUE":["{{AvatarId}}"]}"""
                : _treeJson;
            context.Response.StatusCode = body is null ? 503 : 200;
            context.Response.Close(Encoding.UTF8.GetBytes(body ?? ""), willBlock: false);
        }
    }

    async Task ReceiveAsync()
    {
        while (true)
        {
            byte[] data;
            try { data = (await _udp.ReceiveAsync()).Buffer; }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { return; }

            // Check byte by byte: the address, at least one 0 padded to a multiple of 4, then ",T" or ",F" and two 0 bytes.
            var address = Encoding.ASCII.GetString(data).Split('\0')[0];
            int padded = address.Length + 4 - address.Length % 4;
            var expected = Encoding.ASCII.GetBytes(address.PadRight(padded, '\0') + ",?\0\0");
            char tag = data.Length == padded + 4 ? (char)data[padded + 1] : '?';
            if (tag is 'T' or 'F')
                expected[padded + 1] = (byte)tag;
            if (tag is not ('T' or 'F') || !data.AsSpan().SequenceEqual(expected))
            {
                Malformed = Convert.ToHexString(data);
                continue;
            }

            lock (_packets)
                _packets.Add(new Packet(DateTime.UtcNow, address, tag == 'T'));
        }
    }

    static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
