using EsUtil.Feature.TextRecognition;
using EsUtil.Feature.TextRecognition.OneOcr;
using EsUtil.Feature.TextRecognition.RapidOcr;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Enums;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>エンジンごとの文字認識器を作る（既定の実装）。</summary>
/// <remarks>
/// <b>インスタンスは 1 つだけ作る</b>: 可用性の判定（Snipping Tool の照会・モデルの確認）と OneOCR の
/// パイプラインの初期化は重いため、切り替えのたびに作り直さない。<br/>
/// <b>自動は <see cref="OcrEngineChain"/></b>: OneOCR → RapidOCR → Windows の OCR の順に、利用できるものを試す
/// （優先順は <see cref="TextRecognitionEngines.FallbackOrder"/> が単一所有する）。<br/>
/// <b>RapidOCR のモデルはアプリのデータのフォルダーへ取得する</b>（配布物へ含めない。 取得は利用者の指示で行う）。
/// <param name="logger">試行の記録に使うロガー。 null の場合は何も記録しない。</param>
/// </remarks>
internal sealed class TextRecognizerFactory(ILogger? logger = null) : ITextRecognizerFactory
{
    /// <summary>RapidOCR のモデルと DLL を置くフォルダー（アプリのデータ）。</summary>
    private static readonly string s_rapidOcrRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SaveEvidence",
        "ocr",
        "rapidocr");

    /// <summary>RapidOCR の調整値（置き場所をアプリのデータへ向ける）。</summary>
    private static readonly RapidOcrOptions s_rapidOcrOptions = new RapidOcrOptions
    {
        ModelDirectory = Path.Combine(s_rapidOcrRoot, "models"),
        RuntimeDirectory = Path.Combine(s_rapidOcrRoot, "runtime"),
    }.Normalize();

    /// <summary>OneOCR の実装（初回に作る）。</summary>
    private readonly Lazy<IOcrEngine> _oneOcr = new(() => new OneOcrEngine());

    /// <summary>RapidOCR の実装（初回に作る）。</summary>
    private readonly Lazy<IOcrEngine> _rapidOcr = new(() => new RapidOcrTextRecognizer(s_rapidOcrOptions));

    /// <summary>Windows の OCR の実装（初回に作る）。</summary>
    private readonly Lazy<IOcrEngine> _windowsOcr = new(() => new WinOcrTextRecognizer());

    /// <inheritdoc />
    public IOcrEngine Create(TextRecognitionEngine engine) => engine switch
    {
        TextRecognitionEngine.OneOcr => _oneOcr.Value,
        TextRecognitionEngine.RapidOcr => _rapidOcr.Value,
        TextRecognitionEngine.WindowsOcr => _windowsOcr.Value,
        _ => CreateAuto(),
    };

    /// <inheritdoc />
    public RapidOcrAssetStatus GetRapidOcrStatus() => RapidOcrAssets.GetStatus(s_rapidOcrOptions);

    /// <inheritdoc />
    public async Task<RapidOcrAssetStatus> DownloadRapidOcrAsync(
        IProgress<RapidOcrDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var status = await RapidOcrAssets.DownloadAsync(s_rapidOcrOptions, progress, cancellationToken)
            .ConfigureAwait(false);

        // 取得したモデルを次の認識から使えるようにする（可用性の判定を測り直す）
        if (_rapidOcr.IsValueCreated)
        {
            _rapidOcr.Value.RefreshAvailability();
        }

        return status;
    }

    /// <summary>優先順に試す実装を作る。</summary>
    /// <returns>利用できるエンジンを順に試す文字認識器。</returns>
    private OcrEngineChain CreateAuto()
        => new(TextRecognitionEngines.FallbackOrder.Select(Create), logger);
}
