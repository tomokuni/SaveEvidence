using EsUtil.Feature.AreaSelector;
using EsUtil.Platform.Core.Capture;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.Core;

/// <summary>キャプチャ・切り出しの 4 値モードと、キャプチャ種別・EsUtil の領域選択の動作モードの対応を単一所有する。</summary>
/// <remarks>
/// UI 層はモードごとの分岐を持たず、本クラスの写像結果だけを割り当てる（4 UI の挙動が一致する）。<br/>
/// UI フレームワークに依存しないため、UI 初期化なしの <c>[Fact]</c> で並列検証できる。
/// </remarks>
public static class CaptureSelectorModes
{
    /// <summary>4 値モードから内包コントロールへ適用する表示・動作計画を解決する。</summary>
    /// <param name="mode">4 値モード。</param>
    /// <returns>切り出しビューと領域選択コントロールへ適用する計画。</returns>
    public static CaptureSelectorModePlan Resolve(CaptureSelectorMode mode)
        => new(
            IsCrop(mode),
            IsHighlighted(mode),
            ToAreaSelectorMode(mode));

    /// <summary>キャプチャ種別から 4 値モードを取得する。</summary>
    /// <param name="captureType">キャプチャ種別。</param>
    /// <returns>対応する 4 値モード。 未定義の種別は <see cref="CaptureSelectorMode.AreaSelect"/> として扱う。</returns>
    /// <remarks>切り出し（<see cref="CaptureSelectorMode.Crop"/>）はキャプチャ種別を持たないため、本写像の対象外である。</remarks>
    public static CaptureSelectorMode FromCaptureType(CaptureType captureType) => captureType switch
    {
        CaptureType.ScreenSelect => CaptureSelectorMode.ScreenSelect,
        CaptureType.WindowSelect => CaptureSelectorMode.WindowSelect,
        _ => CaptureSelectorMode.AreaSelect,
    };

    /// <summary>4 値モードからキャプチャ種別を取得する。</summary>
    /// <param name="mode">4 値モード。</param>
    /// <returns>対応するキャプチャ種別。 切り出しの場合は null。</returns>
    public static CaptureType? ToCaptureType(CaptureSelectorMode mode) => mode switch
    {
        CaptureSelectorMode.AreaSelect => CaptureType.AreaSelect,
        CaptureSelectorMode.ScreenSelect => CaptureType.ScreenSelect,
        CaptureSelectorMode.WindowSelect => CaptureType.WindowSelect,
        _ => null,
    };

    /// <summary>4 値モードから EsUtil の領域選択コントロールの動作モードを取得する。</summary>
    /// <param name="mode">4 値モード。</param>
    /// <returns>領域選択の動作モード。 切り出し・範囲選択は <see cref="AreaSelectorMode.Select"/>、スクリーン選択・ウィンドウ選択は <see cref="AreaSelectorMode.Highlight"/>。</returns>
    public static AreaSelectorMode ToAreaSelectorMode(CaptureSelectorMode mode)
        => mode is CaptureSelectorMode.Crop or CaptureSelectorMode.AreaSelect
            ? AreaSelectorMode.Select
            : AreaSelectorMode.Highlight;

    /// <summary>ハイライト（検出矩形の強調）で選択するモードかどうかを判定する。</summary>
    /// <param name="mode">4 値モード。</param>
    /// <returns>スクリーン選択・ウィンドウ選択の場合は true。</returns>
    public static bool IsHighlighted(CaptureSelectorMode mode)
        => mode is CaptureSelectorMode.ScreenSelect or CaptureSelectorMode.WindowSelect;

    /// <summary>切り出しのモードかどうかを判定する。</summary>
    /// <param name="mode">4 値モード。</param>
    /// <returns>切り出しの場合は true。</returns>
    public static bool IsCrop(CaptureSelectorMode mode) => mode == CaptureSelectorMode.Crop;
}
