namespace GripTriggerOSC;

/// <summary>Writes to the console in a normal run and to a file when running in the background.</summary>
static class Log
{
    const long MaxFileSize = 1024 * 1024;
    static readonly object Lock = new();
    static StreamWriter? _file;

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
            else
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");
        }
    }
}
