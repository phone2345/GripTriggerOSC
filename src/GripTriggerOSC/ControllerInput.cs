using System.Runtime.InteropServices;
using System.Text;
using Valve.VR;

namespace GripTriggerOSC;

/// <summary>Reads the four buttons through IVRInput. SteamVr.Register must run first.</summary>
sealed class ControllerInput
{
    static readonly TimeSpan MissingInputDelay = TimeSpan.FromSeconds(10);
    static readonly TimeSpan ServerCheckInterval = TimeSpan.FromSeconds(5);
    static readonly uint DigitalDataSize = (uint)Marshal.SizeOf<InputDigitalActionData_t>();
    static readonly uint ActionSetSize = (uint)Marshal.SizeOf<VRActiveActionSet_t>();
    static readonly uint EventSize = (uint)Marshal.SizeOf<VREvent_t>();

    static readonly (ETrackedControllerRole Role, string Name, int Trigger, int Grip)[] Hands =
    [
        (ETrackedControllerRole.LeftHand, "左手", 0, 1),
        (ETrackedControllerRole.RightHand, "右手", 2, 3),
    ];

    readonly ulong[] _actions = new ulong[Buttons.Count];
    readonly bool[] _active = new bool[Buttons.Count];
    readonly VRActiveActionSet_t[] _actionSets;
    DateTime? _missingSince;
    bool _hintShown;
    DateTime _nextServerCheck = DateTime.UtcNow + ServerCheckInterval;

    public ControllerInput()
    {
        var input = OpenVR.Input;
        Check(input.SetActionManifestPath(Installer.ActionsFile), "載入 action 設定");

        ulong actionSet = 0;
        Check(input.GetActionSetHandle("/actions/main", ref actionSet), "取得 action set");
        for (int i = 0; i < Buttons.Count; i++)
            Check(input.GetActionHandle("/actions/main/in/" + Buttons.Names[i], ref _actions[i]), "取得 action");

        // Keep the default priority of 0 so the game's input is never overridden.
        _actionSets = [new VRActiveActionSet_t { ulActionSet = actionSet }];
    }

    /// <summary>Updates states; returns false when SteamVR is quitting.</summary>
    public bool Poll(bool[] states)
    {
        if (IsSteamVrQuitting())
            return false;

        bool updated = OpenVR.Input.UpdateActionState(_actionSets, ActionSetSize) == EVRInputError.None;
        for (int i = 0; i < Buttons.Count; i++)
        {
            var data = new InputDigitalActionData_t();
            _active[i] = updated &&
                OpenVR.Input.GetDigitalActionData(_actions[i], ref data, DigitalDataSize, 0) == EVRInputError.None &&
                data.bActive;
            states[i] = _active[i] && data.bState;
        }

        CheckMissingInput();
        return true;
    }

    public static void OpenBindingPage()
    {
        var error = OpenVR.Input.OpenBindingUI(SteamVr.AppKey, 0, 0, true);
        Log.Write(error == EVRInputError.None ? "已開啟 SteamVR 綁定頁面" : $"無法開啟綁定頁面：{error}");
    }

    bool IsSteamVrQuitting()
    {
        var vrEvent = new VREvent_t();
        while (OpenVR.System.PollNextEvent(ref vrEvent, EventSize))
        {
            if ((EVREventType)vrEvent.eventType == EVREventType.VREvent_Quit)
            {
                OpenVR.System.AcknowledgeQuit_Exiting();
                return true;
            }
        }

        // SteamVR sends no quit event when it crashes.
        if (DateTime.UtcNow < _nextServerCheck)
            return false;
        _nextServerCheck = DateTime.UtcNow + ServerCheckInterval;
        return !SteamVr.IsRunning();
    }

    void CheckMissingInput()
    {
        if (_hintShown)
            return;

        // Input is expected to pause while the SteamVR menu is open.
        var missing = OpenVR.Overlay.IsDashboardVisible() ? [] : FindHandsWithoutInput();
        if (missing.Count == 0)
        {
            _missingSince = null;
            return;
        }

        _missingSince ??= DateTime.UtcNow;
        if (DateTime.UtcNow - _missingSince < MissingInputDelay)
            return;

        _hintShown = true;
        Log.Write("控制器已連線，但讀不到按鍵，可能是目前的控制器沒有綁定：");
        foreach (var line in missing)
            Log.Write("  " + line);
        Log.Write("請到 SteamVR 設定 → 控制器 → 管理控制器配置，選擇 GripTriggerOSC 檢查綁定。一般執行時也可以按 B 開啟。");
    }

    List<string> FindHandsWithoutInput()
    {
        var result = new List<string>();
        foreach (var hand in Hands)
        {
            if (_active[hand.Trigger] && _active[hand.Grip])
                continue;
            uint device = OpenVR.System.GetTrackedDeviceIndexForControllerRole(hand.Role);
            if (device == OpenVR.k_unTrackedDeviceIndexInvalid || !OpenVR.System.IsTrackedDeviceConnected(device))
                continue;

            var buttons = new[] { hand.Trigger, hand.Grip }.Where(i => !_active[i]).Select(i => Buttons.DisplayNames[i]);
            result.Add($"{hand.Name}控制器類型：{GetControllerType(device)}（讀不到：{string.Join("、", buttons)}）");
        }
        return result;
    }

    static string GetControllerType(uint device)
    {
        var text = new StringBuilder((int)OpenVR.k_unMaxPropertyStringSize);
        var error = ETrackedPropertyError.TrackedProp_Success;
        OpenVR.System.GetStringTrackedDeviceProperty(device, ETrackedDeviceProperty.Prop_ControllerType_String,
            text, (uint)text.Capacity, ref error);
        return error == ETrackedPropertyError.TrackedProp_Success ? text.ToString() : "未知";
    }

    static void Check(EVRInputError error, string action)
    {
        if (error != EVRInputError.None)
            throw new InvalidOperationException($"SteamVR {action}失敗：{error}");
    }
}
