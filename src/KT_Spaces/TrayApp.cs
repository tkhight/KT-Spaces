using System.Diagnostics;
using Microsoft.Win32;

namespace KT_Spaces;

internal sealed class TrayApp : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "KT_Spaces";

    private readonly Storage _storage = new(Storage.DefaultFolder);
    private readonly SpacesController _controller;
    private readonly HotkeyWindow _hotkeys = new();
    private readonly MapOverlay _map = new();
    private readonly NotifyIcon _icon = new();
    // タスクビューや Win+Ctrl+矢印 での変化は、定期的に確認して拾う。
    private readonly System.Windows.Forms.Timer _watch = new() { Interval = 300 };
    private Settings _settings = new();
    private Guid _shownId;
    private bool _dialogOpen;

    public TrayApp(IDesktops desktops)
    {
        _controller = new SpacesController(desktops, _storage.LoadLayout(), _storage.SaveLayout,
            _storage.LoadColors(), _storage.SaveColors);
        _controller.ImportNames(_storage.LoadOldNames());
        _storage.FinishNameImport();
        _shownId = _controller.CurrentId;

        _icon.Icon = SystemIcons.Application;
        _icon.Text = AppName;
        _icon.ContextMenuStrip = CreateMenu();
        _icon.DoubleClick += (_, _) => ShowMap();
        _icon.Visible = true;

        LoadSettings();

        _watch.Tick += (_, _) => Watch();
        _watch.Start();
    }

    private ContextMenuStrip CreateMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("地図を表示", null, (_, _) => ShowMap());
        menu.Items.Add("今の行にマスを追加", null, (_, _) => Run(_controller.AddToRow));
        menu.Items.Add("下に行を追加", null, (_, _) => Run(_controller.AddRowBelow));
        menu.Items.Add("今のマスを削除", null, (_, _) => Run(_controller.RemoveCurrent));
        menu.Items.Add("今のマスの名前と色を変更", null, (_, _) => Run(EditCell));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("設定ファイルを開く", null, (_, _) =>
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_storage.SettingsPath}\"")));
        menu.Items.Add("設定を再読み込み", null, (_, _) => Run(LoadSettings));
        var autoStart = new ToolStripMenuItem("Windows 起動時に開始") { Checked = IsAutoStart() };
        autoStart.Click += (_, _) => Run(() =>
        {
            SetAutoStart(!autoStart.Checked);
            autoStart.Checked = IsAutoStart();
        });
        menu.Items.Add(autoStart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => ExitThread());
        return menu;
    }

    private void LoadSettings()
    {
        _settings = _storage.LoadSettings();
        _hotkeys.Clear();
        var problems = new List<string>(_storage.Warnings);
        _storage.Warnings.Clear();

        var actions = new Dictionary<string, Action>
        {
            ["MoveLeft"] = () => _controller.Move(Direction.Left, false),
            ["MoveRight"] = () => _controller.Move(Direction.Right, false),
            ["MoveUp"] = () => _controller.Move(Direction.Up, false),
            ["MoveDown"] = () => _controller.Move(Direction.Down, false),
            ["CarryLeft"] = () => _controller.Move(Direction.Left, true),
            ["CarryRight"] = () => _controller.Move(Direction.Right, true),
            ["CarryUp"] = () => _controller.Move(Direction.Up, true),
            ["CarryDown"] = () => _controller.Move(Direction.Down, true),
            ["AddToRow"] = _controller.AddToRow,
            ["AddRow"] = _controller.AddRowBelow,
            ["Remove"] = _controller.RemoveCurrent,
            ["Rename"] = EditCell,
        };
        foreach (var (name, action) in actions)
        {
            var text = _settings.Hotkeys.GetValueOrDefault(name);
            if (string.IsNullOrEmpty(text)) continue;
            if (!Hotkey.TryParse(text, out var hotkey)) problems.Add($"{name}: 書き方が不正です ({text})");
            else if (!_hotkeys.Register(hotkey, () => Run(action))) problems.Add($"{name}: 他で使用中です ({text})");
        }
        if (problems.Count > 0) Notify(string.Join("\n", problems));
    }

    private void EditCell()
    {
        _controller.Sync();
        // ダイアログを開いた時点のマスを対象にする。
        var id = _controller.CurrentId;
        Color? color = _controller.Colors.TryGetValue(id, out var value) ? value : null;
        using var dialog = new CellDialog(_controller.Layout.NumberOf(id), _controller.GetName(id), color);
        _dialogOpen = true;
        try
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            _controller.SetName(id, dialog.EnteredName);
            _controller.SetColor(id, dialog.SelectedColor);
        }
        finally { _dialogOpen = false; }
    }

    private void Run(Action action)
    {
        // 名前の入力中は、他の操作を受け付けない。
        if (_dialogOpen) return;
        try
        {
            action();
            // 端で動けなかったときも、現在位置が分かるように表示する。
            ShowMap();
        }
        catch (Exception e) { Notify(e.Message); }
    }

    private void ShowMap()
    {
        _controller.Sync();
        _shownId = _controller.CurrentId;
        _map.Show(_controller.Layout.ToMap(_shownId, _controller.GetNames(), _controller.Colors), _settings.MapMilliseconds);
    }

    private void Watch()
    {
        try
        {
            _controller.Sync();
            if (_controller.CurrentId != _shownId) ShowMap();
        }
        catch (Exception) { /* エクスプローラー再起動中など。次の回で再試行する。 */ }
    }

    private void Notify(string message) => _icon.ShowBalloonTip(5000, AppName, message, ToolTipIcon.Warning);

    private static bool IsAutoStart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(AppName) as string == $"\"{Environment.ProcessPath}\"";
    }

    private static void SetAutoStart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(AppName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(AppName, throwOnMissingValue: false);
    }

    protected override void ExitThreadCore()
    {
        _watch.Dispose();
        _hotkeys.Dispose();
        _map.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }
}
