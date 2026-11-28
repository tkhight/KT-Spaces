using System.Drawing.Drawing2D;

namespace KT_Spaces;

/// <summary>全モニターの中央に、配置と現在位置を少しの間表示する。</summary>
internal sealed class MapOverlay : IDisposable
{
    private readonly List<MapForm> _forms = [];
    private readonly System.Windows.Forms.Timer _timer = new();

    public MapOverlay() => _timer.Tick += (_, _) => Hide();

    public void Show(GridLayout layout, Guid current, int milliseconds)
    {
        Hide();
        if (milliseconds <= 0) return;
        foreach (var screen in Screen.AllScreens)
        {
            var form = new MapForm(layout.Rows.Select(r => r.Select(id => id == current).ToArray()).ToArray());
            _forms.Add(form);
            form.ShowOn(screen);
        }
        _timer.Interval = milliseconds;
        _timer.Start();
    }

    private void Hide()
    {
        _timer.Stop();
        foreach (var form in _forms) form.Dispose();
        _forms.Clear();
    }

    public void Dispose()
    {
        Hide();
        _timer.Dispose();
    }

    private sealed class MapForm : Form
    {
        private readonly bool[][] _cells;
        private int _cellWidth, _cellHeight, _gap;

        public MapForm(bool[][] cells)
        {
            _cells = cells;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 32, 32);
            Opacity = 0.9;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                // 最前面・クリック素通し・非アクティブ。ツールウィンドウは全デスクトップに表示される。
                const int topmost = 0x8, transparent = 0x20, tool = 0x80, noActivate = 0x08000000;
                var p = base.CreateParams;
                p.ExStyle |= topmost | transparent | tool | noActivate;
                return p;
            }
        }

        public void ShowOn(Screen screen)
        {
            // 先に対象モニターへ置いて、そのモニターの DPI を取得する。
            Location = screen.Bounds.Location;
            var scale = DeviceDpi / 96f;
            var area = screen.WorkingArea;
            var columns = _cells.Max(r => r.Length);
            var rows = _cells.Length;
            // マスが多いときは画面に収まるように縮める。
            var fit = Math.Min(1f, Math.Min(area.Width * 0.8f / (columns * 72 * scale), area.Height * 0.8f / (rows * 48 * scale)));
            _cellWidth = Math.Max(4, (int)(64 * scale * fit));
            _cellHeight = Math.Max(3, (int)(40 * scale * fit));
            _gap = Math.Max(1, (int)(8 * scale * fit));
            var size = new Size(columns * (_cellWidth + _gap) + _gap, rows * (_cellHeight + _gap) + _gap);
            Bounds = new Rectangle(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
            Show();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var current = new SolidBrush(Color.FromArgb(0, 120, 215));
            using var other = new SolidBrush(Color.FromArgb(96, 96, 96));
            for (var r = 0; r < _cells.Length; r++)
                for (var c = 0; c < _cells[r].Length; c++)
                    e.Graphics.FillRectangle(_cells[r][c] ? current : other,
                        _gap + c * (_cellWidth + _gap), _gap + r * (_cellHeight + _gap), _cellWidth, _cellHeight);
        }
    }
}
