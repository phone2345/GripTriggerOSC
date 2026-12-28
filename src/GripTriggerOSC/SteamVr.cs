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
            throw new InvalidOperationException("SteamVR 版本太舊，請更新後再試一次。");

        var apps = OpenVR.Applications;
        if (!apps.IsApplicationInstalled(AppKey))
        {
            Check(apps.AddApplicationManifest(Installer.ManifestFile, false), "註冊程式");
            Log.Write("已向 SteamVR 註冊");
        }

        if (!File.Exists(Installer.AutoLaunchMarker))
        {
            Check(apps.SetApplicationAutoLaunch(AppKey, true), "設定自動啟動");
            File.WriteAllText(Installer.AutoLaunchMarker, "");
            Log.Write("已設定隨 SteamVR 啟動，可在 SteamVR 設定中關閉");
        }

        // On a manual start SteamVR does not know which app key this process has, so the bindings would not match.
        Check(apps.IdentifyApplication((uint)Environment.ProcessId, AppKey), "識別程式");
    }

    public static int Uninstall()
    {
        if (!File.Exists(Installer.ManifestFile) || !File.Exists(Installer.OpenVrLibrary))
        {
            Log.Write($"沒有找到安裝檔案（{Installer.Folder}），不需要移除。");
            return 0;
        }

        UseInstalledLibrary();
        if (IsInstalled())
        {
            if (!TryConnect(EVRApplicationType.VRApplication_Utility, out var error))
            {
                Log.Write($"無法連上 SteamVR：{OpenVR.GetStringForHmdError(error)}");
                Log.Write("尚未移除。請先開啟 SteamVR，再執行一次 --uninstall。");
                return 1;
            }

            try
            {
                var apps = OpenVR.Applications;
                if (apps.IsApplicationInstalled(AppKey))
                {
                    apps.SetApplicationAutoLaunch(AppKey, false);
                    Check(apps.RemoveApplicationManifest(Installer.ManifestFile), "取消註冊");
                }
            }
            finally
            {
                OpenVR.Shutdown();
            }
        }

        File.Delete(Installer.AutoLaunchMarker);
        Log.Write("已從 SteamVR 移除。");
        Log.Write($"可以自行刪除資料夾：{Installer.Folder}");
        return 0;
    }

    static void Check(EVRApplicationError error, string action)
    {
        if (error != EVRApplicationError.None)
            throw new InvalidOperationException($"SteamVR {action}失敗：{error}");
    }
}
