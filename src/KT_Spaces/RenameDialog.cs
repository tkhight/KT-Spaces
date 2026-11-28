namespace KT_Spaces;

/// <summary>マスの名前を入力する小さなダイアログ。空欄で OK すると番号表示に戻る。</summary>
internal sealed class RenameDialog : Form
{
    public const string Title = "KT_Spaces - 名前の変更";
    private readonly TextBox _input = new() { Width = 280, MaxLength = 40 };

    public RenameDialog(int number, string name)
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

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, ok]);
        var panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(12) };
        panel.Controls.Add(new Label { Text = $"{number} 番のマスの名前(空欄で番号に戻す)", AutoSize = true });
        panel.Controls.Add(_input);
        panel.Controls.Add(buttons);
        Controls.Add(panel);

        AcceptButton = ok;
        CancelButton = cancel;
        _input.Text = name;
        ResumeLayout(true);
    }

    public string EnteredName => _input.Text;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        Native.SetForegroundWindow(Handle);
        _input.Focus();
        _input.SelectAll();
    }
}
