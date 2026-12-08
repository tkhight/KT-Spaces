using System.Runtime.InteropServices;

namespace KT_Spaces;

// 非公開の COM インターフェース。IID とメソッドの並びは Windows 11 24H2 / 25H2 (build 26100 以降) 用。
// Windows Update で動かなくなった場合は、このファイルを直す。

[ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IServiceProvider10
{
    [return: MarshalAs(UnmanagedType.IUnknown)]
    object QueryService(ref Guid service, ref Guid riid);
}

[ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IObjectArray
{
    void GetCount(out int count);
    void GetAt(int index, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
}

[ComImport, Guid("3F07F4BE-B107-441A-AF0F-39D82529072C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVirtualDesktop
{
    [PreserveSig] int IsViewVisible(IntPtr view, out int visible);
    Guid GetId();
    IntPtr GetName(); // HSTRING
}

[ComImport, Guid("53F5CA0B-158F-4124-900C-057158060B27"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVirtualDesktopManagerInternal
{
    int GetCount();
    void MoveViewToDesktop(IntPtr view, IVirtualDesktop desktop);
    [PreserveSig] int CanViewMoveDesktops(IntPtr view, out int canMove);
    IVirtualDesktop GetCurrentDesktop();
    void GetDesktops(out IObjectArray desktops);
    [PreserveSig] int GetAdjacentDesktop(IVirtualDesktop from, int direction, out IVirtualDesktop desktop);
    void SwitchDesktop(IVirtualDesktop desktop);
    void SwitchDesktopAndMoveForegroundView(IVirtualDesktop desktop);
    IVirtualDesktop CreateDesktop();
    void MoveDesktop(IVirtualDesktop desktop, int index);
    void RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
    IVirtualDesktop FindDesktop(ref Guid id);
    void GetDesktopSwitchIncludeExcludeViews(IVirtualDesktop desktop, out IntPtr include, out IntPtr exclude);
    void SetDesktopName(IVirtualDesktop desktop, IntPtr name); // HSTRING
}

[ComImport, Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IApplicationViewCollection
{
    [PreserveSig] int GetViews(out IObjectArray views);
    [PreserveSig] int GetViewsByZOrder(out IObjectArray views);
    [PreserveSig] int GetViewsByAppUserModelId([MarshalAs(UnmanagedType.LPWStr)] string id, out IObjectArray views);
    [PreserveSig] int GetViewForHwnd(IntPtr hwnd, out IntPtr view);
}

[ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVirtualDesktopManager
{
    [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr hwnd, out int onCurrent);
    [PreserveSig] int GetWindowDesktopId(IntPtr hwnd, out Guid id);
    [PreserveSig] int MoveWindowToDesktop(IntPtr hwnd, ref Guid id);
}

public sealed class VirtualDesktops : IDesktops
{
    private static readonly Guid ImmersiveShell = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    private static readonly Guid ManagerInternalService = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    private static readonly Guid PublicManager = new("AA509086-5CA9-4C25-8F95-589D3C07B48A");

    private IVirtualDesktopManagerInternal _internal = null!;
    private IApplicationViewCollection _views = null!;
    private IVirtualDesktopManager _public = null!;

    public VirtualDesktops() => Connect();

    private void Connect()
    {
        var shell = (IServiceProvider10)Activator.CreateInstance(Type.GetTypeFromCLSID(ImmersiveShell, true)!)!;
        var service = ManagerInternalService;
        var iid = typeof(IVirtualDesktopManagerInternal).GUID;
        _internal = (IVirtualDesktopManagerInternal)shell.QueryService(ref service, ref iid);
        var viewsIid = typeof(IApplicationViewCollection).GUID;
        var viewsService = viewsIid;
        _views = (IApplicationViewCollection)shell.QueryService(ref viewsService, ref viewsIid);
        _public = (IVirtualDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(PublicManager, true)!)!;
    }

    // エクスプローラーが再起動すると COM の接続が切れるので、1 回だけつなぎ直す。
    private T Retry<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception e) when (IsDisconnected(e))
        {
            Connect();
            return action();
        }
    }

    private static bool IsDisconnected(Exception e) =>
        e is InvalidComObjectException ||
        (uint)e.HResult is 0x800706BA /* RPC サーバー利用不可 */ or 0x800706BE or 0x80010108 /* 切断 */;

    private void Retry(Action action) => Retry(() => { action(); return true; });

    public IReadOnlyList<Guid> GetIds() => Retry(() =>
    {
        _internal.GetDesktops(out var array);
        array.GetCount(out var count);
        var ids = new List<Guid>(count);
        var iid = typeof(IVirtualDesktop).GUID;
        for (var i = 0; i < count; i++)
        {
            array.GetAt(i, ref iid, out var desktop);
            ids.Add(((IVirtualDesktop)desktop).GetId());
        }
        return ids;
    });

    public Guid CurrentId => Retry(() => _internal.GetCurrentDesktop().GetId());

    private IVirtualDesktop Find(Guid id) => _internal.FindDesktop(ref id);

    public void Switch(Guid id) => Retry(() =>
    {
        // 移動元のウィンドウにフォーカスが残るとタスクバーが点滅するため、先にタスクバーへ逃がす。
        Native.SetForegroundWindow(Native.FindWindow("Shell_TrayWnd", null));
        _internal.SwitchDesktop(Find(id));
        FocusTopWindow();
    });

    public Guid Create() => Retry(() => _internal.CreateDesktop().GetId());

    public void Reorder(Guid id, int index) => Retry(() => _internal.MoveDesktop(Find(id), index));

    public void Remove(Guid id, Guid fallback) => Retry(() => _internal.RemoveDesktop(Find(id), Find(fallback)));

    // 名前はタスクビューに表示されるものと同じ。未設定なら空文字。
    public string GetName(Guid id) => Retry(() => HString.TakeString(Find(id).GetName()));

    public void SetName(Guid id, string name) => Retry(() =>
    {
        using var text = new HString(name);
        _internal.SetDesktopName(Find(id), text.Handle);
    });

    public void SwitchWithForegroundWindow(Guid id)
    {
        var hwnd = Native.GetForegroundWindow();
        if (!MoveWindow(hwnd, id))
        {
            Switch(id);
            return;
        }
        Retry(() => _internal.SwitchDesktop(Find(id)));
        Native.SetForegroundWindow(hwnd);
    }

    /// <summary>ウィンドウを指定のデスクトップへ移す。移せない種類のウィンドウなら false。</summary>
    public bool MoveWindow(IntPtr hwnd, Guid id) => Retry(() =>
    {
        if (hwnd == IntPtr.Zero || _views.GetViewForHwnd(hwnd, out var view) != 0 || view == IntPtr.Zero)
            return false;
        try
        {
            _internal.MoveViewToDesktop(view, Find(id));
            return true;
        }
        finally { Marshal.Release(view); }
    });

    public Guid? GetWindowDesktopId(IntPtr hwnd) =>
        Retry<Guid?>(() => _public.GetWindowDesktopId(hwnd, out var id) == 0 ? id : null);

    private void FocusTopWindow()
    {
        var target = IntPtr.Zero;
        Native.EnumWindows((hwnd, _) =>
        {
            if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd) || Native.IsCloakedOrTool(hwnd))
                return true;
            if (_public.IsWindowOnCurrentVirtualDesktop(hwnd, out var onCurrent) != 0 || onCurrent == 0)
                return true;
            target = hwnd;
            return false;
        }, IntPtr.Zero);
        if (target != IntPtr.Zero) Native.SetForegroundWindow(target);
    }
}
