using KT_Spaces;

// 引数なし : 単体テスト(画面は変化しない)
// --probe  : 実際の仮想デスクトップを読むだけ(画面は変化しない)
// --live   : 実際にデスクトップを追加・切り替え・削除する(画面が一瞬切り替わる)
// --render <png> : 地図の見本を画像に書き出す(画面は変化しない)
// --render-icon <png> : アイコンの見本を画像に書き出す(画面は変化しない)
// --make-icon <ico> : アプリのアイコン(src/KT_Spaces/app.ico)を作り直す
// --render-editor <png> : 編集画面の見本を画像に書き出す(偽のデスクトップ。画面は変化しない)

var failures = 0;
void Check(bool ok, string name)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
    if (!ok) failures++;
}

var thread = new Thread(() =>
{
    if (args.Contains("--probe")) Probe();
    else if (args.Contains("--live")) Live();
    else if (args is ["--render", var path]) Render(path);
    else if (args is ["--render-icon", var iconPreview]) RenderIcon(iconPreview);
    else if (args is ["--make-icon", var iconPath]) IconRenderer.SaveAppIcon(iconPath);
    else if (args is ["--render-editor", var editorPath]) RenderEditor(editorPath);
    else Unit();
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
Console.WriteLine(failures == 0 ? "ALL PASS" : $"{failures} FAILED");
return failures == 0 ? 0 : 1;

void Unit()
{
    var g = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
    Guid a = g[0], b = g[1], c = g[2], d = g[3], e = g[4], f = g[5], x = g[6];
    GridLayout Sample() => new([[a, b], [c, d, e, f]]);
    bool Is(GridLayout layout, params Guid[][] rows) =>
        layout.Rows.Count == rows.Length && layout.Rows.Zip(rows).All(p => p.First.SequenceEqual(p.Second));

    var s = Sample();
    Check(s.Neighbor(a, Direction.Right) == b && s.Neighbor(b, Direction.Left) == a, "左右の移動");
    Check(s.Neighbor(b, Direction.Right) is null && s.Neighbor(a, Direction.Left) is null, "左右の端では動かない");
    Check(s.Neighbor(b, Direction.Down) == d && s.Neighbor(d, Direction.Up) == b, "同じ列への上下移動");
    Check(s.Neighbor(e, Direction.Up) == b && s.Neighbor(f, Direction.Up) == b, "真上が無ければ上の行の右端");
    Check(s.Neighbor(a, Direction.Up) is null && s.Neighbor(c, Direction.Down) is null, "上下の端では動かない");

    s = Sample();
    s.AddToRow(a, x);
    Check(Is(s, [a, b, x], [c, d, e, f]), "今の行の右端に追加");
    s = Sample();
    s.AddRowBelow(b, x);
    Check(Is(s, [a, b], [x], [c, d, e, f]), "下に行を追加");

    s = Sample();
    Check(s.Fallback(b) == a && s.Fallback(c) == d, "削除の移り先は左、無ければ右");
    Check(new GridLayout([[a], [b]]).Fallback(b) == a, "行に 1 マスだけなら上の行へ");
    Check(new GridLayout([[a]]).Fallback(a) is null, "最後の 1 マスは削除しない");

    s = new GridLayout();
    Check(s.Sync([a, b, c]) && Is(s, [a, b, c]), "初回は 1 行に並べる");
    s = Sample();
    Check(!s.Sync([a, b, c, d, e, f]) && Is(s, [a, b], [c, d, e, f]), "並びが同じなら変化なし");
    Check(s.Sync([f, a, b, c, d, e]) && Is(s, [f, a], [b, c, d, e]), "タスクビューの並び替えに合わせて、行のマス数を保って詰め直す");
    s = Sample();
    Check(s.Sync([x, a, b, c, d, e, f]) && Is(s, [x, a], [b, c, d, e, f]), "途中に増えた分は順番どおりに置き、最後の行が伸びる");
    s = Sample();
    Check(s.Sync([c, d, e, f, x]) && Is(s, [c, d, e, f, x]), "削除されたマスと空の行を除き、追加分は末尾へ");

    // 端でのループ
    s = Sample();
    Check(s.Neighbor(b, Direction.Right, true) == a && s.Neighbor(a, Direction.Left, true) == b &&
        s.Neighbor(f, Direction.Right, true) == c && s.Neighbor(c, Direction.Left, true) == f, "ループ: 左右は同じ行の反対の端へ");
    Check(s.Neighbor(c, Direction.Down, true) == a && s.Neighbor(a, Direction.Up, true) == c &&
        s.Neighbor(e, Direction.Down, true) == b && s.Neighbor(b, Direction.Up, true) == d, "ループ: 上下は反対の端の行へ。列が無ければ右端");
    Check(s.Neighbor(a, Direction.Right, true) == b && s.Neighbor(b, Direction.Down, true) == d, "ループ: 端でなければ今までどおり");
    var single = new GridLayout([[a]]);
    Check(Enum.GetValues<Direction>().All(direction => single.Neighbor(a, direction, true) is null) &&
        new GridLayout([[a, b]]).Neighbor(a, Direction.Up, true) is null &&
        new GridLayout([[a], [b]]).Neighbor(a, Direction.Left, true) is null, "ループ: 移る先が自分だけなら動かない");
    Check(s.Fallback(a) == b && s.Fallback(c) == d, "削除の移り先はループしない");
    var loopFake = new FakeDesktops(a, b, c);
    var looping = new SpacesController(loopFake, new GridLayout([[a, b], [c]]), _ => { });
    looping.Move(Direction.Left, false);
    var stayed = loopFake.CurrentId == a;
    looping.Loop = true;
    looping.Move(Direction.Left, false);
    var wrapped = loopFake.CurrentId == b;
    looping.Move(Direction.Right, true);
    Check(stayed && wrapped && loopFake.CurrentId == a && loopFake.Carried == 1, "設定したときだけループする(ウィンドウを連れた移動も)");

    // 番号と名前
    s = Sample();
    var noNames = new Dictionary<Guid, string>();
    string Labels(GridLayout layout, IReadOnlyDictionary<Guid, string> names) =>
        string.Join("/", layout.ToMap(a, names).Select(r => string.Join(",", r.Select(cell => cell.Label))));
    Check(Labels(s, noNames) == "1,2/3,4,5,6", "左上から行ごとに番号を振る");
    s.AddToRow(a, x);
    Check(Labels(s, noNames) == "1,2,3/4,5,6,7" && s.NumberOf(x) == 3 && s.NumberOf(c) == 4, "追加すると番号を振り直す");
    Check(Labels(s, new Dictionary<Guid, string> { [b] = "メール" }) == "1,メール,3/4,5,6,7", "名前があれば番号の代わりに表示する");
    var numbered = s.ToMap(a, new Dictionary<Guid, string> { [b] = "メール" })[0];
    Check(numbered[1].Number == "2" && numbered[0].Number == "", "名前を付けたマスだけ、左上の番号を持つ");

    var nameFake = new FakeDesktops(a, b, c);
    var colorSaves = 0;
    var named = new SpacesController(nameFake, new GridLayout(), _ => { }, null, _ => colorSaves++);
    named.SetName(b, "  作業  ");
    named.SetName(x, "存在しない");
    Check(nameFake.GetName(b) == "作業" && named.GetNames().Count == 1, "名前は前後の空白を除いてデスクトップに設定する");
    nameFake.SetName(c, "タスクビューで変更");
    Check(named.GetNames()[c] == "タスクビューで変更", "タスクビューで付けた名前を読み直す");
    named.SetName(c, " ");
    Check(nameFake.GetName(c) == "" && !named.GetNames().ContainsKey(c), "空欄で番号に戻す");
    named.ImportNames(new Dictionary<Guid, string> { [b] = "古い名前", [c] = "資料", [x] = "存在しない" });
    Check(nameFake.GetName(b) == "作業" && nameFake.GetName(c) == "資料", "旧版の名前は未設定のマスだけに移す");

    named.SetColor(b, Color.Red);
    named.SetColor(c, Color.Yellow);
    named.SetColor(x, Color.Red);
    Check(named.Colors.Count == 2 && colorSaves == 2, "色を設定して保存する");
    var map = named.Layout.ToMap(a, named.GetNames(), named.Colors);
    Check(map[0][0].Color is null && map[0][1].Color == Color.Red && map[0][2].Color == Color.Yellow, "地図にマスの色を反映する");
    Check(MapRenderer.TextBrush(Color.Yellow) == Brushes.Black && MapRenderer.TextBrush(Color.Blue) == Brushes.White,
        "明るい色には黒文字、暗い色には白文字");
    named.SetColor(c, null);
    Check(!named.Colors.ContainsKey(c), "色を既定に戻す");
    nameFake.Switch(b);
    named.RemoveCurrent();
    Check(!named.Colors.ContainsKey(b), "削除したマスの色は消す");
    named.SetColor(c, Color.Red);
    nameFake.Ids.Clear();
    named.Sync();
    Check(named.Colors.ContainsKey(c), "一覧が空で返っても色を消さない");
    nameFake.Ids.Add(a);
    named.Sync();
    Check(named.Colors.Count == 0, "外で削除されたマスの色も消す");
    // 保存と読み込み
    var folder = Path.Combine(Path.GetTempPath(), "KT_Spaces_test_" + Guid.NewGuid().ToString("N"));
    try
    {
        var storage = new Storage(folder);
        storage.SaveLayout(Sample());
        Check(Is(storage.LoadLayout(), [a, b], [c, d, e, f]), "配置を保存して読み込める");
        storage.SaveColors(new Dictionary<Guid, Color> { [a] = Color.FromArgb(1, 2, 3) });
        Check(storage.LoadColors()[a] == Color.FromArgb(1, 2, 3) && File.ReadAllText(storage.ColorsPath).Contains("#010203"),
            "色を保存して読み込める");
        File.WriteAllText(storage.ColorsPath, $"{{ \"{a}\": \"red\", \"{b}\": null }}");
        Check(storage.LoadColors().Count == 0, "読めない色の指定は無視する");
        File.WriteAllText(storage.NamesPath, $"{{ \"{a}\": \"作業\" }}");
        var old = storage.LoadOldNames();
        storage.FinishNameImport();
        Check(old[a] == "作業" && storage.LoadOldNames().Count == 0 && File.Exists(storage.NamesPath + ".imported"),
            "旧版の名前ファイルは一度だけ読む");
        File.WriteAllText(storage.LayoutPath, "{ こわれた");
        Check(storage.LoadLayout().Rows.Count == 0 && File.Exists(storage.LayoutPath + ".bak") && storage.Warnings.Count == 1,
            "壊れた配置は退避して空にする");
        Check(storage.LoadSettings().Hotkeys.Count == Settings.DefaultHotkeys.Count && File.Exists(storage.SettingsPath),
            "設定ファイルを既定値で作る");
        File.WriteAllText(storage.SettingsPath, "{ \"Hotkeys\": { \"Remove\": \"\" } }");
        var loaded = storage.LoadSettings();
        Check(loaded.Hotkeys["Remove"] == "" && loaded.Hotkeys["MoveUp"] == "Ctrl+Alt+Win+Up", "無効指定は残し、不足分は既定値");
        Check(loaded.MapMilliseconds == 900 && loaded.MapFadeMilliseconds == 300, "地図の時間が無ければ既定値");
        loaded.MapMilliseconds = 1500;
        loaded.MapFadeMilliseconds = 0;
        loaded.MapPosition = "Top";
        Check(!loaded.Loop, "ループは既定でしない");
        Check(!loaded.HideOtherDesktopAlerts, "通知を隠すのは既定でしない");
        loaded.HideOtherDesktopAlerts = true;
        loaded.Loop = true;
        storage.SaveSettings(loaded);
        var saved2 = storage.LoadSettings();
        Check(saved2.HideOtherDesktopAlerts && saved2.Loop && saved2.GetMapDisplay() == new MapDisplay(1500, 0, MapPosition.Top) && saved2.Hotkeys["Remove"] == "",
            "地図の時間を保存し、他の項目は残す");
    }
    finally { Directory.Delete(folder, recursive: true); }

    Check(MapRenderer.FadeOpacity(0, 300) == MapRenderer.Opacity && MapRenderer.FadeOpacity(150, 300) == MapRenderer.Opacity / 2 &&
        MapRenderer.FadeOpacity(300, 300) == 0 && MapRenderer.FadeOpacity(500, 300) == 0 && MapRenderer.FadeOpacity(0, 0) == 0,
        "地図は指定の時間で薄くなって消える");

    var area = new Rectangle(100, 50, 1000, 600);
    var size = new Size(200, 100);
    Point At(MapPosition p) => MapRenderer.Place(area, size, p, 24);
    Check(At(MapPosition.Center) == new Point(500, 300) && At(MapPosition.TopLeft) == new Point(124, 74) &&
        At(MapPosition.BottomRight) == new Point(876, 526) && At(MapPosition.Top) == new Point(500, 74) &&
        At(MapPosition.Left) == new Point(124, 300), "指定の位置に地図を置く");
    Check(Enum.GetValues<MapPosition>().All(p => area.Contains(new Rectangle(MapRenderer.Place(area, new Size(990, 590), p, 24), new Size(990, 590)))),
        "大きい地図も画面からはみ出さない");
    Check(new Settings { MapPosition = "bottomright" }.GetMapDisplay().Position == MapPosition.BottomRight &&
        new[] { "どこか", "99", "", null }.All(t => new Settings { MapPosition = t! }.GetMapDisplay().Position == MapPosition.Center),
        "読めない位置の指定は中央にする");

    foreach (var iconSize in new[] { 16, 24, 32 })
    {
        using var one = IconRenderer.DrawNumber(1, iconSize);
        using var two = IconRenderer.DrawNumber(2, iconSize);
        using var many = IconRenderer.DrawNumber(150, iconSize);
        using var max = IconRenderer.DrawNumber(99, iconSize);
        var pixels = Enumerable.Range(0, iconSize * iconSize).Select(i => new Point(i % iconSize, i / iconSize)).ToList();
        bool Same(Bitmap left, Bitmap right) => pixels.All(p => left.GetPixel(p.X, p.Y) == right.GetPixel(p.X, p.Y));
        Check(one.GetPixel(iconSize / 2, 1).ToArgb() == IconRenderer.Accent.ToArgb() && one.GetPixel(0, 0).A < 128 &&
            !Same(one, two) && Same(many, max), $"通知領域のアイコンは番号ごとに変わる({iconSize}px)");
    }
    var icoPath = Path.Combine(Path.GetTempPath(), $"KT_Spaces_{Guid.NewGuid():N}.ico");
    try
    {
        IconRenderer.SaveAppIcon(icoPath);
        using var large = new Icon(icoPath, 32, 32);
        Check(BitConverter.ToInt16(File.ReadAllBytes(icoPath), 4) == 9 && large.Width == 32, "アプリのアイコンは複数のサイズを持つ");
    }
    finally { File.Delete(icoPath); }

    Check(Settings.DefaultHotkeys.Values.All(t => Hotkey.TryParse(t, out _)), "既定のキーはすべて解釈できる");
    Check(Hotkey.TryParse("ctrl+Win+left", out var k) && k == new Hotkey(Hotkey.Control | Hotkey.Win, Keys.Left), "大文字小文字を区別しない");
    Check(new[] { "", "Left", "Ctrl+", "Ctrl+Foo", "Ctrl+A+B", "Ctrl+1", "Ctrl+A,B" }.All(t => !Hotkey.TryParse(t, out _)), "不正なキー指定を拒否");

    // 操作の流れ(偽のデスクトップ)
    var fake = new FakeDesktops(a, b);
    var saved = 0;
    var controller = new SpacesController(fake, new GridLayout(), _ => saved++);
    controller.AddRowBelow();
    var added = fake.CurrentId;
    Check(Is(controller.Layout, [a, b], [added]) && added != a && saved >= 2, "行を追加すると新しいマスへ移る");
    controller.Move(Direction.Up, false);
    Check(fake.CurrentId == a, "上へ移動できる");
    controller.Move(Direction.Right, true);
    Check(fake.CurrentId == b && fake.Carried == 1, "ウィンドウを連れて移動する");
    controller.RemoveCurrent();
    Check(fake.CurrentId == a && Is(controller.Layout, [a], [added]) && !fake.GetIds().Contains(b), "削除すると左のマスへ移る");
    fake.Ids.Clear();
    controller.Sync();
    Check(Is(controller.Layout, [a], [added]), "一覧が空で返っても配置を消さない");

    // 編集画面から使う操作
    fake = new FakeDesktops(a, b, c);
    controller = new SpacesController(fake, new GridLayout([[a, b], [c]]), _ => { });
    var right = controller.AddCell(a)!.Value;
    var bottom = controller.AddRowAtBottom();
    Check(Is(controller.Layout, [a, b, right], [c], [bottom]) && fake.CurrentId == a, "指定の行と一番下に追加し、移動しない");
    Check(controller.AddCell(x) is null && fake.Ids.Count == 5, "無いマスの行には追加しない");
    controller.GoTo(c);
    Check(fake.CurrentId == c, "指定のマスへ移動する");
    Check(controller.Remove([a, b, right]) && Is(controller.Layout, [c], [bottom]) && fake.CurrentId == c && fake.Ids.Count == 2,
        "今いない行を削除しても移動しない");
    Check(fake.Fallbacks.TakeLast(3).All(id => id == c), "行のウィンドウは残る行へ移す");
    Check(controller.Remove([c]) && fake.CurrentId == bottom, "今いるマスを削除すると移る");
    Check(!controller.Remove([bottom]) && fake.Ids.Count == 1, "すべて無くなる削除はしない");

    // Windows 側の並びとの一致
    bool SameOrder(SpacesController sc, FakeDesktops desktops) =>
        sc.Layout.Rows.SelectMany(r => r).SequenceEqual(desktops.Ids);
    var orderFake = new FakeDesktops(a, b, c);
    var ordered = new SpacesController(orderFake, new GridLayout([[a, b], [c]]), _ => { });
    var inFirstRow = ordered.AddCell(a)!.Value;
    ordered.Sync();
    Check(Is(ordered.Layout, [a, b, inFirstRow], [c]) && SameOrder(ordered, orderFake), "行に追加すると Windows 側も同じ位置になる");
    ordered.AddRowBelow();
    var below = orderFake.CurrentId;
    ordered.Sync();
    Check(Is(ordered.Layout, [a, b, inFirstRow], [below], [c]) && SameOrder(ordered, orderFake), "途中に行を追加しても並びが一致する");
    var last = ordered.AddRowAtBottom();
    ordered.Remove([b]);
    ordered.Sync();
    Check(Is(ordered.Layout, [a, inFirstRow], [below], [c], [last]) && SameOrder(ordered, orderFake), "削除しても並びが一致する");
    orderFake.SetName(c, "資料");
    orderFake.Reorder(c, 0);
    ordered.Sync();
    Check(Is(ordered.Layout, [c, a], [inFirstRow], [below], [last]) && ordered.Layout.NumberOf(c) == 1 &&
        ordered.GetNames()[c] == "資料", "並び替えると番号が変わり、名前はデスクトップに付いて動く");

    // 行の削除の確認
    var confirm = new RowRemovalConfirm();
    Check(!confirm.Press([a, b]) && confirm.Press([a, b]), "同じ行を 2 回続けて押すと削除");
    Check(!confirm.Press([a, b]) && !confirm.Press([c]) && !confirm.Press([a, b]), "別の行を押したら確認し直す");
    confirm.Reset();
    Check(!confirm.Press([a, b]), "解除したら確認し直す");
    confirm.Reset();
    confirm.Press([a]);
    Check(!confirm.Press([a, b]), "行の中身が変わったら確認し直す");

    EditorFlow();
    AlertFlow();
}

// 通知中のウィンドウのデスクトップを離れていたら、通知を解く。
void AlertFlow()
{
    Guid one = Guid.NewGuid(), two = Guid.NewGuid();
    IntPtr here = 1, there = 2, everywhere = 3;
    var current = one;
    var desktops = new Dictionary<IntPtr, Guid> { [here] = one, [there] = two, [everywhere] = Guid.Empty };
    var bar = new FakeTaskbar();
    var alerts = new FlashingTabs(bar, w => desktops.TryGetValue(w, out var d) ? d : null, () => current) { Enabled = true };
    string Log() { var log = string.Join(",", bar.Log); bar.Log.Clear(); return log; }

    alerts.OnFlash(there);
    Check(Log() == $"{there}>{two}", "通知: 別のデスクトップのウィンドウは、所属先を指定して通知を解く");
    alerts.Update();
    Check(Log() == "", "通知: 解いた後は何度も操作しない");
    alerts.OnFlash(here);
    alerts.OnFlash(everywhere);
    Check(Log() == "", "通知: 今のデスクトップと、所属の分からないウィンドウは触らない");
    current = two;
    alerts.Update();
    Check(Log() == $"{here}>{one}", "通知: 通知中のまま離れると解く");

    current = one;
    alerts.OnFlash(here);
    alerts.OnActivated(here);
    current = two;
    alerts.Update();
    Check(Log() == "", "通知: 手前にしたウィンドウは触らない");

    current = one;
    alerts.Enabled = false;
    alerts.OnFlash(there);
    Check(Log() == "", "通知: 無効の間は何もしない");
    alerts.Enabled = true;
    Check(Log() == $"{there}>{two}", "通知: 有効にすると通知中のものを解く");
    alerts.Enabled = false;
    alerts.OnFlash(there);
    bar.Closed.Add(there);
    alerts.Enabled = true;
    Check(Log() == "", "通知: 閉じたウィンドウは触らない");
}

// 編集画面を画面の外に開く。
GridEditor OpenOffscreen(SpacesController controller, bool? dark = null, Func<MapDisplay>? mapSettings = null, Func<bool>? loop = null, Func<bool>? hideAlerts = null)
{
    var editor = new GridEditor(controller)
    {
        StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), DarkOverride = dark, MapSettings = mapSettings, LoopSetting = loop, HideAlertsSetting = hideAlerts,
    };
    editor.Show();
    Application.DoEvents();
    return editor;
}

void EditorFlow()
{
    var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
    var fake = new FakeDesktops(ids);
    var controller = new SpacesController(fake, new GridLayout([[ids[0], ids[1]], [ids[2], ids[3]]]), _ => { });
    using var editor = OpenOffscreen(controller);
    T Find<T>(string name) where T : Control => (T)editor.Controls.Find(name, true).Single();
    void Press(string name)
    {
        Find<Button>(name).PerformClick();
        Application.DoEvents();
    }
    bool Armed(int row) => Find<Button>($"removeRow:{row}").Text == "もう一度で削除";

    // 確認待ちの後に何か操作したら、もう一度確認する。
    foreach (var (other, label) in new[]
    {
        ($"cell:{ids[0]}", "別の行のマスを選ぶ"), ("color:赤", "色を変える"), ("go", "移動する"),
    })
    {
        Press("removeRow:1");
        Press(other);
        var released = !Armed(1) && Find<Label>("message").Text == "";
        Press("removeRow:1");
        Check(released && Armed(1) && fake.Ids.Count == 4, $"画面: {label}と確認し直す");
        Press($"cell:{ids[0]}");
    }
    Press("removeRow:1");
    Press("removeRow:0");
    Press("removeRow:1");
    Check(Armed(1) && !Armed(0) && fake.Ids.Count == 4, "画面: 別の行の削除を押すと確認し直す");
    Press("add:0");
    Check(fake.Ids.Count == 5 && controller.Layout.Rows[0].Count == 3 && !Armed(1), "画面: 行の右端に追加し、確認待ちを解除");
    Press("removeRow:1");
    Press("removeRow:1");
    Check(fake.Ids.Count == 3 && controller.Layout.Rows.Count == 1, "画面: 続けて 2 回押すと行を削除");
    Press("removeRow:0");
    Check(Find<Label>("message").Text == "最後の行は削除できません" && fake.Ids.Count == 3, "画面: 最後の行は削除しない");
    Press("addRow");
    Check(controller.Layout.Rows.Count == 2, "画面: 行を追加");

    Press($"cell:{ids[1]}");
    Find<TextBox>("name").Text = "資料";
    Press($"cell:{ids[0]}");
    Check(fake.GetName(ids[1]) == "資料" && fake.GetName(ids[0]) == "", "画面: 入力した名前は元のマスに反映");
    fake.SetName(ids[0], "外で変更");
    editor.RefreshView();
    Check(Find<TextBox>("name").Text == "外で変更", "画面: 外で変えた名前を読み直す");
    Press("remove");
    Check(fake.Ids.Count == 3 && !fake.Ids.Contains(ids[0]), "画面: 選んだマスを削除");
    Check(editor.Controls.Find("mapShow", true).Length == 0, "画面: 地図の設定先が無ければ欄を出さない");

    var map = new MapDisplay(900, 300, MapPosition.Center);
    var loop = false;
    var hideAlerts = false;
    var previews = 0;
    using var withMap = new GridEditor(controller)
    {
        StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000),
        MapSettings = () => map, SaveMapSettings = value => map = value, PreviewMap = () => previews++,
        LoopSetting = () => loop, SaveLoop = value => loop = value,
        HideAlertsSetting = () => hideAlerts, SaveHideAlerts = value => hideAlerts = value,
    };
    withMap.Show();
    Application.DoEvents();
    var loopBox = (CheckBox)withMap.Controls.Find("loop", true).Single();
    var initial = !loopBox.Checked && !loop;
    loopBox.Checked = true;
    Check(initial && loop, "画面: ループの切り替えを保存する");
    var alertBox = (CheckBox)withMap.Controls.Find("hideAlerts", true).Single();
    alertBox.Checked = true;
    Check(hideAlerts, "画面: 通知を隠す切り替えを保存する");
    var show = (NumericUpDown)withMap.Controls.Find("mapShow", true).Single();
    var fade = (NumericUpDown)withMap.Controls.Find("mapFade", true).Single();
    Check(show.Value == 0.9m && fade.Value == 0.3m && map == new MapDisplay(900, 300, MapPosition.Center),
        "画面: 地図の時間を秒で表示し、開くだけでは保存しない");
    show.Value = 1.5m;
    fade.Value = 0.8m;
    ((Button)withMap.Controls.Find("mapPreview", true).Single()).PerformClick();
    Check(map == new MapDisplay(1500, 800, MapPosition.Center) && previews == 1, "画面: 地図の時間を保存して試せる");
    ((Button)withMap.Controls.Find("mapPosition:TopRight", true).Single()).PerformClick();
    Check(map == new MapDisplay(1500, 800, MapPosition.TopRight) &&
        withMap.Controls.Find("mapPositionName", true).Single().Text == "右上", "画面: 地図の位置を選んで保存する");
}

void RenderEditor(string path)
{
    var ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
    var fake = new FakeDesktops(ids);
    var colors = new Dictionary<Guid, Color> { [ids[0]] = Color.FromArgb(0, 90, 158), [ids[2]] = Color.FromArgb(252, 225, 0) };
    var controller = new SpacesController(fake, new GridLayout([[ids[0], ids[1]], [ids[2], ids[3], ids[4], ids[5]]]), _ => { }, colors);
    fake.SetName(ids[0], "仕事");
    fake.SetName(ids[3], "とても長い名前のデスクトップ");
    // ライトとダークの 2 枚を書き出す。
    var darkPath = Path.ChangeExtension(path, null) + "_dark.png";
    foreach (var (dark, file) in new[] { (false, path), (true, darkPath) })
    {
        using var editor = OpenOffscreen(controller, dark, () => new MapDisplay(900, 300, MapPosition.Center), () => false, () => false);
        ((Button)editor.Controls.Find("removeRow:1", true).Single()).PerformClick();
        Application.DoEvents();
        using var bitmap = new Bitmap(editor.Width, editor.Height);
        editor.DrawToBitmap(bitmap, new Rectangle(Point.Empty, editor.Size));
        bitmap.Save(file);
        Check(File.Exists(file), $"編集画面の見本を書き出せる({(dark ? "ダーク" : "ライト")})");
    }
}

void Render(string path)
{
    var ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
    var layout = new GridLayout([[ids[0], ids[1]], [ids[2], ids[3], ids[4], ids[5]]]);
    var names = new Dictionary<Guid, string> { [ids[1]] = "メール", [ids[3]] = "Maya 作業", [ids[4]] = "とても長い名前のデスクトップは省略される" };
    var colors = new Dictionary<Guid, Color>
    {
        [ids[0]] = Color.FromArgb(196, 43, 28), [ids[2]] = Color.FromArgb(252, 225, 0), [ids[3]] = Color.FromArgb(16, 124, 16),
    };
    var map = layout.ToMap(ids[3], names, colors);
    var metrics = MapRenderer.Measure(map, 1.5f, new Size(1500, 800));
    using var bitmap = new Bitmap(metrics.Size.Width, metrics.Size.Height);
    using (var g = Graphics.FromImage(bitmap))
    {
        g.Clear(MapRenderer.Background);
        MapRenderer.Paint(g, map, metrics);
    }
    bitmap.Save(path);
    Check(File.Exists(path), "地図の見本を書き出せる");
}

// 上段は明るい背景、下段は暗い背景。左から格子(256, 48, 32, 16px)と番号(32, 24, 16px)。
void RenderIcon(string path)
{
    using var bitmap = new Bitmap(640, 560);
    using (var g = Graphics.FromImage(bitmap))
    {
        g.Clear(Color.FromArgb(243, 243, 243));
        using var dark = new SolidBrush(Color.FromArgb(45, 45, 45));
        g.FillRectangle(dark, 0, 280, 640, 280);
        foreach (var top in new[] { 12, 292 })
        {
            var x = 12;
            foreach (var iconSize in new[] { 256, 48, 32, 16 })
            {
                using var grid = IconRenderer.DrawGrid(iconSize);
                g.DrawImageUnscaled(grid, x, top);
                x += iconSize + 16;
            }
            x = 300;
            foreach (var (number, iconSize) in new[] { (1, 32), (5, 24), (12, 24), (2, 16), (12, 16) })
            {
                using var icon = IconRenderer.DrawNumber(number, iconSize);
                g.DrawImageUnscaled(icon, x, top + 80);
                x += iconSize + 16;
            }
        }
    }
    bitmap.Save(path);
    Check(File.Exists(path), "アイコンの見本を書き出せる");
}

void Probe()
{
    var desktops = new VirtualDesktops();
    var ids = desktops.GetIds();
    var current = desktops.CurrentId;
    Console.WriteLine($"desktops: {ids.Count}, current index: {ids.ToList().IndexOf(current)}");
    Check(ids.Count > 0 && ids.Contains(current), "デスクトップ一覧と現在位置を取得できる");
}

void Live()
{
    var desktops = new VirtualDesktops();
    var original = desktops.CurrentId;
    var before = desktops.GetIds().ToList();
    var added = Guid.Empty;
    using var window = new Form { Text = "KT_Spaces test", Width = 320, Height = 160 };
    void Pump(int ms)
    {
        var until = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(10); }
    }
    try
    {
        window.Show();
        Pump(500);
        added = desktops.Create();
        Check(desktops.GetIds().Count == before.Count + 1, "デスクトップを追加できる");
        // 名前の読み書きは、追加したテスト用のデスクトップだけで確かめる。
        Check(desktops.GetName(added) == "", "追加直後は名前が無い");
        desktops.SetName(added, "KT テスト 名前");
        Pump(500);
        Check(desktops.GetName(added) == "KT テスト 名前", "名前を設定して読める");
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
            $@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops\Desktops\{added:B}"))
            Check(key?.GetValue("Name") as string == "KT テスト 名前", "Windows 側(タスクビュー)の名前になっている");
        desktops.SetName(added, "");
        Check(desktops.GetName(added) == "", "名前を消せる");
        // 並び替えは、追加したテスト用のデスクトップだけを動かして確かめる。
        desktops.Reorder(added, 0);
        Pump(500);
        Check(desktops.GetIds().SequenceEqual([added, .. before]), "デスクトップの並びを変えられる(先頭へ)");
        desktops.Reorder(added, before.Count);
        Pump(500);
        Check(desktops.GetIds().SequenceEqual([.. before, added]), "元の末尾へ戻せる");
        Check(desktops.MoveWindow(window.Handle, added), "ウィンドウを移せる");
        Pump(500);
        Check(desktops.GetWindowDesktopId(window.Handle) == added, "移した先にウィンドウがある");
        desktops.Switch(added);
        Pump(700);
        Check(desktops.CurrentId == added, "切り替えられる");
        desktops.Switch(original);
        Pump(700);
        Check(desktops.CurrentId == original, "元に戻れる");
        desktops.Remove(added, original);
        Pump(500);
        Check(desktops.GetIds().SequenceEqual(before), "削除すると元の一覧に戻る");
        Check(desktops.GetWindowDesktopId(window.Handle) == original, "削除先のウィンドウは移り先に移る");
        added = Guid.Empty;
    }
    finally
    {
        if (added != Guid.Empty && desktops.GetIds().Contains(added))
        {
            desktops.Switch(original);
            desktops.Remove(added, original);
        }
    }
}

sealed class FakeTaskbar : ITaskbarTabs
{
    public List<string> Log { get; } = [];
    public HashSet<IntPtr> Closed { get; } = [];
    public bool Exists(IntPtr window) => !Closed.Contains(window);
    public void Dismiss(IntPtr window, Guid desktop) => Log.Add($"{window}>{desktop}");
}

sealed class FakeDesktops(params Guid[] initial) : IDesktops
{
    public List<Guid> Ids { get; } = [.. initial];
    public int Carried { get; private set; }
    public Guid CurrentId { get; private set; } = initial[0];
    public IReadOnlyList<Guid> GetIds() => Ids.ToList();
    public void Switch(Guid id) => CurrentId = id;
    public Guid Create() { var id = Guid.NewGuid(); Ids.Add(id); return id; }
    public void Reorder(Guid id, int index) { Ids.Remove(id); Ids.Insert(index, id); }
    private readonly Dictionary<Guid, string> _names = [];
    public string GetName(Guid id) => _names.GetValueOrDefault(id, "");
    public void SetName(Guid id, string name) => _names[id] = name;
    public List<Guid> Fallbacks { get; } = [];
    public void Remove(Guid id, Guid fallback) { Fallbacks.Add(fallback); Ids.Remove(id); }
    public void SwitchWithForegroundWindow(Guid id) { Carried++; CurrentId = id; }
    public Guid? GetWindowDesktopId(IntPtr window) => null;
    public bool MoveWindow(IntPtr window, Guid id) => false;
}
