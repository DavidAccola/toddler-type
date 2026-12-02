using System.IO;

namespace ToddlerType;

/// <summary>
/// Simple file logger. Writes timestamped entries to %LocalAppData%\ToddlerType\debug.log.
/// Rotates at 1MB to avoid filling disk.
/// </summary>
public static class Logger
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ToddlerType", "debug.log");

    private static readonly object _lock = new();

    static Logger()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!); }
        catch { }
    }

    public static void Log(string message)
    {
        try
        {
            lock (_lock)
            {
                // Rotate if over 1MB
                var fi = new FileInfo(LogPath);
                if (fi.Exists && fi.Length > 1_000_000)
                    File.Delete(LogPath);

                File.AppendAllText(LogPath,
                    $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
            }
        }
        catch { }
    }

    public static void Clear()
    {
        try { File.Delete(LogPath); } catch { }
    }
}
