using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace GripTriggerOSC;

/// <summary>The console window and keyboard input.</summary>
static class ConsoleWindow
{
    static bool _ownsWindow;
    static bool _hasKeyboard;

    /// <summary>
    /// The Windows builds have no console of their own, so a program that needs one opens it here.
    /// Output that is already redirected (for example by tests) is left as it is.
    /// </summary>
    public static void Open()
    {
        if (OperatingSystem.IsWindows())
        {
            // A command-line launch can leave an invalid handle behind, so check its actual type instead of only comparing it with 0.
            bool redirected = GetFileType(GetStdHandle(StdOutput)) is FileTypeDisk or FileTypePipe;
            if (redirected)
            {
                // There is no console here, so OutputEncoding cannot be set and the writer has to be replaced instead.
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
                return;
            }
            if (AllocConsole())
            {
                _ownsWindow = true;
                DisableQuickEdit();
            }
        }
        Console.OutputEncoding = new UTF8Encoding(false);
        _hasKeyboard = !Console.IsInputRedirected;
    }

    /// <summary>Waits for a key only if we opened the window ourselves; otherwise the message would vanish with it.</summary>
    public static void PauseBeforeClose()
    {
        if (!_ownsWindow)
            return;
        Console.WriteLine(Text.PressAnyKey);
        Console.ReadKey(intercept: true);
    }

    /// <summary>Keeps a window that closes by itself open long enough to read the last message.</summary>
    public static void LeaveTimeToRead()
    {
        if (_ownsWindow)
            Thread.Sleep(3000);
    }

    public static ConsoleKey? ReadKey() =>
        _hasKeyboard && Console.KeyAvailable ? Console.ReadKey(intercept: true).Key : null;

    /// <summary>In quick edit mode a click in the window blocks output, which would also stop button updates.</summary>
    [SupportedOSPlatform("windows")]
    static void DisableQuickEdit()
    {
        nint input = GetStdHandle(StdInput);
        if (GetConsoleMode(input, out uint mode))
            SetConsoleMode(input, (mode & ~QuickEdit) | ExtendedFlags);
    }

    const int StdInput = -10;
    const int StdOutput = -11;
    const uint FileTypeDisk = 1;
    const uint FileTypePipe = 3;
    const uint QuickEdit = 0x40;
    const uint ExtendedFlags = 0x80;

    [DllImport("kernel32.dll")]
    static extern nint GetStdHandle(int handle);

    [DllImport("kernel32.dll")]
    static extern uint GetFileType(nint handle);

    [DllImport("kernel32.dll")]
    static extern bool AllocConsole();

    [DllImport("kernel32.dll")]
    static extern bool GetConsoleMode(nint handle, out uint mode);

    [DllImport("kernel32.dll")]
    static extern bool SetConsoleMode(nint handle, uint mode);
}
