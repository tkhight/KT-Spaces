namespace KT_Spaces;

/// <summary>全モニターに、配置と現在位置を少しの間表示する。</summary>
internal sealed class MapOverlay : IDisposable
{
    private readonly List<MapForm> _forms = [];
    private readonly System.Windows.Forms.Timer _timer = new();
    private int _fade;
    // 消え始めた時刻。表示中は null。
    private long? _fadeStart;

    public MapOverlay() => _timer.Tick += (_, _) => Tick();

    /// <summary>指定の位置に表示し、その後フェードアウトする。</summary>
    public void Show(IReadOnlyList<IReadOnlyList<MapCell>> cells, MapDisplay display)
    {
        Hide();
        if (display.Show <= 0 || cells.Count == 0) return;
        foreach (var screen in Screen.AllScreens)
        {
            var form = new MapForm(cells);
            _forms.Add(form);
            form.ShowOn(screen, display.Position);
        }
        _fade = display.Fade;
        _timer.Interval = display.Show;
        _timer.Start();
    }

    private void Tick()
    {
        if (_fadeStart is null)
        {
            _fadeStart = Environment.TickCount64;
            _timer.Interval = 15;
        }
        var opacity = MapRenderer.FadeOpacity(Environment.TickCount64 - _fadeStart.Value, _fade);
        // 消え始めた直後は、まだ表示中の濃さのまま。
        if (opacity <= 0) Hide();
        else foreach (var form in _forms) form.Opacity = opacity;
    }

    private void Hide()
    {
        _timer.Stop();
        _fadeStart = null;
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
        private readonly IReadOnlyList<IReadOnlyList<MapCell>> _cells;
        private MapRenderer.Metrics _metrics;

        public MapForm(IReadOnlyList<IReadOnlyList<MapCell>> cells)
        {
            _cells = cells;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = MapRenderer.Background;
            Opacity = MapRenderer.Opacity;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation => true;

        // 地図の角を丸くする。
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.Get(dark: true).ApplyToWindow(Handle);
        }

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

        public void ShowOn(Screen screen, MapPosition position)
        {
            // 先に対象モニターへ置いてハンドルを作り、そのモニターの DPI を取得する。
            Location = screen.Bounds.Location;
            _ = Handle;
            var area = screen.WorkingArea;
            _metrics = MapRenderer.Measure(_cells, DeviceDpi / 96f, new Size(area.Width * 8 / 10, area.Height * 8 / 10));
            var size = _metrics.Size;
            Bounds = new Rectangle(MapRenderer.Place(area, size, position, 24 * DeviceDpi / 96), size);
            Show();
        }

        protected override void OnPaint(PaintEventArgs e) => MapRenderer.Paint(e.Graphics, _cells, _metrics);
    }
}
