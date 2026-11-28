namespace KT_Spaces;

/// <summary>格子の配置と、実際の仮想デスクトップをつなぐ。</summary>
public sealed class SpacesController
{
    private readonly IDesktops _desktops;
    private readonly Action<GridLayout> _save;

    private readonly Dictionary<Guid, string> _names;
    private readonly Action<IReadOnlyDictionary<Guid, string>>? _saveNames;

    public SpacesController(IDesktops desktops, GridLayout layout, Action<GridLayout> save,
        IReadOnlyDictionary<Guid, string>? names = null, Action<IReadOnlyDictionary<Guid, string>>? saveNames = null)
    {
        _desktops = desktops;
        Layout = layout;
        _save = save;
        _names = names?.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value) ?? [];
        _saveNames = saveNames;
        Sync();
    }

    public IReadOnlyDictionary<Guid, string> Names => _names;

    /// <summary>空欄にすると番号表示に戻る。</summary>
    public void SetName(Guid id, string name)
    {
        if (Layout.Find(id) is null) return;
        name = name.Trim();
        if (name.Length == 0) _names.Remove(id);
        else _names[id] = name;
        _saveNames?.Invoke(_names);
    }

    // 無くなったデスクトップの名前を消す。
    private void PruneNames()
    {
        var removed = _names.Keys.Where(id => Layout.Find(id) is null).ToList();
        if (removed.Count == 0) return;
        foreach (var id in removed) _names.Remove(id);
        _saveNames?.Invoke(_names);
    }

    public GridLayout Layout { get; }

    public Guid CurrentId => _desktops.CurrentId;

    public void Sync()
    {
        var ids = _desktops.GetIds();
        // エクスプローラー再起動中などに空が返っても、配置を消さない。
        if (ids.Count == 0) return;
        if (Layout.Sync(ids)) _save(Layout);
        PruneNames();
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
        PruneNames();
    }
}
