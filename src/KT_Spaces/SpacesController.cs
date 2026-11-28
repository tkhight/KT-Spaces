namespace KT_Spaces;

/// <summary>格子の配置と、実際の仮想デスクトップをつなぐ。</summary>
public sealed class SpacesController
{
    private readonly IDesktops _desktops;
    private readonly Action<GridLayout> _save;

    public SpacesController(IDesktops desktops, GridLayout layout, Action<GridLayout> save)
    {
        _desktops = desktops;
        Layout = layout;
        _save = save;
        Sync();
    }

    public GridLayout Layout { get; }

    public Guid CurrentId => _desktops.CurrentId;

    public void Sync()
    {
        var ids = _desktops.GetIds();
        // エクスプローラー再起動中などに空が返っても、配置を消さない。
        if (ids.Count > 0 && Layout.Sync(ids)) _save(Layout);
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
    }
}
