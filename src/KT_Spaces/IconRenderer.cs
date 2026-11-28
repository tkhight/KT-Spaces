using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KT_Spaces;

/// <summary>アプリのアイコン(格子の形)と、通知領域のアイコン(今のマスの番号)を描く。</summary>
public static class IconRenderer
{
    public static Color Accent { get; } = Color.FromArgb(0, 103, 192);

    private static readonly int[] AppSizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

    /// <summary>上の行が 3 マス、下の行が 1 マスの格子。左上が現在地。</summary>
    public static Bitmap DrawGrid(int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        FillRounded(g, new RectangleF(0, 0, size, size), size * 0.2f, Color.FromArgb(32, 32, 32));

        // 小さいサイズでもにじまないように、マスは整数のピクセルに合わせる。
        var gap = Math.Max(1, (int)Math.Round(size * 0.07));
        var cell = Math.Max(2, (size - Math.Max(1, size / 10) * 2 - gap * 2) / 3);
        var left = (size - (cell * 3 + gap * 2)) / 2;
        var top = (size - (cell * 2 + gap)) / 2;
        void Cell(int column, int row, Color color) => FillRounded(g,
            new RectangleF(left + column * (cell + gap), top + row * (cell + gap), cell, cell), cell * 0.2f, color);

        Cell(0, 0, Color.FromArgb(46, 155, 240));
        Cell(1, 0, Color.FromArgb(160, 160, 160));
        Cell(2, 0, Color.FromArgb(160, 160, 160));
        Cell(0, 1, Color.FromArgb(160, 160, 160));
        return bitmap;
    }

    /// <summary>青い角丸に番号。100 以上は 99 と表示する。</summary>
    public static Bitmap DrawNumber(int number, int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        FillRounded(g, new RectangleF(0, 0, size, size), size * 0.22f, Accent);

        var text = Math.Clamp(number, 0, 99).ToString();
        // 文字の形そのものを測って、中央に大きく置く。
        using var path = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        path.AddString(text, family, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
        var bounds = path.GetBounds();
        var scale = Math.Min(size * 0.72f / bounds.Height, size * 0.82f / bounds.Width);
        using var move = new Matrix();
        move.Translate(size / 2f, size / 2f);
        move.Scale(scale, scale);
        move.Translate(-(bounds.X + bounds.Width / 2), -(bounds.Y + bounds.Height / 2));
        path.Transform(move);
        g.FillPath(Brushes.White, path);
        return bitmap;
    }

    /// <summary>複数のサイズを持つ .ico を書き出す(各サイズは PNG で格納)。</summary>
    public static void SaveAppIcon(string path)
    {
        var images = AppSizes.Select(size =>
        {
            using var bitmap = DrawGrid(size);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            return (Size: size, Data: stream.ToArray());
        }).ToList();

        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((short)0);
        writer.Write((short)1); // アイコン
        writer.Write((short)images.Count);
        var offset = 6 + 16 * images.Count;
        foreach (var (size, data) in images)
        {
            writer.Write((byte)(size % 256)); // 256 は 0 と書く
            writer.Write((byte)(size % 256));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(data.Length);
            writer.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, data) in images) writer.Write(data);
    }

    private static void FillRounded(Graphics g, RectangleF box, float radius, Color color)
    {
        using var path = Theme.RoundedRectangle(box, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }
}
