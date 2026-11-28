namespace KT_Spaces;

/// <summary>マスの名前と色を設定するダイアログ。</summary>
internal sealed class CellDialog : Form
{
    public const string Title = "KT_Spaces - マスの設定";

    private sealed record Choice(string Label, Color? Color)
    {
        public override string ToString() => Label;
    }

    private static readonly Choice[] Presets =
    [
        new("なし(既定)", null),
        new("赤", Color.FromArgb(196, 43, 28)),
        new("橙", Color.FromArgb(202, 80, 16)),
        new("黄", Color.FromArgb(252, 225, 0)),
        new("緑", Color.FromArgb(16, 124, 16)),
        new("青緑", Color.FromArgb(0, 128, 128)),
        new("青", Color.FromArgb(0, 90, 158)),
        new("紫", Color.FromArgb(116, 77, 169)),
        new("桃", Color.FromArgb(227, 0, 140)),
    ];

    private readonly TextBox _name = new() { Width = 280, MaxLength = 40 };
    private readonly ComboBox _color = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed };

    public CellDialog(int number, string name, Color? color)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = Title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _name.Text = name;
        _color.Items.AddRange(Presets);
        _color.DrawItem += DrawColorItem;
        Select(color);

        var other = new Button { Text = "その他の色…", AutoSize = true };
        other.Click += (_, _) =>
        {
            using var picker = new ColorDialog { FullOpen = true, Color = SelectedColor ?? Color.Gray };
            if (picker.ShowDialog(this) == DialogResult.OK) Select(picker.Color);
        };
        var colorRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        colorRow.Controls.AddRange([_color, other]);

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, ok]);

        var panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(12) };
        panel.Controls.Add(new Label { Text = $"{number} 番のマスの名前(空欄で番号に戻す)", AutoSize = true });
        panel.Controls.Add(_name);
        panel.Controls.Add(new Label { Text = "色", AutoSize = true });
        panel.Controls.Add(colorRow);
        panel.Controls.Add(buttons);
        Controls.Add(panel);

        AcceptButton = ok;
        CancelButton = cancel;
        ResumeLayout(true);
    }

    public string EnteredName => _name.Text;

    public Color? SelectedColor => (_color.SelectedItem as Choice)?.Color;

    // 一覧に無い色は「指定色」として追加する。
    private void Select(Color? color)
    {
        var choice = _color.Items.Cast<Choice>().FirstOrDefault(c => c.Color?.ToArgb() == color?.ToArgb());
        if (choice is null)
        {
            choice = new Choice($"指定色 #{color!.Value.R:X2}{color.Value.G:X2}{color.Value.B:X2}", color);
            _color.Items.Add(choice);
        }
        _color.SelectedItem = choice;
    }

    private void DrawColorItem(object? sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0) return;
        var choice = (Choice)_color.Items[e.Index]!;
        var side = e.Bounds.Height - 4;
        var swatch = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 2, side, side);
        if (choice.Color is { } color)
        {
            using var brush = new SolidBrush(color);
            e.Graphics.FillRectangle(brush, swatch);
        }
        e.Graphics.DrawRectangle(Pens.Gray, swatch);
        TextRenderer.DrawText(e.Graphics, choice.Label, e.Font,
            new Rectangle(swatch.Right + 6, e.Bounds.Y, e.Bounds.Right - swatch.Right - 6, e.Bounds.Height),
            e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        e.DrawFocusRectangle();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        Native.SetForegroundWindow(Handle);
        _name.Focus();
        _name.SelectAll();
    }
}
