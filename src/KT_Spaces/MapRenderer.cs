using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace KT_Spaces;

public readonly record struct MapCell(string Label, bool IsCurrent);

/// <summary>地図の大きさの計算と描画。</summary>
public static class MapRenderer
{
    private const float CellWidth = 64, MaxCellWidth = 180, CellHeight = 40, Gap = 8, FontSize = 15, Padding = 8;

    public readonly record struct Metrics(int CellWidth, int CellHeight, int Gap, float FontSize, Size Size);

    /// <summary>名前に合わせてマスの幅を決める(全マス同じ幅)。画面に収まらなければ全体を縮める。</summary>
    public static Metrics Measure(IReadOnlyList<IReadOnlyList<MapCell>> rows, float scale, Size available)
    {
        var columns = rows.Max(r => r.Count);
        float width = CellWidth;
        using (var bitmap = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(bitmap))
        using (var font = CreateFont(FontSize))
        using (var format = CreateFormat())
        {
            foreach (var cell in rows.SelectMany(r => r))
                width = Math.Max(width, g.MeasureString(cell.Label, font, PointF.Empty, format).Width + Padding * 2);
        }
        width = Math.Min(width, MaxCellWidth);

        var fit = Math.Min(1f, Math.Min(
            available.Width / ((columns * (width + Gap) + Gap) * scale),
            available.Height / ((rows.Count * (CellHeight + Gap) + Gap) * scale)));
        var s = scale * fit;
        var cellWidth = Math.Max(4, (int)(width * s));
        var cellHeight = Math.Max(3, (int)(CellHeight * s));
        var gap = Math.Max(1, (int)(Gap * s));
        var size = new Size(columns * (cellWidth + gap) + gap, rows.Count * (cellHeight + gap) + gap);
        return new Metrics(cellWidth, cellHeight, gap, Math.Max(1f, FontSize * s), size);
    }

    public static void Paint(Graphics g, IReadOnlyList<IReadOnlyList<MapCell>> rows, Metrics m)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var current = new SolidBrush(Color.FromArgb(0, 120, 215));
        using var other = new SolidBrush(Color.FromArgb(96, 96, 96));
        using var font = CreateFont(m.FontSize);
        using var format = CreateFormat();
        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < rows[r].Count; c++)
            {
                var box = new Rectangle(m.Gap + c * (m.CellWidth + m.Gap), m.Gap + r * (m.CellHeight + m.Gap), m.CellWidth, m.CellHeight);
                g.FillRectangle(rows[r][c].IsCurrent ? current : other, box);
                g.DrawString(rows[r][c].Label, font, Brushes.White, box, format);
            }
    }

    private static Font CreateFont(float pixels) => new("Yu Gothic UI", pixels, GraphicsUnit.Pixel);

    private static StringFormat CreateFormat() => new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap,
    };
}
