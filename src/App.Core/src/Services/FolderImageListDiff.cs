namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>フォルダー画像一覧の前後差分。</summary>
/// <param name="IsChanged">並びを含めて一覧が変わったかどうか。</param>
/// <param name="Added">前回に無く、今回にあるパス。</param>
/// <param name="Removed">前回にあり、今回にないパス。</param>
/// <param name="Previous">変更前の一覧。</param>
/// <param name="Current">変更後の一覧。</param>
public readonly record struct FolderImageListDiff(
    bool IsChanged,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    IReadOnlyList<string> Previous,
    IReadOnlyList<string> Current)
{
    /// <summary>変更の無い差分。</summary>
    public static FolderImageListDiff CreateUnchanged(IReadOnlyList<string> files)
        => new(false, [], [], files, files);

    /// <summary>変更前と変更後の一覧から差分を生成する。</summary>
    public static FolderImageListDiff Create(
        IReadOnlyList<string> previous,
        IReadOnlyList<string> current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);

        var previousSet = new HashSet<string>(previous, StringComparer.OrdinalIgnoreCase);
        var currentSet = new HashSet<string>(current, StringComparer.OrdinalIgnoreCase);

        var added = current.Where(path => !previousSet.Contains(path)).ToArray();
        var removed = previous.Where(path => !currentSet.Contains(path)).ToArray();
        var isChanged = added.Length > 0
            || removed.Length > 0
            || !previous.SequenceEqual(current, StringComparer.OrdinalIgnoreCase);

        return new FolderImageListDiff(isChanged, added, removed, previous, current);
    }
}
