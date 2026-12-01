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
    private GridEditor? _editor;
    private readonly FlashingTabs _alerts;
    private readonly ShellHookWindow _shellHook = new();
    // 通知領域のアイコンに描いている番号と、そのハンドル。
    private int _iconNumber = -1;
    private IntPtr _iconHandle;

    public TrayApp(IDesktops desktops)
    {
        _controller = new SpacesController(desktops, _storage.LoadLayout(), _storage.SaveLayout,
            _storage.LoadColors(), _storage.SaveColors);
        _controller.ImportNames(_storage.LoadOldNames());
        _storage.FinishNameImport();
        _shownId = _controller.CurrentId;

        _alerts = new FlashingTabs(new TaskbarTabs(desktops.MoveWindow, desktops.GetWindowDesktopId),
            desktops.GetWindowDesktopId, () => desktops.CurrentId);
        _shellHook.Flashed += window => Quietly(() => _alerts.OnFlash(window));
        _shellHook.Activated += window => Quietly(() => _alerts.OnActivated(window));

        UpdateIcon();
        _icon.Text = AppName;
        _icon.ContextMenuStrip = CreateMenu();
        _icon.DoubleClick += (_, _) => Try(OpenEditor);
        _icon.Visible = true;

        LoadSettings();

        _watch.Tick += (_, _) => Watch();
        _watch.Start();
    }

    private ContextMenuStrip CreateMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("地図を表示", null, (_, _) => ShowMap());
        menu.Items.Add("格子を編集", null, (_, _) => Try(OpenEditor));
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
        _controller.Loop = _settings.Loop;
        Quietly(() => _alerts.Enabled = _settings.HideOtherDesktopAlerts);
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
        };
        foreach (var (name, action) in actions) RegisterHotkey(name, () => Run(action), problems);
        // 編集画面を開くときは、地図を重ねて表示しない。
        RegisterHotkey("Rename", () => Try(OpenEditor), problems);
        if (problems.Count > 0) Notify(string.Join("\n", problems));
    }

    private void RegisterHotkey(string name, Action action, List<string> problems)
    {
        var text = _settings.Hotkeys.GetValueOrDefault(name);
        if (string.IsNullOrEmpty(text)) return;
        if (!Hotkey.TryParse(text, out var hotkey)) problems.Add($"{name}: 書き方が不正です ({text})");
        else if (!_hotkeys.Register(hotkey, action)) problems.Add($"{name}: 他で使用中です ({text})");
    }

    // 今のマスを選んだ状態で、格子の編集画面を開く。
    private void OpenEditor()
    {
        _controller.Sync();
        if (_editor is null or { IsDisposed: true })
        {
            _editor = new GridEditor(_controller)
            {
                MapSettings = () => _settings.GetMapDisplay(),
                SaveMapSettings = SaveMapSettings,
                PreviewMap = () => Try(ShowMap),
                LoopSetting = () => _settings.Loop,
                SaveLoop = loop => UpdateSettings(s => s.Loop = loop),
                HideAlertsSetting = () => _settings.HideOtherDesktopAlerts,
                SaveHideAlerts = hide => UpdateSettings(s => s.HideOtherDesktopAlerts = hide),
            };
            _editor.Show();
        }
        else
        {
            _editor.SelectCell(_controller.CurrentId);
            _editor.Activate();
            Native.SetForegroundWindow(_editor.Handle);
        }
    }

    private void SaveMapSettings(MapDisplay display) => UpdateSettings(settings =>
    {
        settings.MapMilliseconds = display.Show;
        settings.MapFadeMilliseconds = display.Fade;
        settings.MapPosition = display.Position.ToString();
    });

    private void UpdateSettings(Action<Settings> change)
    {
        // 手で書き換えた他の項目を残すため、読み直してから保存する。
        var settings = _storage.LoadSettings();
        change(settings);
        _storage.SaveSettings(settings);
        _settings = settings;
        _controller.Loop = settings.Loop;
        _alerts.Enabled = settings.HideOtherDesktopAlerts;
    }

    private void Run(Action action) => Try(() =>
    {
        action();
        // 端で動けなかったときも、現在位置が分かるように表示する。
        ShowMap();
    });

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception e) { Notify(e.Message); }
    }

    private void ShowMap()
    {
        _controller.Sync();
        _shownId = _controller.CurrentId;
        UpdateIcon();
        _map.Show(_controller.Layout.ToMap(_shownId, _controller.GetNames(), _controller.Colors), _settings.GetMapDisplay());
    }

    private void Watch()
    {
        try
        {
            _controller.Sync();
            if (_controller.CurrentId != _shownId) ShowMap();
            // 移動しなくても、マスの追加や削除で番号は変わる。
            UpdateIcon();
            _alerts.Update();
            if (_editor is { IsDisposed: false }) _editor.RefreshView();
        }
        catch (Exception) { /* エクスプローラー再起動中など。次の回で再試行する。 */ }
    }

    // 通知領域には、今のマスの番号を表示する。
    private void UpdateIcon()
    {
        var number = _controller.Layout.NumberOf(_controller.CurrentId);
        if (number == _iconNumber) return;
        using var bitmap = IconRenderer.DrawNumber(number, SystemInformation.SmallIconSize.Width);
        var handle = bitmap.GetHicon();
        _icon.Icon = Icon.FromHandle(handle);
        if (_iconHandle != IntPtr.Zero) Native.DestroyIcon(_iconHandle);
        _iconHandle = handle;
        _iconNumber = number;
    }

    // 通知の処理に失敗しても、アプリは続ける。
    private static void Quietly(Action action)
    {
        try { action(); }
        catch (Exception) { /* エクスプローラー再起動中など。 */ }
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
        _shellHook.Dispose();
        _editor?.Close();
        _hotkeys.Dispose();
        _map.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        if (_iconHandle != IntPtr.Zero) Native.DestroyIcon(_iconHandle);
        base.ExitThreadCore();
    }
}
