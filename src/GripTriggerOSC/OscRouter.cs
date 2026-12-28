using System.Net;
using System.Net.Sockets;

namespace GripTriggerOSC;

/// <summary>Decides which programs receive the button states and regularly checks that they are still there.</summary>
sealed class OscRouter : IDisposable
{
    const string VrChatPrefix = "VRChat-Client";
    const int MaxFailures = 3;
    static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);
    static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

    sealed class Service(string name, IPEndPoint http)
    {
        public string Name { get; } = name;
        public IPEndPoint Http { get; } = http;
        public bool IsVrChat { get; } = name.StartsWith(VrChatPrefix, StringComparison.OrdinalIgnoreCase);
        public DateTime NextCheck { get; set; }
        public int Failures { get; set; }
        /// <summary>Created only after HOST_INFO has been read successfully for the first time.</summary>
        public Receiver? Receiver { get; set; }
        public string? AvatarId { get; set; }
    }

    readonly object _lock = new();
    readonly bool[] _states = new bool[Buttons.Count];
    readonly Dictionary<string, Service> _services = new(StringComparer.OrdinalIgnoreCase);
    readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    readonly OscQueryClient _client = new();
    readonly Receiver _vrChatFallback;
    bool _fallbackActive = true;
    bool _stopped;

    public OscRouter(IPEndPoint vrChatFallback)
    {
        _vrChatFallback = new Receiver(vrChatFallback, Send);
        _vrChatFallback.SetSubscriptions(AllAddresses());
        _vrChatFallback.Update(_states);
    }

    public void SetStates(bool[] states)
    {
        lock (_lock)
        {
            if (_stopped)
                return;
            states.CopyTo(_states, 0);
            foreach (var receiver in ActiveReceivers())
                receiver.Update(_states);
        }
    }

    public bool[] GetStates()
    {
        lock (_lock)
            return (bool[])_states.Clone();
    }

    /// <summary>Called when mDNS finds a service; the same service is reported repeatedly.</summary>
    public void AddService(string name, IPEndPoint http)
    {
        lock (_lock)
        {
            // A different endpoint means the program restarted, so treat it as a new receiver.
            if (!_services.TryGetValue(name, out var known) || !known.Http.Equals(http))
                _services[name] = new Service(name, http);
        }
    }

    /// <summary>VRChat reported an avatar change. The message does not say which VRChat sent it, so resync all of them.</summary>
    public void OnAvatarChanged(string? avatarId)
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            _vrChatFallback.ScheduleResync(now);
            foreach (var service in _services.Values.Where(s => s.IsVrChat))
            {
                service.AvatarId = avatarId ?? service.AvatarId;
                service.Receiver?.ScheduleResync(now);
            }
        }
    }

    public async Task RunAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            Service[] due;
            lock (_lock)
            {
                foreach (var receiver in ActiveReceivers())
                {
                    receiver.RunScheduledResync(now, _states);
                    receiver.Update(_states); // Retry anything that failed to send earlier.
                }
                due = _services.Values.Where(s => s.NextCheck <= now).ToArray();
                foreach (var service in due)
                    service.NextCheck = now + CheckInterval;
            }

            // Not awaited, so one unresponsive program cannot delay the others. The timeouts add up to less than the check interval, so checks of one service never overlap.
            foreach (var service in due)
                _ = CheckAsync(service, cancel);

            try { await Task.Delay(TickInterval, cancel); }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Releases the buttons on every receiver and sends nothing afterwards.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_stopped)
                return;
            foreach (var receiver in ActiveReceivers())
                receiver.ReleaseAll();
            _stopped = true;
        }
    }

    public void Dispose()
    {
        Stop();
        _client.Dispose();
        _socket.Dispose();
    }

    async Task CheckAsync(Service service, CancellationToken cancel)
    {
        try
        {
            var osc = await _client.GetOscEndPointAsync(service.Http, cancel);
            if (service.IsVrChat)
            {
                var avatarId = await _client.GetAvatarIdAsync(service.Http, cancel);
                OnServiceOnline(service, osc, AllAddresses(), avatarId);
            }
            else
            {
                var subscriptions = await _client.GetSubscriptionsAsync(service.Http, cancel);
                OnServiceOnline(service, osc, subscriptions, null);
            }
        }
        catch (Exception e) when (OscQueryClient.IsQueryFailure(e) || e is ObjectDisposedException)
        {
            if (!cancel.IsCancellationRequested)
                OnCheckFailed(service);
        }
    }

    void OnServiceOnline(Service service, IPEndPoint osc, bool[] subscriptions, string? avatarId)
    {
        lock (_lock)
        {
            if (_stopped || !IsCurrent(service))
                return;

            service.Failures = 0;
            bool firstTime = service.Receiver is null;
            bool wasSubscribed = service.Receiver?.HasSubscription ?? false;
            var receiver = service.Receiver ??= new Receiver(osc, Send);
            receiver.SetEndPoint(osc);
            receiver.SetSubscriptions(subscriptions);

            if (service.IsVrChat)
            {
                UseFallback(false, osc);
                if (avatarId is not null && avatarId != service.AvatarId)
                {
                    // A new connection already gets the current state, so it does not count as an avatar change.
                    if (!firstTime)
                        receiver.ScheduleResync(DateTime.UtcNow);
                    service.AvatarId = avatarId;
                }
            }

            receiver.Update(_states);

            if (receiver.HasSubscription && !wasSubscribed)
                Log.Write(Text.ServiceConnected(service.Name, osc));
            else if (!receiver.HasSubscription && wasSubscribed)
                Log.Write(Text.ServiceUnsubscribed(service.Name));
        }
    }

    void OnCheckFailed(Service service)
    {
        lock (_lock)
        {
            if (_stopped || !IsCurrent(service) || ++service.Failures < MaxFailures)
                return;

            // If the program is still there, mDNS will find it again and the state will be resent.
            _services.Remove(service.Name);
            if (service.Receiver is { HasSubscription: true })
                Log.Write(Text.ServiceOffline(service.Name));
            if (service.IsVrChat && !_services.Values.Any(s => s.IsVrChat && s.Receiver is not null))
                UseFallback(true, null);
        }
    }

    bool IsCurrent(Service service) => _services.TryGetValue(service.Name, out var current) && current == service;

    void UseFallback(bool active, IPEndPoint? foundVrChat)
    {
        if (_fallbackActive == active)
            return;
        _fallbackActive = active;
        if (active)
            _vrChatFallback.Resend(_states);
        else if (!_vrChatFallback.EndPoint.Equals(foundVrChat))
            _vrChatFallback.ReleaseAll(); // This endpoint gets no more updates, so do not leave buttons pressed there.
    }

    IEnumerable<Receiver> ActiveReceivers()
    {
        if (_fallbackActive)
            yield return _vrChatFallback;
        foreach (var service in _services.Values)
        {
            if (service.Receiver is not null)
                yield return service.Receiver;
        }
    }

    bool Send(IPEndPoint endPoint, byte[] packet)
    {
        try
        {
            _socket.SendTo(packet, endPoint);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    static bool[] AllAddresses() => Buttons.Addresses.Select(_ => true).ToArray();
}
