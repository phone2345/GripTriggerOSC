using System.Diagnostics;
using System.Runtime.InteropServices;
using GripTriggerOSC;
using Valve.VR;

using var stop = new CancellationTokenSource();
using var finished = new ManualResetEventSlim();

var mode = args.Length == 0 ? "" : args[0];
bool background = mode == "--background";
if (!background)
    ConsoleWindow.Open();

if (args.Length > 1 || mode is not ("" or "--background" or "--simulate" or "--uninstall"))
{
    Console.WriteLine(Text.Usage);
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
    Log.Write(Text.Error(expected ? e.Message : e));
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
        Log.Write(Text.OtherDidNotExit);
        return 1;
    }
    return SteamVr.Uninstall();
}

int Run()
{
    using var instance = SingleInstance.TryAcquire();
    if (instance is null)
    {
        Log.Write(Text.AlreadyRunning);
        Log.Write(Text.HowToAdjust);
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
    Log.Write(Text.Simulating);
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
        Log.Write(Text.SteamVrNotFound);
        return 1;
    }

    if (!WaitForSteamVr())
        return 0;
    try
    {
        SteamVr.Register();
        var input = new ControllerInput();
        Log.Write(background ? Text.Connected : $"{Text.Connected} {Text.Keys}");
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
                Log.Write(Text.RetryingConnection(OpenVR.GetStringForHmdError(error)));
            lastError = error;
        }
        else if (!waiting)
        {
            Log.Write(background ? Text.WaitingForSteamVr : $"{Text.WaitingForSteamVr} {Text.QuitKey}");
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
            Log.Write(Text.SteamVrClosed);
            break;
        }

        if (!states.AsSpan().SequenceEqual(previous))
        {
            // Send before printing, because console output is slower.
            osc.SetStates(states);
            for (int i = 0; i < Buttons.Count && !background; i++)
            {
                if (states[i] != previous[i])
                    Log.Write(Text.ButtonChanged(i, states[i]));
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
