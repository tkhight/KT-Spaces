using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace KT_Spaces;

/// <summary>編集画面の配色。Windows のアプリのライト・ダーク設定に合わせる。</summary>
internal sealed record Theme(
    bool IsDark, Color Window, Color Card, Color Surface, Color Field, Color Border, Color Text, Color SubText,
    Color Accent, Color OnAccent, Color Danger, Color DangerFill)
{
    private static readonly Theme Light = new(false,
        Color.FromArgb(249, 249, 249), Color.FromArgb(238, 238, 238), Color.FromArgb(230, 230, 230), Color.White,
        Color.FromArgb(190, 190, 190), Color.FromArgb(27, 27, 27), Color.FromArgb(96, 96, 96),
        Color.FromArgb(0, 103, 192), Color.White, Color.FromArgb(180, 35, 24), Color.FromArgb(253, 231, 233));

    private static readonly Theme Dark = new(true,
        Color.FromArgb(32, 32, 32), Color.FromArgb(43, 43, 43), Color.FromArgb(58, 58, 58), Color.FromArgb(31, 31, 31),
        Color.FromArgb(95, 95, 95), Color.FromArgb(243, 243, 243), Color.FromArgb(178, 178, 178),
        Color.FromArgb(76, 194, 255), Color.Black, Color.FromArgb(255, 153, 164), Color.FromArgb(68, 39, 38));

    public static Theme Get(bool? dark = null) => dark ?? SystemUsesDark() ? Dark : Light;

    private static bool SystemUsesDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>タイトルバーの色と、角の丸みを合わせる。</summary>
    public void ApplyToWindow(IntPtr hwnd)
    {
        const int immersiveDarkMode = 20, cornerPreference = 33, round = 2;
        var dark = IsDark ? 1 : 0;
        var corner = round;
        _ = DwmSetWindowAttribute(hwnd, immersiveDarkMode, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, cornerPreference, ref corner, sizeof(int));
    }

    public static GraphicsPath RoundedRectangle(RectangleF box, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1f, Math.Min(radius * 2, Math.Min(box.Width, box.Height)));
        path.AddArc(box.X, box.Y, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal enum TileKind { Normal, Primary, Danger, Cell, Add, Swatch }

/// <summary>角を丸めて自分で描くボタン。キー操作や読み上げは通常のボタンと同じ。</summary>
internal sealed class TileButton : Button
{
    private bool _hover, _pressed;

    public TileButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        UseMnemonic = false;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Theme Theme { get; set; } = Theme.Get();

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TileKind Kind { get; set; }

    /// <summary>マスと色見本の色。null は既定。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? TileColor { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get; set; }

    /// <summary>現在地のマス。下に短い線を引く。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsCurrent { get; set; }

    /// <summary>名前を付けたマスの左上に出す番号。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Number { get; set; } = "";

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Window);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var s = DeviceDpi / 96f;
        // マスと色見本は、選択の枠を外側に描くための余白を取る。
        var inset = Kind is TileKind.Cell or TileKind.Add or TileKind.Swatch ? 3.5f * s : 0.5f * s;
        var box = new RectangleF(inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
        var radius = Kind switch { TileKind.Swatch => box.Height / 2, TileKind.Cell or TileKind.Add => 8 * s, _ => 5 * s };

        var (fill, text, border) = Kind switch
        {
            TileKind.Primary => (Theme.Accent, Theme.OnAccent, (Color?)null),
            TileKind.Danger => (BackColor == Theme.DangerFill ? Theme.DangerFill : Theme.Window, Theme.Danger, Theme.Border),
            TileKind.Add => (Parent?.BackColor ?? Theme.Window, Theme.SubText, Theme.Border),
            TileKind.Cell => (TileColor ?? Theme.Surface, TextOn(TileColor), null),
            TileKind.Swatch => (TileColor ?? Theme.Field, TextOn(TileColor), TileColor is null ? Theme.Border : null),
            _ => (Theme.Field, Theme.Text, Theme.Border),
        };
        if (_hover || _pressed) fill = Blend(fill, Theme.Text, _pressed ? 0.18f : 0.08f);

        using var path = Theme.RoundedRectangle(box, radius);
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        if (border is { } line)
        {
            using var pen = new Pen(line, Math.Max(1f, s));
            if (Kind == TileKind.Add) pen.DashStyle = DashStyle.Dash;
            g.DrawPath(pen, path);
        }

        var focused = Focused && ShowFocusCues;
        if (Selected || focused)
        {
            var grow = Kind is TileKind.Cell or TileKind.Add or TileKind.Swatch ? 2.5f * s : -2f * s;
            using var ring = Theme.RoundedRectangle(RectangleF.Inflate(box, grow, grow), radius + grow);
            using var pen = new Pen(Selected ? Theme.Text : Theme.Accent, 2 * s);
            if (!Selected) pen.DashStyle = DashStyle.Dot;
            g.DrawPath(pen, ring);
        }

        // 色を指定していないことは、斜線で示す。
        if (Kind == TileKind.Swatch && TileColor is null && Text.Length == 0)
        {
            using var slash = new Pen(Theme.SubText, Math.Max(1f, 1.5f * s));
            g.DrawLine(slash, box.X + box.Width * 0.25f, box.Bottom - box.Height * 0.25f, box.Right - box.Width * 0.25f, box.Y + box.Height * 0.25f);
        }

        if (Number.Length > 0)
        {
            using var small = new Font(Font.FontFamily, Font.Size * 0.78f, Font.Unit);
            TextRenderer.DrawText(g, Number, small, new Point((int)(box.X + 5 * s), (int)(box.Y + 2 * s)), text, fill);
        }

        var area = Rectangle.Round(box);
        if (Kind != TileKind.Swatch) area.Inflate(-(int)(4 * s), 0);
        // 番号だけのマスは大きめに表示する。
        var big = Kind == TileKind.Cell && Number.Length == 0;
        using var large = big ? new Font(Font.FontFamily, Font.Size * 1.4f, Font.Unit) : null;
        if (Kind == TileKind.Cell && Number.Length > 0) area = new Rectangle(area.X, area.Y + (int)(14 * s), area.Width, area.Height - (int)(22 * s));
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
        // 長い名前は 2 行に折り返し、入りきらなければ省略する。
        flags |= Kind switch
        {
            TileKind.Cell => TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis,
            TileKind.Swatch => TextFormatFlags.SingleLine | TextFormatFlags.NoPadding,
            _ => TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis,
        };
        TextRenderer.DrawText(g, Text, large ?? Font, area, text, flags);

        if (IsCurrent)
        {
            using var brush = new SolidBrush(text);
            using var bar = Theme.RoundedRectangle(new RectangleF(box.X + box.Width / 2 - 9 * s, box.Bottom - 8 * s, 18 * s, 3.5f * s), 2 * s);
            g.FillPath(brush, bar);
        }
    }

    private Color TextOn(Color? background) => background is not { } color
        ? Theme.Text
        : MapRenderer.TextBrush(color) == Brushes.White ? Color.White : Color.Black;

    private static Color Blend(Color from, Color to, float amount) => Color.FromArgb(
        (int)(from.R + (to.R - from.R) * amount),
        (int)(from.G + (to.G - from.G) * amount),
        (int)(from.B + (to.B - from.B) * amount));
}

/// <summary>角の丸い面。中の部品は、この面の背景色を引き継ぐ。</summary>
internal sealed class CardPanel : FlowLayoutPanel
{
    public CardPanel() => DoubleBuffered = true;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundedRectangle(new RectangleF(0, 0, Width - 1, Height - 1), 10 * DeviceDpi / 96f);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
    }
}
