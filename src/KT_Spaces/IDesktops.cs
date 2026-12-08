namespace KT_Spaces;

/// <summary>Windows の仮想デスクトップ操作。テストでは偽物に差し替える。</summary>
public interface IDesktops
{
    IReadOnlyList<Guid> GetIds();
    Guid CurrentId { get; }
    void Switch(Guid id);
    Guid Create();
    /// <summary>Windows 側の並び(タスクビューの順)の index 番目(0 始まり)へ移す。</summary>
    void Reorder(Guid id, int index);
    /// <summary>タスクビューのデスクトップ名。未設定なら空文字。</summary>
    string GetName(Guid id);
    void SetName(Guid id, string name);
    /// <summary>id を削除する。そこにあったウィンドウは fallback へ移る。</summary>
    void Remove(Guid id, Guid fallback);
    /// <summary>今のウィンドウを連れて移動する。ウィンドウが無ければ切り替えだけ行う。</summary>
    void SwitchWithForegroundWindow(Guid id);
    /// <summary>ウィンドウがあるデスクトップ。分からなければ null。</summary>
    Guid? GetWindowDesktopId(IntPtr window);
    /// <summary>ウィンドウを指定のデスクトップへ移す。移せない種類のウィンドウなら false。</summary>
    bool MoveWindow(IntPtr window, Guid id);
}
