using System.Diagnostics;
using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Makaretu.Dns;

// End-to-end test: starts GripTriggerOSC --simulate and checks its real behavior with fake OSCQuery programs.
// Usage: FakeReceiver <path to the GripTriggerOSC executable>
// This test does not connect to SteamVR and does not install anything.

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.WriteLine("用法：FakeReceiver <GripTriggerOSC 執行檔路徑>");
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
    Section("訂閱與傳送");
    Check("Fake-Full 收到兩組共 8 個位址", await WaitFor(() => all.All(a => full.Packets.Any(p => p.Address == a && p.Value)), 15));
    Check("假 VRChat 沒有公開參數也收到兩組共 8 個位址", await WaitFor(() => all.All(a => vrChat.Packets.Any(p => p.Address == a && p.Value)), 10));
    Check("Fake-AvatarOnly 只收到 /avatar/parameters 這一組",
        await WaitFor(() => all[..4].All(a => avatarOnly.Packets.Any(p => p.Address == a && p.Value)), 10) &&
        avatarOnly.Packets.All(p => all[..4].Contains(p.Address)));
    Check("Fake-Partial 收到公開的位址", partial.Packets.Any(p => p.Value));
    Check("Fake-Partial 沒有收到其他位址", partial.Packets.All(p => p.Address == all[7]));
    Check("連上時先收到 8 個位址的目前狀態", full.Packets.Take(8).Select(p => p.Address).SequenceEqual(all));
    Check("Fake-Full 沒有重複的狀態", CountRepeats(full.Packets) == 0);

    Section("本程式的 OSCQuery 服務");
    Check("mDNS 找得到 _oscjson._tcp", await WaitFor(() => finder.Http is not null, 10));
    Check("mDNS 找得到 _osc._udp", await WaitFor(() => finder.Osc is not null, 10));
    if (finder.Http is { } http && finder.Osc is { } osc)
        await CheckServer(http, osc);

    // These use different receivers and do not affect each other, so run them together to save time.
    Section("換角色、離線與重新上線");
    await Task.WhenAll(CheckAvatarChange(), CheckOffline());

    Section("單一執行與結束");
    using (var second = Process.Start(new ProcessStartInfo(exe, "--simulate") { RedirectStandardOutput = true })!)
    {
        bool exited = second.WaitForExit(10000);
        if (!exited)
            second.Kill();
        Check("第二份會自行結束", exited && second.ExitCode == 1);
    }

    // Ask it to exit while a button is pressed; otherwise this would not prove that releases are sent.
    await WaitFor(() => partial.Packets.LastOrDefault()?.Value == true, 10);
    RequestStop(app);
    Check("能正常結束", app.WaitForExit(10000) && app.ExitCode == 0);
    await Task.Delay(300);
    foreach (var receiver in new[] { full, avatarOnly, partial, vrChat })
    {
        var expected = receiver == partial ? all[7..] : receiver == avatarOnly ? all[..4] : all;
        Check($"{receiver.Name} 最後收到的都是 false",
            receiver.Packets.TakeLast(expected.Length).Select(p => (p.Address, p.Value)).SequenceEqual(expected.Select(a => (a, false))));
    }

    Section("整體");
    // A real VRChat would do this: send its own float parameter to a program that publishes /avatar.
    await otherSender.SendAsync("/avatar/parameters/Voice\0\0\0\0,f\0\0\0\0\0\0"u8.ToArray(), new IPEndPoint(IPAddress.Loopback, parentOnly.OscPort));
    int otherPort = ((IPEndPoint)otherSender.Client.LocalEndPoint!).Port;
    Check("其他程式的封包不會算成本程式送的", await WaitForPacket(() => parentOnly.CountFrom(otherPort) == 1) && parentOnly.MalformedCount == 0);
    Check("只公開上層 /avatar 的程式沒有收到任何封包", parentOnly.Packets.Length == 0);
    Check("只公開唯讀節點的程式沒有收到任何封包", readOnly.Packets.Length == 0);
    foreach (var receiver in new[] { full, avatarOnly, partial, parentOnly, readOnly, vrChat })
        Check($"{receiver.Name} 的封包格式全部正確（{receiver.Packets.Length} 個）", receiver.MalformedCount == 0);
}
finally
{
    if (!app.HasExited)
        app.Kill();
}

Console.WriteLine();
if (failures > 0)
    Console.WriteLine("GripTriggerOSC 的輸出：\n" + Output());
Console.WriteLine(failures == 0 ? "全部通過" : $"{failures} 項失敗");
return failures == 0 ? 0 : 1;

string Output() { lock (output) return output.ToString(); }

static string Tree(string avatarContents, string ctrlInputContents) =>
    """{"FULL_PATH":"/","CONTENTS":{"avatar":{"CONTENTS":{"parameters":{"CONTENTS":{"CtrlInput":{"CONTENTS":{"""
    + avatarContents + "}}}}}}," + "\"CtrlInput\":{\"CONTENTS\":{" + ctrlInputContents + "}}}}";

static void Section(string title) => Console.WriteLine($"\n[{title}]");

void Check(string name, bool ok)
{
    Console.WriteLine($"  {(ok ? "通過" : "失敗")}  {name}");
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
            throw new InvalidOperationException("GripTriggerOSC 提早結束，結束代碼 " + app.ExitCode);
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
        Console.WriteLine("  通知後的補送時間（秒）：" + string.Join("、", times.Select(t => t.ToString("0.00"))));
        Check("通知後約 1 秒與 4 秒各補送一次", times.Count == 2 && times[0] is > 0.9 and < 1.7 && times[1] is > 3.9 and < 4.7);
    }

    var polled = DateTime.UtcNow;
    vrChat.AvatarId = "avtr_third";
    Check("沒有通知時，由輪詢發現換角色並補送", await WaitFor(() => RepeatTimes(vrChat.PacketsSince(polled), polled).Count == 2, 13));
}

async Task CheckOffline()
{
    // The program announces the connection first, so a second mention means offline in any language.
    full.Online = false;
    Check("連續失敗 3 次後視為離線", await WaitFor(() => Output().Split("Fake-Full").Length > 2, 25));
    var offline = DateTime.UtcNow;
    await Task.Delay(2500);
    Check("離線後不再傳送", full.PacketsSince(offline.AddMilliseconds(200)).Length == 0);
    full.Online = true;
    var online = DateTime.UtcNow;
    Check("重新上線後補送 8 個位址", await WaitFor(() => full.PacketsSince(online).Take(8).Select(p => p.Address).SequenceEqual(all), 15));
}
async Task CheckServer(IPEndPoint http, IPEndPoint osc)
{
    using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = new Uri($"http://{http}") };
    async Task<JsonElement> Get(string path) => JsonDocument.Parse(await client.GetStringAsync(path)).RootElement;

    var info = await Get("/?HOST_INFO");
    Check("HOST_INFO 的 port 與 _osc._udp 相同", info.GetProperty("OSC_PORT").GetInt32() == osc.Port);

    var root = (await Get("/")).GetProperty("CONTENTS");
    var avatar = root.GetProperty("avatar").GetProperty("CONTENTS");
    Check("節點樹公開 /avatar/change（ACCESS 2）", avatar.GetProperty("change").GetProperty("ACCESS").GetInt32() == 2);
    foreach (var parent in new[] { avatar.GetProperty("parameters").GetProperty("CONTENTS"), root })
    {
        var outputs = parent.GetProperty("CtrlInput").GetProperty("CONTENTS").EnumerateObject().ToArray();
        Check($"節點樹公開 {outputs[0].Value.GetProperty("FULL_PATH")} 等 4 個輸出（ACCESS 1）",
            outputs.Length == 4 && outputs.All(n => n.Value.GetProperty("ACCESS").GetInt32() == 1));
    }

    Check("單一節點查詢", (await Get(all[4])).GetProperty("FULL_PATH").GetString() == all[4]);
    var values = new HashSet<JsonValueKind>();
    for (int i = 0; i < 50 && values.Count < 2; i++)
    {
        values.Add((await Get(all[4] + "?VALUE")).GetProperty("VALUE")[0].ValueKind);
        await Task.Delay(100);
    }
    Check("屬性查詢的 VALUE 會隨按鍵改變", values.SetEquals([JsonValueKind.True, JsonValueKind.False]));
    Check("不存在的節點回覆 404", (await client.GetAsync("/nothing")).StatusCode == HttpStatusCode.NotFound);
    Check("沒有的屬性回覆 204", (await client.GetAsync("/avatar?VALUE")).StatusCode == HttpStatusCode.NoContent);

    var system = IPGlobalProperties.GetIPGlobalProperties();
    Check("HTTP 只綁在 127.0.0.1",
        system.GetActiveTcpListeners().Where(l => l.Port == http.Port).All(l => l.Address.Equals(IPAddress.Loopback)));
    Check("OSC 只綁在 127.0.0.1",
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
