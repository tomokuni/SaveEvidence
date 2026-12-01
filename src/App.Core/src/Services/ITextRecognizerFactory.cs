using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>選んだエンジンの文字認識器を作る（差し替え点）。</summary>
/// <remarks>
/// <b>エンジンの選択を 1 か所へ集約する</b>: アプリは本インターフェースを DI へ登録するだけで、
/// どの実装をどこで生成するかを知らない。 生成できない場合（RapidOCR のモデルが無い等）は
/// <see langword="null"/> を返し、呼び出し側は「利用できない」として扱う（例外にしない）。
/// </remarks>
public interface ITextRecognizerFactory
{
    /// <summary>指定したエンジンの文字認識器を作る。</summary>
    /// <param name="engine">エンジン。</param>
    /// <returns>文字認識器。 そのエンジンを利用できない場合は <see langword="null"/>。</returns>
    ITextRecognizer? Create(TextRecognitionEngine engine);
}