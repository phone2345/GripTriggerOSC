using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace GripTriggerOSC;

/// <summary>
/// This program's OSCQuery service: HTTP serves the nodes and UDP receives /avatar/change.
/// Uses TcpListener directly because HttpListener cannot pick a free port by itself.
/// </summary>
sealed class OscQueryServer : IDisposable
{
    const string AvatarChange = "/avatar/change";
    static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    readonly TcpListener _http = new(IPAddress.Loopback, 0);
    readonly UdpClient _osc = new(new IPEndPoint(IPAddress.Loopback, 0));
    readonly CancellationTokenSource _stop = new();
    readonly string _name;
    readonly Func<bool[]> _getStates;
    readonly Action<string?> _avatarChanged;
    volatile string _avatarId = "";

    public OscQueryServer(string name, Func<bool[]> getStates, Action<string?> avatarChanged)
    {
        _name = name;
        _getStates = getStates;
        _avatarChanged = avatarChanged;
        _http.Start();
        _ = AcceptAsync();
        _ = ReceiveOscAsync();
    }

    public int HttpPort => ((IPEndPoint)_http.LocalEndpoint).Port;
    public int OscPort => ((IPEndPoint)_osc.Client.LocalEndPoint!).Port;

    public void Dispose()
    {
        _stop.Cancel();
        _http.Stop();
        _osc.Dispose();
    }

    async Task ReceiveOscAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var packet = await _osc.ReceiveAsync(_stop.Token);
                foreach (var (address, text) in OscPacket.Decode(packet.Buffer))
                {
                    if (address != AvatarChange)
                        continue;
                    _avatarId = text ?? _avatarId;
                    _avatarChanged(text);
                }
            }
            catch (SocketException) { }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
        }
    }

    async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { _ = HandleAsync(await _http.AcceptTcpClientAsync(_stop.Token)); }
            catch (SocketException) { }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { return; }
        }
    }

    async Task HandleAsync(TcpClient client)
    {
        using var _ = client;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            var stream = client.GetStream();
            if (await ReadRequestLineAsync(stream, timeout.Token) is not { } requestLine)
                return;

            var (status, json) = Respond(requestLine);
            var body = json is null ? [] : Encoding.UTF8.GetBytes(json.ToJsonString());
            // A 204 response must not have a Content-Length.
            string length = status.StartsWith("204") ? "" : $"Content-Length: {body.Length}\r\n";
            var head = $"HTTP/1.1 {status}\r\nContent-Type: application/json; charset=utf-8\r\n{length}Connection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head).Concat(body).ToArray(), timeout.Token);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
    }

    /// <summary>Reads the whole header before answering; closing too early would reset the other side's connection.</summary>
    static async Task<string?> ReadRequestLineAsync(NetworkStream stream, CancellationToken cancel)
    {
        var buffer = new byte[16 * 1024];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(length), cancel);
            if (read == 0)
                return null;
            length += read;
            if (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0)
                return Encoding.ASCII.GetString(buffer, 0, buffer.AsSpan(0, length).IndexOf("\r\n"u8));
        }
        return null;
    }

    internal (string Status, JsonNode? Body) Respond(string requestLine)
    {
        var parts = requestLine.Split(' ');
        if (parts.Length != 3)
            return ("400 Bad Request", null);
        if (parts[0] != "GET")
            return ("405 Method Not Allowed", null);

        var target = parts[1].Split('?', 2);
        var path = Uri.UnescapeDataString(target[0]);
        var attribute = target.Length > 1 ? target[1].Split('&', '=')[0] : "";

        if (attribute == "HOST_INFO")
            return ("200 OK", HostInfo());

        JsonNode? node = BuildTree();
        foreach (var name in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            node = node?["CONTENTS"]?[name];
        if (node is null)
            return ("404 Not Found", null);
        if (attribute == "")
            return ("200 OK", node);

        // The specification requires 204 when the node exists but does not have the attribute.
        return node[attribute] is { } value
            ? ("200 OK", new JsonObject { [attribute] = value.DeepClone() })
            : ("204 No Content", null);
    }

    JsonObject HostInfo() => new()
    {
        ["NAME"] = _name,
        ["OSC_IP"] = "127.0.0.1",
        ["OSC_PORT"] = OscPort,
        ["OSC_TRANSPORT"] = "UDP",
        ["EXTENSIONS"] = new JsonObject { ["ACCESS"] = true, ["VALUE"] = true, ["DESCRIPTION"] = true },
    };

    JsonObject BuildTree()
    {
        var root = Container("/", "GripTriggerOSC");
        AddLeaf(root, AvatarChange, "Current VRChat avatar", access: 2, type: "s", _avatarId);

        var states = _getStates();
        for (int i = 0; i < Buttons.Addresses.Length; i++)
        {
            int button = Buttons.ButtonOf(i);
            AddLeaf(root, Buttons.Addresses[i], Buttons.Names[button] + ", true while pressed", access: 1, type: "T", states[button]);
        }
        return root;
    }

    static JsonObject Container(string path, string description) => new()
    {
        ["DESCRIPTION"] = description,
        ["FULL_PATH"] = path,
        ["ACCESS"] = 0,
        ["CONTENTS"] = new JsonObject(),
    };

    static void AddLeaf(JsonObject root, string address, string description, int access, string type, JsonNode value)
    {
        var names = address.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var contents = root["CONTENTS"]!.AsObject();
        for (int i = 0; i < names.Length - 1; i++)
        {
            if (contents[names[i]] is null)
                contents[names[i]] = Container("/" + string.Join('/', names[..(i + 1)]), "");
            contents = contents[names[i]]!["CONTENTS"]!.AsObject();
        }

        contents[names[^1]] = new JsonObject
        {
            ["DESCRIPTION"] = description,
            ["FULL_PATH"] = address,
            ["ACCESS"] = access,
            ["TYPE"] = type,
            ["VALUE"] = new JsonArray(value),
        };
    }
}
