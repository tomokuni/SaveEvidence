using System.ComponentModel;

namespace EsUtil.SaveEvidence.App.Core.Enums;

/// <summary>文字認識（OCR）のエンジン。</summary>
/// <remarks>
/// <b>どれもローカルで動く</b>（外部への送信・ダウンロードは、利用者が取得を指示したときだけ行う）。<br/>
/// <see cref="Auto"/> は <b>OneOCR → RapidOCR → Windows の OCR の順に、利用できるものを試す</b>
/// （OneOCR は Snipping Tool が入っていれば追加の配布物なしで使えるため第一候補）。<br/>
/// <see cref="OneOcr"/> は Snipping Tool のネイティブ OCR、<see cref="RapidOcr"/> は ONNX のモデル、
/// <see cref="WindowsOcr"/> は OS の言語機能を使う。 既定は <see cref="Auto"/>。
/// </remarks>
public enum TextRecognitionEngine
{
    /// <summary>利用できるエンジンを OneOCR → RapidOCR → Windows の OCR の順に試す。</summary>
    [Description("自動（OneOCR → RapidOCR → Windows の OCR）")]
    Auto = 0,

    /// <summary>OneOCR（Snipping Tool の <c>oneocr.dll</c>）。</summary>
    [Description("OneOCR（Snipping Tool）")]
    OneOcr = 1,

    /// <summary>RapidOCR（PP-OCRv5 / ONNX Runtime）。 モデルを取得した場合だけ使える。</summary>
    [Description("RapidOCR（ONNX）")]
    RapidOcr = 2,

    /// <summary>Windows の OCR（<c>Windows.Media.Ocr</c>）。 追加の配布物が無い。</summary>
    [Description("Windows の OCR")]
    WindowsOcr = 3,
}
