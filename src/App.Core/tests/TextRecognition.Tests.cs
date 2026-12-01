using System.Collections.Immutable;
using EsUtil.Feature.TextRecognition;
using EsUtil.Feature.TextRecognition.RapidOcr;
using EsUtil.SaveEvidence.App.Core.Enums;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using Xunit;
using MockImageWriter = EsUtil.SaveEvidence.App.Core.Tests.MainViewModelTests.MockImageWriter;
using MockSettingsService = EsUtil.SaveEvidence.App.Core.Tests.MainViewModelTests.MockSettingsService;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary>文字認識（OCR）の状態・コピー・結果の保存と読み込みを検証する。</summary>
public sealed class TextRecognitionTests
{
    /// <summary>認識器が無い場合は実行できないことを確認する。</summary>
    [Fact]
    internal async Task RecognizeText_is_unavailable_without_recognizer()
    {
        var viewModel = new MainViewModel(new MockSettingsService(), new MockImageWriter(), textClipboard: new FakeClipboard());
        using var image = CreateImage();
        viewModel.SetPreviewImage(image);

        Assert.False(viewModel.IsTextRecognitionAvailable);
        Assert.False(viewModel.CanRecognizeText);

        await viewModel.RecognizeTextAsync();

        Assert.Null(viewModel.TextRecognitionDocument);
        Assert.Equal(StatusMessages.TextRecognitionUnavailable(), viewModel.StatusMessage);
    }

    /// <summary>認識した結果を表示し、文字列を返すことを確認する。</summary>
    [Fact]
    internal async Task RecognizeText_sets_document_and_visible()
    {
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));

        await viewModel.RecognizeTextAsync();

        Assert.NotNull(viewModel.TextRecognitionDocument);
        Assert.True(viewModel.IsTextRecognitionVisible);
        Assert.True(viewModel.HasTextRecognition);
        Assert.Equal("文字", viewModel.RecognizedText);
        Assert.Equal("言語: ja", viewModel.RecognizedLanguageText);
    }

    /// <summary>文字が無い場合は表示しないことを確認する。</summary>
    [Fact]
    internal async Task RecognizeText_hides_document_without_text()
    {
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 0)));

        await viewModel.RecognizeTextAsync();

        Assert.Null(viewModel.TextRecognitionDocument);
        Assert.False(viewModel.IsTextRecognitionVisible);
        Assert.Equal(StatusMessages.TextRecognitionNoText(), viewModel.StatusMessage);
    }

    /// <summary>認識した文字をクリップボードへコピーすることを確認する。</summary>
    [Fact]
    internal async Task CopyRecognizedText_writes_clipboard()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)), clipboard);
        await viewModel.RecognizeTextAsync();

        var copied = await viewModel.CopyRecognizedTextAsync();

        Assert.True(copied);
        Assert.Equal("文字", clipboard.Text);
        Assert.Equal(StatusMessages.TextRecognitionCopied(), viewModel.StatusMessage);
    }

    /// <summary>画像を差し替えると結果と表示が消えることを確認する。</summary>
    [Fact]
    internal async Task Replacing_image_clears_text_recognition()
    {
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));
        await viewModel.RecognizeTextAsync();

        using var next = CreateImage();
        viewModel.SetPreviewImage(next);

        Assert.Null(viewModel.TextRecognitionDocument);
        Assert.False(viewModel.IsTextRecognitionVisible);
    }

    /// <summary>保存済みの画像では結果を JSON へ書き、開き直したときに読み込むことを確認する。</summary>
    [Fact]
    internal async Task Result_is_saved_and_loaded_for_saved_image()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SaveEvidenceTextRecognition_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var imagePath = Path.Combine(directory, "shot.png");
            var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));
            viewModel.MarkImageSaved(imagePath);

            await viewModel.RecognizeTextAsync();

            var documentPath = TextRecognitionJson.GetDocumentPath(imagePath);
            Assert.True(File.Exists(documentPath));

            // 開き直したときと同じ手順（画像を設定して保存済みとして記録する）で結果が戻る
            var reopened = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 0)));
            using var image = CreateImage();
            reopened.SetPreviewImage(image);
            reopened.MarkImageSaved(imagePath);

            Assert.NotNull(reopened.TextRecognitionDocument);
            Assert.True(reopened.IsTextRecognitionVisible);
            Assert.Equal("文字", reopened.RecognizedText);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>すべて選ぶと全行の文字がコピーされることを確認する。</summary>
    [Fact]
    internal async Task SelectAll_and_copy_writes_every_line()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 2)), clipboard);
        await viewModel.RecognizeTextAsync();

        viewModel.SelectAllRecognizedText();
        Assert.True(viewModel.HasTextSelection);
        await viewModel.CopyRecognizedTextAsync();

        Assert.Equal("文字\r\n文字", clipboard.Text);
    }

    /// <summary>選択した範囲だけがコピーされることを確認する。</summary>
    [Fact]
    internal async Task Copy_writes_only_selected_characters()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)), clipboard);
        await viewModel.RecognizeTextAsync();

        viewModel.BeginTextSelection(new TextRecognitionTextPosition(0, 0));
        viewModel.ExtendTextSelection(new TextRecognitionTextPosition(0, 1));
        await viewModel.CopyRecognizedTextAsync();

        Assert.Equal("文", clipboard.Text);
    }

    /// <summary>表としてコピーするとタブ区切りになることを確認する。</summary>
    [Fact]
    internal async Task CopyAsTable_writes_tab_separated_text()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 2)), clipboard);
        await viewModel.RecognizeTextAsync();

        await viewModel.CopyRecognizedTextTableAsync();

        Assert.Equal("文字\r\n文字", clipboard.Text);
    }

    /// <summary>1 行にまとめてコピーすると改行が空白にならない（日本語は詰める）ことを確認する。</summary>
    [Fact]
    internal async Task CopyAsSingleLine_joins_lines()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 2)), clipboard);
        await viewModel.RecognizeTextAsync();

        await viewModel.CopyRecognizedTextSingleLineAsync();

        Assert.Equal("文字文字", clipboard.Text);
    }

    /// <summary>文字の上を指したときだけ位置を返すことを確認する。</summary>
    [Fact]
    internal async Task TryHitTestRecognizedText_requires_text_line()
    {
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));
        await viewModel.RecognizeTextAsync();

        // 行の矩形の中央（表示は元画像と同じ 1:1）を指すと、その行の文字の間が返る
        var line = viewModel.TextRecognitionDocument!.Lines[0].Bounds;
        var center = new EsPoint(line.X + (line.Width / 2.0), line.Y + (line.Height / 2.0));
        Assert.True(viewModel.TryHitTestRecognizedText(
            center, new EsRect(0, 0, 10, 10), out var position));
        Assert.Equal(0, position.Line);

        // 文字の無い場所（行の下）は「文字の上」ではない
        Assert.False(viewModel.TryHitTestRecognizedText(
            new EsPoint(line.X + 1, line.Bottom + 5), new EsRect(0, 0, 10, 10), out _));
    }

    /// <summary>画像を差し替えると選択も消えることを確認する。</summary>
    [Fact]
    internal async Task Replacing_image_clears_selection()
    {
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));
        await viewModel.RecognizeTextAsync();
        viewModel.SelectAllRecognizedText();
        Assert.True(viewModel.HasTextSelection);

        using var next = CreateImage();
        viewModel.SetPreviewImage(next);

        Assert.False(viewModel.HasTextSelection);
        Assert.Null(viewModel.TextRecognitionSelection);
    }
    /// <summary>未保存の画像を認識してから初めて保存したときも、結果を JSON へ書くことを確認する。</summary>
    /// <remarks>
    /// 保存の途中では「保存済み」の印が付く前に結果を書こうとするため、<b>初回の保存だけ結果が残らなかった</b>。
    /// 認識 → 保存（初回）でも <c>&lt;画像名&gt;.ocr.json</c> ができることを確かめる。
    /// </remarks>
    [Fact]
    internal async Task Result_is_saved_on_first_save()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SaveEvidenceTextRecognition_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)));
            viewModel.SaveFolderPath = directory;
            viewModel.FileNameTemplateText = "shot_001.png";

            await viewModel.RecognizeTextAsync();
            Assert.True(await viewModel.SaveImageAsync());

            var documentPath = TextRecognitionJson.GetDocumentPath(Path.Combine(directory, "shot_001.png"));
            Assert.True(File.Exists(documentPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>設定に保存されたエンジンで認識器を作ることを確認する。</summary>
    [Fact]
    internal void Constructor_uses_engine_from_settings()
    {
        var settings = new MockSettingsService();
        settings.Current.TextRecognitionEngine = TextRecognitionEngine.RapidOcr;
        var factory = new FakeFactory();

        _ = new MainViewModel(
            settings,
            new MockImageWriter(),
            textRecognizer: null,
            logger: null,
            textClipboard: new FakeClipboard(),
            textRecognizerFactory: factory);

        Assert.Equal([TextRecognitionEngine.RapidOcr], factory.Requests);
    }

    /// <summary>エンジンを変えると設定へ保存し、そのエンジンで認識器を作り直すことを確認する。</summary>
    [Fact]
    internal void EngineChange_persists_and_recreates_recognizer()
    {
        var settings = new MockSettingsService();
        var factory = new FakeFactory();
        var viewModel = new MainViewModel(
            settings,
            new MockImageWriter(),
            textRecognizer: null,
            logger: null,
            textClipboard: new FakeClipboard(),
            textRecognizerFactory: factory);

        Assert.True(viewModel.IsTextRecognitionAvailable);

        // 利用できないエンジンへ変えると（偽の工場では RapidOCR が利用できない）利用できない扱いになる
        viewModel.TextRecognitionEngine = TextRecognitionEngine.RapidOcr;

        Assert.Equal(
            [TextRecognitionEngine.Auto, TextRecognitionEngine.RapidOcr],
            factory.Requests);
        Assert.Equal(TextRecognitionEngine.RapidOcr, settings.Current.TextRecognitionEngine);
        Assert.False(viewModel.IsTextRecognitionAvailable);
        Assert.False(viewModel.CanRecognizeText);
        Assert.NotEqual("", viewModel.TextRecognitionUnavailableReason);
    }

    /// <summary>自動の優先順が OneOCR → RapidOCR → Windows の OCR であることを確認する。</summary>
    /// <remarks>既定は「追加の配布物が要らないものから順に試す」である（Snipping Tool が入っていれば OneOCR）。</remarks>
    [Fact]
    internal void Fallback_order_is_oneocr_rapidocr_windows()
    {
        Assert.Equal(TextRecognitionEngine.Auto, TextRecognitionEngines.Default);
        Assert.Equal(
            [TextRecognitionEngine.OneOcr, TextRecognitionEngine.RapidOcr, TextRecognitionEngine.WindowsOcr],
            TextRecognitionEngines.FallbackOrder);
    }

    /// <summary>自動を選ぶと優先順（OneOCR → RapidOCR → Windows の OCR）の鎖になることを確認する。</summary>
    [Fact]
    internal void Auto_engine_uses_fallback_order()
    {
        var identity = new TextRecognizerFactory();

        var engine = identity.Create(TextRecognitionEngine.Auto);

        var chain = Assert.IsType<OcrEngineChain>(engine);
        Assert.Equal(
            ["oneocr", "rapidocr", "windows-ocr"],
            chain.Engines.Select(item => item.EngineId));
    }

    /// <summary>RapidOCR の取得を指示すると状態が更新されることを確認する。</summary>
    [Fact]
    internal async Task DownloadRapidOcrAssets_updates_state()
    {
        var factory = new FakeFactory();
        var viewModel = new MainViewModel(
            new MockSettingsService(),
            new MockImageWriter(),
            textRecognizer: null,
            logger: null,
            textClipboard: new FakeClipboard(),
            textRecognizerFactory: factory);

        Assert.True(viewModel.CanDownloadRapidOcrAssets);
        Assert.False(string.IsNullOrEmpty(viewModel.RapidOcrAssetsText));

        await viewModel.DownloadRapidOcrAssetsAsync();

        Assert.Equal(1, factory.Downloads);
        Assert.Equal(StatusMessages.TextRecognitionDownloadFailed(), viewModel.StatusMessage);
        Assert.False(viewModel.IsRapidOcrAssetsDownloading);
    }

    /// <summary>テスト用の ViewModel を作る（画像と認識器を設定する）。</summary>
    /// <param name="recognizer">文字認識の実行手段。</param>
    /// <param name="clipboard">クリップボード（省略時はテスト用）。</param>
    /// <returns>画像を設定した ViewModel。</returns>
    private static MainViewModel CreateViewModel(ITextRecognizer recognizer, IClipboardService? clipboard = null)
    {
        var viewModel = new MainViewModel(
            new MockSettingsService(),
            new MockImageWriter(),
            recognizer,
            logger: null,
            textClipboard: clipboard ?? new FakeClipboard());
        var image = CreateImage();
        viewModel.SetPreviewImage(image);
        return viewModel;
    }


    /// <summary>テスト用の画像（白・10x10）を作る。</summary>
    /// <returns>読み取り専用の画像。 破棄は呼び出し側。</returns>
    private static EsReadOnlyBitmap CreateImage()
    {
        using var bitmap = EsBitmap.Create(10, 10, System.Drawing.Color.White);
        bitmap.SetReadOnly();
        return EsReadOnlyBitmap.FromBitmap(bitmap);
    }

    /// <summary>テスト用の認識結果を作る。</summary>
    /// <param name="lineCount">行の数（0 の場合は文字なし）。</param>
    /// <returns>認識結果。</returns>
    private static TextRecognitionResult CreateResult(int lineCount)
    {
        var lines = ImmutableArray.CreateBuilder<TextRecognitionLine>(lineCount);
        for (var i = 0; i < lineCount; i++)
        {
            var bounds = new EsRectInt(0, i * 10, 10, 10);
            lines.Add(new TextRecognitionLine(
                ImmutableArray.Create(new TextRecognitionWord("文字", bounds))));
        }

        return new TextRecognitionResult("ja", lines.ToImmutable());
    }

    /// <summary>テスト用の認識器（決まった結果を返す）。</summary>
    /// <param name="result">返す結果。</param>
    private sealed class FakeRecognizer(TextRecognitionResult? result) : ITextRecognizer
    {
        /// <inheritdoc />
        public string EngineName => "test";

        /// <inheritdoc />
        public int MaxImageDimension => 10000;

        /// <inheritdoc />
        public TextRecognitionAvailability GetAvailability()
            => new(true, [new TextRecognitionLanguage("ja", "日本語")], MaxImageDimension);

        /// <inheritdoc />
        public Task<TextRecognitionResult?> RecognizeAsync(
            EsReadOnlyBitmap image,
            TextRecognitionLanguage language,
            CancellationToken cancellationToken = default)
            => Task.FromResult(result);
    }

    /// <summary>RapidOCR のエンジンを作れることと、モデルの置き場所を確認する。</summary>
    /// <remarks>
    /// モデル（合計 21 MB）はリポジトリへ含めないため、取得の状態は環境によって変わる
    /// （取得の手順は <c>models/rapidocr/README.md</c>）。 ここでは置き場所だけを確かめる。
    /// </remarks>
    [Fact]
    internal void Factory_creates_rapidocr_engine_with_app_data_directory()
    {
        var factory = new TextRecognizerFactory();

        var engine = factory.Create(TextRecognitionEngine.RapidOcr);
        var status = factory.GetRapidOcrStatus();

        Assert.Equal("rapidocr", engine.EngineId);
        Assert.StartsWith(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SaveEvidence",
                "ocr",
                "rapidocr"),
            status.ModelDirectory,
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>テスト用の工場（Windows の OCR だけ利用できる）。</summary>
    private sealed class FakeFactory : ITextRecognizerFactory
    {
        /// <summary>取得したモデルの状態（テストでは常に不足）。</summary>
        private static readonly RapidOcrAssetStatus s_status =
            new(ModelsAvailable: false, RuntimeAvailable: false, "models", "runtime");

        /// <summary>作るよう求められたエンジンの並び。</summary>
        public List<TextRecognitionEngine> Requests { get; } = [];

        /// <summary>取得を求められた回数。</summary>
        public int Downloads { get; private set; }

        /// <inheritdoc />
        public IOcrEngine Create(TextRecognitionEngine engine)
        {
            Requests.Add(engine);

            // Windows の OCR だけ利用できる（自動は Windows の OCR が 1 つだけの鎖になる）
            var available = engine == TextRecognitionEngine.Auto || engine == TextRecognitionEngine.WindowsOcr;
            return new FakeEngine(engine.ToString(), available, CreateResult(lineCount: 1));
        }

        /// <inheritdoc />
        public RapidOcrAssetStatus GetRapidOcrStatus() => s_status;

        /// <inheritdoc />
        public Task<RapidOcrAssetStatus> DownloadRapidOcrAsync(
            IProgress<RapidOcrDownloadProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            Downloads++;
            return Task.FromResult(s_status);
        }
    }

    /// <summary>テスト用のエンジン（決まった結果を返す）。</summary>
    /// <param name="engineId">エンジンの識別子。</param>
    /// <param name="available">利用できるかどうか。</param>
    /// <param name="result">返す結果。</param>
    private sealed class FakeEngine(string engineId, bool available, TextRecognitionResult? result) : IOcrEngine
    {
        /// <inheritdoc />
        public string EngineId => engineId;

        /// <inheritdoc />
        public string DisplayName => engineId;

        /// <inheritdoc />
        public string EngineName => engineId;

        /// <inheritdoc />
        public int MaxImageDimension => 10000;

        /// <summary>測り直しを求められた回数。</summary>
        public int Refreshes { get; private set; }

        /// <inheritdoc />
        public TextRecognitionAvailability GetAvailability()
            => available
                ? new TextRecognitionAvailability(true, [new TextRecognitionLanguage("ja", "日本語")], MaxImageDimension)
                : TextRecognitionAvailability.Unavailable(MaxImageDimension);

        /// <inheritdoc />
        public TextRecognitionAvailability RefreshAvailability()
        {
            Refreshes++;
            return GetAvailability();
        }

        /// <inheritdoc />
        public Task<TextRecognitionResult?> RecognizeAsync(
            EsReadOnlyBitmap image,
            TextRecognitionLanguage language,
            CancellationToken cancellationToken = default)
            => Task.FromResult(result);
    }

    /// <summary>テスト用のクリップボード（最後に書いた文字列を保持する）。</summary>
    private sealed class FakeClipboard : IClipboardService
    {
        /// <summary>最後に書いた文字列。</summary>
        public string? Text { get; private set; }

        /// <inheritdoc />
        public uint SequenceNumber => 0;

        /// <inheritdoc />
        public bool TryReadDib(uint format, Action<IntPtr> read) => false;

        /// <inheritdoc />
        public bool TryReadText(out string? text)
        {
            text = Text;
            return Text is not null;
        }

        /// <inheritdoc />
        public bool TryWriteText(string text)
        {
            Text = text;
            return true;
        }
    }
}
