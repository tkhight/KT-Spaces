using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KT_Spaces;

public sealed class Settings
{
    public static IReadOnlyDictionary<string, string> DefaultHotkeys { get; } = new Dictionary<string, string>
    {
        ["MoveLeft"] = "Ctrl+Alt+Win+Left",
        ["MoveRight"] = "Ctrl+Alt+Win+Right",
        ["MoveUp"] = "Ctrl+Alt+Win+Up",
        ["MoveDown"] = "Ctrl+Alt+Win+Down",
        ["CarryLeft"] = "Ctrl+Alt+Win+Shift+Left",
        ["CarryRight"] = "Ctrl+Alt+Win+Shift+Right",
        ["CarryUp"] = "Ctrl+Alt+Win+Shift+Up",
        ["CarryDown"] = "Ctrl+Alt+Win+Shift+Down",
        ["AddToRow"] = "Ctrl+Alt+Win+N",
        ["AddRow"] = "Ctrl+Alt+Win+M",
        ["Remove"] = "Ctrl+Alt+Win+W",
        ["Rename"] = "Ctrl+Alt+Win+F2",
    };

    public Dictionary<string, string> Hotkeys { get; set; } = new(DefaultHotkeys);

    /// <summary>端からさらに移動すると、反対側の端へ移る。</summary>
    public bool Loop { get; set; }

    /// <summary>別のデスクトップのウィンドウの通知(オレンジ色のボタン)を、タスクバーに出さない。</summary>
    public bool HideOtherDesktopAlerts { get; set; }

    /// <summary>地図を表示する時間(ミリ秒)。0 で表示しない。</summary>
    public int MapMilliseconds { get; set; } = 900;

    /// <summary>表示した後、薄くなって消えるまでの時間(ミリ秒)。0 ですぐに消す。</summary>
    public int MapFadeMilliseconds { get; set; } = 300;

    /// <summary>地図の位置。MapPosition の名前。</summary>
    public string MapPosition { get; set; } = nameof(KT_Spaces.MapPosition.Center);

    // 書き間違えても他の設定を失わないように、文字列で持つ。読めない値は中央。
    public MapDisplay GetMapDisplay() => new(MapMilliseconds, MapFadeMilliseconds,
        Enum.TryParse<KT_Spaces.MapPosition>(MapPosition, true, out var position) && Enum.IsDefined(position)
            ? position
            : KT_Spaces.MapPosition.Center);
}

public sealed class Storage(string folder)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "+" をそのまま書く
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KT_Spaces");

    public string SettingsPath => Path.Combine(folder, "settings.json");
    public string LayoutPath => Path.Combine(folder, "layout.json");

    public string NamesPath => Path.Combine(folder, "names.json");
    public string ColorsPath => Path.Combine(folder, "colors.json");

    /// <summary>読み込みに失敗した内容の説明。</summary>
    public List<string> Warnings { get; } = [];

    public Settings LoadSettings()
    {
        var settings = Load<Settings>(SettingsPath);
        if (settings is null)
        {
            settings = new Settings();
            if (!File.Exists(SettingsPath)) Save(SettingsPath, settings);
        }
        settings.Hotkeys ??= [];
        // ファイルに無い項目は既定値を使う。"" を指定した項目は無効のまま。
        foreach (var (name, key) in Settings.DefaultHotkeys) settings.Hotkeys.TryAdd(name, key);
        return settings;
    }

    public void SaveSettings(Settings settings) => Save(SettingsPath, settings);

    public GridLayout LoadLayout() => new(Load<List<List<Guid>>>(LayoutPath));

    public void SaveLayout(GridLayout layout) => Save(LayoutPath, layout.Rows);

    /// <summary>旧版の names.json。移し終えたら FinishNameImport を呼ぶ。</summary>
    public Dictionary<Guid, string> LoadOldNames() => Load<Dictionary<Guid, string>>(NamesPath) ?? [];

    public void FinishNameImport()
    {
        if (File.Exists(NamesPath)) File.Move(NamesPath, NamesPath + ".imported", overwrite: true);
    }

    // 色は "#RRGGBB" で保存する。読めない値は無視する。
    public Dictionary<Guid, Color> LoadColors()
    {
        var colors = new Dictionary<Guid, Color>();
        foreach (var (id, text) in Load<Dictionary<Guid, string>>(ColorsPath) ?? [])
            if (text is { Length: 7 } && text[0] == '#' &&
                int.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                colors[id] = Color.FromArgb(255, Color.FromArgb(rgb));
        return colors;
    }

    public void SaveColors(IReadOnlyDictionary<Guid, Color> colors) =>
        Save(ColorsPath, colors.ToDictionary(p => p.Key, p => $"#{p.Value.R:X2}{p.Value.G:X2}{p.Value.B:X2}"));

    private T? Load<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options); }
        catch (JsonException e)
        {
            // 壊れたファイルは上書きされる前に退避する。
            File.Copy(path, path + ".bak", overwrite: true);
            Warnings.Add($"{Path.GetFileName(path)} を読めませんでした(.bak に退避): {e.Message}");
            return null;
        }
    }

    private void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(folder);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, overwrite: true);
    }
}
