using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>選べる文字認識のエンジンと、その表示名（単一所有）。</summary>
/// <remarks>表示名は設定画面で使う（4 つの UI 版で同じ表記にする）。</remarks>
internal static class TextRecognitionEngines
{
    /// <summary>既定のエンジンを取得する。</summary>
    internal static TextRecognitionEngine Default => TextRecognitionEngine.WindowsOcr;

    /// <summary>選べるエンジンの並びを取得する。</summary>
    /// <value>設定画面に出す順（既定を先頭にする）。</value>
    internal static IReadOnlyList<TextRecognitionEngine> All { get; } =
    [
        TextRecognitionEngine.WindowsOcr,
        TextRecognitionEngine.RapidOcr,
    ];

    /// <summary>エンジンの表示名を取得する。</summary>
    /// <param name="engine">エンジン。</param>
    /// <returns>表示名。</returns>
    internal static string DisplayName(TextRecognitionEngine engine) => engine switch
    {
        TextRecognitionEngine.RapidOcr => "RapidOCR（ONNX）",
        _ => "Windows の OCR",
    };

    /// <summary>エンジンの説明（設定画面の補足）を取得する。</summary>
    /// <param name="engine">エンジン。</param>
    /// <returns>説明。</returns>
    internal static string Description(TextRecognitionEngine engine) => engine switch
    {
        TextRecognitionEngine.RapidOcr => "モデルを同梱した場合だけ選べます（小さい文字に強い）",
        _ => "追加の配布物が不要です（Windows の OCR 言語が必要）",
    };
}