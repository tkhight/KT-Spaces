using System.Runtime.InteropServices;

namespace KT_Spaces;

[ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ITaskbarList
{
    void HrInit();
    void AddTab(IntPtr hwnd);
    void DeleteTab(IntPtr hwnd);
}

internal sealed class TaskbarTabs(Func<IntPtr, Guid, bool> moveWindow, Func<IntPtr, Guid?> desktopOf) : ITaskbarTabs
{
    private static readonly Guid TaskbarListClass = new("56FDF344-FD6D-11d0-958A-006097C9A090");
    private readonly HashSet<IntPtr> _busy = [];

    public bool Exists(IntPtr window) => Native.IsWindow(window);

    // 点滅を止めるだけではボタンが残るので、一度外して付け直す。
    // 外すとウィンドウがデスクトップの管理からも外れるため、付け直した後に必ず元のデスクトップへ移す。
    public async void Dismiss(IntPtr window, Guid desktop)
    {
        if (!_busy.Add(window)) return;
        try
        {
            var info = new Native.FlashInfo { Size = (uint)Marshal.SizeOf<Native.FlashInfo>(), Window = window };
            Native.FlashWindowEx(ref info);

            // エクスプローラーの再起動後も使えるように、毎回作る。
            var list = (ITaskbarList)Activator.CreateInstance(Type.GetTypeFromCLSID(TaskbarListClass, true)!)!;
            list.HrInit();
            list.DeleteTab(window);
            try { await Task.Delay(50); }
            finally { list.AddTab(window); }

            // タスクバーの処理は少し遅れるので、移ったことを確かめるまで繰り返す。
            for (var attempt = 0; attempt < 10 && Native.IsWindow(window); attempt++)
            {
                await Task.Delay(50);
                try
                {
                    if (moveWindow(window, desktop) && desktopOf(window) == desktop) break;
                }
                catch (Exception) { /* 付け直しの途中。次の回で再試行する。 */ }
            }
        }
        catch (Exception) { /* エクスプローラー再起動中など。 */ }
        finally { _busy.Remove(window); }
    }
}

/// <summary>ウィンドウの通知と、手前になったことを受け取る。</summary>
internal sealed class ShellHookWindow : NativeWindow, IDisposable
{
    private const int WindowActivated = 4, Flash = 0x8006, RudeAppActivated = 0x8004;
    private readonly uint _message = Native.RegisterWindowMessage("SHELLHOOK");

    public ShellHookWindow()
    {
        // 通知はトップレベルのウィンドウにだけ届くので、表示しない通常のウィンドウを作る。
        CreateHandle(new CreateParams());
        Native.RegisterShellHookWindow(Handle);
    }

    public event Action<IntPtr>? Flashed;
    public event Action<IntPtr>? Activated;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)_message)
        {
            var code = (int)(m.WParam.ToInt64() & 0xFFFF);
            if (code == Flash) Flashed?.Invoke(m.LParam);
            else if (code is WindowActivated or RudeAppActivated) Activated?.Invoke(m.LParam);
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle == IntPtr.Zero) return;
        Native.DeregisterShellHookWindow(Handle);
        DestroyHandle();
    }
}
