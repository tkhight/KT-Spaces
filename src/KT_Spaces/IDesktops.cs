namespace KT_Spaces;

/// <summary>Windows の仮想デスクトップ操作。テストでは偽物に差し替える。</summary>
public interface IDesktops
{
    IReadOnlyList<Guid> GetIds();
    Guid CurrentId { get; }
    void Switch(Guid id);
    Guid Create();
    /// <summary>id を削除する。そこにあったウィンドウは fallback へ移る。</summary>
    void Remove(Guid id, Guid fallback);
    /// <summary>今のウィンドウを連れて移動する。ウィンドウが無ければ切り替えだけ行う。</summary>
    void SwitchWithForegroundWindow(Guid id);
}
