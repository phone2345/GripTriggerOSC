using System.Diagnostics;
using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Makaretu.Dns;

// End-to-end test: starts GripTriggerOSC-Reader --simulate and checks its real behavior with fake OSCQuery programs.
// Usage: FakeReceiver <path to the GripTriggerOSC-Reader executable>
// This test does not connect to SteamVR and does not install anything.

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.WriteLine("Usage: FakeReceiver <path to the GripTriggerOSC-Reader executable>");
    return 2;
}

string[] names = ["LeftTriggerClick", "LeftGripClick", "RightTriggerClick", "RightGripClick"];
string[] all = [.. names.Select(n => "/avatar/parameters/CtrlInput/" + n), .. names.Select(n => "/CtrlInput/" + n)];
const string AllWritable = """
    "LeftTriggerClick":{"ACCESS":3},"LeftGripClick":{"ACCESS":2},"RightTriggerClick":{},"RightGripClick":{"ACCESS":3}
    """;
int failures = 0;
string exe = Path.GetFullPath(args[0]); // Windows cannot directly start a relative path that uses / as the separator.

using var full = new FakeOscQueryReceiver("Fake-Full", Tree(AllWritable, AllWritable));
using var avatarOnly = new FakeOscQueryReceiver("Fake-AvatarOnly", Tree(AllWritable, ""));
using var partial = new FakeOscQueryReceiver("Fake-Partial", Tree("", """ "RightGripClick":{"ACCESS":2} """));
using var parentOnly = new FakeOscQueryReceiver("Fake-ParentOnly", """{"CONTENTS":{"avatar":{"FULL_PATH":"/avatar","ACCESS":2}}}""");
using var readOnly = new FakeOscQueryReceiver("Fake-ReadOnly", Tree(""" "LeftTriggerClick":{"ACCESS":1} """, """ "LeftTriggerClick":{"ACCESS":1} """));
using var vrChat = new FakeOscQueryReceiver("VRChat-Client-FAKE01", """{"CONTENTS":{}}""");
using var finder = new ServiceFinder();
using var otherSender = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));

using var app = Process.Start(new ProcessStartInfo(exe, "--simulate")
{
    RedirectStandardOutput = true,
    StandardOutputEncoding = Encoding.UTF8,
})!;
var output = new StringBuilder();
app.OutputDataReceived += (_, e) => { lock (output) output.AppendLine(e.Data); };
app.BeginOutputReadLine();

try
{
    Section("Subscribing and sending");
    Check("Fake-Full receives all 8 addresses of both sets", await WaitFor(() => all.All(a => full.Packets.Any(p => p.Address == a && p.Value)), 15));
    Check("The fake VRChat receives all 8 addresses without publishing them", await WaitFor(() => all.All(a => vrChat.Packets.Any(p => p.Address == a && p.Value)), 10));
    Check("Fake-AvatarOnly receives only the /avatar/parameters set",
        await WaitFor(() => all[..4].All(a => avatarOnly.Packets.Any(p => p.Address == a && p.Value)), 10) &&
        avatarOnly.Packets.All(p => all[..4].Contains(p.Address)));
    Check("Fake-Partial receives the address it publishes", partial.Packets.Any(p => p.Value));
    Check("Fake-Partial receives no other address", partial.Packets.All(p => p.Address == all[7]));
    Check("The current state of all 8 addresses arrives first", full.Packets.Take(8).Select(p => p.Address).SequenceEqual(all));
    Check("Fake-Full receives no repeated state", CountRepeats(full.Packets) == 0);

    Section("OSCQuery service of the program");
    Check("mDNS finds _oscjson._tcp", await WaitFor(() => finder.Http is not null, 10));
    Check("mDNS finds _osc._udp", await WaitFor(() => finder.Osc is not null, 10));
    if (finder.Http is { } http && finder.Osc is { } osc)
        await CheckServer(http, osc);

    // These use different receivers and do not affect each other, so run them together to save time.
    Section("Avatar change, going offline and coming back");
    await Task.WhenAll(CheckAvatarChange(), CheckOffline());

    Section("Single instance and exit");
    using (var debugSwitch = Process.Start(exe, "--debug-mode-switch"))
        Check("The debug mode switch exits at once", debugSwitch.WaitForExit(10000) && debugSwitch.ExitCode == 0);
    using (var second = Process.Start(new ProcessStartInfo(exe, "--simulate") { RedirectStandardOutput = true })!)
    {
        bool exited = second.WaitForExit(10000);
        if (!exited)
            second.Kill();
        Check("A second copy exits by itself", exited && second.ExitCode == 1);
    }

    // Ask it to exit while a button is pressed; otherwise this would not prove that releases are sent.
    await WaitFor(() => partial.Packets.LastOrDefault()?.Value == true, 10);
    RequestStop(app);
    Check("Exits normally", app.WaitForExit(10000) && app.ExitCode == 0);
    await Task.Delay(300);
    foreach (var receiver in new[] { full, avatarOnly, partial, vrChat })
    {
        var expected = receiver == partial ? all[7..] : receiver == avatarOnly ? all[..4] : all;
        Check($"{receiver.Name} receives false for everything at the end",
            receiver.Packets.TakeLast(expected.Length).Select(p => (p.Address, p.Value)).SequenceEqual(expected.Select(a => (a, false))));
    }

    Section("Overall");
    // A real VRChat would do this: send its own float parameter to a program that publishes /avatar.
    await otherSender.SendAsync("/avatar/parameters/Voice\0\0\0\0,f\0\0\0\0\0\0"u8.ToArray(), new IPEndPoint(IPAddress.Loopback, parentOnly.OscPort));
    int otherPort = ((IPEndPoint)otherSender.Client.LocalEndPoint!).Port;
    Check("Packets from other programs are not counted", await WaitForPacket(() => parentOnly.CountFrom(otherPort) == 1) && parentOnly.MalformedCount == 0);
    Check("Publishing only the parent /avatar receives nothing", parentOnly.Packets.Length == 0);
    Check("Publishing only a read-only node receives nothing", readOnly.Packets.Length == 0);
    foreach (var receiver in new[] { full, avatarOnly, partial, parentOnly, readOnly, vrChat })
        Check($"All packets to {receiver.Name} are well-formed ({receiver.Packets.Length})", receiver.MalformedCount == 0);
}
finally
{
    if (!app.HasExited)
        app.Kill();
}

Console.WriteLine();
if (failures > 0)
    Console.WriteLine("Output of GripTriggerOSC:\n" + Output());
Console.WriteLine(failures == 0 ? "All passed" : $"{failures} failed");
return failures == 0 ? 0 : 1;

string Output() { lock (output) return output.ToString(); }

static string Tree(string avatarContents, string ctrlInputContents) =>
    """{"FULL_PATH":"/","CONTENTS":{"avatar":{"CONTENTS":{"parameters":{"CONTENTS":{"CtrlInput":{"CONTENTS":{"""
    + avatarContents + "}}}}}}," + "\"CtrlInput\":{\"CONTENTS\":{" + ctrlInputContents + "}}}}";

static void Section(string title) => Console.WriteLine($"\n[{title}]");

void Check(string name, bool ok)
{
    Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok)
        Interlocked.Increment(ref failures);
}

async Task<bool> WaitFor(Func<bool> condition, double seconds)
{
    var clock = Stopwatch.StartNew();
    while (clock.Elapsed.TotalSeconds < seconds)
    {
        if (condition())
            return true;
        if (app.HasExited)
            throw new InvalidOperationException("GripTriggerOSC exited early with code " + app.ExitCode);
        await Task.Delay(50);
    }
    return condition();
}

/// Unlike WaitFor, this works after GripTriggerOSC has exited.
static async Task<bool> WaitForPacket(Func<bool> condition)
{
    for (int i = 0; i < 40 && !condition(); i++)
        await Task.Delay(50);
    return condition();
}

/// How many times an address received the same value twice in a row.
static int CountRepeats(FakeOscQueryReceiver.Packet[] packets) =>
    packets.GroupBy(p => p.Address).Sum(g => g.Zip(g.Skip(1)).Count(pair => pair.First.Value == pair.Second.Value));

/// A resync delivers 8 addresses within a very short time; a normal state change delivers only 2.
static List<double> RepeatTimes(FakeOscQueryReceiver.Packet[] packets, DateTime since)
{
    var times = new List<double>();
    for (int i = 0; i + 7 < packets.Length; i++)
    {
        if ((packets[i + 7].Time - packets[i].Time).TotalMilliseconds < 100 &&
            packets.Skip(i).Take(8).Select(p => p.Address).Distinct().Count() == 8)
        {
            times.Add((packets[i].Time - since).TotalSeconds);
            i += 7;
        }
    }
    return times;
}

async Task CheckAvatarChange()
{
    if (finder.Osc is { } osc)
    {
        // Let the polling of the initial connection finish before announcing the avatar change over OSC.
        await Task.Delay(6000);
        vrChat.AvatarId = "avtr_second";
        var changed = DateTime.UtcNow;
        await SendAvatarChange(osc, "avtr_second");
        await Task.Delay(5000);
        var times = RepeatTimes(vrChat.PacketsSince(changed), changed);
        Console.WriteLine("  Resyncs after the notification (seconds): " + string.Join(", ", times.Select(t => t.ToString("0.00"))));
        Check("Resyncs about 1 and 4 seconds after the notification", times.Count == 2 && times[0] is > 0.9 and < 1.7 && times[1] is > 3.9 and < 4.7);
    }

    var polled = DateTime.UtcNow;
    vrChat.AvatarId = "avtr_third";
    Check("Polling finds an avatar change without a notification and resyncs", await WaitFor(() => RepeatTimes(vrChat.PacketsSince(polled), polled).Count == 2, 13));
}

async Task CheckOffline()
{
    // The program announces the connection first, so a second mention means offline in any language.
    full.Online = false;
    Check("Counts as offline after 3 failures in a row", await WaitFor(() => Output().Split("Fake-Full").Length > 2, 25));
    var offline = DateTime.UtcNow;
    await Task.Delay(2500);
    Check("Nothing is sent while offline", full.PacketsSince(offline.AddMilliseconds(200)).Length == 0);
    full.Online = true;
    var online = DateTime.UtcNow;
    Check("All 8 addresses are sent again after coming back", await WaitFor(() => full.PacketsSince(online).Take(8).Select(p => p.Address).SequenceEqual(all), 15));
}
async Task CheckServer(IPEndPoint http, IPEndPoint osc)
{
    using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = new Uri($"http://{http}") };
    async Task<JsonElement> Get(string path) => JsonDocument.Parse(await client.GetStringAsync(path)).RootElement;

    var info = await Get("/?HOST_INFO");
    Check("HOST_INFO has the same port as _osc._udp", info.GetProperty("OSC_PORT").GetInt32() == osc.Port);

    var root = (await Get("/")).GetProperty("CONTENTS");
    var avatar = root.GetProperty("avatar").GetProperty("CONTENTS");
    Check("The tree publishes /avatar/change (ACCESS 2)", avatar.GetProperty("change").GetProperty("ACCESS").GetInt32() == 2);
    foreach (var parent in new[] { avatar.GetProperty("parameters").GetProperty("CONTENTS"), root })
    {
        var outputs = parent.GetProperty("CtrlInput").GetProperty("CONTENTS").EnumerateObject().ToArray();
        Check($"The tree publishes {outputs[0].Value.GetProperty("FULL_PATH")} and the other 3 outputs (ACCESS 1)",
            outputs.Length == 4 && outputs.All(n => n.Value.GetProperty("ACCESS").GetInt32() == 1));
    }

    Check("A single node can be queried", (await Get(all[4])).GetProperty("FULL_PATH").GetString() == all[4]);
    var values = new HashSet<JsonValueKind>();
    for (int i = 0; i < 50 && values.Count < 2; i++)
    {
        values.Add((await Get(all[4] + "?VALUE")).GetProperty("VALUE")[0].ValueKind);
        await Task.Delay(100);
    }
    Check("The VALUE attribute follows the buttons", values.SetEquals([JsonValueKind.True, JsonValueKind.False]));
    Check("A missing node returns 404", (await client.GetAsync("/nothing")).StatusCode == HttpStatusCode.NotFound);
    Check("A missing attribute returns 204", (await client.GetAsync("/avatar?VALUE")).StatusCode == HttpStatusCode.NoContent);

    var system = IPGlobalProperties.GetIPGlobalProperties();
    Check("HTTP listens only on 127.0.0.1",
        system.GetActiveTcpListeners().Where(l => l.Port == http.Port).All(l => l.Address.Equals(IPAddress.Loopback)));
    Check("OSC listens only on 127.0.0.1",
        system.GetActiveUdpListeners().Where(l => l.Port == osc.Port).All(l => l.Address.Equals(IPAddress.Loopback)));
}

static async Task SendAvatarChange(IPEndPoint osc, string avatarId)
{
    static string Pad(string text) => text.PadRight(text.Length + 4 - text.Length % 4, '\0');
    using var udp = new UdpClient();
    await udp.SendAsync(Encoding.ASCII.GetBytes(Pad("/avatar/change") + Pad(",s") + Pad(avatarId)), osc);
}

static void RequestStop(Process process)
{
    if (OperatingSystem.IsWindows())
    {
        using var pipe = new NamedPipeClientStream(".", $"GripTriggerOSC-{Environment.UserName}", PipeDirection.Out);
        pipe.Connect(3000);
    }
    else
    {
        Process.Start("kill", ["-TERM", process.Id.ToString()]).WaitForExit();
    }
}

/// Finds the services advertised by GripTriggerOSC over mDNS, like VRChat does.
sealed class ServiceFinder : IDisposable
{
    readonly MulticastService _mdns = new();
    readonly Timer _timer;

    public ServiceFinder()
    {
        _mdns.AnswerReceived += (_, e) =>
        {
            foreach (var srv in e.Message.Answers.Concat(e.Message.AdditionalRecords).OfType<SRVRecord>())
            {
                if (!srv.Name.Labels[0].StartsWith("GripTriggerOSC-"))
                    continue;
                var endPoint = new IPEndPoint(IPAddress.Loopback, srv.Port);
                if (srv.Name.Labels[1] == "_oscjson")
                    Http = endPoint;
                else if (srv.Name.Labels[1] == "_osc")
                    Osc = endPoint;
            }
        };
        _mdns.Start();
        _timer = new Timer(_ =>
        {
            _mdns.SendQuery("_oscjson._tcp.local", type: DnsType.PTR);
            _mdns.SendQuery("_osc._udp.local", type: DnsType.PTR);
        }, null, 1000, 2000);
    }

    public volatile IPEndPoint? Http;
    public volatile IPEndPoint? Osc;

    public void Dispose()
    {
        _timer.Dispose();
        _mdns.Dispose();
    }
}
