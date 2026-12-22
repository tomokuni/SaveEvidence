using EsUtil.Feature.AreaSelector;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.Core;

/// <summary>CaptureSelector のモードから内包コントロールへ適用する計画。</summary>
/// <param name="IsCrop">切り出しビューを表示するかどうか。</param>
/// <param name="IsHighlighted">領域選択コントロールをハイライトモードで使うかどうか。</param>
/// <param name="AreaSelectorMode">領域選択コントロールの動作モード。</param>
public readonly record struct CaptureSelectorModePlan(
    bool IsCrop,
    bool IsHighlighted,
    AreaSelectorMode AreaSelectorMode);
