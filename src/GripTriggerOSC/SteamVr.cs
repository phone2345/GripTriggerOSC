using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Valve.VR;

namespace GripTriggerOSC;

/// <summary>Connecting to SteamVR, and registering and removing this program.</summary>
static class SteamVr
{
    public const string AppKey = "oscquery.griptriggerosc";

    /// <summary>The library is in the install folder, not next to the executable, so its location must be given explicitly.</summary>
    public static void UseInstalledLibrary() =>
        NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, _, _) =>
            name == "openvr_api" ? NativeLibrary.Load(Installer.OpenVrLibrary) : 0);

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

    /// <summary>Registers with SteamVR. Auto-launch is enabled only the first time; after that the user's setting is respected.</summary>
    public static void Register()
    {
        // If SteamVR is older than the SDK, connecting succeeds but the newer interfaces are missing.
        if (OpenVR.Applications is null || OpenVR.Input is null || OpenVR.Overlay is null)
            throw new InvalidOperationException(Text.SteamVrTooOld);

        var apps = OpenVR.Applications;
        if (!apps.IsApplicationInstalled(AppKey))
        {
            Check(apps.AddApplicationManifest(Installer.ManifestFile, false), "AddApplicationManifest");
            Log.Write(Text.Registered);
        }

        if (!File.Exists(Installer.AutoLaunchMarker))
        {
            Check(apps.SetApplicationAutoLaunch(AppKey, true), "SetApplicationAutoLaunch");
            File.WriteAllText(Installer.AutoLaunchMarker, "");
            Log.Write(Text.AutoLaunchEnabled);
        }

        // On a manual start SteamVR does not know which app key this process has, so the bindings would not match.
        Check(apps.IdentifyApplication((uint)Environment.ProcessId, AppKey), "IdentifyApplication");
    }

    public static int Uninstall()
    {
        if (!File.Exists(Installer.ManifestFile) || !File.Exists(Installer.OpenVrLibrary))
        {
            Log.Write(Text.NothingToUninstall(Installer.Folder));
            return 0;
        }

        UseInstalledLibrary();
        if (IsInstalled())
        {
            if (!TryConnect(EVRApplicationType.VRApplication_Utility, out var error))
            {
                Log.Write(Text.CannotConnect(OpenVR.GetStringForHmdError(error)));
                Log.Write(Text.NotUninstalledYet);
                return 1;
            }

            try
            {
                var apps = OpenVR.Applications;
                if (apps.IsApplicationInstalled(AppKey))
                {
                    apps.SetApplicationAutoLaunch(AppKey, false);
                    Check(apps.RemoveApplicationManifest(Installer.ManifestFile), "RemoveApplicationManifest");
                }
            }
            finally
            {
                OpenVR.Shutdown();
            }
        }

        File.Delete(Installer.AutoLaunchMarker);
        Log.Write(Text.Uninstalled);
        Log.Write(Text.MayDeleteFolder(Installer.Folder));
        return 0;
    }

    static void Check(EVRApplicationError error, string call)
    {
        if (error != EVRApplicationError.None)
            throw new InvalidOperationException(Text.SteamVrCallFailed(call, error));
    }
}
