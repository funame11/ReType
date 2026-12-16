using ReType.Core.Settings;

namespace ReType.Core;

/// <summary>
/// Keeps the pre-conversion originals of renamed files so Undo can restore
/// them bit-identically instead of re-encoding (which degrades lossy formats).
/// Backups live under %APPDATA%\ReType\backups and are pruned by age and count.
/// </summary>
public sealed class BackupStore
{
    /// <summary>Maximum number of backups kept; the oldest are removed beyond this.</summary>
    public const int MaxBackups = 200;

    /// <summary>Backups older than this are removed on prune.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public static string DefaultDirectory =>
        Path.Combine(SettingsService.SettingsDirectory, "backups");

    private readonly string _directory;

    public BackupStore(string? directory = null) => _directory = directory ?? DefaultDirectory;

    /// <summary>The directory backups are stored in.</summary>
    public string DirectoryPath => _directory;

    /// <summary>
    /// Moves <paramref name="sourcePath"/> into the backup store. Returns the
    /// backup path, or null when the move failed; the caller then deletes the
    /// source and continues without a backup.
    /// </summary>
    public string? CreateBackup(string sourcePath)
    {
        try
        {
            System.IO.Directory.CreateDirectory(_directory);
            var backupPath = Path.Combine(_directory, $"retype-{Guid.NewGuid():N}.bak");
            File.Move(sourcePath, backupPath);
            return backupPath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Moves a backup back to its original location. True on success.</summary>
    public bool Restore(string backupPath, string destinationPath)
    {
        try
        {
            File.Move(backupPath, destinationPath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Removes a backup file. Best effort.</summary>
    public void Delete(string? backupPath)
    {
        if (backupPath is null)
        {
            return;
        }

        try
        {
            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
            }
        }
        catch (IOException)
        {
        }
    }

    /// <summary>
    /// Removes backups older than the retention period and enforces the count
    /// cap (oldest first). Best effort; called once at startup.
    /// </summary>
    public void Prune()
    {
        try
        {
            if (!System.IO.Directory.Exists(_directory))
            {
                return;
            }

            var files = System.IO.Directory.GetFiles(_directory, "retype-*.bak")
                .Select(path => new { Path = path, Modified = File.GetLastWriteTimeUtc(path) })
                .OrderBy(item => item.Modified)
                .ToList();

            var cutoff = DateTime.UtcNow - Retention;
            var overCap = Math.Max(0, files.Count - MaxBackups);
            for (var i = 0; i < files.Count; i++)
            {
                if (files[i].Modified < cutoff || i < overCap)
                {
                    TryDelete(files[i].Path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
    }
}
