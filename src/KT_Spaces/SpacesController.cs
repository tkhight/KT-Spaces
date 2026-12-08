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

    /// <summary>端から反対側へ移動する。削除時のウィンドウの移り先には影響しない。</summary>
    public bool Loop { get; set; }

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
        if (Layout.Neighbor(_desktops.CurrentId, direction, Loop) is not { } target) return;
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
        Arrange(added);
        _desktops.Switch(added);
    }

    // 追加したデスクトップは Windows 側では末尾にできるので、格子と同じ位置へ移す。
    private void Arrange(Guid added)
    {
        var index = Layout.NumberOf(added) - 1;
        _save(Layout);
        if (index >= 0 && index < _desktops.GetIds().Count - 1) _desktops.Reorder(added, index);
    }

    /// <summary>anchor がある行の右端にマスを追加する。移動はしない。anchor が無ければ null。</summary>
    public Guid? AddCell(Guid anchor)
    {
        Sync();
        if (Layout.Find(anchor) is null) return null;
        var added = _desktops.Create();
        Layout.AddToRow(anchor, added);
        Arrange(added);
        return added;
    }

    /// <summary>一番下に 1 マスの行を追加する。移動はしない。</summary>
    public Guid AddRowAtBottom()
    {
        Sync();
        var anchor = Layout.Rows.Count > 0 ? Layout.Rows[^1][0] : _desktops.CurrentId;
        var added = _desktops.Create();
        Layout.AddRowBelow(anchor, added);
        Arrange(added);
        return added;
    }

    public void GoTo(Guid id)
    {
        Sync();
        if (Layout.Find(id) is not null && id != _desktops.CurrentId) _desktops.Switch(id);
    }

    public void RemoveCurrent()
    {
        Sync();
        Remove([_desktops.CurrentId]);
    }

    /// <summary>指定のマスを削除する。1 マスも残らなくなる場合は何もせず false。</summary>
    public bool Remove(IReadOnlyList<Guid> ids)
    {
        Sync();
        var removing = ids.Where(id => Layout.Find(id) is not null).Distinct().ToList();
        var remaining = Layout.Rows.SelectMany(r => r).Except(removing).ToList();
        if (removing.Count == 0 || remaining.Count == 0) return false;

        // ウィンドウの移り先。隣のマスが一緒に消える場合は、上、下の行を選ぶ。
        var first = removing[0];
        var fallback = new[] { Layout.Fallback(first), Layout.Neighbor(first, Direction.Up), Layout.Neighbor(first, Direction.Down) }
            .FirstOrDefault(id => id is { } value && remaining.Contains(value)) ?? remaining[0];

        if (removing.Contains(_desktops.CurrentId)) _desktops.Switch(fallback);
        foreach (var id in removing)
        {
            _desktops.Remove(id, fallback);
            Layout.Detach(id);
        }
        _save(Layout);
        PruneColors();
        return true;
    }
}
