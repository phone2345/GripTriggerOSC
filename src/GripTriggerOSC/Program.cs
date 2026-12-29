using System.Diagnostics;
using GripTriggerOSC;
using Valve.VR;

// The launcher: installs and registers the reader, starts it if SteamVR is running, and exits.

ConsoleWindow.Open();

int exitCode;
bool keepOpen;
try
{
    (exitCode, keepOpen) = args switch
    {
        [] => Launch(),
        ["--uninstall"] => (Uninstall(), true),
        ["--extract", var folder] => (Extract(folder), false),
        _ => (ShowUsage(), true),
    };
}
catch (Exception e)
{
    bool expected = e is InvalidOperationException or IOException or UnauthorizedAccessException;
    Log.Write(Text.Error(expected ? e.Message : e));
    (exitCode, keepOpen) = (1, true);
}

if (keepOpen)
    ConsoleWindow.PauseBeforeClose();
return exitCode;

(int ExitCode, bool KeepOpen) Launch()
{
    if (SingleInstance.IsHeld())
    {
        Log.Write(Text.AlreadyRunning);
        Log.Write(Text.HowToAdjust);
        return (0, true);
    }

    Installer.Install();
    SteamVr.UseInstalledLibrary();
    if (!SteamVr.IsInstalled())
    {
        Log.Write(Text.SteamVrNotFound);
        return (1, true);
    }

    bool registered = TryRegister();
    if (!SteamVr.IsRunning())
    {
        Log.Write(Text.SteamVrNotRunning);
        return (registered ? 0 : 1, true);
    }

    if (!StartReader())
    {
        Log.Write(Text.ReaderDidNotStart(InstalledFiles.Log));
        return (1, true);
    }

    Log.Write(Text.StartedInBackground);
    if (registered)
        ConsoleWindow.LeaveTimeToRead();
    return (registered ? 0 : 1, !registered);
}

// The reader also works without a registration, so a failure here must not keep it from starting.
bool TryRegister()
{
    try
    {
        SteamVr.Connect(EVRApplicationType.VRApplication_Utility);
        try
        {
            SteamVr.Register();
        }
        finally
        {
            OpenVR.Shutdown();
        }
        return true;
    }
    catch (InvalidOperationException e)
    {
        Log.Write(Text.NotRegistered(e.Message));
        return false;
    }
}

bool StartReader()
{
    // On Windows, starting through the shell keeps the reader from inheriting this window.
    using var reader = Process.Start(new ProcessStartInfo(InstalledFiles.Reader)
    {
        UseShellExecute = OperatingSystem.IsWindows(),
        WorkingDirectory = InstalledFiles.Folder,
    })!;

    var clock = Stopwatch.StartNew();
    while (clock.Elapsed < TimeSpan.FromSeconds(15) && !reader.HasExited)
    {
        if (SingleInstance.IsHeld())
            return true;
        Thread.Sleep(200);
    }
    return false;
}

int Uninstall()
{
    using var instance = SingleInstance.StopOtherAndAcquire(TimeSpan.FromSeconds(15));
    if (instance is null)
    {
        Log.Write(Text.OtherDidNotExit);
        return 1;
    }

    if (!File.Exists(InstalledFiles.AppManifest) || !File.Exists(InstalledFiles.OpenVrLibrary))
    {
        Log.Write(Text.NothingToUninstall(InstalledFiles.Folder));
        return 0;
    }

    SteamVr.UseInstalledLibrary();
    if (SteamVr.IsInstalled())
    {
        try
        {
            SteamVr.Connect(EVRApplicationType.VRApplication_Utility);
        }
        catch (InvalidOperationException e)
        {
            Log.Write(e.Message);
            Log.Write(Text.NotUninstalledYet);
            return 1;
        }

        try
        {
            SteamVr.Unregister();
        }
        finally
        {
            OpenVR.Shutdown();
        }
    }

    File.Delete(InstalledFiles.AutoLaunchMarker);
    Log.Write(Text.Uninstalled);
    Log.Write(Text.MayDeleteFolder(InstalledFiles.Folder));
    return 0;
}

int Extract(string folder)
{
    folder = Path.GetFullPath(folder);
    Installer.WriteFiles(folder);
    Log.Write(Text.Extracted(folder));
    return 0;
}

int ShowUsage()
{
    Console.WriteLine(Text.Usage);
    return 2;
}
