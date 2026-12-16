using ReType.Core;
using Xunit;

namespace ReType.Tests;

public sealed class ConversionServiceTests : IDisposable
{
    private readonly string _dir;

    public ConversionServiceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retype-tests-" + Guid.NewGuid().ToString("N"));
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

    private string CreateFile(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task SupportedRename_ReplacesFileWithConvertedContent()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"));
        var decision = new RenameDetector().Detect(oldPath, newPath);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.True(File.Exists(newPath));
        Assert.Equal("CONVERTED", File.ReadAllText(newPath));
        Assert.False(File.Exists(oldPath));
    }

    [Fact]
    public async Task FailedConversion_RestoresOriginalName()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, fail: true));
        var decision = new RenameDetector().Detect(oldPath, newPath);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        // The renamed file is rolled back to its original name with its original content.
        Assert.True(File.Exists(oldPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(oldPath));
        Assert.False(File.Exists(newPath));
    }

    [Fact]
    public async Task NoConverterRegistered_RestoresOriginalName()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: false, produce: "x"));
        var decision = new RenameDetector().Detect(oldPath, newPath);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.True(File.Exists(oldPath));
        Assert.False(File.Exists(newPath));
    }

    [Fact]
    public async Task UnsupportedRename_RestoresOriginalName()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.mp3");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "x"));
        var decision = new RenameDetector().Detect(oldPath, newPath);
        Assert.Equal(RenameDecisionKind.Unsupported, decision.Kind);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.True(File.Exists(oldPath));
        Assert.False(File.Exists(newPath));
    }

    [Fact]
    public async Task HiddenExtensionRename_ReplacesFileWithConvertedContent()
    {
        // "photo.jpg" -> "photo.webp.jpg" (hidden-extension case).
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp.jpg");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"));
        var decision = new RenameDetector().Detect(oldPath, newPath);
        Assert.Equal(RenameDecisionKind.Convert, decision.Kind);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.True(File.Exists(newPath));
        Assert.Equal("CONVERTED", File.ReadAllText(newPath));
    }

    [Fact]
    public async Task HiddenExtensionUnsupportedRename_RestoresOriginalName()
    {
        // Extensions hidden: "song.jpg" renamed to "song.mp3" yields song.mp3.jpg on disk.
        var oldPath = CreateFile("song.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "song.mp3.jpg");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "x"));
        var decision = new RenameDetector().Detect(oldPath, newPath);
        Assert.Equal(RenameDecisionKind.Unsupported, decision.Kind);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.True(File.Exists(oldPath));
        Assert.False(File.Exists(newPath));
    }

    [Fact]
    public async Task FileVanishedBeforeProcessing_ReportsNotFound()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);
        File.Delete(newPath); // vanished before the queue got to it

        var reporter = new RecordingReporter();
        var service = new ConversionService(
            [new FakeConverter(canConvert: true, produce: "x")],
            new SelfChangeLedger(),
            reporter,
            TimeSpan.FromMilliseconds(200));
        var decision = new RenameDetector().Detect(oldPath, newPath);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.Contains(reporter.Failures, f => f.Reason == "ファイルが見つかりません");
    }

    [Fact]
    public async Task ConverterProgress_IsForwardedToReporter()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var reporter = new RecordingReporter();
        var service = new ConversionService(
            [new FakeConverter(canConvert: true, produce: "CONVERTED")],
            new SelfChangeLedger(),
            reporter,
            TimeSpan.FromMilliseconds(500));
        var decision = new RenameDetector().Detect(oldPath, newPath);

        await service.ProcessRenameAsync(decision, CancellationToken.None);

        Assert.Contains(50.0, reporter.ProgressTicks);
    }

    [Fact]
    public async Task Outcomes_AreRecordedInHistory()
    {
        var historyPath = Path.Combine(_dir, "history.json");
        var history = new ConversionHistoryStore(historyPath);

        // Success.
        var okOld = CreateFile("ok.jpg", "x");
        var okNew = Path.Combine(_dir, "ok.webp");
        File.Move(okOld, okNew);
        var service = MakeService(new FakeConverter(canConvert: true, produce: "y"), history);
        await service.ProcessRenameAsync(new RenameDetector().Detect(okOld, okNew), CancellationToken.None);

        // Failure.
        var badOld = CreateFile("bad.jpg", "x");
        var badNew = Path.Combine(_dir, "bad.webp");
        File.Move(badOld, badNew);
        var failing = MakeService(new FakeConverter(canConvert: true, fail: true), history);
        await failing.ProcessRenameAsync(new RenameDetector().Detect(badOld, badNew), CancellationToken.None);

        var entries = history.Load();
        Assert.Contains(entries, e => e.Outcome == ConversionOutcome.Failed);
        Assert.Contains(entries, e => e.Outcome == ConversionOutcome.Succeeded && e.NewPath == okNew);
        // Newest first.
        Assert.Equal(ConversionOutcome.Failed, entries[0].Outcome);
    }

    [Fact]
    public async Task UndoAsync_ConvertsBackAndRestoresOriginalName()
    {
        var historyPath = Path.Combine(_dir, "history.json");
        var history = new ConversionHistoryStore(historyPath);

        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history);
        var decision = new RenameDetector().Detect(oldPath, newPath);
        await service.ProcessRenameAsync(decision, CancellationToken.None);
        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(oldPath));
        Assert.False(File.Exists(newPath));
        Assert.Contains(history.Load(), e => e.Outcome == ConversionOutcome.Undone);
    }

    [Fact]
    public async Task UndoAsync_MissingFileReportsReason()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var service = MakeService(new FakeConverter(canConvert: true, produce: "x"), history);
        var entry = new ConversionEntry(
            DateTimeOffset.Now,
            Path.Combine(_dir, "gone.jpg"),
            Path.Combine(_dir, "gone.webp"),
            ".jpg",
            ".webp",
            ConversionOutcome.Succeeded);

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Contains("見つかりません", error);
    }

    [Fact]
    public async Task ProcessRenameAsync_KeepsBackupAndRecordsItInHistory()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var backups = new BackupStore(Path.Combine(_dir, "backups"));

        var oldPath = CreateFile("photo.jpg", "ORIGINAL-BYTES");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history, backups);
        await service.ProcessRenameAsync(new RenameDetector().Detect(oldPath, newPath), CancellationToken.None);

        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);
        Assert.NotNull(entry.BackupPath);
        Assert.True(File.Exists(entry.BackupPath));
        Assert.Equal("ORIGINAL-BYTES", File.ReadAllText(entry.BackupPath!));
    }

    [Fact]
    public async Task UndoAsync_RestoresBackupBitIdentically()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var backups = new BackupStore(Path.Combine(_dir, "backups"));

        var oldPath = CreateFile("photo.jpg", "ORIGINAL-BYTES");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history, backups);
        await service.ProcessRenameAsync(new RenameDetector().Detect(oldPath, newPath), CancellationToken.None);
        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(oldPath));
        // Bit-identical restore: the original bytes, not the converted output.
        Assert.Equal("ORIGINAL-BYTES", File.ReadAllText(oldPath));
        Assert.False(File.Exists(newPath));
        Assert.False(File.Exists(entry.BackupPath));
        Assert.Contains(history.Load(), e => e.Outcome == ConversionOutcome.Undone);
    }

    [Fact]
    public async Task UndoAsync_ConvertedFileDeleted_RestoresFromBackupAnyway()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var backups = new BackupStore(Path.Combine(_dir, "backups"));

        var oldPath = CreateFile("photo.jpg", "ORIGINAL-BYTES");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history, backups);
        await service.ProcessRenameAsync(new RenameDetector().Detect(oldPath, newPath), CancellationToken.None);
        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);
        File.Delete(newPath); // the user removed the converted file before undoing

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(oldPath));
        Assert.Equal("ORIGINAL-BYTES", File.ReadAllText(oldPath));
    }

    [Fact]
    public async Task UndoAsync_LegacyEntryWithoutBackup_FallsBackToReEncode()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));

        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        // No backup store: the entry records no backup and undo re-encodes.
        var service = MakeService(new FakeConverter(canConvert: true, produce: "RE-ENCODED"), history);
        await service.ProcessRenameAsync(new RenameDetector().Detect(oldPath, newPath), CancellationToken.None);
        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);
        Assert.Null(entry.BackupPath);

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(oldPath));
        Assert.Equal("RE-ENCODED", File.ReadAllText(oldPath));
    }

    [Fact]
    public async Task UndoAsync_CopyEntry_RemovesCopyAndKeepsOriginal()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var originalPath = CreateFile("photo.jpg", "ORIGINAL");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history);
        Assert.Null(await service.ConvertCopyAsync(originalPath, ".webp", CancellationToken.None));
        var entry = history.Load().Single(e => e.Outcome == ConversionOutcome.Succeeded);
        Assert.True(entry.KeptOriginal);

        var error = await service.UndoAsync(entry, CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(originalPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(originalPath));
        Assert.False(File.Exists(entry.NewPath));
        Assert.Contains(history.Load(), e => e.Outcome == ConversionOutcome.Undone);
    }

    [Fact]
    public async Task ConvertInPlaceAsync_ReplacesFileWithConvertedContent()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"));
        var error = await service.ConvertInPlaceAsync(oldPath, ".webp", CancellationToken.None);

        Assert.Null(error);
        Assert.False(File.Exists(oldPath));
        var newPath = Path.Combine(_dir, "photo.webp");
        Assert.True(File.Exists(newPath));
        Assert.Equal("CONVERTED", File.ReadAllText(newPath));
    }

    [Fact]
    public async Task ConvertInPlaceAsync_UnsupportedPair_LeavesFileAlone()
    {
        var path = CreateFile("photo.jpg", "ORIGINAL");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "x"));
        var error = await service.ConvertInPlaceAsync(path, ".mp3", CancellationToken.None);

        Assert.Contains("未対応", error);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task ConvertInPlaceAsync_ExistingTarget_ReportsConflict()
    {
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        CreateFile("photo.webp", "EXISTING");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "x"));
        var error = await service.ConvertInPlaceAsync(oldPath, ".webp", CancellationToken.None);

        Assert.Contains("既に存在", error);
        Assert.Equal("ORIGINAL", File.ReadAllText(oldPath));
    }

    [Fact]
    public async Task ConvertCopyAsync_KeepsOriginalAndWritesConvertedCopy()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var originalPath = CreateFile("photo.jpg", "ORIGINAL");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"), history);
        var error = await service.ConvertCopyAsync(originalPath, ".webp", CancellationToken.None);

        Assert.Null(error);
        Assert.True(File.Exists(originalPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(originalPath));
        var copyPath = Path.Combine(_dir, "photo.webp");
        Assert.True(File.Exists(copyPath));
        Assert.Equal("CONVERTED", File.ReadAllText(copyPath));
        Assert.Contains(history.Load(), e => e.Outcome == ConversionOutcome.Succeeded && e.NewPath == copyPath);
    }

    [Fact]
    public async Task ConvertCopyAsync_ExistingTarget_ReportsConflictWithoutModifyingOriginal()
    {
        var originalPath = CreateFile("photo.jpg", "ORIGINAL");
        var existingTarget = CreateFile("photo.webp", "EXISTING");

        var service = MakeService(new FakeConverter(canConvert: true, produce: "CONVERTED"));
        var error = await service.ConvertCopyAsync(originalPath, ".webp", CancellationToken.None);

        Assert.Contains("既に存在", error);
        Assert.Equal("ORIGINAL", File.ReadAllText(originalPath));
        Assert.Equal("EXISTING", File.ReadAllText(existingTarget));
    }

    [Fact]
    public async Task CanceledConversion_RestoresOriginalNameAndRecordsCanceled()
    {
        var history = new ConversionHistoryStore(Path.Combine(_dir, "history.json"));
        var reporter = new RecordingReporter();
        var oldPath = CreateFile("photo.jpg", "ORIGINAL");
        var newPath = Path.Combine(_dir, "photo.webp");
        File.Move(oldPath, newPath);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var service = new ConversionService(
            [new FakeConverter(canConvert: true, produce: "CONVERTED")],
            new SelfChangeLedger(),
            reporter,
            TimeSpan.FromMilliseconds(500),
            history);
        var decision = new RenameDetector().Detect(oldPath, newPath);

        var ok = await service.ProcessRenameAsync(decision, cts.Token);

        Assert.False(ok);
        Assert.True(File.Exists(oldPath));
        Assert.Equal("ORIGINAL", File.ReadAllText(oldPath));
        Assert.False(File.Exists(newPath));
        Assert.Single(reporter.Cancellations);
        Assert.True(reporter.Cancellations[0]);
        Assert.Contains(history.Load(), e => e.Outcome == ConversionOutcome.Canceled);
    }

    private static ConversionService MakeService(IConverter converter, ConversionHistoryStore? history = null, BackupStore? backups = null) =>
        new([converter], new SelfChangeLedger(), NullConversionReporter.Instance, TimeSpan.FromMilliseconds(500), history, backups);

    private sealed class FakeConverter : IConverter
    {
        private readonly bool _canConvert;
        private readonly string? _produce;
        private readonly bool _fail;

        public FakeConverter(bool canConvert, string? produce = null, bool fail = false)
        {
            _canConvert = canConvert;
            _produce = produce;
            _fail = fail;
        }

        public bool CanConvert(string fromExt, string toExt) =>
            _canConvert &&
            ((fromExt == ".jpg" && toExt == ".webp") || (fromExt == ".webp" && toExt == ".jpg"));

        public Task ConvertAsync(string inputPath, string fromExt, string toExt, string outputPath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_fail)
            {
                throw new ConversionFailedException("simulated failure");
            }

            File.WriteAllText(outputPath, _produce ?? "OUTPUT");
            return Task.CompletedTask;
        }

        public Task ConvertAsync(
            string inputPath, string fromExt, string toExt, string outputPath,
            IProgress<ConversionProgress>? progress, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ConversionProgress(50));
            return ConvertAsync(inputPath, fromExt, toExt, outputPath, cancellationToken);
        }
    }

    private sealed class RecordingReporter : IConversionReporter
    {
        public List<(string Reason, bool RolledBack)> Failures { get; } = [];
        public List<double?> ProgressTicks { get; } = [];
        public List<bool> Cancellations { get; } = [];

        public void ConversionStarted(RenameDecision decision)
        {
        }

        public void ConversionSucceeded(RenameDecision decision, string outputPath)
        {
        }

        public void ConversionFailed(RenameDecision decision, string reason, bool rolledBack) =>
            Failures.Add((reason, rolledBack));

        public void ConversionUnsupported(RenameDecision decision)
        {
        }

        public void ConversionProgress(RenameDecision decision, double? percent) =>
            ProgressTicks.Add(percent);

        public void ConversionCanceled(RenameDecision decision, bool rolledBack) =>
            Cancellations.Add(rolledBack);
    }
}
