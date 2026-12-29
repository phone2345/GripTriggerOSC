using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Valve.VR;

namespace GripTriggerOSC;

/// <summary>Connecting to SteamVR, and registering and removing this program.</summary>
static class SteamVr
{
    public const string AppKey = "oscquery.griptriggerosc";

    /// <summary>
    /// SteamVR has no way for a program to add its own setting, so debug mode is a second entry in the list of startup apps.
    /// Its on/off switch is the setting. SteamVR also starts the entry when it is on, and the reader then exits at once.
    /// </summary>
    public const string DebugAppKey = "oscquery.griptriggerosc.debug";

    /// <summary>The library is in the install folder, not next to the executable, so its location must be given explicitly.</summary>
    public static void UseInstalledLibrary() =>
        NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, _, _) =>
            name == "openvr_api" ? NativeLibrary.Load(InstalledFiles.OpenVrLibrary) : 0);

    public static bool IsInstalled() => OpenVR.IsRuntimeInstalled();

    public static bool IsRunning()
    {
        var processes = Process.GetProcessesByName("vrserver");
        foreach (var process in processes)
            process.Dispose();
        return processes.Length > 0;
    }

    public static bool TryConnect(EVRApplicationType type, out EVRInitError error)
    {
        error = EVRInitError.None;
        OpenVR.Init(ref error, type);
        return error == EVRInitError.None;
    }

    public static void Connect(EVRApplicationType type)
    {
        if (!TryConnect(type, out var error))
            throw new InvalidOperationException(Text.CannotConnect(OpenVR.GetStringForHmdError(error)));
    }

    /// <summary>Registers with SteamVR. Auto-launch is enabled only the first time; after that the user's setting is respected.</summary>
    public static void Register()
    {
        var apps = GetApplications();
        if (!apps.IsApplicationInstalled(AppKey) || !apps.IsApplicationInstalled(DebugAppKey))
        {
            Check(apps.AddApplicationManifest(InstalledFiles.AppManifest, false), "AddApplicationManifest");
            Log.Write(Text.Registered);
        }

        if (!File.Exists(InstalledFiles.AutoLaunchMarker))
        {
            Check(apps.SetApplicationAutoLaunch(AppKey, true), "SetApplicationAutoLaunch");
            File.WriteAllText(InstalledFiles.AutoLaunchMarker, "");
            Log.Write(Text.AutoLaunchEnabled);
        }
        else if (!apps.GetApplicationAutoLaunch(AppKey))
        {
            Log.Write(Text.AutoLaunchOff);
        }
    }

    public static void Unregister()
    {
        var apps = GetApplications();
        if (!apps.IsApplicationInstalled(AppKey))
            return;
        apps.SetApplicationAutoLaunch(AppKey, false);
        apps.SetApplicationAutoLaunch(DebugAppKey, false);
        Check(apps.RemoveApplicationManifest(InstalledFiles.AppManifest), "RemoveApplicationManifest");
    }

    /// <summary>When the launcher starts the reader, SteamVR does not know its app key, so the bindings would not match.</summary>
    public static void Identify() =>
        Check(GetApplications().IdentifyApplication((uint)Environment.ProcessId, AppKey), "IdentifyApplication");

    public static bool IsDebugModeOn() => GetApplications().GetApplicationAutoLaunch(DebugAppKey);

    static CVRApplications GetApplications() =>
        // If SteamVR is older than the SDK, connecting succeeds but the newer interfaces are missing.
        OpenVR.Applications ?? throw new InvalidOperationException(Text.SteamVrTooOld);

    static void Check(EVRApplicationError error, string call)
    {
        if (error != EVRApplicationError.None)
            throw new InvalidOperationException(Text.SteamVrCallFailed(call, error));
    }
}
