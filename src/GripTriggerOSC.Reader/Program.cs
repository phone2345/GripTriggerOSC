using System.Diagnostics;
using System.Runtime.InteropServices;
using GripTriggerOSC;
using Valve.VR;

// The reader: runs without a window, reads the buttons and sends them. It is started by SteamVR or by the launcher.

// SteamVR starts this entry when debug mode is on. The entry is only a switch, so there is nothing to do.
if (args is ["--debug-mode-switch"])
    return 0;
bool simulate = args is ["--simulate"];
if (args.Length > 0 && !simulate)
    return 2;

using var stop = new CancellationTokenSource();
using var finished = new ManualResetEventSlim();
var signals = new List<PosixSignalRegistration>();
RegisterSignals();

if (simulate)
    ShowWindow();
else if (OperatingSystem.IsLinux())
    LinuxTerminal.LeaveTerminal();

int exitCode;
try
{
    exitCode = Run();
}
catch (Exception e)
{
    bool expected = e is InvalidOperationException or IOException or UnauthorizedAccessException;
    Log.Write(Text.Error(expected ? e.Message : e));
    exitCode = 1;
}
finally
{
    finished.Set();
}

if (exitCode != 0)
    ConsoleWindow.PauseBeforeClose();
return exitCode;

int Run()
{
    // The launcher takes the lock for a moment to check it, so one failed attempt does not mean that another reader is running.
    using var instance = SingleInstance.WaitAndAcquire(TimeSpan.FromSeconds(2));
    if (instance is null)
    {
        // The running reader is using the log file, so only a window can show this.
        if (simulate)
            Log.Write(Text.AlreadyRunning);
        return 1;
    }

    if (!simulate)
        Log.UseFile(InstalledFiles.Log);
    _ = instance.ListenForStopAsync(stop.Cancel);
    return simulate ? RunSimulation() : RunWithSteamVr();
}

void RegisterSignals()
{
    foreach (var signal in new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP })
        signals.Add(PosixSignalRegistration.Create(signal, OnSignal));
}

void OnSignal(PosixSignalContext context)
{
    context.Cancel = true;
    stop.Cancel();
    // When the window is closed, Windows ends the process as soon as this returns, so wait until the releases are sent.
    if (context.Signal != PosixSignal.SIGINT)
        finished.Wait(TimeSpan.FromSeconds(4));
}

void ShowWindow()
{
    // Windows forgets the handlers when a console is created, so register them again afterwards.
    signals.ForEach(signal => signal.Dispose());
    signals.Clear();
    ConsoleWindow.Open();
    RegisterSignals();
}

void ShowDebugWindow()
{
    if (OperatingSystem.IsLinux())
    {
        Log.Write(Text.DebugMode);
        if (!LinuxTerminal.ShowLog(InstalledFiles.Log))
            Log.Write(Text.CannotOpenWindow);
        return;
    }

    ShowWindow();
    Log.ShowInConsole = true;
    Log.Write($"{Text.DebugMode} {Text.Keys}");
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
    }, showButtons: true, openBindingPage: null);
    return 0;
}

int RunWithSteamVr()
{
    SteamVr.UseInstalledLibrary();
    if (!ConnectToSteamVr())
        return 0;
    try
    {
        SteamVr.Identify();
        bool debug = SteamVr.IsDebugModeOn();
        if (debug)
            ShowDebugWindow();

        var input = new ControllerInput();
        Log.Write(Text.Connected);
        SendUntilStopped(input.Poll, showButtons: debug, ControllerInput.OpenBindingPage);
    }
    finally
    {
        OpenVR.Shutdown();
    }
    return 0;
}

// SteamVR may still be starting, so keep trying as long as it is running.
bool ConnectToSteamVr()
{
    var lastError = EVRInitError.None;
    while (!stop.IsCancellationRequested)
    {
        if (!SteamVr.IsRunning())
        {
            Log.Write(Text.SteamVrClosed);
            return false;
        }

        if (SteamVr.TryConnect(EVRApplicationType.VRApplication_Background, out var error))
            return true;
        if (error != lastError && error != EVRInitError.Init_NoServerForBackgroundApp)
            Log.Write(Text.RetryingConnection(OpenVR.GetStringForHmdError(error)));
        lastError = error;
        stop.Token.WaitHandle.WaitOne(2000);
    }
    return false;
}

void SendUntilStopped(Func<bool[], bool> poll, bool showButtons, Action? openBindingPage)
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
            for (int i = 0; i < Buttons.Count && showButtons; i++)
            {
                if (states[i] != previous[i])
                    Log.Write(Text.ButtonChanged(i, states[i]));
            }
            states.CopyTo(previous, 0);
        }

        // Without a window this never returns a key.
        var key = ConsoleWindow.ReadKey();
        if (key == ConsoleKey.Q)
            break;
        if (key == ConsoleKey.B)
            openBindingPage?.Invoke();

        stop.Token.WaitHandle.WaitOne(5);
    }
}
