using EsUtil.Feature.TextRecognition.RapidOcr;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>選んだエンジンの文字認識器を作る（差し替え点）。</summary>
/// <remarks>
/// <b>エンジンの選択を 1 か所へ集約する</b>: アプリは本インターフェースを DI へ登録するだけで、
/// どの実装をどこで生成するかを知らない。 生成したインスタンスは保持して使い回す（可用性の判定と
/// OneOCR のパイプラインの初期化を 1 回だけにするため）。<br/>
/// <b>使えないエンジンも返す</b>: 利用可否は <see cref="ITextRecognizer.GetAvailability"/> が表す（生成の失敗と
/// 利用できない状態を混ぜない）。<br/>
/// <b>RapidOCR のモデルは取得できる</b>: 配布物へ含めないため、利用者の指示で取得する口を持つ。
/// </remarks>
public interface ITextRecognizerFactory
{
    /// <summary>指定したエンジンの文字認識器を作る（自動の場合は優先順に試す 1 つの実装）。</summary>
    /// <param name="engine">エンジン。</param>
    /// <returns>文字認識器。 利用できない場合も「利用できない」を返す実装を返す。</returns>
    IOcrEngine Create(TextRecognitionEngine engine);

    /// <summary>RapidOCR のモデルとネイティブ DLL の状態を取得する。</summary>
    /// <returns>モデルと DLL が揃っているか。</returns>
    RapidOcrAssetStatus GetRapidOcrStatus();

    /// <summary>RapidOCR のモデルとネイティブ DLL を取得する。</summary>
    /// <param name="progress">進み具合の通知。 null の場合は通知しない。</param>
    /// <param name="cancellationToken">処理の取り消し。</param>
    /// <returns>取得した後の状態。</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> が取り消された場合。</exception>
    Task<RapidOcrAssetStatus> DownloadRapidOcrAsync(
        IProgress<RapidOcrDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
