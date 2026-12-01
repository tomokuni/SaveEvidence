using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>文字認識（OCR）のエンジンの既定（単一所有）。</summary>
/// <remarks>
/// 表示名は列挙の説明属性（<c>EnumDisplayNames</c>）が、設定画面の補足は <c>SettingsMetrics</c> が単一所有する。<br/>
/// <b>既定は Windows の OCR</b> である（追加の配布物が無く、モデルを置いていない環境でも動く）。
/// </remarks>
internal static class TextRecognitionEngines
{
    /// <summary>既定のエンジンを取得する。</summary>
    internal static TextRecognitionEngine Default => TextRecognitionEngine.WindowsOcr;
}