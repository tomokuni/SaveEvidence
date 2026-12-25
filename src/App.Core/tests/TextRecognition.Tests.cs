using System.Collections.Immutable;
using EsUtil.Feature.TextRecognition;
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

    /// <summary>同じボタンの操作で重ね表示を隠し、もう一度押すと認識し直さずに表示することを確認する。</summary>
    [Fact]
    internal async Task ToggleTextRecognition_hides_and_shows_without_recognizing_again()
    {
        var recognizer = new FakeRecognizer(CreateResult(lineCount: 1));
        var viewModel = CreateViewModel(recognizer);
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await viewModel.ToggleTextRecognitionAsync();

        Assert.True(viewModel.IsTextRecognitionVisible);
        Assert.Equal(1, recognizer.RecognizeCount);

        // 隠しても結果は捨てない（次に押したときに認識し直さない）
        await viewModel.ToggleTextRecognitionAsync();

        Assert.False(viewModel.IsTextRecognitionVisible);
        Assert.NotNull(viewModel.TextRecognitionDocument);
        Assert.Contains(nameof(MainViewModel.IsTextRecognitionVisible), raised);

        await viewModel.ToggleTextRecognitionAsync();

        Assert.True(viewModel.IsTextRecognitionVisible);
        Assert.Equal(1, recognizer.RecognizeCount);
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

            var documentPath = TextRecognitionCore.GetDocumentPath(imagePath);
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

    /// <summary>矩形選択方式で選んだ矩形と重なる文字だけがコピーされることを確認する。</summary>
    [Fact]
    internal async Task Copy_writes_only_characters_inside_rectangle_selection()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)), clipboard);
        // 2 行の結果を直接設定する（画像の前処理による座標の丸めを避け、文字の位置を固定する）
        var firstLine = new TextRecognitionDocumentLine(
            "文字",
            new EsRectInt(0, 0, 10, 10),
            ImmutableArray.Create(new TextRecognitionWord("文字", new EsRectInt(0, 0, 10, 10))),
            "文字");
        var secondLine = new TextRecognitionDocumentLine(
            "漢字",
            new EsRectInt(0, 20, 10, 10),
            ImmutableArray.Create(new TextRecognitionWord("漢字", new EsRectInt(0, 20, 10, 10))),
            "漢字");
        viewModel.TextRecognitionDocument = new TextRecognitionDocument(10, 40, "ja", "test", [firstLine, secondLine]);
        viewModel.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Rectangle;

        // 1 行目だけを覆う矩形（2 行目は選ばれない）
        viewModel.TextRecognitionRectangleSelection = new EsRectInt(0, 0, 10, 10);
        Assert.True(viewModel.HasTextSelection);
        await viewModel.CopyRecognizedTextAsync();
        Assert.Equal("文字", clipboard.Text);

        // 先頭の文字（0〜5）だけに重なる矩形（文字単位で選ぶ）
        viewModel.TextRecognitionRectangleSelection = new EsRectInt(0, 0, 5, 10);
        await viewModel.CopyRecognizedTextAsync();
        Assert.Equal("文", clipboard.Text);
    }

    /// <summary>実測と表示矩形を設定した状態（実際の UI の同期と同じ状態）でも、矩形選択の文字列が取得できることを確認する。</summary>
    [Fact]
    internal async Task Copy_writes_rectangle_selection_with_measurer_and_display_rect()
    {
        var clipboard = new FakeClipboard();
        var viewModel = CreateViewModel(new FakeRecognizer(CreateResult(lineCount: 1)), clipboard);
        viewModel.TextRecognitionMeasurer = new FixedMeasurer();
        var firstLine = new TextRecognitionDocumentLine(
            "文字",
            new EsRectInt(0, 0, 10, 10),
            ImmutableArray.Create(new TextRecognitionWord("文字", new EsRectInt(0, 0, 10, 10))),
            "文字");
        viewModel.TextRecognitionDocument = new TextRecognitionDocument(10, 10, "ja", "test", [firstLine]);
        viewModel.IsTextRecognitionVisible = true;
        viewModel.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Rectangle;
        // 右クリックの判定で表示矩形が設定される（実際の操作でも起こる）
        Assert.True(viewModel.TryHitTestRecognizedText(new EsPoint(5, 5), new EsRect(0, 0, 10, 10), out _));

        // 先頭の文字（表示で 0〜5）だけに重なる矩形
        viewModel.TextRecognitionRectangleSelection = new EsRectInt(0, 0, 5, 10);
        Assert.True(viewModel.HasTextSelection);
        await viewModel.CopyRecognizedTextAsync();

        Assert.Equal("文", clipboard.Text);
    }

    /// <summary>文字の幅をすべて同じにして測るテスト用の実測。</summary>
    private sealed class FixedMeasurer : ITextRecognitionTextMeasurer
    {
        /// <inheritdoc />
        public TextRecognitionTextMetrics Measure(string text, double fontSize)
        {
            var offsets = ImmutableArray.CreateBuilder<double>(text.Length + 1);
            for (var i = 0; i <= text.Length; i++)
            {
                offsets.Add(5.0 * i);
            }

            return new TextRecognitionTextMetrics(new EsSize(5.0 * text.Length, fontSize), offsets.ToImmutable());
        }
    }

    /// <summary>選択方式を変えると設定へ保存され、選択が解除されることを確認する。</summary>
    [Fact]
    internal async Task SelectionMode_change_is_saved_and_clears_selection()
    {
        var settings = new MockSettingsService();
        var viewModel = new MainViewModel(settings, new MockImageWriter(), new FakeRecognizer(CreateResult(lineCount: 1)), textClipboard: new FakeClipboard());
        viewModel.SetPreviewImage(CreateImage());
        await viewModel.RecognizeTextAsync();
        viewModel.SelectAllRecognizedText();
        Assert.True(viewModel.HasTextSelection);
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        viewModel.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Rectangle;

        Assert.Equal(TextRecognitionSelectionMode.Rectangle, settings.Current.TextRecognitionSelectionMode);
        Assert.Equal(TextRecognitionSelectionMode.Rectangle, viewModel.TextRecognitionSelectionMode);
        Assert.False(viewModel.HasTextSelection);
        Assert.Null(viewModel.TextRecognitionSelection);
        Assert.Null(viewModel.TextRecognitionRectangleSelection);
        Assert.Contains(nameof(MainViewModel.TextRecognitionSelectionMode), raised);
    }

    /// <summary>保存された選択方式が起動時に ViewModel へ復元されることを確認する。</summary>
    [Fact]
    internal void SelectionMode_is_restored_from_settings()
    {
        var settings = new MockSettingsService();
        settings.Current.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Rectangle;

        var viewModel = new MainViewModel(settings, new MockImageWriter(), textClipboard: new FakeClipboard());

        Assert.Equal(TextRecognitionSelectionMode.Rectangle, viewModel.TextRecognitionSelectionMode);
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

            var documentPath = TextRecognitionCore.GetDocumentPath(Path.Combine(directory, "shot_001.png"));
            Assert.True(File.Exists(documentPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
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
        /// <summary>認識を実行した回数（認識し直していないことの確認に使う）。</summary>
        public int RecognizeCount { get; private set; }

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
        {
            RecognizeCount++;
            return Task.FromResult(result);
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
                : TextRecognitionAvailability.CreateUnavailable(MaxImageDimension);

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
