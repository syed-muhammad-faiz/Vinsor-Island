using System.Runtime.InteropServices;
using VinsorIsland.Core.Diagnostics;

namespace VinsorIsland.Infrastructure.Diagnostics;

public sealed class FileLogger : IAppLogger
{
    private readonly object _gate = new();
    private readonly string _path;

    public FileLogger(string? directory = null)
    {
        directory ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VinsorIsland", "logs");
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "app.log");
        Rotate();
    }

    public string LogPath => _path;

    public void Info(string message) => Write("INFO", message, null);
    public void Warn(string message) => Write("WARN", message, null);
    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        try
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
            if (exception != null) line += Environment.NewLine + exception;
            lock (_gate)
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    private void Rotate()
    {
        try
        {
            var info = new FileInfo(_path);
            if (info.Exists && info.Length > 1_000_000)
            {
                var old = Path.Combine(Path.GetDirectoryName(_path)!, "app.old.log");
                File.Copy(_path, old, true);
                File.Delete(_path);
            }
        }
        catch
        {
        }
    }
}
