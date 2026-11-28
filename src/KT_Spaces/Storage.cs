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

    /// <summary>地図を表示する時間(ミリ秒)。0 で表示しない。</summary>
    public int MapMilliseconds { get; set; } = 900;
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

    public GridLayout LoadLayout() => new(Load<List<List<Guid>>>(LayoutPath));

    public void SaveLayout(GridLayout layout) => Save(LayoutPath, layout.Rows);

    public Dictionary<Guid, string> LoadNames() => Load<Dictionary<Guid, string>>(NamesPath) ?? [];

    public void SaveNames(IReadOnlyDictionary<Guid, string> names) => Save(NamesPath, names);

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
