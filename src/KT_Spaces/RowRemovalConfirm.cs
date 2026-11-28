namespace KT_Spaces;

/// <summary>行の削除は 2 回押して実行する。間に他の操作をしたら、最初からやり直す。</summary>
public sealed class RowRemovalConfirm
{
    private Guid[] _armed = [];

    /// <summary>確認待ちの行。無ければ空。</summary>
    public IReadOnlyList<Guid> Armed => _armed;

    /// <summary>同じ中身の行を続けて押したら true(削除してよい)。それ以外は確認待ちにする。</summary>
    public bool Press(IReadOnlyList<Guid> row)
    {
        if (_armed.SequenceEqual(row))
        {
            _armed = [];
            return true;
        }
        _armed = [.. row];
        return false;
    }

    public void Reset() => _armed = [];
}
