using ReType.Core;
using Xunit;

namespace ReType.Tests;

public sealed class BackupStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly BackupStore _store;

    public BackupStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retype-backup-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _store = new BackupStore(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string CreateFile(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void CreateBackup_MovesSourceIntoStore()
    {
        var source = CreateFile("photo.jpg", "ORIGINAL");

        var backupPath = _store.CreateBackup(source);

        Assert.NotNull(backupPath);
        Assert.False(File.Exists(source));
        Assert.True(File.Exists(backupPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(backupPath!));
        Assert.StartsWith("retype-", Path.GetFileName(backupPath));
        Assert.EndsWith(".bak", backupPath);
    }

    [Fact]
    public void CreateBackup_MissingSource_ReturnsNull()
    {
        Assert.Null(_store.CreateBackup(Path.Combine(_dir, "gone.jpg")));
    }

    [Fact]
    public void Restore_MovesBackupBack()
    {
        var source = CreateFile("photo.jpg", "ORIGINAL");
        var backupPath = _store.CreateBackup(source)!;
        var destination = Path.Combine(_dir, "restored.jpg");

        Assert.True(_store.Restore(backupPath, destination));
        Assert.False(File.Exists(backupPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(destination));
    }

    [Fact]
    public void Restore_MissingBackup_ReturnsFalse()
    {
        Assert.False(_store.Restore(Path.Combine(_dir, "gone.bak"), Path.Combine(_dir, "x.jpg")));
    }

    [Fact]
    public void Delete_RemovesBackup_AndIgnoresNull()
    {
        var backupPath = _store.CreateBackup(CreateFile("photo.jpg", "x"))!;

        _store.Delete(backupPath);
        Assert.False(File.Exists(backupPath));

        _store.Delete(null); // must not throw
    }

    [Fact]
    public void Prune_RemovesBackupsOlderThanRetention()
    {
        var oldPath = Path.Combine(_dir, "retype-old.bak");
        File.WriteAllText(oldPath, "old");
        File.SetLastWriteTimeUtc(oldPath, DateTime.UtcNow - BackupStore.Retention - TimeSpan.FromDays(1));
        var freshPath = _store.CreateBackup(CreateFile("fresh.jpg", "x"))!;

        _store.Prune();

        Assert.False(File.Exists(oldPath));
        Assert.True(File.Exists(freshPath));
    }

    [Fact]
    public void Prune_EnforcesCountCap_KeepingNewest()
    {
        var paths = new List<string>();
        for (var i = 0; i < BackupStore.MaxBackups + 5; i++)
        {
            var path = Path.Combine(_dir, $"retype-{i:D4}.bak");
            File.WriteAllText(path, "x");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(i)); // later index = newer
            paths.Add(path);
        }

        _store.Prune();

        Assert.Equal(BackupStore.MaxBackups, Directory.GetFiles(_dir, "retype-*.bak").Length);
        for (var i = 0; i < 5; i++)
        {
            Assert.False(File.Exists(paths[i]));
        }

        Assert.True(File.Exists(paths[^1]));
    }
}
