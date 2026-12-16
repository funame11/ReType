using System.Diagnostics;
using ReType.Core;
using ReType.Core.Settings;
using ReType.Core.Updates;

namespace ReType.App;

/// <summary>ReType settings organized into tabs: General, Watched Folders, and Recent Conversions.</summary>
public sealed class SettingsForm : Form
{
    private readonly TabControl _tabs = new()
    {
        Location = new Point(12, 10),
        Size = new Size(552, 428),
    };

    // --- Watched folders tab ---
    private readonly ListBox _folderList = new()
    {
        Location = new Point(12, 38),
        Size = new Size(400, 298),
        IntegralHeight = false,
        AllowDrop = true,
    };
    private readonly Button _removeFolderButton = new()
    {
        Text = "削除",
        Location = new Point(420, 76),
        Size = new Size(112, 30),
        Enabled = false,
    };
    private readonly Button _openFolderButton = new()
    {
        Text = "開く",
        Location = new Point(420, 114),
        Size = new Size(112, 30),
        Enabled = false,
    };
    private readonly CheckBox _subdirectories = new()
    {
        Text = "サブフォルダも監視する",
        Location = new Point(12, 348),
        AutoSize = true,
    };

    // --- General tab ---
    private readonly CheckBox _images = new() { Text = "画像", Location = new Point(14, 24), AutoSize = true };
    private readonly CheckBox _video = new() { Text = "動画", Location = new Point(92, 24), AutoSize = true };
    private readonly CheckBox _audio = new() { Text = "音声", Location = new Point(170, 24), AutoSize = true };
    private readonly CheckBox _documents = new() { Text = "文書", Location = new Point(248, 24), AutoSize = true };
    private readonly CheckBox _autoStart = new()
    {
        Text = "Windows の起動時に ReType を自動的に開始する",
        Location = new Point(14, 24),
        AutoSize = true,
    };
    private readonly CheckBox _showSuccessNotifications = new()
    {
        Text = "変換完了時にバルーン通知を表示する",
        Location = new Point(14, 50),
        AutoSize = true,
    };
    private readonly Label _versionLabel = new() { Location = new Point(14, 22), AutoSize = true };
    private readonly Button _checkUpdateButton = new()
    {
        Text = "更新を確認",
        Location = new Point(14, 52),
        Size = new Size(116, 30),
    };
    private readonly Label _updateStatus = new()
    {
        Location = new Point(138, 58),
        AutoSize = true,
    };
    private readonly Button _updateButton = new()
    {
        Location = new Point(396, 52),
        Size = new Size(116, 30),
        Visible = false,
    };

    // --- History tab ---
    private readonly ListView _historyList = new()
    {
        Location = new Point(12, 12),
        Size = new Size(520, 302),
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        MultiSelect = false,
    };
    private readonly Button _undoButton = new()
    {
        Text = "元に戻す",
        Location = new Point(12, 324),
        Size = new Size(104, 30),
        Enabled = false,
    };
    private readonly Button _revealButton = new()
    {
        Text = "フォルダで表示",
        Location = new Point(124, 324),
        Size = new Size(142, 30),
        Enabled = false,
    };
    private readonly Button _clearHistoryButton = new()
    {
        Text = "履歴を消去",
        Location = new Point(412, 324),
        Size = new Size(120, 30),
    };
    private readonly Label _historyStatus = new()
    {
        Location = new Point(12, 362),
        Size = new Size(520, 22),
        ForeColor = SystemColors.GrayText,
    };

    private readonly Func<Task<ReleaseInfo?>> _checkForUpdates;
    private readonly Func<ReleaseInfo, Task> _applyUpdate;
    private readonly Version _currentVersion;
    private readonly ConversionHistoryStore? _history;
    private readonly Func<ConversionEntry, Task<string?>>? _undoHandler;
    private ReleaseInfo? _availableUpdate;

    public AppSettings ResultSettings { get; private set; }
    public bool ResultAutoStart { get; private set; }

    public SettingsForm(
        AppSettings settings,
        bool autoStartEnabled,
        Version currentVersion,
        Func<Task<ReleaseInfo?>> checkForUpdates,
        Func<ReleaseInfo, Task> applyUpdate,
        ConversionHistoryStore? history = null,
        Func<ConversionEntry, Task<string?>>? undoHandler = null,
        int initialTab = 0)
    {
        ResultSettings = settings;
        ResultAutoStart = autoStartEnabled;
        _currentVersion = currentVersion;
        _checkForUpdates = checkForUpdates;
        _applyUpdate = applyUpdate;
        _history = history;
        _undoHandler = undoHandler;

        Text = "ReType 設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        // FixedDialogs are hidden from the taskbar by default; keep the button
        // so the window is findable even if activation ever fails.
        ShowInTaskbar = true;
        ClientSize = new Size(576, 488);

        // --- Tab 1: General ---
        var generalTab = new TabPage("全般");

        var categoriesGroup = new GroupBox { Text = "変換カテゴリ", Location = new Point(10, 8), Size = new Size(524, 178) };
        _images.Checked = settings.EnableImageConversions;
        _video.Checked = settings.EnableVideoConversions;
        _audio.Checked = settings.EnableAudioConversions;
        _documents.Checked = settings.EnableDocumentConversions;
        categoriesGroup.Controls.AddRange([_images, _video, _audio, _documents]);

        // Show what each category actually accepts, generated from the same
        // table the detector consults so the UI can never drift from it.
        categoriesGroup.Controls.AddRange([
            new Label { Text = "画像: " + FormatFormats(ConversionMatrix.ImageFormats), Location = new Point(14, 54), AutoSize = true },
            new Label { Text = "動画: " + FormatFormats(ConversionMatrix.VideoFormats), Location = new Point(14, 77), AutoSize = true },
            new Label { Text = "音声: " + FormatFormats(ConversionMatrix.AudioFormats), Location = new Point(14, 100), AutoSize = true },
            new Label { Text = "文書: " + FormatFormats(ConversionMatrix.DocumentFormats), Location = new Point(14, 123), AutoSize = true },
            new Label
            {
                Text = "カテゴリをまたぐ変換（画像→音声など）は未対応です",
                Location = new Point(14, 148),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
            },
        ]);

        var behaviorGroup = new GroupBox { Text = "動作", Location = new Point(10, 194), Size = new Size(524, 84) };
        _autoStart.Checked = autoStartEnabled;
        _showSuccessNotifications.Checked = settings.ShowSuccessNotifications;
        behaviorGroup.Controls.AddRange([_autoStart, _showSuccessNotifications]);

        var updateGroup = new GroupBox { Text = "バージョンとアップデート", Location = new Point(10, 286), Size = new Size(524, 98) };
        _versionLabel.Text = $"現在のバージョン: {_currentVersion}";
        _checkUpdateButton.Click += OnCheckUpdateClick;
        _updateButton.Click += OnUpdateClick;
        updateGroup.Controls.AddRange([_versionLabel, _checkUpdateButton, _updateStatus, _updateButton]);

        generalTab.Controls.AddRange([categoriesGroup, behaviorGroup, updateGroup]);
        _tabs.TabPages.Add(generalTab);

        // --- Tab 2: Watched folders ---
        var foldersTab = new TabPage("監視フォルダ");
        var folderHint = new Label
        {
            Text = "拡張子変更を監視するフォルダ（フォルダをドロップして追加できます）",
            Location = new Point(12, 12),
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
        };
        foreach (var folder in settings.WatchedFolders)
        {
            _folderList.Items.Add(folder);
        }

        _folderList.SelectedIndexChanged += (_, _) => UpdateFolderButtons();
        _folderList.DragEnter += OnFolderDragEnter;
        _folderList.DragDrop += OnFolderDragDrop;
        _folderList.DoubleClick += (_, _) => OpenSelectedFolder();

        var addButton = new Button { Text = "追加...", Location = new Point(420, 38), Size = new Size(112, 30) };
        addButton.Click += OnAddFolder;
        _removeFolderButton.Click += (_, _) =>
        {
            if (_folderList.SelectedIndex >= 0)
            {
                _folderList.Items.RemoveAt(_folderList.SelectedIndex);
                UpdateFolderButtons();
            }
        };
        _openFolderButton.Click += (_, _) => OpenSelectedFolder();
        var resetFoldersButton = new Button { Text = "既定に戻す", Location = new Point(420, 162), Size = new Size(112, 30) };
        resetFoldersButton.Click += (_, _) =>
        {
            _folderList.Items.Clear();
            foreach (var folder in AppSettings.CreateDefault().WatchedFolders)
            {
                _folderList.Items.Add(folder);
            }

            UpdateFolderButtons();
        };

        _subdirectories.Checked = settings.IncludeSubdirectories;
        foldersTab.Controls.AddRange([
            folderHint,
            _folderList,
            addButton,
            _removeFolderButton,
            _openFolderButton,
            resetFoldersButton,
            _subdirectories,
        ]);
        _tabs.TabPages.Add(foldersTab);

        // --- Tab 3: Recent conversions (optional; hidden for hosts without a store) ---
        if (_history is not null)
        {
            var historyTab = new TabPage("最近の変換");
            _historyList.Columns.Add("日時", 122);
            _historyList.Columns.Add("変換内容", 284);
            _historyList.Columns.Add("結果", 106);
            _historyList.SelectedIndexChanged += (_, _) => UpdateHistoryButtons();
            _historyList.DoubleClick += (_, _) => RevealSelectedHistoryFile();
            PopulateHistory();
            _undoButton.Click += OnUndoClick;
            _revealButton.Click += (_, _) => RevealSelectedHistoryFile();
            _clearHistoryButton.Click += (_, _) =>
            {
                _history.Clear();
                _historyList.Items.Clear();
                UpdateHistoryButtons();
                _historyStatus.Text = "履歴を消去しました";
            };
            historyTab.Controls.AddRange([_historyList, _undoButton, _revealButton, _clearHistoryButton, _historyStatus]);
            _tabs.TabPages.Add(historyTab);
        }

        if (initialTab >= 0 && initialTab < _tabs.TabPages.Count)
        {
            _tabs.SelectedIndex = initialTab;
        }

        // --- Dialog buttons ---
        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(356, 446), Size = new Size(100, 30) };
        okButton.Click += OnOk;
        var cancelButton = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Location = new Point(464, 446), Size = new Size(100, 30) };
        // DialogResult only auto-closes forms shown via ShowDialog; this form is
        // modeless, so close it ourselves. Button.OnClick has already set
        // Form.DialogResult by the time the Click event fires, so TrayContext can
        // still tell OK from Cancel/X in FormClosed.
        cancelButton.Click += (_, _) => Close();

        Controls.AddRange([_tabs, okButton, cancelButton]);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    /// <summary>Selects a tab by index when bringing an already-open settings window to the front.</summary>
    public void SelectTab(int index)
    {
        if (index >= 0 && index < _tabs.TabPages.Count)
        {
            _tabs.SelectedIndex = index;
            if (_history is not null && index == _tabs.TabPages.Count - 1)
            {
                PopulateHistory();
            }
        }
    }

    private void UpdateFolderButtons()
    {
        var hasSelection = _folderList.SelectedIndex >= 0;
        _removeFolderButton.Enabled = hasSelection;
        _openFolderButton.Enabled = hasSelection;
    }

    private void OpenSelectedFolder()
    {
        if (_folderList.SelectedItem is string folder && Directory.Exists(folder))
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            catch
            {
            }
        }
    }

    private static void OnFolderDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true &&
            e.Data.GetData(DataFormats.FileDrop) is string[] items &&
            items.Any(Directory.Exists))
        {
            e.Effect = DragDropEffects.Copy;
        }
        else
        {
            e.Effect = DragDropEffects.None;
        }
    }

    private void OnFolderDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] items)
        {
            return;
        }

        foreach (var dir in items.Where(Directory.Exists))
        {
            if (!_folderList.Items.Contains(dir))
            {
                _folderList.Items.Add(dir);
            }
        }
    }

    private void PopulateHistory()
    {
        _historyList.Items.Clear();
        foreach (var entry in _history!.Load())
        {
            var item = new ListViewItem(entry.Timestamp.ToString("MM-dd HH:mm"));
            var label = $"{Path.GetFileName(entry.OldPath)} → {entry.ToExtension}";
            item.SubItems.Add(label);
            item.SubItems.Add(entry.Outcome switch
            {
                ConversionOutcome.Succeeded => "完了",
                ConversionOutcome.Failed => "失敗",
                ConversionOutcome.Unsupported => "未対応",
                ConversionOutcome.Undone => "元に戻した",
                ConversionOutcome.Canceled => "キャンセル",
                _ => entry.Outcome.ToString(),
            });
            if (entry.Reason is { Length: > 0 } reason)
            {
                item.ToolTipText = reason;
            }

            item.Tag = entry;
            _historyList.Items.Add(item);
        }

        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        if (_historyList.SelectedItems.Count == 0 || _historyList.SelectedItems[0].Tag is not ConversionEntry entry)
        {
            _undoButton.Enabled = false;
            _revealButton.Enabled = false;
            return;
        }

        _undoButton.Enabled = _undoHandler is not null
            && entry.Outcome == ConversionOutcome.Succeeded
            && (File.Exists(entry.NewPath)
                || (entry.BackupPath is not null && File.Exists(entry.BackupPath)));
        _revealButton.Enabled = File.Exists(entry.NewPath) || File.Exists(entry.OldPath);
    }

    private void RevealSelectedHistoryFile()
    {
        if (_historyList.SelectedItems.Count == 0 || _historyList.SelectedItems[0].Tag is not ConversionEntry entry)
        {
            return;
        }

        var path = File.Exists(entry.NewPath) ? entry.NewPath
            : File.Exists(entry.OldPath) ? entry.OldPath
            : null;
        if (path is null)
        {
            _historyStatus.Text = "ファイルが見つかりません";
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

    private async void OnUndoClick(object? sender, EventArgs e)
    {
        if (_undoHandler is null || _historyList.SelectedItems.Count == 0)
        {
            return;
        }

        var entry = (ConversionEntry)_historyList.SelectedItems[0].Tag!;
        _undoButton.Enabled = false;
        _revealButton.Enabled = false;
        _clearHistoryButton.Enabled = false;
        _historyStatus.Text = "元に戻しています...";
        try
        {
            var error = await _undoHandler(entry);
            _historyStatus.Text = error ?? (entry.BackupPath is not null || entry.KeptOriginal
                ? "元に戻しました"
                : "元に戻しました（バックアップがないため再エンコードされています）");
            PopulateHistory();
        }
        catch (Exception ex)
        {
            _historyStatus.Text = $"元に戻せませんでした: {ex.Message}";
        }
        finally
        {
            _clearHistoryButton.Enabled = true;
            UpdateHistoryButtons();
        }
    }

    private static string FormatFormats(IReadOnlyList<string> extensions) =>
        string.Join(" / ", extensions.Select(e => e.TrimStart('.')));

    private void OnAddFolder(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog();
        if (dialog.ShowDialog(this) == DialogResult.OK &&
            !_folderList.Items.Contains(dialog.SelectedPath))
        {
            _folderList.Items.Add(dialog.SelectedPath);
        }
    }

    private void OnOk(object? sender, EventArgs e)
    {
        ResultSettings = ResultSettings with
        {
            WatchedFolders = _folderList.Items.Cast<string>().ToList(),
            IncludeSubdirectories = _subdirectories.Checked,
            EnableImageConversions = _images.Checked,
            EnableVideoConversions = _video.Checked,
            EnableAudioConversions = _audio.Checked,
            EnableDocumentConversions = _documents.Checked,
            ShowSuccessNotifications = _showSuccessNotifications.Checked,
        };
        ResultAutoStart = _autoStart.Checked;
        Close();
    }

    private async void OnCheckUpdateClick(object? sender, EventArgs e)
    {
        _checkUpdateButton.Enabled = false;
        _updateButton.Visible = false;
        _availableUpdate = null;
        _updateStatus.Text = "確認中...";
        try
        {
            var release = await _checkForUpdates();
            if (release?.Version is null)
            {
                _updateStatus.Text = "公開されているリリースが見つかりません";
            }
            else if (release.Version > _currentVersion)
            {
                _availableUpdate = release;
                _updateStatus.Text = $"新しいバージョン {release.Version} が利用できます";
                _updateButton.Text = $"{release.Version} に更新";
                _updateButton.Visible = true;
            }
            else
            {
                _updateStatus.Text = "最新です";
            }
        }
        catch (Exception ex)
        {
            _updateStatus.Text = $"確認に失敗: {ex.Message}";
        }
        finally
        {
            _checkUpdateButton.Enabled = true;
        }
    }

    private async void OnUpdateClick(object? sender, EventArgs e)
    {
        var release = _availableUpdate;
        if (release is null)
        {
            return;
        }

        _checkUpdateButton.Enabled = false;
        _updateButton.Enabled = false;
        _updateStatus.Text = "インストーラーをダウンロードしています...";
        try
        {
            await _applyUpdate(release);
            // The app exits once the update is handed off; the form closes with it.
        }
        catch (Exception ex)
        {
            _updateStatus.Text = $"更新に失敗: {ex.Message}";
            _checkUpdateButton.Enabled = true;
            _updateButton.Enabled = true;
        }
    }
}
