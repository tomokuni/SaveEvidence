using EsUtil.Platform.Core.Palette;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>注釈を選択したときの枠線の色を解決する。</summary>
/// <remarks>
/// <b>選択枠の色は注釈ごとの外観ではない</b>: 新規作成の既定値（<c>AnnotationDraftDefaults</c>）と違い、
/// レイヤーが 1 つだけ持ち、<b>既存の注釈にも同じ色が適用される</b>（表示の設定）。<br/>
/// 既定は透明（<see cref="Default"/>）で、色を選ぶまで選択枠の線は見えない。 ハンドルの色は変えない
/// （透明にするとハンドルが見えなくなり、掴めることが分からなくなる）。<br/>
/// 文字列の解釈は <see cref="ColorString.TryParse"/>（EsUtil.Platform.Core）が単一所有する。
/// </remarks>
internal static class AnnotationSelectionColor
{
    /// <summary>既定の色（透明）。</summary>
    public const string Default = "#00000000";

    /// <summary>設定の色文字列を色へ変換する。</summary>
    /// <param name="argb">設定の色文字列（<c>#AARRGGBB</c> / <c>#RRGGBB</c>）。 前後の空白と <c>#</c> は省略可能。</param>
    /// <returns>変換した色。 解析できない場合は透明。</returns>
    /// <remarks>解析できない値を透明にするのは、設定の扱い（<see cref="CaptureSettingsMapper"/> の色と同じ）に合わせるため。</remarks>
    public static System.Drawing.Color Resolve(string? argb)
        => ColorString.TryParse(argb, out var color, out _) ? color : System.Drawing.Color.Transparent;
}
