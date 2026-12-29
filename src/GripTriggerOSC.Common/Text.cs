using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace GripTriggerOSC;

/// <summary>
/// Every message shown to the user. The texts are in languages/*.json, and each key is the name of the member here.
/// </summary>
static class Text
{
    public const string ResourceFolder = "languages/";

    static Dictionary<string, string> _texts = Load(DetectLanguage());

    public static string Usage => Get();
    public static string PressAnyKey => Get();
    public static string Error(object details) => Format(nameof(Error), details);
    public static string Button(int button) => Get(Buttons.Names[button]);
    public static string ButtonChanged(int button, bool pressed) => $"{Button(button)} {Get(pressed ? "Pressed" : "Released")}";

    // Starting and stopping
    public static string AlreadyRunning => Get();
    public static string StartedInBackground => Get();
    public static string ReaderDidNotStart(string logFile) => Format(nameof(ReaderDidNotStart), logFile);
    public static string HowToAdjust => Get();
    public static string OtherDidNotExit => Get();
    public static string CannotReceiveStop(string details) => Format(nameof(CannotReceiveStop), details);
    public static string Simulating => Get();

    // Installation
    public static string Installed(string folder) => Format(nameof(Installed), folder);
    public static string Extracted(string folder) => Format(nameof(Extracted), folder);
    public static string DevelopmentBuild => Get();
    public static string NothingToUninstall(string folder) => Format(nameof(NothingToUninstall), folder);
    public static string NotUninstalledYet => Get();
    public static string Uninstalled => Get();
    public static string MayDeleteFolder(string folder) => Format(nameof(MayDeleteFolder), folder);

    // SteamVR
    public static string SteamVrNotFound => Get();
    public static string SteamVrTooOld => Get();
    public static string SteamVrNotRunning => Get();
    public static string Connected => Get();
    public static string Keys => Get();
    public static string DebugMode => Get();
    public static string CannotOpenWindow => Get();
    public static string RetryingConnection(string details) => Format(nameof(RetryingConnection), details);
    public static string CannotConnect(string details) => Format(nameof(CannotConnect), details);
    public static string SteamVrClosed => Get();
    public static string Registered => Get();
    public static string AutoLaunchEnabled => Get();
    public static string AutoLaunchOff => Get();
    public static string NotRegistered(string details) => Format(nameof(NotRegistered), details);

    /// <summary>The call is the OpenVR function name, which is the same in every language.</summary>
    public static string SteamVrCallFailed(string call, object error) => Format(nameof(SteamVrCallFailed), call, error);

    public static string BindingPageOpened => Get();
    public static string CannotOpenBindingPage(object error) => Format(nameof(CannotOpenBindingPage), error);
    public static string NoInput => Get();
    public static string NoInputDetails(bool left, string? type, IEnumerable<int> buttons) => Format(nameof(NoInputDetails),
        Get(left ? "LeftHand" : "RightHand"), type ?? Get("UnknownType"), string.Join(", ", buttons.Select(Button)));
    public static string HowToCheckBinding => Get();

    // OSC
    public static string ServiceConnected(string name, object endPoint) => Format(nameof(ServiceConnected), name, endPoint);
    public static string ServiceUnsubscribed(string name) => Format(nameof(ServiceUnsubscribed), name);
    public static string ServiceOffline(string name) => Format(nameof(ServiceOffline), name);
    public static string MdnsUnavailable(string details, object fallback) => Format(nameof(MdnsUnavailable), details, fallback);

    static string Get([CallerMemberName] string key = "") => _texts[key];

    static string Format(string key, params object[] values) => string.Format(Get(key), values);

    internal static void UseLanguage(string language) => _texts = Load(language);

    static Dictionary<string, string> Load(string language)
    {
        using var stream = typeof(Text).Assembly.GetManifestResourceStream($"{ResourceFolder}{language}.json")!;
        // Not JsonSerializer, because it needs reflection, which is turned off in the trimmed launcher.
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject().ToDictionary(text => text.Name, text => text.Value.GetString()!);
    }

    // CultureInfo cannot be used, because it is always invariant when InvariantGlobalization is on.
    static string DetectLanguage() => OperatingSystem.IsWindows()
        ? FromWindowsLanguage(GetUserDefaultUILanguage())
        : FromPosixLocale(new[] { "LC_ALL", "LC_MESSAGES", "LANG" }
            .Select(Environment.GetEnvironmentVariable).FirstOrDefault(value => !string.IsNullOrEmpty(value)));

    internal static string FromWindowsLanguage(ushort id) => (id & 0x3FF) switch // The low 10 bits are the language without the region.
    {
        0x04 => id is 0x0404 or 0x0C04 or 0x1404 or 0x7C04 ? "zh-TW" : "zh-CN", // Taiwan, Hong Kong, Macau, no region
        0x11 => "ja",
        0x12 => "ko",
        _ => "en",
    };

    internal static string FromPosixLocale(string? locale)
    {
        var parts = (locale ?? "").Split('.', '@')[0].Split('_', '-');
        return parts[0].ToLowerInvariant() switch
        {
            "zh" => parts.Skip(1).Any(p => p.ToUpperInvariant() is "TW" or "HK" or "MO" or "HANT") ? "zh-TW" : "zh-CN",
            "ja" => "ja",
            "ko" => "ko",
            _ => "en",
        };
    }

    [DllImport("kernel32.dll")]
    static extern ushort GetUserDefaultUILanguage();
}
