namespace GripTriggerOSC;

/// <summary>Where the launcher puts the files, and where the reader finds them.</summary>
static class InstalledFiles
{
    static readonly string ExeSuffix = OperatingSystem.IsWindows() ? ".exe" : "";

    public static readonly string LauncherName = "GripTriggerOSC" + ExeSuffix;
    public static readonly string ReaderName = "GripTriggerOSC-Reader" + ExeSuffix;

    // On Linux, LocalApplicationData is $XDG_DATA_HOME, which defaults to ~/.local/share.
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "GripTriggerOSC");

    public static readonly string Launcher = Path.Combine(Folder, LauncherName);
    public static readonly string Reader = Path.Combine(Folder, ReaderName);
    public static readonly string Log = Path.Combine(Folder, "log.txt");
    public static readonly string AppManifest = Path.Combine(Folder, "griptriggerosc.vrmanifest");
    public static readonly string ActionManifest = Path.Combine(Folder, "actions.json");
    public static readonly string OpenVrLibrary =
        Path.Combine(Folder, OperatingSystem.IsWindows() ? "openvr_api.dll" : "libopenvr_api.so");

    /// <summary>If this exists, auto-launch was already enabled once for the user and must not be changed again.</summary>
    public static readonly string AutoLaunchMarker = Path.Combine(Folder, "autolaunch-configured");
}
