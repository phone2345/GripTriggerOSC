using System.Reflection;

namespace GripTriggerOSC;

/// <summary>Puts the programs and their files in a fixed folder so SteamVR can find them later.</summary>
static class Installer
{
    /// <summary>Files with identical content are not rewritten, so this can run on every start and also handles updates.</summary>
    public static void Install()
    {
        bool firstTime = !File.Exists(InstalledFiles.Reader);
        WriteFiles(InstalledFiles.Folder);

        // Keep the launcher too, so --uninstall still works after the downloaded file is deleted.
        var launcher = Environment.ProcessPath!;
        if (!Path.GetFullPath(launcher).Equals(InstalledFiles.Launcher, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            WriteExecutable(InstalledFiles.Launcher, File.ReadAllBytes(launcher));

        if (firstTime)
            Log.Write(Text.Installed(InstalledFiles.Folder));
    }

    /// <summary>Writes every file except the launcher itself.</summary>
    public static void WriteFiles(string folder)
    {
        // A development build does not contain the reader, and its launcher would not run if copied on its own.
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames();
        if (!names.Contains(InstalledFiles.ReaderName) || File.Exists(Path.Combine(AppContext.BaseDirectory, "GripTriggerOSC.dll")))
            throw new InvalidOperationException(Text.DevelopmentBuild);

        Directory.CreateDirectory(folder);
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var content = new MemoryStream();
            stream.CopyTo(content);
            var path = Path.Combine(folder, name);
            if (name == InstalledFiles.ReaderName)
                WriteExecutable(path, content.ToArray());
            else
                WriteIfChanged(path, content.ToArray());
        }
    }

    static void WriteExecutable(string path, byte[] content)
    {
        WriteIfChanged(path, content);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, File.GetUnixFileMode(path) |
                UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
    }

    static void WriteIfChanged(string path, byte[] content)
    {
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            File.WriteAllBytes(path, content);
    }
}
