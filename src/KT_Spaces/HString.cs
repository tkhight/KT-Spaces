using System.Runtime.InteropServices;

namespace KT_Spaces;

// .NET 5 以降は HSTRING を自動変換しないので、自分で作成と解放をする。
internal sealed class HString : IDisposable
{
    [DllImport("combase.dll", PreserveSig = false)]
    private static extern void WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, int length, out IntPtr handle);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr handle);
    [DllImport("combase.dll")] private static extern IntPtr WindowsGetStringRawBuffer(IntPtr handle, out uint length);

    public HString(string text)
    {
        WindowsCreateString(text, text.Length, out var handle);
        Handle = handle;
    }

    public IntPtr Handle { get; private set; }

    /// <summary>受け取った HSTRING を文字列にして解放する。</summary>
    public static string TakeString(IntPtr handle)
    {
        var buffer = WindowsGetStringRawBuffer(handle, out var length);
        var text = Marshal.PtrToStringUni(buffer, (int)length) ?? "";
        _ = WindowsDeleteString(handle);
        return text;
    }

    public void Dispose()
    {
        _ = WindowsDeleteString(Handle);
        Handle = IntPtr.Zero;
    }
}
