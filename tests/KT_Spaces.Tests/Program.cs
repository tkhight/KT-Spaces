using KT_Spaces;

// 引数なし : 単体テスト(画面は変化しない)
// --probe  : 実際の仮想デスクトップを読むだけ(画面は変化しない)
// --live   : 実際にデスクトップを追加・切り替え・削除する(画面が一瞬切り替わる)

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
    Check(!s.Sync([f, e, d, c, b, a]) && Is(s, [a, b], [c, d, e, f]), "Windows 側の順序が違っても配置は変えない");
    Check(s.Sync([c, d, e, f, x]) && Is(s, [c, d, e, f, x]), "削除されたマスと空の行を除き、追加分は末尾へ");

    // 保存と読み込み
    var folder = Path.Combine(Path.GetTempPath(), "KT_Spaces_test_" + Guid.NewGuid().ToString("N"));
    try
    {
        var storage = new Storage(folder);
        storage.SaveLayout(Sample());
        Check(Is(storage.LoadLayout(), [a, b], [c, d, e, f]), "配置を保存して読み込める");
        File.WriteAllText(storage.LayoutPath, "{ こわれた");
        Check(storage.LoadLayout().Rows.Count == 0 && File.Exists(storage.LayoutPath + ".bak") && storage.Warnings.Count == 1,
            "壊れた配置は退避して空にする");
        Check(storage.LoadSettings().Hotkeys.Count == Settings.DefaultHotkeys.Count && File.Exists(storage.SettingsPath),
            "設定ファイルを既定値で作る");
        File.WriteAllText(storage.SettingsPath, "{ \"Hotkeys\": { \"Remove\": \"\" } }");
        var loaded = storage.LoadSettings();
        Check(loaded.Hotkeys["Remove"] == "" && loaded.Hotkeys["MoveUp"] == "Ctrl+Alt+Win+Up", "無効指定は残し、不足分は既定値");
    }
    finally { Directory.Delete(folder, recursive: true); }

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

sealed class FakeDesktops(params Guid[] initial) : IDesktops
{
    public List<Guid> Ids { get; } = [.. initial];
    public int Carried { get; private set; }
    public Guid CurrentId { get; private set; } = initial[0];
    public IReadOnlyList<Guid> GetIds() => Ids.ToList();
    public void Switch(Guid id) => CurrentId = id;
    public Guid Create() { var id = Guid.NewGuid(); Ids.Add(id); return id; }
    public void Remove(Guid id, Guid fallback) => Ids.Remove(id);
    public void SwitchWithForegroundWindow(Guid id) { Carried++; CurrentId = id; }
}
