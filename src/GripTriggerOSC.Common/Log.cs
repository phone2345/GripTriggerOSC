namespace GripTriggerOSC;

/// <summary>Writes to the console, or to a file once UseFile was called, or to both.</summary>
static class Log
{
    const long MaxFileSize = 1024 * 1024;
    static readonly object Lock = new();
    static StreamWriter? _file;

    /// <summary>Also writes to the console although a file is used.</summary>
    public static bool ShowInConsole { get; set; }

    public static void UseFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bool append = !File.Exists(path) || new FileInfo(path).Length < MaxFileSize;
        _file = new StreamWriter(path, append) { AutoFlush = true };
    }

    public static void Write(string message)
    {
        lock (Lock)
        {
            if (_file is not null)
                _file.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}");
            if (_file is null || ShowInConsole)
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");
        }
    }
}
