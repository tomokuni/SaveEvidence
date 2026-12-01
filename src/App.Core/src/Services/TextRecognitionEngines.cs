using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>文字認識（OCR）のエンジンの既定と優先順（単一所有）。</summary>
/// <remarks>
/// 表示名は列挙の説明属性（<c>EnumDisplayNames</c>）が、設定画面の補足は <c>SettingsMetrics</c> が単一所有する。<br/>
/// <b>既定は自動</b>である（利用できるエンジンを優先順に試す）。 優先順は
/// <b>OneOCR → RapidOCR → Windows の OCR</b> で、追加の配布物が要らないものから順に試す。
/// </remarks>
internal static class TextRecognitionEngines
{
    /// <summary>既定のエンジンを取得する。</summary>
    internal static TextRecognitionEngine Default => TextRecognitionEngine.Auto;

    /// <summary>自動で試す順（先頭ほど優先）を取得する。</summary>
    internal static IReadOnlyList<TextRecognitionEngine> FallbackOrder { get; } =
    [
        TextRecognitionEngine.OneOcr,
        TextRecognitionEngine.RapidOcr,
        TextRecognitionEngine.WindowsOcr,
    ];
}
