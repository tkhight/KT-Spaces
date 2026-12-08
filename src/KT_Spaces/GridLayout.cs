namespace KT_Spaces;

public enum Direction { Left, Right, Up, Down }

/// <summary>行ごとにマス数が違ってよい格子。各マスは仮想デスクトップの ID。</summary>
public sealed class GridLayout
{
    private readonly List<List<Guid>> _rows;

    public GridLayout(IEnumerable<IEnumerable<Guid>>? rows = null)
    {
        var seen = new HashSet<Guid>();
        _rows = (rows ?? []).Select(r => (r ?? []).Where(seen.Add).ToList()).Where(r => r.Count > 0).ToList();
    }

    public IReadOnlyList<IReadOnlyList<Guid>> Rows => _rows;

    public (int Row, int Column)? Find(Guid id)
    {
        for (var r = 0; r < _rows.Count; r++)
        {
            var c = _rows[r].IndexOf(id);
            if (c >= 0) return (r, c);
        }
        return null;
    }

    /// <summary>左上から行ごとに数えた番号(1 始まり)。無ければ 0。</summary>
    public int NumberOf(Guid id)
    {
        var number = 0;
        foreach (var cell in _rows.SelectMany(r => r))
        {
            number++;
            if (cell == id) return number;
        }
        return 0;
    }

    /// <summary>地図の内容。名前があれば名前、無ければ番号を表示する。</summary>
    public IReadOnlyList<IReadOnlyList<MapCell>> ToMap(Guid current, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<Guid, Color>? colors = null) =>
        _rows.Select(row => (IReadOnlyList<MapCell>)row
            .Select(id =>
            {
                var number = NumberOf(id).ToString();
                var named = names.TryGetValue(id, out var name);
                return new MapCell(
                    named ? name! : number,
                    id == current,
                    colors is not null && colors.TryGetValue(id, out var color) ? color : null,
                    named ? number : "");
            })
            .ToList()).ToList();

    /// <summary>
    /// 実際のデスクトップ一覧に合わせる。変化があれば true。
    /// 行ごとのマス数は保ち、左上から Windows(タスクビュー)の順に並べる。
    /// </summary>
    public bool Sync(IReadOnlyList<Guid> actual)
    {
        var before = _rows.SelectMany(r => r).ToList();
        var changed = false;
        var existing = actual.ToHashSet();
        foreach (var row in _rows)
            changed |= row.RemoveAll(id => !existing.Contains(id)) > 0;
        _rows.RemoveAll(r => r.Count == 0);

        // タスクビューなどで追加された分は、最後の行を伸ばす。
        var added = actual.Count(id => !before.Contains(id));
        if (added > 0)
        {
            if (_rows.Count == 0) _rows.Add([]);
            _rows[^1].AddRange(Enumerable.Repeat(Guid.Empty, added));
            changed = true;
        }

        var next = 0;
        foreach (var row in _rows)
            for (var column = 0; column < row.Count; column++, next++)
            {
                changed |= row[column] != actual[next];
                row[column] = actual[next];
            }
        return changed;
    }

    /// <summary>
    /// 移動先。端なら null。上下で同じ列が無ければ、その行の右端。
    /// loop なら端から反対側へ移る。移る先が自分だけなら null。
    /// </summary>
    public Guid? Neighbor(Guid from, Direction direction, bool loop = false)
    {
        if (Find(from) is not var (row, column)) return null;
        switch (direction)
        {
            case Direction.Left: column--; break;
            case Direction.Right: column++; break;
            case Direction.Up: row--; break;
            case Direction.Down: row++; break;
        }
        if (loop)
        {
            row = (row + _rows.Count) % _rows.Count;
            if (direction == Direction.Left && column < 0) column = _rows[row].Count - 1;
            if (direction == Direction.Right && column >= _rows[row].Count) column = 0;
        }
        if (row < 0 || row >= _rows.Count || column < 0) return null;
        if (column >= _rows[row].Count)
        {
            if (direction == Direction.Right) return null;
            column = _rows[row].Count - 1;
        }
        var target = _rows[row][column];
        return target == from ? null : target;
    }

    public void AddToRow(Guid current, Guid added)
    {
        var row = Find(current)?.Row ?? _rows.Count - 1;
        Detach(added);
        if (row < 0 || row >= _rows.Count) _rows.Add([added]);
        else _rows[row].Add(added);
    }

    public void AddRowBelow(Guid current, Guid added)
    {
        Detach(added);
        var row = Find(current)?.Row ?? _rows.Count - 1;
        _rows.Insert(row + 1, [added]);
    }

    /// <summary>削除するときの移り先。左、右、上、下の順。最後の 1 マスなら null。</summary>
    public Guid? Fallback(Guid removing) =>
        Neighbor(removing, Direction.Left) ?? Neighbor(removing, Direction.Right) ??
        Neighbor(removing, Direction.Up) ?? Neighbor(removing, Direction.Down);

    public void Detach(Guid id)
    {
        foreach (var row in _rows) row.Remove(id);
        _rows.RemoveAll(r => r.Count == 0);
    }
}
