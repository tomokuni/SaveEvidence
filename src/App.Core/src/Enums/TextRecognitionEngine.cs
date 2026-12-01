using System.ComponentModel;

namespace EsUtil.SaveEvidence.App.Core.Enums;

/// <summary>文字認識（OCR）のエンジン。</summary>
/// <remarks>
/// <b>どちらもローカルで動く</b>（外部への送信・ダウンロードは行わない）。<br/>
/// <see cref="WindowsOcr"/> は OS の言語機能だけで動き追加の配布物が無い。 <see cref="RapidOcr"/> は ONNX のモデルを
/// 同梱する必要があるが、小さい文字の認識率が高い。 既定は <see cref="WindowsOcr"/>。
/// </remarks>
public enum TextRecognitionEngine
{
    /// <summary>Windows の OCR（<c>Windows.Media.Ocr</c>）。 追加の配布物が無い。</summary>
    [Description("Windows の OCR")]
    WindowsOcr = 0,

    /// <summary>RapidOCR（PP-OCRv5 / ONNX Runtime）。 モデルを同梱した場合だけ選べる。</summary>
    [Description("RapidOCR")]
    RapidOcr = 1,
}