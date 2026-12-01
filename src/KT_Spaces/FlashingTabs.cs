namespace KT_Spaces;

/// <summary>タスクバーのボタンの操作。テストでは偽物に差し替える。</summary>
public interface ITaskbarTabs
{
    bool Exists(IntPtr window);
    /// <summary>通知の状態を解き、ボタンを desktop のタスクバーだけに出し直す。</summary>
    void Dismiss(IntPtr window, Guid desktop);
}

/// <summary>
/// 通知(オレンジ色)の状態のボタンは、別のデスクトップのタスクバーにも出る。
/// そのウィンドウのデスクトップを離れていたら、通知を解いてボタンを出し直す。
/// </summary>
public sealed class FlashingTabs(ITaskbarTabs taskbar, Func<IntPtr, Guid?> desktopOf, Func<Guid> currentDesktop)
{
    // 通知中で、まだ手前にされていないウィンドウ。
    private readonly HashSet<IntPtr> _alerting = [];
    private bool _enabled;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            Update();
        }
    }

    public void OnFlash(IntPtr window)
    {
        _alerting.Add(window);
        Update();
    }

    /// <summary>手前にされたウィンドウは、通知の状態が解ける。</summary>
    public void OnActivated(IntPtr window) => _alerting.Remove(window);

    /// <summary>通知中のウィンドウのデスクトップを離れていたら、通知を解く。</summary>
    public void Update()
    {
        _alerting.RemoveWhere(w => !taskbar.Exists(w));
        if (!_enabled || _alerting.Count == 0) return;

        var current = currentDesktop();
        foreach (var window in _alerting.ToList())
        {
            // 全デスクトップに表示するウィンドウなどは、所属が分からないので触らない。
            if (desktopOf(window) is not { } desktop || desktop == Guid.Empty || desktop == current) continue;
            _alerting.Remove(window);
            taskbar.Dismiss(window, desktop);
        }
    }
}
