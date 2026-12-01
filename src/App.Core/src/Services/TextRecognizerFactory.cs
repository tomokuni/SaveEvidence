using EsUtil.Feature.TextRecognition.RapidOcr;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>エンジンごとの文字認識器を作る（既定の実装）。</summary>
/// <remarks>
/// <b>モデルの置き場所はアプリのフォルダー配下</b>（<c>models/rapidocr</c>）である。 配布物へモデルを含めた場合だけ
/// RapidOCR が使える（無い場合は <see cref="Create"/> が <see langword="null"/> を返し、設定画面で選べない）。<br/>
/// <b>生成するのは認識器だけ</b>である: 結果の保存・重ね表示の計画は <c>EsUtil.Feature.TextRecognition.Core</c> が持つ。
/// </remarks>
internal sealed class TextRecognizerFactory : ITextRecognizerFactory
{
    /// <inheritdoc />
    public ITextRecognizer? Create(TextRecognitionEngine engine) => engine switch
    {
        TextRecognitionEngine.RapidOcr => CreateRapidOcr(),
        _ => new WinOcrTextRecognizer(),
    };

    /// <summary>RapidOCR の認識器を作る（モデルが無い場合は null）。</summary>
    /// <returns>認識器。 モデルが無い場合は <see langword="null"/>。</returns>
    private static ITextRecognizer? CreateRapidOcr()
    {
        var recognizer = new RapidOcrTextRecognizer();
        return recognizer.GetAvailability().IsAvailable ? recognizer : null;
    }
}