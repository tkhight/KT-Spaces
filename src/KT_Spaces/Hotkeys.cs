namespace KT_Spaces;

public readonly record struct Hotkey(uint Modifiers, Keys Key)
{
    public const uint Alt = 0x1, Control = 0x2, Shift = 0x4, Win = 0x8, NoRepeat = 0x4000;

    /// <summary>"Ctrl+Alt+Win+Left" の形式。修飾キーが 1 つも無いものは認めない。</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        uint modifiers = 0;
        var key = Keys.None;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": modifiers |= Control; break;
                case "alt": modifiers |= Alt; break;
                case "shift": modifiers |= Shift; break;
                case "win": modifiers |= Win; break;
                default:
                    if (key != Keys.None || part.Length == 0 || !char.IsLetter(part[0]) || part.Contains(',') ||
                        !Enum.TryParse(part, ignoreCase: true, out key) || !Enum.IsDefined(key))
                        return false;
                    break;
            }
        }
        if (modifiers == 0 || key == Keys.None) return false;
        hotkey = new Hotkey(modifiers, key);
        return true;
    }
}

/// <summary>グローバルホットキーを受け取る非表示ウィンドウ。</summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 1;

    public HotkeyWindow() => CreateHandle(new CreateParams());

    public bool Register(Hotkey hotkey, Action action)
    {
        var id = _nextId++;
        if (!Native.RegisterHotKey(Handle, id, hotkey.Modifiers | Hotkey.NoRepeat, (uint)hotkey.Key))
            return false;
        _actions[id] = action;
        return true;
    }

    public void Clear()
    {
        foreach (var id in _actions.Keys) Native.UnregisterHotKey(Handle, id);
        _actions.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && _actions.TryGetValue((int)m.WParam, out var action)) action();
        else base.WndProc(ref m);
    }

    public void Dispose()
    {
        Clear();
        DestroyHandle();
    }
}
