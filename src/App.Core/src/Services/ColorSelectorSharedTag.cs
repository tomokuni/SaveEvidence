namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>SaveEvidence の色選択（ColorSelector）がタブ設定を共有するための Tag の値を保持する。</summary>
/// <remarks>
/// <b>同じ <c>Tag</c> を持つ ColorSelector はタブの表示・非表示と並び順を共有する</b>
/// （共有の仕組みは EsUtil の <c>ColorSelectorTabSettingsStore</c> が単一所有する。 プロセス内で共有し、永続化しない）。<br/>
/// 設定ページの色選択とキャプチャ ページの注釈の色選択（右クリックの外観と書式バー）はすべてこの <c>Tag</c> を設定し、
/// どの色選択から変更しても同じタブ設定を使う。
/// </remarks>
public static class ColorSelectorSharedTag
{
    /// <summary>タブ設定を共有するための <c>Tag</c> の値。</summary>
    public const string Value = "SaveEvidenceCommon";
}
