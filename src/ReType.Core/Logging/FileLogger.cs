using System.Text;
using ReType.Core.Settings;

namespace ReType.Core.Logging;

/// <summary>
/// Append-only file logger: one UTF-8 log per day under the logs directory
/// (%APPDATA%\ReType\logs by default). Logging must never crash the app or a
/// conversion, so every IO failure is swallowed.
/// </summary>
public sealed class FileLogger
{
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly int _retentionDays;

    public static string DefaultDirectory =>
        Path.Combine(SettingsService.SettingsDirectory, "logs");

    public FileLogger(string? directory = null, int retentionDays = 14)
    {
        _directory = directory ?? DefaultDirectory;
        _retentionDays = retentionDays;
    }

    /// <summary>The directory log files are written to.</summary>
    public string DirectoryPath => _directory;

    public void Info(string message) => Write("INFO", message, null);

    public void Warn(string message) => Write("WARN", message, null);

    public void Error(string message, Exception? error = null) => Write("ERROR", message, error);

    /// <summary>Removes log files older than the retention period. Best effort.</summary>
    public void PruneOldLogs()
    {
        try
        {
            if (!System.IO.Directory.Exists(_directory))
            {
                return;
            }

            var cutoff = DateTime.Now.AddDays(-_retentionDays);
            foreach (var file in System.IO.Directory.GetFiles(_directory, "retype-*.log"))
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private void Write(string level, string message, Exception? error)
    {
        try
        {
            lock (_gate)
            {
                System.IO.Directory.CreateDirectory(_directory);
                var now = DateTime.Now;
                var path = Path.Combine(_directory, $"retype-{now:yyyyMMdd}.log");
                var line = new StringBuilder()
                    .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                    .Append(' ')
                    .Append(level.PadLeft(5))
                    .Append(' ')
                    .AppendLine(message);
                if (error is not null)
                {
                    line.AppendLine(error.ToString());
                }

                File.AppendAllText(path, line.ToString(), Encoding.UTF8);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Logging is best effort: never let it break the caller.
        }
    }
}

/// <summary>Process-wide logger facade used by the hosts (tray app, CLI).</summary>
public static class Log
{
    public static FileLogger Instance { get; set; } = new();

    public static void Info(string message) => Instance.Info(message);

    public static void Warn(string message) => Instance.Warn(message);

    public static void Error(string message, Exception? error = null) => Instance.Error(message, error);
}
