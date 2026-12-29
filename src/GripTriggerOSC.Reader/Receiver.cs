using System.Net;

namespace GripTriggerOSC;

/// <summary>
/// An OSC receiver. Remembers the state last sent to it and sends only what changed.
/// Not thread-safe; OscRouter does the locking.
/// </summary>
sealed class Receiver(IPEndPoint endPoint, Func<IPEndPoint, byte[], bool> send)
{
    static readonly TimeSpan FirstResync = TimeSpan.FromSeconds(1);
    static readonly TimeSpan SecondResync = FirstResync + TimeSpan.FromSeconds(3);

    /// <summary>The last value sent; null means nothing was sent yet, so the next Update always sends.</summary>
    readonly bool?[] _sent = new bool?[Buttons.Addresses.Length];
    readonly Queue<DateTime> _resyncTimes = new();
    bool[] _subscribed = new bool[Buttons.Addresses.Length];

    public IPEndPoint EndPoint { get; private set; } = endPoint;

    public bool HasSubscription => _subscribed.Contains(true);

    public void SetEndPoint(IPEndPoint endPoint)
    {
        if (EndPoint.Equals(endPoint))
            return;
        EndPoint = endPoint;
        Array.Clear(_sent);
    }

    /// <summary>Uses the same order as Buttons.Addresses.</summary>
    public void SetSubscriptions(bool[] subscribed)
    {
        for (int i = 0; i < _sent.Length; i++)
        {
            if (!subscribed[i])
                _sent[i] = null;
        }
        _subscribed = subscribed;
    }

    public void Update(bool[] states)
    {
        for (int i = 0; i < _sent.Length; i++)
        {
            bool state = states[Buttons.ButtonOf(i)];
            if (_subscribed[i] && _sent[i] != state)
                Send(i, state);
        }
    }

    /// <summary>Sends everything again, whatever was sent before.</summary>
    public void Resend(bool[] states)
    {
        Array.Clear(_sent);
        Update(states);
    }

    public void ReleaseAll() => Resend(new bool[Buttons.Count]);

    /// <summary>The avatar change message can arrive before the parameters are ready, so resync twice with a delay.</summary>
    public void ScheduleResync(DateTime now)
    {
        _resyncTimes.Clear();
        _resyncTimes.Enqueue(now + FirstResync);
        _resyncTimes.Enqueue(now + SecondResync);
    }

    public void RunScheduledResync(DateTime now, bool[] states)
    {
        bool due = false;
        while (_resyncTimes.TryPeek(out var time) && time <= now)
        {
            _resyncTimes.Dequeue();
            due = true;
        }
        if (due)
            Resend(states);
    }

    void Send(int address, bool value)
    {
        bool ok = send(EndPoint, OscPacket.EncodeBool(Buttons.Addresses[address], value));
        _sent[address] = ok ? value : null;
    }
}
