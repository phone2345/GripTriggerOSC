using System.IO.Pipes;

namespace GripTriggerOSC;

/// <summary>
/// Makes sure only one reader runs, lets the launcher see it, and lets --uninstall ask it to exit cleanly.
/// Uses a file lock instead of a named Mutex because a Mutex is per session on Linux; the lock is also released if the program crashes.
/// </summary>
sealed class SingleInstance : IDisposable
{
    static readonly string RuntimeFolder =
        Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } folder && Directory.Exists(folder)
            ? folder
            : Path.GetTempPath();

    static readonly string BaseName = $"GripTriggerOSC-{Environment.UserName}";
    static readonly string PipeName = OperatingSystem.IsWindows() ? BaseName : Path.Combine(RuntimeFolder, BaseName + ".pipe");

    readonly FileStream _lock;

    SingleInstance(FileStream fileLock) => _lock = fileLock;

    public static SingleInstance? TryAcquire()
    {
        try
        {
            return new SingleInstance(new FileStream(
                Path.Combine(RuntimeFolder, BaseName + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether another process is running. This takes the lock for a moment, so the reader has to use WaitAndAcquire.</summary>
    public static bool IsHeld()
    {
        using var instance = TryAcquire();
        return instance is null;
    }

    public static SingleInstance? WaitAndAcquire(TimeSpan timeout) => Acquire(timeout, stopOther: false);

    /// <summary>Acquires the right to run, first asking any running instance to exit.</summary>
    public static SingleInstance? StopOtherAndAcquire(TimeSpan timeout) => Acquire(timeout, stopOther: true);

    static SingleInstance? Acquire(TimeSpan timeout, bool stopOther)
    {
        var deadline = DateTime.UtcNow + timeout;
        bool requested = !stopOther;
        while (true)
        {
            if (TryAcquire() is { } instance)
                return instance;
            if (DateTime.UtcNow > deadline)
                return null;
            requested = requested || RequestStop();
            Thread.Sleep(100);
        }
    }

    /// <summary>Calls stop when another process asks us to exit. Connecting is the request itself; no data is needed.</summary>
    public async Task ListenForStopAsync(Action stop)
    {
        try
        {
            using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync();
            stop();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write(Text.CannotReceiveStop(e.Message));
        }
    }

    public void Dispose() => _lock.Dispose();

    static bool RequestStop()
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(1000);
            return true;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
