namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>保存フォルダーの画像一覧が変更されたことを通知するイベント引数。</summary>
public sealed class FolderImageListChangedEventArgs(FolderImageListDiff diff) : EventArgs
{
    /// <summary>発生した差分。</summary>
    public FolderImageListDiff Diff { get; } = diff;
}
