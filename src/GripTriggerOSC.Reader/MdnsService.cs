using System.Net;
using System.Net.Sockets;
using Makaretu.Dns;

namespace GripTriggerOSC;

/// <summary>Advertises this program over mDNS and finds other OSCQuery programs on this computer.</summary>
sealed class MdnsService : IDisposable
{
    const string OscJson = "_oscjson._tcp";
    const string OscUdp = "_osc._udp";
    static readonly TimeSpan QueryInterval = TimeSpan.FromSeconds(5);

    readonly MulticastService _mdns = new();
    readonly ServiceDiscovery _discovery;
    readonly string _ownName;
    readonly Action<string, IPEndPoint> _serviceFound;
    readonly Timer _queryTimer;

    public MdnsService(string ownName, int httpPort, int oscPort, Action<string, IPEndPoint> serviceFound)
    {
        _ownName = ownName;
        _serviceFound = serviceFound;
        _discovery = new ServiceDiscovery(_mdns);
        _queryTimer = new Timer(_ => Query());

        _mdns.AnswerReceived += OnAnswer;
        // Queries can only be sent once a network interface is ready, including adapters added later.
        _mdns.NetworkInterfaceDiscovered += (_, _) => Query();

        // Advertise only 127.0.0.1 so other computers on the network cannot connect.
        _discovery.Advertise(new ServiceProfile(ownName, OscJson, (ushort)httpPort, [IPAddress.Loopback]));
        _discovery.Advertise(new ServiceProfile(ownName, OscUdp, (ushort)oscPort, [IPAddress.Loopback]));

        _mdns.Start();
        _queryTimer.Change(QueryInterval, QueryInterval);
    }

    public void Dispose()
    {
        _queryTimer.Dispose();
        try { _discovery.Unadvertise(); }
        catch (Exception e) when (e is SocketException or InvalidOperationException) { }
        _discovery.Dispose();
        _mdns.Dispose();
    }

    void Query() => Send(OscJson + ".local", DnsType.PTR);

    void Send(DomainName name, DnsType type)
    {
        try { _mdns.SendQuery(name, DnsClass.IN, type); }
        catch (Exception e) when (e is SocketException or InvalidOperationException or ObjectDisposedException) { }
    }

    void OnAnswer(object? sender, MessageEventArgs e)
    {
        var records = e.Message.Answers.Concat(e.Message.AdditionalRecords).Where(r => r.TTL > TimeSpan.Zero).ToList();
        if (!records.Any(r => IsOscJson(r) && r is PTRRecord or SRVRecord))
            return;
        if (!LocalAddress.IsLocal(e.RemoteEndPoint.Address))
            return;

        foreach (var (name, endPoint) in ReadServices(records))
        {
            if (!name.Equals(_ownName, StringComparison.OrdinalIgnoreCase))
                _serviceFound(name, endPoint);
        }

        // Some programs answer with only a name, so ask again to get the port.
        foreach (var pointer in records.OfType<PTRRecord>().Where(IsOscJson))
        {
            if (!records.OfType<SRVRecord>().Any(srv => srv.Name == pointer.DomainName))
                Send(pointer.DomainName, DnsType.SRV);
        }
    }

    /// <summary>The caller must first check that the message came from this computer.</summary>
    internal static IEnumerable<(string Name, IPEndPoint EndPoint)> ReadServices(IReadOnlyCollection<ResourceRecord> records)
    {
        foreach (var service in records.OfType<SRVRecord>().Where(IsOscJson))
        {
            var addresses = records.OfType<ARecord>()
                .Where(a => a.Name == service.Target && LocalAddress.IsLocal(a.Address))
                .Select(a => a.Address)
                .ToList();
            var address = addresses.Find(IPAddress.IsLoopback) ?? addresses.FirstOrDefault() ?? IPAddress.Loopback;
            yield return (service.Name.Labels[0], new IPEndPoint(address, service.Port));
        }
    }

    /// <summary>A PTR record is named after the service type itself; an SRV record has the service name in front of it.</summary>
    static bool IsOscJson(ResourceRecord record)
    {
        var labels = record.Name.Labels;
        int typeStart = record is SRVRecord ? 1 : 0;
        return labels.Count >= typeStart + 2 &&
               labels[typeStart].Equals("_oscjson", StringComparison.OrdinalIgnoreCase) &&
               labels[typeStart + 1].Equals("_tcp", StringComparison.OrdinalIgnoreCase);
    }
}
