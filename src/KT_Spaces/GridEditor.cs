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
    private readonly Dictionary<Guid, TileButton> _cells = [];
    private readonly List<(TileButton Button, Guid[] Ids)> _removeRowButtons = [];
    private readonly List<(TileButton Button, Color? Color)> _swatches = [];
    private Theme _theme = Theme.Get();

    private Panel _gridArea = null!;
    private Label _heading = null!, _message = null!;
    private TextBox _name = null!;
    private TileButton _otherColor = null!;
    private CardPanel _card = null!;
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

    /// <summary>配色を指定する(見本の書き出し用)。null は Windows の設定に合わせる。</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool? DarkOverride { get; set; }

    /// <summary>地図の表示の設定。指定が無ければ、設定欄を出さない。</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<MapDisplay>? MapSettings { get; set; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<MapDisplay>? SaveMapSettings { get; set; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? PreviewMap { get; set; }

    /// <summary>端でループする設定。指定が無ければ、切り替えを出さない。</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<bool>? LoopSetting { get; set; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<bool>? SaveLoop { get; set; }

    /// <summary>別のマスの通知を隠す設定。指定が無ければ、切り替えを出さない。</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<bool>? HideAlertsSetting { get; set; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<bool>? SaveHideAlerts { get; set; }

    // 開いている間に Windows の配色が変わったら、作り直す。
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int settingChange = 0x001A;
        if (m.Msg == settingChange && _gridArea is not null && Theme.Get(DarkOverride) != _theme) Rebuild();
    }

    private void Rebuild() => BeginInvoke(() => Try(() =>
    {
        CommitName();
        BuildUi();
    }));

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
        Rebuild();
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
            var number = _controller.Layout.NumberOf(id).ToString();
            var named = names.TryGetValue(id, out var name);
            button.Text = named ? name : number;
            button.Number = named ? number : "";
            button.IsCurrent = id == current;
            button.AccessibleName = $"{number} 番 {name}{(id == current ? "(現在地)" : "")}";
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
        _theme = Theme.Get(DarkOverride);
        BackColor = _theme.Window;
        ForeColor = _theme.Text;
        _theme.ApplyToWindow(Handle);

        var root = Flow(FlowDirection.TopDown);
        root.Padding = new Padding(S(16), S(12), S(16), S(12));
        _gridArea = new Panel { AutoScroll = true, Margin = Padding.Empty };
        _card = new CardPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, BackColor = _theme.Card, Padding = new Padding(S(14), S(10), S(14), S(14)),
            Margin = new Padding(0, S(12), 0, 0),
        };
        _heading = new Label { AutoSize = true, ForeColor = _theme.SubText, Margin = new Padding(S(3), 0, S(3), S(8)) };

        var nameRow = Flow(FlowDirection.LeftToRight);
        _name = new TextBox
        {
            Name = "name", Width = S(346), MaxLength = 40, PlaceholderText = "空欄なら番号を表示",
            BorderStyle = BorderStyle.FixedSingle, BackColor = _theme.Field, ForeColor = _theme.Text,
        };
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
        colorRow.Margin = new Padding(0, S(8), 0, 0);
        colorRow.Controls.Add(Caption("色"));
        _swatches.Clear();
        foreach (var (label, color) in Presets)
        {
            var swatch = NewButton($"color:{label}", "", () => _controller.SetColor(_selected, color), TileKind.Swatch);
            swatch.Size = new Size(S(32), S(32));
            swatch.Margin = new Padding(S(1));
            swatch.AccessibleName = label;
            _tips.SetToolTip(swatch, label);
            _swatches.Add((swatch, color));
            colorRow.Controls.Add(swatch);
        }
        _otherColor = NewButton("color:other", "…", PickColor, TileKind.Swatch);
        _otherColor.Size = new Size(S(32), S(32));
        _otherColor.Margin = new Padding(S(1));
        _otherColor.AccessibleName = "その他の色";
        _tips.SetToolTip(_otherColor, "その他の色");
        colorRow.Controls.Add(_otherColor);

        var actions = Flow(FlowDirection.LeftToRight);
        actions.Margin = new Padding(0, S(14), 0, 0);
        var go = NewButton("go", "このマスへ移動", () =>
        {
            _controller.GoTo(_selected);
            TakeFocus();
        }, TileKind.Primary);
        var remove = NewButton("remove", "このマスを削除", RemoveSelected, TileKind.Danger);
        remove.BackColor = _theme.Window;
        go.Size = remove.Size = new Size(S(140), S(32));
        actions.Controls.AddRange([go, remove]);

        _message = new Label
        {
            Name = "message", AutoSize = true, ForeColor = _theme.SubText,
            Margin = new Padding(S(3), S(8), S(3), 0), MinimumSize = new Size(0, S(22)),
        };

        _card.Controls.AddRange([_heading, nameRow, colorRow, actions]);
        root.Controls.AddRange([_gridArea, _card, _message]);
        if (LoopSetting is not null)
            root.Controls.Add(BuildCheckBox("loop", "端でループする(反対側の端へ移動)", LoopSetting(), v => SaveLoop?.Invoke(v)));
        if (HideAlertsSetting is not null)
            root.Controls.Add(BuildCheckBox("hideAlerts", "別のマスの通知(オレンジ色のボタン)をタスクバーに出さない",
                HideAlertsSetting(), v => SaveHideAlerts?.Invoke(v)));
        if (MapSettings is not null) root.Controls.AddRange(BuildMapRows(MapSettings()));
        // 余白をクリックしても、確認待ちは解除する。
        foreach (var control in new Control[] { root, _gridArea, _card, _heading, nameRow, colorRow, actions })
            control.Click += (_, _) => Disarm();
        Controls.Add(root);

        _structure = "";
        _nameId = Guid.Empty;
        ResumeLayout(true);
        RefreshView();
    }

    private CheckBox BuildCheckBox(string name, string text, bool value, Action<bool> save)
    {
        var box = new CheckBox
        {
            Name = name, Text = text, AutoSize = true, Checked = value,
            Margin = new Padding(S(3), S(6), 0, 0),
        };
        box.CheckedChanged += (_, _) => Try(() =>
        {
            Disarm();
            save(box.Checked);
        });
        box.Enter += (_, _) => Disarm();
        return box;
    }

    private static readonly string[] PositionNames = ["左上", "上", "右上", "左", "中央", "右", "左下", "下", "右下"];

    // 地図の表示の設定。変えるとすぐに保存する。
    private Control[] BuildMapRows(MapDisplay display)
    {
        var row = Flow(FlowDirection.LeftToRight);
        row.Margin = new Padding(0, S(6), 0, 0);
        row.Click += (_, _) => Disarm();

        NumericUpDown Seconds(string name, int milliseconds, int max) => new()
        {
            Name = name, DecimalPlaces = 1, Increment = 0.1m, Maximum = max, Width = S(64),
            Value = Math.Clamp(milliseconds / 1000m, 0, max),
            BorderStyle = BorderStyle.FixedSingle, BackColor = _theme.Field, ForeColor = _theme.Text,
        };
        Label Text(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(S(3), S(6), S(3), 0) };

        var show = Seconds("mapShow", display.Show, 10);
        var fade = Seconds("mapFade", display.Fade, 5);
        var position = display.Position;
        void Save() => Try(() =>
        {
            Disarm();
            SaveMapSettings?.Invoke(new MapDisplay((int)(show.Value * 1000), (int)(fade.Value * 1000), position));
        });
        show.ValueChanged += (_, _) => Save();
        fade.ValueChanged += (_, _) => Save();
        show.Enter += (_, _) => Disarm();
        fade.Enter += (_, _) => Disarm();

        var preview = NewButton("mapPreview", "試す", () => PreviewMap?.Invoke(), TileKind.Normal);
        preview.Size = new Size(S(64), S(30));
        preview.BackColor = _theme.Window;
        preview.Margin = new Padding(S(10), 0, 0, 0);

        row.Controls.AddRange([Text("地図の表示"), show, Text("秒"), Text("フェードアウト"), fade, Text("秒"), preview]);

        // 位置は、画面に見立てた 3×3 のボタンで選ぶ。
        var positionRow = Flow(FlowDirection.LeftToRight);
        positionRow.Margin = new Padding(0, S(8), 0, 0);
        positionRow.Click += (_, _) => Disarm();
        var picker = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Margin = new Padding(S(8), 0, S(8), 0) };
        var current = new Label { Name = "mapPositionName", AutoSize = true, ForeColor = _theme.SubText, Margin = new Padding(0, S(22), 0, 0) };
        var buttons = new List<TileButton>();
        void ShowPosition()
        {
            for (var i = 0; i < buttons.Count; i++)
            {
                var chosen = i == (int)position;
                buttons[i].Kind = chosen ? TileKind.Primary : TileKind.Normal;
                buttons[i].AccessibleName = PositionNames[i] + (chosen ? "(選択中)" : "");
                buttons[i].Invalidate();
            }
            current.Text = PositionNames[(int)position];
        }
        foreach (var value in Enum.GetValues<MapPosition>())
        {
            var button = NewButton($"mapPosition:{value}", "", () =>
            {
                position = value;
                ShowPosition();
                Save();
            }, TileKind.Normal);
            button.Size = new Size(S(32), S(22));
            button.Margin = new Padding(S(1));
            _tips.SetToolTip(button, PositionNames[(int)value]);
            buttons.Add(button);
            picker.Controls.Add(button, (int)value % 3, (int)value / 3);
        }
        ShowPosition();
        positionRow.Controls.AddRange([Text("地図の位置"), picker, current]);
        return [row, positionRow];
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
                var cell = NewButton($"cell:{id}", "", () => _selected = id, TileKind.Cell);
                cell.Size = new Size(S(112), S(68));
                cell.Margin = new Padding(0, S(1), S(2), S(1));
                _cells[id] = cell;
                line.Controls.Add(cell);
            }
            var add = NewButton($"add:{r}", "＋", () =>
            {
                if (_controller.AddCell(ids[0]) is { } added) _selected = added;
            }, TileKind.Add);
            add.Size = new Size(S(52), S(68));
            add.Margin = new Padding(0, S(1), 0, S(1));
            add.AccessibleName = $"{r + 1} 行目にマスを追加";
            _tips.SetToolTip(add, add.AccessibleName);
            line.Controls.Add(add);

            // 行の削除だけは、確認待ちを解除せずに処理する。
            var removeRow = new TileButton
            {
                Name = $"removeRow:{r}", Size = new Size(S(124), S(32)), Anchor = AnchorStyles.Right,
                Margin = new Padding(S(20), 0, 0, 0), Theme = _theme, BackColor = _theme.Window,
            };
            removeRow.Click += (_, _) => PressRemoveRow(ids);
            _removeRowButtons.Add((removeRow, ids));

            table.Controls.Add(line, 0, r);
            table.Controls.Add(removeRow, 1, r);
        }
        var addRow = NewButton("addRow", "＋ 行を追加", () => _selected = _controller.AddRowAtBottom(), TileKind.Add);
        addRow.Size = new Size(S(160), S(44));
        addRow.Margin = new Padding(0, S(4), 0, 0);
        table.Controls.Add(addRow, 0, rows.Count);

        _gridArea.Controls.Add(table);
        // 大きくなりすぎる場合はスクロールする。
        var area = Screen.FromControl(this).WorkingArea;
        var wanted = table.GetPreferredSize(Size.Empty);
        var max = new Size(area.Width * 8 / 10, area.Height / 2);
        var width = Math.Min(wanted.Width + (wanted.Height > max.Height ? SystemInformation.VerticalScrollBarWidth : 0), max.Width);
        var height = Math.Min(wanted.Height + (wanted.Width > max.Width ? SystemInformation.HorizontalScrollBarHeight : 0), max.Height);
        _gridArea.Size = new Size(width, height);
        // 下の設定欄は、格子と同じ幅まで広げる。
        _card.MinimumSize = new Size(width, 0);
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
            // 確認待ちは、赤い面にする。
            button.Kind = armed ? TileKind.Danger : TileKind.Normal;
            button.BackColor = armed ? _theme.DangerFill : _theme.Window;
            button.Invalidate();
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

    private TileButton NewButton(string name, string text, Action action, TileKind kind)
    {
        var button = new TileButton { Name = name, Text = text, Kind = kind, Theme = _theme };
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

    private static void Style(TileButton button, Color? color, bool selected)
    {
        button.TileColor = color;
        button.Selected = selected;
        button.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _tips.Dispose();
        _font?.Dispose();
    }
}
