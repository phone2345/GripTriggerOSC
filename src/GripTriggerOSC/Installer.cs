using System.Reflection;

namespace GripTriggerOSC;

/// <summary>Puts the program and its files in a fixed folder so SteamVR can find them later.</summary>
static class Installer
{
    // On Linux, LocalApplicationData is $XDG_DATA_HOME, which defaults to ~/.local/share.
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "GripTriggerOSC");

    public static readonly string LogFile = Path.Combine(Folder, "log.txt");
    public static readonly string ManifestFile = Path.Combine(Folder, "griptriggerosc.vrmanifest");
    public static readonly string ActionsFile = Path.Combine(Folder, "actions.json");
    public static readonly string OpenVrLibrary =
        Path.Combine(Folder, OperatingSystem.IsWindows() ? "openvr_api.dll" : "libopenvr_api.so");

    /// <summary>If this exists, auto-launch was already enabled once for the user and must not be changed again.</summary>
    public static readonly string AutoLaunchMarker = Path.Combine(Folder, "autolaunch-configured");

    static readonly string InstalledExe =
        Path.Combine(Folder, OperatingSystem.IsWindows() ? "GripTriggerOSC.exe" : "GripTriggerOSC");

    /// <summary>Files with identical content are not rewritten, so this can run on every start and also handles updates.</summary>
    public static void Install()
    {
        bool firstTime = !File.Exists(InstalledExe);
        Directory.CreateDirectory(Folder);

        var assembly = Assembly.GetExecutingAssembly();
        foreach (var name in assembly.GetManifestResourceNames().Where(name => !name.StartsWith(Text.ResourceFolder)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var content = new MemoryStream();
            stream.CopyTo(content);
            WriteIfChanged(Path.Combine(Folder, name), content.ToArray());
        }

        InstallExecutable();
        if (firstTime)
            Log.Write(Text.Installed(Folder));
    }

    static void InstallExecutable()
    {
        var source = Environment.ProcessPath!;
        if (Path.GetFullPath(source).Equals(InstalledExe, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            return;

        // A development build needs the DLLs next to it and would not run if copied on its own.
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "GripTriggerOSC.dll")))
            throw new InvalidOperationException(Text.DevelopmentBuild);

        WriteIfChanged(InstalledExe, File.ReadAllBytes(source));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(InstalledExe, File.GetUnixFileMode(InstalledExe) |
                UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
    }

    static void WriteIfChanged(string path, byte[] content)
    {
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            File.WriteAllBytes(path, content);
    }
}
