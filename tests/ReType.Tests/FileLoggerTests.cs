using ReType.Core.Logging;
using Xunit;

namespace ReType.Tests;

public sealed class FileLoggerTests : IDisposable
{
    private readonly string _dir;

    public FileLoggerTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retype-log-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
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

    private string TodayLogPath => Path.Combine(_dir, $"retype-{DateTime.Now:yyyyMMdd}.log");

    [Fact]
    public void Info_WritesDailyFileWithLevel()
    {
        var logger = new FileLogger(_dir);

        logger.Info("hello");

        Assert.True(File.Exists(TodayLogPath));
        var text = File.ReadAllText(TodayLogPath);
        Assert.Contains("INFO", text);
        Assert.Contains("hello", text);
    }

    [Fact]
    public void Error_IncludesExceptionDetails()
    {
        var logger = new FileLogger(_dir);

        logger.Error("boom", new InvalidOperationException("inner-detail"));

        var text = File.ReadAllText(TodayLogPath);
        Assert.Contains("ERROR", text);
        Assert.Contains("boom", text);
        Assert.Contains("inner-detail", text);
    }

    [Fact]
    public void PruneOldLogs_RemovesOnlyOldFiles()
    {
        var oldPath = Path.Combine(_dir, "retype-20200101.log");
        File.WriteAllText(oldPath, "old");
        File.SetLastWriteTime(oldPath, DateTime.Now.AddDays(-30));

        var logger = new FileLogger(_dir, retentionDays: 14);
        logger.Info("fresh");
        logger.PruneOldLogs();

        Assert.False(File.Exists(oldPath));
        Assert.True(File.Exists(TodayLogPath));
    }

    [Fact]
    public void Logging_NeverThrows_OnInvalidDirectory()
    {
        // A path with illegal characters must not break the caller: logging is
        // best effort by design.
        var logger = new FileLogger(Path.Combine(_dir, "bad\0dir"));

        logger.Info("must not throw");
        logger.Warn("must not throw");
        logger.Error("must not throw");
        logger.PruneOldLogs();
    }
}
