namespace KT_Spaces;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\KT_Spaces", out var first);
        if (!first) return;

        ApplicationConfiguration.Initialize();
        TrayApp app;
        try
        {
            app = new TrayApp(new VirtualDesktops());
        }
        catch (Exception e)
        {
            MessageBox.Show(
                "起動できませんでした。この Windows のビルドでは、仮想デスクトップの操作に対応していない可能性があります。\n\n" + e.Message,
                "KT_Spaces", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Run(app);
    }
}
