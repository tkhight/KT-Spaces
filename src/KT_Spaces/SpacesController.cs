namespace KT_Spaces;

/// <summary>格子の配置と、実際の仮想デスクトップをつなぐ。</summary>
public sealed class SpacesController
{
    private readonly IDesktops _desktops;
    private readonly Action<GridLayout> _save;

    private readonly Dictionary<Guid, Color> _colors;
    private readonly Action<IReadOnlyDictionary<Guid, Color>>? _saveColors;

    public SpacesController(IDesktops desktops, GridLayout layout, Action<GridLayout> save,
        IReadOnlyDictionary<Guid, Color>? colors = null, Action<IReadOnlyDictionary<Guid, Color>>? saveColors = null)
    {
        _desktops = desktops;
        Layout = layout;
        _save = save;
        _colors = colors?.ToDictionary(p => p.Key, p => p.Value) ?? [];
        _saveColors = saveColors;
        Sync();
    }

    public IReadOnlyDictionary<Guid, Color> Colors => _colors;

    /// <summary>名前を付けたマスだけの一覧。タスクビューでの変更も反映するため、毎回読み直す。</summary>
    public IReadOnlyDictionary<Guid, string> GetNames() => Layout.Rows.SelectMany(r => r)
        .Select(id => (Id: id, Name: _desktops.GetName(id)))
        .Where(p => p.Name.Length > 0)
        .ToDictionary(p => p.Id, p => p.Name);

    public string GetName(Guid id) => _desktops.GetName(id);

    /// <summary>空欄にすると番号表示に戻る。</summary>
    public void SetName(Guid id, string name)
    {
        if (Layout.Find(id) is null) return;
        name = name.Trim();
        if (name != _desktops.GetName(id)) _desktops.SetName(id, name);
    }

    /// <summary>null で既定の色に戻る。</summary>
    public void SetColor(Guid id, Color? color)
    {
        if (Layout.Find(id) is null) return;
        if (color is { } value) _colors[id] = value;
        else if (!_colors.Remove(id)) return;
        _saveColors?.Invoke(_colors);
    }

    /// <summary>旧版が names.json に保存した名前を移す。タスクビューで付けた名前があれば、そちらを残す。</summary>
    public void ImportNames(IReadOnlyDictionary<Guid, string> names)
    {
        foreach (var (id, name) in names)
            if (Layout.Find(id) is not null && _desktops.GetName(id).Length == 0)
                SetName(id, name);
    }

    // 無くなったデスクトップの色を消す。
    private void PruneColors()
    {
        var removed = _colors.Keys.Where(id => Layout.Find(id) is null).ToList();
        if (removed.Count == 0) return;
        foreach (var id in removed) _colors.Remove(id);
        _saveColors?.Invoke(_colors);
    }
    public GridLayout Layout { get; }

    public Guid CurrentId => _desktops.CurrentId;

    public void Sync()
    {
        var ids = _desktops.GetIds();
        // エクスプローラー再起動中などに空が返っても、配置を消さない。
        if (ids.Count == 0) return;
        if (Layout.Sync(ids)) _save(Layout);
        PruneColors();
    }

    public void Move(Direction direction, bool withWindow)
    {
        Sync();
        if (Layout.Neighbor(_desktops.CurrentId, direction) is not { } target) return;
        if (withWindow) _desktops.SwitchWithForegroundWindow(target);
        else _desktops.Switch(target);
    }

    public void AddToRow() => Add(Layout.AddToRow);

    public void AddRowBelow() => Add(Layout.AddRowBelow);

    private void Add(Action<Guid, Guid> place)
    {
        Sync();
        var current = _desktops.CurrentId;
        var added = _desktops.Create();
        place(current, added);
        _save(Layout);
        _desktops.Switch(added);
    }

    public void RemoveCurrent()
    {
        Sync();
        var current = _desktops.CurrentId;
        if (Layout.Fallback(current) is not { } fallback) return;
        _desktops.Switch(fallback);
        _desktops.Remove(current, fallback);
        Layout.Detach(current);
        _save(Layout);
        PruneColors();
    }
}
