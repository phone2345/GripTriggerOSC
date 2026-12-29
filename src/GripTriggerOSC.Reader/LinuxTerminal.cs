using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GripTriggerOSC;

/// <summary>Linux programs cannot create a console window themselves, so debug mode shows the log file in a terminal program.</summary>
[SupportedOSPlatform("linux")]
static class LinuxTerminal
{
    // Each terminal program and the option that comes before the command to run.
    static readonly (string Name, string Option)[] Terminals =
    [
        ("x-terminal-emulator", "-e"),
        ("konsole", "-e"),
        ("gnome-terminal", "--"),
        ("ptyxis", "--"),
        ("xfce4-terminal", "-x"),
        ("xterm", "-e"),
    ];

    /// <summary>Opens a window that follows the log file and closes when this program exits.</summary>
    public static bool ShowLog(string logFile)
    {
        foreach (var (name, option) in Terminals)
        {
            var start = new ProcessStartInfo(name, [option, "tail", "-n", "20", "-f", $"--pid={Environment.ProcessId}", logFile]);
            // SteamVR sets these for its own libraries, which can keep other programs from starting.
            start.Environment.Remove("LD_LIBRARY_PATH");
            start.Environment.Remove("LD_PRELOAD");
            try
            {
                Process.Start(start)?.Dispose();
                return true;
            }
            catch (Win32Exception)
            {
                // Not installed; try the next one.
            }
        }
        return false;
    }

    /// <summary>Leaves the terminal the launcher was started from, so closing it does not end this program.</summary>
    [DllImport("libc", EntryPoint = "setsid")]
    public static extern int LeaveTerminal();
}
