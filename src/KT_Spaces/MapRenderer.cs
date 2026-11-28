using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace KT_Spaces;

/// <summary>地図の 1 マス。Number は、名前を付けたマスの左上に出す番号。</summary>
public readonly record struct MapCell(string Label, bool IsCurrent, Color? Color = null, string Number = "");

/// <summary>地図を表示する位置。並びは画面の左上から右下の順。</summary>
public enum MapPosition
{
    TopLeft, Top, TopRight,
    Left, Center, Right,
    BottomLeft, Bottom, BottomRight,
}

/// <summary>地図の表示の設定。時間はミリ秒。</summary>
public readonly record struct MapDisplay(int Show, int Fade, MapPosition Position);

/// <summary>地図の大きさの計算と描画。</summary>
public static class MapRenderer
{
    private const float CellWidth = 96, MaxCellWidth = 180, CellHeight = 56, Gap = 10, Edge = 12, FontSize = 15, Padding = 8;

    /// <summary>地図の背景色。画面の上で目立つように、Windows の設定によらず暗い色にする。</summary>
    public static Color Background { get; } = Color.FromArgb(32, 32, 32);

    private static readonly Color CellColor = Color.FromArgb(74, 74, 74);

    public readonly record struct Metrics(int CellWidth, int CellHeight, int Gap, int Edge, float FontSize, Size Size);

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

        float Length(int count, float cell) => count * (cell + Gap) - Gap + Edge * 2;
        var fit = Math.Min(1f, Math.Min(
            available.Width / (Length(columns, width) * scale),
            available.Height / (Length(rows.Count, CellHeight) * scale)));
        var s = scale * fit;
        var cellWidth = Math.Max(4, (int)(width * s));
        var cellHeight = Math.Max(3, (int)(CellHeight * s));
        var gap = Math.Max(1, (int)(Gap * s));
        var edge = Math.Max(1, (int)(Edge * s));
        var size = new Size(columns * (cellWidth + gap) - gap + edge * 2, rows.Count * (cellHeight + gap) - gap + edge * 2);
        return new Metrics(cellWidth, cellHeight, gap, edge, Math.Max(1f, FontSize * s), size);
    }

    public static void Paint(Graphics g, IReadOnlyList<IReadOnlyList<MapCell>> rows, Metrics m)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var s = m.CellHeight / CellHeight;
        using var font = CreateFont(m.FontSize);
        using var large = CreateFont(m.FontSize * 1.4f);
        using var small = CreateFont(Math.Max(1f, m.FontSize * 0.75f));
        using var format = CreateFormat();
        using var outline = new Pen(Color.White, Math.Max(1f, 2 * s));
        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < rows[r].Count; c++)
            {
                var cell = rows[r][c];
                var box = new RectangleF(m.Edge + c * (m.CellWidth + m.Gap), m.Edge + r * (m.CellHeight + m.Gap), m.CellWidth, m.CellHeight);
                // 現在地以外は薄くして、今の場所を目立たせる。
                var fill = cell.Color ?? CellColor;
                if (!cell.IsCurrent) fill = Dim(fill);
                var text = TextBrush(fill);
                using (var path = Theme.RoundedRectangle(box, 8 * s))
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);

                // 番号だけのマスは大きめに表示する。
                var numberOnly = cell.Number.Length == 0 && cell.Label.All(char.IsAsciiDigit);
                g.DrawString(cell.Label, numberOnly ? large : font, text, box, format);
                if (cell.Number.Length > 0) g.DrawString(cell.Number, small, text, box.X + 4 * s, box.Y + 2 * s);

                if (!cell.IsCurrent) continue;
                // 色を付けたマスでも現在地が分かるように、少し離した白い枠と短い線で示す。
                using (var ring = Theme.RoundedRectangle(RectangleF.Inflate(box, 3 * s, 3 * s), 11 * s))
                    g.DrawPath(outline, ring);
                using var bar = Theme.RoundedRectangle(
                    new RectangleF(box.X + box.Width / 2 - 9 * s, box.Bottom - 8 * s, 18 * s, Math.Max(1f, 3.5f * s)), 2 * s);
                g.FillPath(text, bar);
            }
    }

    /// <summary>area の中で地図を置く左上の座標。端に寄せる場合は margin だけ離す。</summary>
    public static Point Place(Rectangle area, Size size, MapPosition position, int margin)
    {
        var column = (int)position % 3;
        var row = (int)position / 3;
        // 画面とほぼ同じ大きさの場合は、はみ出さないように余白を縮める。
        int Along(int index, int start, int length, int own)
        {
            var space = Math.Max(0, length - own);
            var edge = Math.Min(margin, space / 2);
            return start + index switch { 0 => edge, 1 => space / 2, _ => space - edge };
        }
        return new Point(Along(column, area.X, area.Width, size.Width), Along(row, area.Y, area.Height, size.Height));
    }

    /// <summary>地図の不透明度(表示中)。</summary>
    public const double Opacity = 0.9;

    /// <summary>消え始めてから elapsed ミリ秒後の不透明度。fade ミリ秒で 0 になる。</summary>
    public static double FadeOpacity(long elapsed, int fade) =>
        fade <= 0 ? 0 : Opacity * Math.Clamp(1 - (double)elapsed / fade, 0, 1);

    /// <summary>背景の色を混ぜて、薄くする。</summary>
    private static Color Dim(Color color)
    {
        int Mix(int from, int to) => (int)(from * 0.6f + to * 0.4f);
        return Color.FromArgb(Mix(color.R, Background.R), Mix(color.G, Background.G), Mix(color.B, Background.B));
    }

    /// <summary>背景の明るさに合わせて、黒か白の文字を選ぶ。</summary>
    public static Brush TextBrush(Color background) =>
        background.R * 299 + background.G * 587 + background.B * 114 > 150_000 ? Brushes.Black : Brushes.White;

    private static Font CreateFont(float pixels) => new("Yu Gothic UI", pixels, GraphicsUnit.Pixel);

    private static StringFormat CreateFormat() => new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap,
    };
}
