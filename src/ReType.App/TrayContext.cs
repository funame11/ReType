using System.Diagnostics;
using ReType.Converters;
using ReType.Core;
using ReType.Core.Logging;
using ReType.Core.Settings;
using ReType.Core.Updates;

namespace ReType.App;

/// <summary>
/// Tray-resident host: watches the configured folders and runs conversions
/// when the user changes a file extension in Explorer.
/// </summary>
public sealed class TrayContext : ApplicationContext
{
    private readonly SettingsService _settingsService = new();
    private readonly SelfChangeLedger _ledger = new();
    private readonly RenameDetector _detector = new();
    private readonly UpdateChecker _updateChecker = new();
    private readonly BackupStore _backups = new();
    private readonly FileLogger _logger = new();
    // Captured lazily on the UI thread: the WinForms sync context is only
    // installed once the message loop starts, i.e. after this constructor runs.
    private SynchronizationContext? _syncContext;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _normalIcon;
    private readonly Icon _pausedIcon;
    private readonly ToolStripMenuItem _cancelMenuItem;
    private readonly ToolStripMenuItem _updateMenuItem;
    private ToolStripMenuItem? _pauseMenuItem;
    private FileWatcherService? _watcher;
    private ConversionQueue? _queue;
    private ConversionService? _service;
    private BalloonReporter? _reporter;
    private readonly ConversionHistoryStore _history = new();
    private AppSettings _settings;
    private ReleaseInfo? _availableUpdate;

    public TrayContext()
    {
        Log.Instance = _logger;
        _logger.Info($"ReType {CurrentVersion} starting");
        _backups.Prune();
        _logger.PruneOldLogs();

        _settings = _settingsService.Load();

        _normalIcon = LoadTrayIcon();
        _pausedIcon = CreatePausedIcon(_normalIcon);
        _notifyIcon = new NotifyIcon
        {
            Icon = _normalIcon,
            Text = "ReType",
            Visible = true,
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("設定...", null, (_, _) => ShowSettings());
        menu.Items.Add("ファイルをドロップ...", null, (_, _) => ShowDropForm());
        menu.Items.Add("最近の変換...", null, (_, _) => ShowSettings(initialTab: 2));

        _cancelMenuItem = new ToolStripMenuItem("現在の変換をキャンセル") { Visible = false };
        _cancelMenuItem.Click += (_, _) => _queue?.CancelCurrent();
        menu.Items.Add(_cancelMenuItem);

        _updateMenuItem = new ToolStripMenuItem { Visible = false };
        _updateMenuItem.Click += OnUpdateClick;
        menu.Items.Add(_updateMenuItem);

        menu.Items.Add("更新を確認...", null, (_, _) => CheckForUpdatesInBackground(manual: true));

        var autoStartItem = new ToolStripMenuItem("Windows 起動時に開始")
        {
            Checked = AutoStart.IsEnabled,
        };
        autoStartItem.Click += (_, _) =>
        {
            AutoStart.SetEnabled(!autoStartItem.Checked);
            autoStartItem.Checked = AutoStart.IsEnabled;
        };
        menu.Items.Add(autoStartItem);

        _pauseMenuItem = new ToolStripMenuItem("監視を一時停止") { CheckOnClick = true };
        _pauseMenuItem.CheckedChanged += (_, _) => ApplyPausedState();
        menu.Items.Add(_pauseMenuItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("ログを開く", null, (_, _) => OpenLogFolder());
        menu.Items.Add("終了", null, (_, _) => ExitThread());
        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.Click += (_, e) =>
        {
            if (e is MouseEventArgs { Button: MouseButtons.Left })
            {
                ShowSettings();
            }
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();
        _notifyIcon.BalloonTipClicked += (_, _) => OpenLastConvertedFile();

        RestartWatching();

        // Background check shortly after startup; silent when up to date. Deferred
        // via a one-shot timer so it runs once the message loop (and with it the
        // WinForms sync context) is up.
        var startupUpdateCheck = new System.Windows.Forms.Timer { Interval = 1500 };
        startupUpdateCheck.Tick += (_, _) =>
        {
            startupUpdateCheck.Dispose();
            _syncContext ??= SynchronizationContext.Current;
            CheckForUpdatesInBackground(manual: false);
        };
        startupUpdateCheck.Start();
    }

    private SettingsForm? _settingsForm;
    private DropForm? _dropForm;

    private void OpenLastConvertedFile()
    {
        var path = _reporter?.LastSucceededPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch
        {
        }
    }

    /// <summary>Opens the log folder in Explorer, creating it when missing.</summary>
    private void OpenLogFolder()
    {
        try
        {
            System.IO.Directory.CreateDirectory(_logger.DirectoryPath);
            Process.Start(new ProcessStartInfo("explorer.exe", _logger.DirectoryPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to open the log folder", ex);
        }
    }

    /// <summary>Singleton drop window; conversions run through the live service.</summary>
    private void ShowDropForm()
    {
        if (_dropForm is { IsDisposed: false })
        {
            RaiseAboveTray(_dropForm);
            return;
        }

        var form = new DropForm(
            (path, toExt, keepOriginal, ct) =>
            {
                if (_service is null)
                {
                    return Task.FromResult<string?>("アプリの準備ができていません");
                }

                return keepOriginal
                    ? _service.ConvertCopyAsync(path, toExt, ct)
                    : _service.ConvertInPlaceAsync(path, toExt, ct);
            },
            keepOriginalDefault: _settings.KeepOriginalOnDrop,
            onKeepOriginalChanged: keep =>
            {
                _settings = _settings with { KeepOriginalOnDrop = keep };
                _settingsService.Save(_settings);
            });
        _dropForm = form;
        form.FormClosed += (_, _) =>
        {
            _dropForm = null;
            form.Dispose();
        };
        form.Show();
        RaiseAboveTray(form);
    }

    private void ShowSettings(int initialTab = 0)
    {
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.SelectTab(initialTab);
            RaiseAboveTray(_settingsForm);
            return;
        }

        // Modeless on purpose: the tray stays responsive while settings are
        // open, and settings are applied on FormClosed.
        var form = new SettingsForm(
            _settings,
            AutoStart.IsEnabled,
            CurrentVersion,
            () => _updateChecker.GetLatestReleaseAsync(),
            ApplyUpdateAsync,
            _history,
            entry => _service?.UndoAsync(entry, CancellationToken.None) ?? Task.FromResult<string?>("アプリの準備ができていません"),
            initialTab);
        _settingsForm = form;
        form.FormClosed += (_, _) =>
        {
            _settingsForm = null;
            if (form.DialogResult == DialogResult.OK)
            {
                _settings = form.ResultSettings;
                _settingsService.Save(_settings);
                AutoStart.SetEnabled(form.ResultAutoStart);
                RestartWatching();
            }

            form.Dispose();
        };
        form.Show();
        RaiseAboveTray(form);
    }

    /// <summary>
    /// Raises the window above everything and gives it focus. A tray app is
    /// never the foreground process (the shell receives the tray click), so
    /// Windows' foreground lock silently blocks Activate()/SetForegroundWindow
    /// and the window opens invisibly behind other windows. Attaching our
    /// input queue to the foreground window's thread lifts the block.
    /// It is repeated shortly after because the shell reasserts its own
    /// z-order when the tray flyout closes.
    /// </summary>
    private static void RaiseAboveTray(Form form)
    {
        BringToForeground(form);

        var raise = new System.Windows.Forms.Timer { Interval = 300 };
        raise.Tick += (_, _) =>
        {
            raise.Stop();
            raise.Dispose();
            if (!form.IsDisposed)
            {
                BringToForeground(form);
            }
        };
        raise.Start();
    }

    private static void BringToForeground(Form form)
    {
        if (form.WindowState == FormWindowState.Minimized)
        {
            form.WindowState = FormWindowState.Normal;
        }

        var foreground = GetForegroundWindow();
        var foregroundThread = GetWindowThreadProcessId(foreground, out _);
        var ourThread = GetCurrentThreadId();
        var attached = foregroundThread != 0 && foregroundThread != ourThread
            && AttachThreadInput(ourThread, foregroundThread, true);
        try
        {
            BringWindowToTop(form.Handle);
            form.Activate();
            SetForegroundWindow(form.Handle);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(ourThread, foregroundThread, false);
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private static Version CurrentVersion =>
        typeof(TrayContext).Assembly.GetName().Version ?? new Version(0, 0);

    /// <summary>
    /// Kicks off the update check off the UI thread. Must be called on the UI
    /// thread: the sync context used to marshal the result back is captured here,
    /// which only works while the message loop is running.
    /// </summary>
    private void CheckForUpdatesInBackground(bool manual)
    {
        _syncContext ??= SynchronizationContext.Current;
        _ = Task.Run(() => CheckForUpdatesAsync(manual));
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        try
        {
            var release = await _updateChecker.GetLatestReleaseAsync();
            var available = UpdateChecker.IsUpdateAvailable(release, CurrentVersion);

            _syncContext?.Post(_ =>
            {
                if (available)
                {
                    _availableUpdate = release!;
                    _updateMenuItem.Text = $"ReType {release!.Version} にアップデート";
                    _updateMenuItem.Visible = true;
                    _updateMenuItem.Enabled = true;
                    if (!manual)
                    {
                        _notifyIcon.ShowBalloonTip(
                            6000, "ReType: アップデート",
                            $"新しいバージョン {release.Version} が利用できます。トレイメニューからアップデートできます。",
                            ToolTipIcon.Info);
                    }
                }
                else if (manual)
                {
                    _notifyIcon.ShowBalloonTip(
                        4000, "ReType: アップデート",
                        $"最新です（バージョン {CurrentVersion}）",
                        ToolTipIcon.Info);
                }
            }, null);
        }
        catch (Exception ex) when (manual)
        {
            _syncContext?.Post(_ => _notifyIcon.ShowBalloonTip(
                6000, "ReType: アップデート確認失敗", ex.Message, ToolTipIcon.Warning), null);
        }
        catch
        {
            // Background checks fail silently.
        }
    }

    private async void OnUpdateClick(object? sender, EventArgs e)
    {
        var release = _availableUpdate;
        if (release is null)
        {
            return;
        }

        _updateMenuItem.Enabled = false;
        _notifyIcon.ShowBalloonTip(
            4000, "ReType: アップデート",
            $"{release.Version} のインストーラーをダウンロードしています...",
            ToolTipIcon.Info);

        try
        {
            await ApplyUpdateAsync(release);
        }
        catch (Exception ex)
        {
            _updateMenuItem.Enabled = true;
            _notifyIcon.ShowBalloonTip(
                6000, "ReType: アップデート失敗",
                $"ダウンロードに失敗しました: {ex.Message}",
                ToolTipIcon.Warning);
        }
    }

    /// <summary>Downloads the release installer and hands it to the update helper; the app then exits.</summary>
    private async Task ApplyUpdateAsync(ReleaseInfo release)
    {
        var installerPath = Path.Combine(Path.GetTempPath(), release.AssetName);
        await _updateChecker.DownloadInstallerAsync(release, installerPath);
        UpdateApplier.ApplyAndRestart(installerPath, Environment.ProcessPath!);
        ExitThread();
    }

    /// <summary>
    /// Applies the pause checkbox: renames are dropped while paused (watchers
    /// stay alive for instant resume) and the icon turns grayscale with a
    /// pause badge so the state is visible at a glance.
    /// </summary>
    private void ApplyPausedState()
    {
        var paused = _pauseMenuItem!.Checked;
        if (_watcher is not null)
        {
            _watcher.Paused = paused;
        }

        _notifyIcon.Icon = paused ? _pausedIcon : _normalIcon;
        _notifyIcon.Text = IdleIconText;
    }

    /// <summary>Tooltip shown when no conversion is running; reflects the pause state.</summary>
    private string IdleIconText => _pauseMenuItem?.Checked == true ? "ReType（監視一時停止中）" : "ReType";

    private void RestartWatching()
    {
        _watcher?.Dispose();
        _queue?.DisposeAsync().AsTask().GetAwaiter().GetResult();

        var reporter = new BalloonReporter(_notifyIcon, () => IdleIconText, () => _settings.ShowSuccessNotifications);
        _reporter = reporter;
        var service = new ConversionService(CreateConverters(_settings), _ledger, reporter, null, _history, _backups, _logger);
        _service = service;
        _queue = new ConversionQueue((decision, ct) => service.ProcessRenameAsync(decision, ct));
        _queue.CurrentJobChanged += OnCurrentJobChanged;
        _watcher = new FileWatcherService(_ledger) { Paused = _pauseMenuItem?.Checked == true };
        _watcher.ExternalRenameDetected += (oldPath, newPath) => _queue.Enqueue(_detector.Detect(oldPath, newPath));
        _watcher.Watch(_settings.WatchedFolders, _settings.IncludeSubdirectories);
    }

    private void OnCurrentJobChanged(RenameDecision? decision)
    {
        void Apply()
        {
            if (decision is null)
            {
                _cancelMenuItem.Visible = false;
            }
            else
            {
                _cancelMenuItem.Text = $"変換をキャンセル ({Path.GetFileName(decision.NewPath)})";
                _cancelMenuItem.Visible = true;
            }
        }

        if (_syncContext is not null)
        {
            _syncContext.Post(_ => Apply(), null);
        }
        else if (_notifyIcon.ContextMenuStrip is { IsHandleCreated: true } strip)
        {
            strip.BeginInvoke(Apply);
        }
    }

    private static Icon LoadTrayIcon()
    {
        var stream = typeof(TrayContext).Assembly.GetManifestResourceStream("app.ico");
        if (stream is not null)
        {
            using (stream)
            {
                return new Icon(stream, 16, 16);
            }
        }

        return SystemIcons.Application;
    }

    /// <summary>
    /// Grayscale copy of the tray icon with a small pause badge, built once at
    /// startup. The HICON from GetHicon is never destroyed; it lives as long as
    /// the process, which is fine for a single generated icon.
    /// </summary>
    private static Icon CreatePausedIcon(Icon source)
    {
        using var original = source.ToBitmap();
        var gray = new Bitmap(original.Width, original.Height);
        using (var g = Graphics.FromImage(gray))
        {
            var matrix = new System.Drawing.Imaging.ColorMatrix([
                [0.30f, 0.30f, 0.30f, 0, 0],
                [0.59f, 0.59f, 0.59f, 0, 0],
                [0.11f, 0.11f, 0.11f, 0, 0],
                [0, 0, 0, 1, 0],
                [0, 0, 0, 0, 1],
            ]);
            var attrs = new System.Drawing.Imaging.ImageAttributes();
            attrs.SetColorMatrix(matrix);
            g.DrawImage(
                original,
                new Rectangle(0, 0, gray.Width, gray.Height),
                0, 0, original.Width, original.Height,
                GraphicsUnit.Pixel, attrs);
        }

        // Pause badge: two light bars on a dark chip, bottom-right corner.
        using (var g = Graphics.FromImage(gray))
        {
            var size = Math.Max(8, gray.Width / 2);
            var left = gray.Width - size;
            var top = gray.Height - size;
            g.FillRectangle(Brushes.DimGray, left, top, size, size);
            g.FillRectangle(Brushes.White, left + size / 4 - 1, top + size / 4, Math.Max(1, size / 6), size / 2);
            g.FillRectangle(Brushes.White, left + 3 * size / 4 - 1, top + size / 4, Math.Max(1, size / 6), size / 2);
        }

        return Icon.FromHandle(gray.GetHicon());
    }

    private static IReadOnlyList<IConverter> CreateConverters(AppSettings settings)
    {
        var converters = new List<IConverter>();
        if (settings.EnableImageConversions)
        {
            converters.Add(new ReType.Converters.ImageConverter());
            converters.Add(new WebPConverter());
        }

        if (settings.EnableVideoConversions || settings.EnableAudioConversions)
        {
            converters.Add(new FfmpegConverter());
        }

        if (settings.EnableDocumentConversions)
        {
            converters.Add(new PandocConverter());
        }

        return converters;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logger.Info("ReType exiting");
            _notifyIcon.Dispose();
            _watcher?.Dispose();
            _queue?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        base.Dispose(disposing);
    }
}
