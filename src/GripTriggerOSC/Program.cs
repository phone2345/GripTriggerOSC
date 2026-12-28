using System.Diagnostics;
using System.Runtime.InteropServices;
using GripTriggerOSC;
using Valve.VR;

const string Usage = """
    用法：GripTriggerOSC [選項]
      （無選項）      一般執行，顯示按下與放開
      --background    不顯示視窗，訊息寫到 log.txt
      --simulate      不需 SteamVR，四個按鍵輪流按下
      --uninstall     從 SteamVR 移除
    """;

using var stop = new CancellationTokenSource();
using var finished = new ManualResetEventSlim();

var mode = args.Length == 0 ? "" : args[0];
bool background = mode == "--background";
if (!background)
    ConsoleWindow.Open();

if (args.Length > 1 || mode is not ("" or "--background" or "--simulate" or "--uninstall"))
{
    Console.WriteLine(Usage);
    ConsoleWindow.PauseBeforeClose();
    return 2;
}

int exitCode;
try
{
    if (background)
        Log.UseFile(Installer.LogFile);
    exitCode = mode == "--uninstall" ? Uninstall() : Run();
}
catch (Exception e)
{
    // There is no window in the background, so an unlogged error would be completely invisible.
    bool expected = e is InvalidOperationException or IOException or UnauthorizedAccessException;
    Log.Write("發生錯誤：" + (expected ? e.Message : e));
    exitCode = 1;
}
finally
{
    finished.Set();
}

if (exitCode != 0 || mode == "--uninstall")
    ConsoleWindow.PauseBeforeClose();
return exitCode;

int Uninstall()
{
    using var instance = SingleInstance.StopOtherAndAcquire(TimeSpan.FromSeconds(15));
    if (instance is null)
    {
        Log.Write("執行中的 GripTriggerOSC 沒有結束，請手動關閉後再試一次。");
        return 1;
    }
    return SteamVr.Uninstall();
}

int Run()
{
    using var instance = SingleInstance.TryAcquire();
    if (instance is null)
    {
        Log.Write("GripTriggerOSC 已在執行中（可能是隨 SteamVR 啟動的背景版本）。");
        Log.Write("要調整力道，請到 SteamVR 設定 → 控制器 → 管理控制器配置。");
        return 1;
    }

    _ = instance.ListenForStopAsync(stop.Cancel);
    using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
    using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
    using var hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, OnSignal);

    return mode == "--simulate" ? RunSimulation() : RunWithSteamVr();
}

void OnSignal(PosixSignalContext context)
{
    context.Cancel = true;
    stop.Cancel();
    // When the window is closed, Windows ends the process as soon as this returns, so wait until the releases are sent.
    if (context.Signal != PosixSignal.SIGINT)
        finished.Wait(TimeSpan.FromSeconds(4));
}

int RunSimulation()
{
    Log.Write("模擬模式：四個按鍵輪流按下。按 Q 結束。");
    var clock = Stopwatch.StartNew();
    SendUntilStopped(states =>
    {
        // Each button is held for 0.5 seconds and released for 0.5 seconds.
        long step = clock.ElapsedMilliseconds / 500;
        for (int i = 0; i < Buttons.Count; i++)
            states[i] = step % 2 == 1 && step / 2 % Buttons.Count == i;
        return true;
    }, openBindingPage: null);
    return 0;
}

int RunWithSteamVr()
{
    Installer.Install();
    SteamVr.UseInstalledLibrary();
    if (!SteamVr.IsInstalled())
    {
        Log.Write("找不到 SteamVR。請先從 Steam 安裝 SteamVR，並至少開啟過一次。");
        return 1;
    }

    if (!WaitForSteamVr())
        return 0;
    try
    {
        SteamVr.Register();
        var input = new ControllerInput();
        Log.Write(background ? "已連上 SteamVR" : "已連上 SteamVR。按 B 開啟綁定頁面，按 Q 結束。");
        SendUntilStopped(input.Poll, ControllerInput.OpenBindingPage);
    }
    finally
    {
        OpenVR.Shutdown();
    }
    return 0;
}

bool WaitForSteamVr()
{
    bool waiting = false;
    var lastError = EVRInitError.None;
    while (!stop.IsCancellationRequested)
    {
        // Check that SteamVR is running first, so OpenVR does not write a log file on every retry.
        if (SteamVr.IsRunning())
        {
            if (SteamVr.TryConnect(EVRApplicationType.VRApplication_Background, out var error))
                return true;
            if (error != lastError && error != EVRInitError.Init_NoServerForBackgroundApp)
                Log.Write($"暫時無法連上 SteamVR，持續重試：{OpenVR.GetStringForHmdError(error)}");
            lastError = error;
        }
        else if (!waiting)
        {
            Log.Write("等待 SteamVR 開啟…" + (background ? "" : "按 Q 結束。"));
            waiting = true;
        }

        for (int i = 0; i < 20 && !stop.IsCancellationRequested; i++)
        {
            if (!background && ConsoleWindow.ReadKey() == ConsoleKey.Q)
                return false;
            stop.Token.WaitHandle.WaitOne(100);
        }
    }
    return false;
}

void SendUntilStopped(Func<bool[], bool> poll, Action? openBindingPage)
{
    using var osc = new OscService(OscService.DefaultVrChat);
    var states = new bool[Buttons.Count];
    var previous = new bool[Buttons.Count];

    while (!stop.IsCancellationRequested)
    {
        if (!poll(states))
        {
            Log.Write("SteamVR 已關閉");
            break;
        }

        if (!states.AsSpan().SequenceEqual(previous))
        {
            // Send before printing, because console output is slower.
            osc.SetStates(states);
            for (int i = 0; i < Buttons.Count && !background; i++)
            {
                if (states[i] != previous[i])
                    Log.Write($"{Buttons.DisplayNames[i]} {(states[i] ? "按下" : "放開")}");
            }
            states.CopyTo(previous, 0);
        }

        if (!background)
        {
            var key = ConsoleWindow.ReadKey();
            if (key == ConsoleKey.Q)
                break;
            if (key == ConsoleKey.B)
                openBindingPage?.Invoke();
        }

        stop.Token.WaitHandle.WaitOne(5);
    }
}
