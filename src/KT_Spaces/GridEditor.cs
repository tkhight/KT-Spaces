namespace KT_Spaces;

/// <summary>格子を編集する画面。操作はすぐに実際のデスクトップへ反映する。</summary>
public sealed class GridEditor : Form
{
    public const string Title = "KT_Spaces - 格子の編集";

    private static readonly (string Label, Color? Color)[] Presets =
    [
        ("なし", null),
        ("赤", Color.FromArgb(196, 43, 28)),
        ("橙", Color.FromArgb(202, 80, 16)),
        ("黄", Color.FromArgb(252, 225, 0)),
        ("緑", Color.FromArgb(16, 124, 16)),
        ("青緑", Color.FromArgb(0, 128, 128)),
        ("青", Color.FromArgb(0, 90, 158)),
        ("紫", Color.FromArgb(116, 77, 169)),
        ("桃", Color.FromArgb(227, 0, 140)),
    ];

    private readonly SpacesController _controller;
    private readonly RowRemovalConfirm _confirm = new();
    private readonly ToolTip _tips = new();
    private readonly Dictionary<Guid, Button> _cells = [];
    private readonly List<(Button Button, Guid[] Ids)> _removeRowButtons = [];
    private readonly List<(Button Button, Color? Color)> _swatches = [];

    private Panel _gridArea = null!;
    private Label _heading = null!, _message = null!;
    private TextBox _name = null!;
    private Button _otherColor = null!;
    private Font? _font;

    private Guid _selected;
    // 入力欄が表している対象と、読み込んだときの名前。変えていなければ書き戻さない。
    private Guid _nameId;
    private string _loadedName = "";
    private string _structure = "";

    public GridEditor(SpacesController controller)
    {
        _controller = controller;
        Text = Title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _controller.Sync();
        _selected = _controller.CurrentId;
    }

    // ツールウィンドウは全デスクトップに表示されるので、移動しても編集を続けられる。
    protected override CreateParams CreateParams
    {
        get
        {
            const int tool = 0x80;
            var p = base.CreateParams;
            p.ExStyle |= tool;
            return p;
        }
    }

    private int S(int value) => value * DeviceDpi / 96;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        BuildUi();
        if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        TakeFocus();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        BeginInvoke(() => Try(() =>
        {
            CommitName();
            BuildUi();
        }));
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Disarm();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Try(CommitName);
        base.OnFormClosing(e);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessDialogKey(keyData);
        // 入力途中の名前は取り消して閉じる。
        _name.Text = _loadedName;
        Close();
        return true;
    }

    /// <summary>指定のマスを編集対象にする。</summary>
    public void SelectCell(Guid id) => Act(() => _selected = id);

    /// <summary>画面の外(キー操作やタスクビュー)での変化を反映する。</summary>
    public void RefreshView()
    {
        if (_gridArea is null) return;
        var rows = _controller.Layout.Rows;
        if (_controller.Layout.Find(_selected) is null) _selected = _controller.CurrentId;

        var structure = string.Join("/", rows.Select(r => string.Join(",", r)));
        if (structure != _structure)
        {
            _structure = structure;
            _confirm.Reset();
            _message.Text = "";
            BuildGrid();
        }

        var current = _controller.CurrentId;
        var names = _controller.GetNames();
        var colors = _controller.Colors;
        foreach (var (id, button) in _cells)
        {
            var label = names.TryGetValue(id, out var name) ? name : _controller.Layout.NumberOf(id).ToString();
            button.Text = (id == current ? "● " : "") + label;
            Style(button, colors.TryGetValue(id, out var color) ? color : null, id == _selected);
        }

        _heading.Text = $"選択中: {_controller.Layout.NumberOf(_selected)} 番のマス";
        var selectedName = names.GetValueOrDefault(_selected, "");
        // 入力途中の文字は上書きしない。
        if (_nameId != _selected || (_name.Text == _loadedName && selectedName != _loadedName))
        {
            _nameId = _selected;
            _loadedName = selectedName;
            _name.Text = selectedName;
        }

        Color? selectedColor = colors.TryGetValue(_selected, out var value) ? value : null;
        var preset = false;
        foreach (var (button, color) in _swatches)
        {
            var chosen = color?.ToArgb() == selectedColor?.ToArgb();
            preset |= chosen;
            Style(button, color, chosen);
        }
        Style(_otherColor, preset ? null : selectedColor, !preset);
        ShowConfirm();
    }

    private void BuildUi()
    {
        SuspendLayout();
        foreach (var control in Controls.Cast<Control>().ToList()) control.Dispose();
        _font?.Dispose();
        _font = new Font("Yu Gothic UI", S(14), GraphicsUnit.Pixel);
        Font = _font;

        var root = Flow(FlowDirection.TopDown);
        root.Padding = new Padding(S(12));
        _gridArea = new Panel { AutoScroll = true, Margin = Padding.Empty };
        _heading = new Label { AutoSize = true, Margin = new Padding(S(3), S(12), S(3), S(6)) };

        var nameRow = Flow(FlowDirection.LeftToRight);
        _name = new TextBox { Name = "name", Width = S(300), MaxLength = 40, PlaceholderText = "空欄なら番号を表示" };
        _name.Enter += (_, _) => Disarm();
        _name.TextChanged += (_, _) => { if (_name.Focused) Disarm(); };
        _name.Leave += (_, _) => Try(() => { CommitName(); RefreshView(); });
        _name.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Act(() => { });
        };
        nameRow.Controls.AddRange([Caption("名前"), _name]);

        var colorRow = Flow(FlowDirection.LeftToRight);
        colorRow.Controls.Add(Caption("色"));
        _swatches.Clear();
        foreach (var (label, color) in Presets)
        {
            var swatch = NewButton($"color:{label}", color is null ? "無" : "", () => _controller.SetColor(_selected, color));
            swatch.Size = new Size(S(30), S(30));
            swatch.AccessibleName = label;
            _tips.SetToolTip(swatch, label);
            _swatches.Add((swatch, color));
            colorRow.Controls.Add(swatch);
        }
        _otherColor = NewButton("color:other", "その他…", PickColor);
        _otherColor.Size = new Size(S(80), S(30));
        colorRow.Controls.Add(_otherColor);

        var actions = Flow(FlowDirection.LeftToRight);
        actions.Margin = new Padding(0, S(8), 0, 0);
        var go = NewButton("go", "このマスへ移動", () =>
        {
            _controller.GoTo(_selected);
            TakeFocus();
        });
        var remove = NewButton("remove", "このマスを削除", RemoveSelected);
        remove.ForeColor = Color.Firebrick;
        go.Size = remove.Size = new Size(S(140), S(32));
        actions.Controls.AddRange([go, remove]);

        _message = new Label { Name = "message", AutoSize = true, Margin = new Padding(S(3), S(8), S(3), 0), MinimumSize = new Size(0, S(22)) };

        root.Controls.AddRange([_gridArea, _heading, nameRow, colorRow, actions, _message]);
        // 余白をクリックしても、確認待ちは解除する。
        foreach (var control in new Control[] { root, _gridArea, _heading, nameRow, colorRow, actions })
            control.Click += (_, _) => Disarm();
        Controls.Add(root);

        _structure = "";
        _nameId = Guid.Empty;
        ResumeLayout(true);
        RefreshView();
    }

    private void BuildGrid()
    {
        var old = _gridArea.Controls.Cast<Control>().ToList();
        _gridArea.Controls.Clear();
        // 押されたボタン自身を含むので、クリックの処理が終わってから破棄する。
        if (old.Count > 0) BeginInvoke(() => old.ForEach(c => c.Dispose()));
        _cells.Clear();
        _removeRowButtons.Clear();

        var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Margin = Padding.Empty };
        table.Click += (_, _) => Disarm();
        var rows = _controller.Layout.Rows;
        for (var r = 0; r < rows.Count; r++)
        {
            var ids = rows[r].ToArray();
            var line = Flow(FlowDirection.LeftToRight);
            line.Click += (_, _) => Disarm();
            foreach (var id in ids)
            {
                var cell = NewButton($"cell:{id}", "", () => _selected = id);
                cell.Size = new Size(S(104), S(48));
                cell.AutoEllipsis = true;
                _cells[id] = cell;
                line.Controls.Add(cell);
            }
            var add = NewButton($"add:{r}", "＋", () =>
            {
                if (_controller.AddCell(ids[0]) is { } added) _selected = added;
            });
            add.Size = new Size(S(48), S(48));
            add.AccessibleName = $"{r + 1} 行目にマスを追加";
            _tips.SetToolTip(add, add.AccessibleName);
            line.Controls.Add(add);

            // 行の削除だけは、確認待ちを解除せずに処理する。
            var removeRow = new Button
            {
                Name = $"removeRow:{r}", Size = new Size(S(124), S(32)), Anchor = AnchorStyles.Right,
                Margin = new Padding(S(20), 0, S(3), 0),
            };
            removeRow.Click += (_, _) => PressRemoveRow(ids);
            _removeRowButtons.Add((removeRow, ids));

            table.Controls.Add(line, 0, r);
            table.Controls.Add(removeRow, 1, r);
        }
        var addRow = NewButton("addRow", "＋ 行を追加", () => _selected = _controller.AddRowAtBottom());
        addRow.Size = new Size(S(140), S(32));
        table.Controls.Add(addRow, 0, rows.Count);

        _gridArea.Controls.Add(table);
        // 大きくなりすぎる場合はスクロールする。
        var area = Screen.FromControl(this).WorkingArea;
        var wanted = table.GetPreferredSize(Size.Empty);
        var max = new Size(area.Width * 8 / 10, area.Height / 2);
        var width = Math.Min(wanted.Width + (wanted.Height > max.Height ? SystemInformation.VerticalScrollBarWidth : 0), max.Width);
        var height = Math.Min(wanted.Height + (wanted.Width > max.Width ? SystemInformation.HorizontalScrollBarHeight : 0), max.Height);
        _gridArea.Size = new Size(width, height);
    }

    private void PressRemoveRow(Guid[] ids) => Try(() =>
    {
        CommitName();
        _controller.Sync();
        _message.Text = "";
        if (_controller.Layout.Rows.Count <= 1)
        {
            _message.Text = "最後の行は削除できません";
        }
        else if (_confirm.Press(ids))
        {
            _controller.Remove(ids);
            TakeFocus();
        }
        RefreshView();
    });

    // 確認待ちの表示。
    private void ShowConfirm()
    {
        foreach (var (button, ids) in _removeRowButtons)
        {
            var armed = _confirm.Armed.SequenceEqual(ids);
            button.Text = armed ? "もう一度で削除" : "行を削除";
            button.ForeColor = armed ? Color.Firebrick : SystemColors.ControlText;
        }
        if (_confirm.Armed.Count > 0)
            _message.Text = $"この行の {_confirm.Armed.Count} マスを削除します。もう一度押すと削除します";
    }

    private void Disarm()
    {
        if (_confirm.Armed.Count == 0) return;
        _confirm.Reset();
        _message.Text = "";
        ShowConfirm();
    }

    private void RemoveSelected()
    {
        if (!_controller.Remove([_selected]))
        {
            _message.Text = "最後のマスは削除できません";
            return;
        }
        _selected = _controller.CurrentId;
        TakeFocus();
    }

    private void PickColor()
    {
        var id = _selected;
        using var picker = new ColorDialog { FullOpen = true, Color = _controller.Colors.TryGetValue(id, out var c) ? c : Color.Gray };
        if (picker.ShowDialog(this) == DialogResult.OK) _controller.SetColor(id, picker.Color);
    }

    private void CommitName()
    {
        if (_name is null || _nameId == Guid.Empty || _name.Text == _loadedName) return;
        _controller.SetName(_nameId, _name.Text);
        _loadedName = _name.Text = _controller.GetName(_nameId);
    }

    // 行の削除以外の操作。確認待ちを解除し、入力中の名前を反映してから実行する。
    private void Act(Action action) => Try(() =>
    {
        Disarm();
        CommitName();
        _controller.Sync();
        if (_message is not null) _message.Text = "";
        action();
        RefreshView();
    });

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            if (_message is not null) _message.Text = e.Message;
        }
    }

    // デスクトップを切り替えると他のウィンドウにフォーカスが移るので、戻す。
    private void TakeFocus()
    {
        Activate();
        Native.SetForegroundWindow(Handle);
    }

    private Button NewButton(string name, string text, Action action)
    {
        var button = new Button { Name = name, Text = text, UseMnemonic = false };
        button.Click += (_, _) => Act(action);
        return button;
    }

    private static FlowLayoutPanel Flow(FlowDirection direction) => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = direction, WrapContents = false, Margin = Padding.Empty,
    };

    private Label Caption(string text) => new()
    {
        Text = text, Width = S(44), Height = S(30), TextAlign = ContentAlignment.MiddleLeft,
    };

    private void Style(Button button, Color? color, bool selected)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = color ?? SystemColors.ControlLight;
        button.ForeColor = color is { } c && MapRenderer.TextBrush(c) == Brushes.White ? Color.White : Color.Black;
        button.FlatAppearance.BorderColor = selected ? SystemColors.ControlText : SystemColors.ControlDark;
        button.FlatAppearance.BorderSize = selected ? S(3) : 1;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _tips.Dispose();
        _font?.Dispose();
    }
}
