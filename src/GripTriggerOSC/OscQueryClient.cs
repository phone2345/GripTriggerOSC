using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace GripTriggerOSC;

/// <summary>Reads OSCQuery data from other programs.</summary>
sealed class OscQueryClient : IDisposable
{
    // Only connects to this computer, so the system proxy must not be used.
    readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(2),
        MaxResponseContentBufferSize = 32 * 1024 * 1024,
    };

    public void Dispose() => _http.Dispose();

    /// <summary>Gets the endpoint where the other program receives OSC from its HOST_INFO.</summary>
    public async Task<IPEndPoint> GetOscEndPointAsync(IPEndPoint http, CancellationToken cancel)
    {
        using var json = await GetJsonAsync(http, "/?HOST_INFO", cancel);
        return ReadOscEndPoint(json.RootElement, http);
    }

    public async Task<bool[]> GetSubscriptionsAsync(IPEndPoint http, CancellationToken cancel)
    {
        using var json = await GetJsonAsync(http, "/", cancel);
        return ReadSubscriptions(json.RootElement);
    }

    /// <summary>The current avatar ID, or null if it cannot be read, for example before VRChat has loaded an avatar.</summary>
    public async Task<string?> GetAvatarIdAsync(IPEndPoint http, CancellationToken cancel)
    {
        try
        {
            using var json = await GetJsonAsync(http, "/avatar/change", cancel);
            return ReadAvatarId(json.RootElement);
        }
        catch (Exception e) when (IsQueryFailure(e) && !cancel.IsCancellationRequested)
        {
            return null;
        }
    }

    public static bool IsQueryFailure(Exception e) =>
        e is HttpRequestException or OperationCanceledException or JsonException or IOException;

    internal static IPEndPoint ReadOscEndPoint(JsonElement hostInfo, IPEndPoint http)
    {
        if (hostInfo.ValueKind != JsonValueKind.Object)
            throw new JsonException("HOST_INFO is not an object");

        // Per the specification, a missing OSC_PORT means the same port as HTTP.
        int port = http.Port;
        if (hostInfo.TryGetProperty("OSC_PORT", out var portValue) &&
            (portValue.ValueKind != JsonValueKind.Number || !portValue.TryGetInt32(out port) || port is < 1 or > 65535))
            throw new JsonException("OSC_PORT is invalid");

        // OSC_IP can be 0.0.0.0 or another computer; accept only addresses that belong to this one.
        var address = http.Address;
        if (hostInfo.TryGetProperty("OSC_IP", out var ipValue) && ipValue.ValueKind == JsonValueKind.String &&
            IPAddress.TryParse(ipValue.GetString(), out var parsed) &&
            parsed.AddressFamily == AddressFamily.InterNetwork && LocalAddress.IsLocal(parsed))
            address = parsed;

        return new IPEndPoint(address, port);
    }

    /// <summary>Only a full, writable address counts as a subscription; publishing just a parent node does not.</summary>
    internal static bool[] ReadSubscriptions(JsonElement root) =>
        Buttons.Addresses.Select(address => FindNode(root, address) is { } node && IsWritable(node)).ToArray();

    internal static string? ReadAvatarId(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("VALUE", out var value))
            return null;
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0)
            value = value[0];
        return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } id ? id : null;
    }

    static JsonElement? FindNode(JsonElement node, string address)
    {
        foreach (var name in address.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (node.ValueKind != JsonValueKind.Object ||
                !node.TryGetProperty("CONTENTS", out var contents) || contents.ValueKind != JsonValueKind.Object ||
                !contents.TryGetProperty(name, out node))
                return null;
        }
        return node.ValueKind == JsonValueKind.Object ? node : null;
    }

    static bool IsWritable(JsonElement node) =>
        !node.TryGetProperty("ACCESS", out var access) ||
        (access.ValueKind == JsonValueKind.Number && access.TryGetInt32(out int flags) && (flags & 2) != 0);

    async Task<JsonDocument> GetJsonAsync(IPEndPoint http, string pathAndQuery, CancellationToken cancel) =>
        JsonDocument.Parse(await _http.GetByteArrayAsync($"http://{http}{pathAndQuery}", cancel));
}
