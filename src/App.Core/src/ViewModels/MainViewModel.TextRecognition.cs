using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EsUtil.Feature.TextRecognition;
using EsUtil.Feature.TextRecognition.Engines;
using EsUtil.Feature.TextRecognition.RapidOcr;
using EsUtil.Platform.Core;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Services;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.Core.ViewModels;

/// <summary>メイン画面の文字認識（OCR）の状態と操作。</summary>
/// <remarks>
/// <b>認識の手順は本層が持たない</b>: 言語の選択・縮小・行の組み立ては
/// <see cref="TextRecognitionCore"/>（EsUtil）が単一所有する。 本層は「いつ認識するか・結果をどこへ残すか」だけを持つ。<br/>
/// <b>結果は画像に属する</b>: 画像を差し替えたら結果と重ね表示を消し、実行中の認識を取り消す。<br/>
/// <b>保存した画像には結果を残す</b>: 画像の保存時に <c>&lt;画像名&gt;.ocr.json</c> を書き、画像を開き直したら
/// 読み込んで重ね表示を再現する（寸法が一致する場合だけ）。
/// </remarks>
public sealed partial class MainViewModel
{
    /// <summary>認識の窓口（エンジンを選べない・モデルが無い場合は null）。</summary>
    private TextRecognitionCore? _textRecognition;

    /// <summary>認識を実行できるかどうかと使える言語（エンジンを変えるたびに取り直す）。</summary>
    private TextRecognitionAvailability _textRecognitionAvailability = TextRecognitionAvailability.CreateUnavailable();

    /// <summary>選んだエンジンの認識器を作る手段（注入されていない場合は切り替えない）。</summary>
    private readonly TextRecognizerFactory? _textRecognizerFactory;

    /// <summary>現在のエンジンの実装（可用性を測り直すために保持する。 無い場合は null）。</summary>
    private IOcrEngine? _textRecognizerEngine;

    /// <summary>文字認識の記録に使うロガー（エンジンを切り替えても作り直すため保持する）。</summary>
    private readonly ILogger? _textRecognitionLogger;

    /// <summary>認識した文字をクリップボードへ書く手段。</summary>
    private readonly IClipboardService _textClipboard;

    /// <summary>実行中の認識の取り消し（実行していない場合は null）。</summary>
    private CancellationTokenSource? _textRecognitionCancellation;

    /// <summary>重ね表示・文字選択・コピー範囲を解決する EsUtil の提示層。</summary>
    private readonly TextRecognitionPresenter _textRecognitionPresenter = new();

    /// <summary>重ねて描く文字の実寸を測る仕組み（UI が渡す。 未設定の場合は null）。</summary>
    /// <remarks>
    /// <b>文字の位置は UI のフォントで決まる</b>: 押した位置がどの文字かを判定するときも同じ実測を使わないと、
    /// 重ねて表示した文字と選択の範囲がずれる（実測 2026-12-03）。
    /// </remarks>
    public ITextRecognitionTextMeasurer? TextRecognitionMeasurer
    {
        get => field;
        set
        {
            field = value;
            _textRecognitionPresenter.Measurer = value;
        }
    }

    /// <summary>文字認識の結果（未認識の場合は null）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTextRecognition))]
    [NotifyPropertyChangedFor(nameof(RecognizedText))]
    [NotifyPropertyChangedFor(nameof(RecognizedLanguageText))]
    private TextRecognitionDocument? _textRecognitionDocument;

    /// <summary>認識を実行中かどうか。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRecognizeText))]
    [NotifyPropertyChangedFor(nameof(CanToggleTextRecognition))]
    private bool _isTextRecognizing;

    /// <summary>認識結果を画像へ重ねて表示するかどうか。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanToggleTextRecognition))]
    private bool _isTextRecognitionVisible;

    /// <summary>重ね表示した文字の選択（行選択方式・選択していない場合は null）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTextSelection))]
    private TextRecognitionTextRange? _textRecognitionSelection;

    /// <summary>重ね表示した文字の選択（矩形選択方式・元画像ピクセル。 選択していない場合は null）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTextSelection))]
    private EsRectInt? _textRecognitionRectangleSelection;

    /// <summary>文字認識の結果を選択する方式（行選択方式 / 矩形選択方式）。</summary>
    /// <value>既定は行選択方式（<see cref="TextRecognitionSelectionMode.Line"/>）。</value>
    /// <remarks>
    /// <b>設定へ保存する</b>: 設定ページの「文字認識設定」と、認識結果の文字の上の右クリック メニューは
    /// 本プロパティを編集する（どちらから変えても同期する）。 変更すると選択は解除される（方式が変わると
    /// 選択の表し方が変わるため）。
    /// </remarks>
    [ObservableProperty]
    private TextRecognitionSelectionMode _textRecognitionSelectionMode = TextRecognitionSelectionMode.Line;

    /// <summary>文字を選択しているかどうか（行選択・矩形選択のどちらか）。</summary>
    public bool HasTextSelection
        => TextRecognitionSelection is { IsEmpty: false } || TextRecognitionRectangleSelection is { IsEmpty: false };

    /// <summary>文字認識の結果があるかどうか。</summary>
    public bool HasTextRecognition => TextRecognitionDocument is not null;

    /// <summary>文字認識を実行できるかどうか（OCR の言語があるか）。</summary>
    public bool IsTextRecognitionAvailable => _textRecognitionAvailability.IsAvailable;

    /// <summary>文字認識を実行できない理由（実行できる場合は空文字）。</summary>
    public string TextRecognitionUnavailableReason
        => IsTextRecognitionAvailable ? "" : TextRecognitionTexts.UnavailableToolTip;

    /// <summary>認識した文字列（行を改行で連結したもの）を取得する。</summary>
    public string RecognizedText => TextRecognitionDocument?.Text ?? "";

    /// <summary>実際に使われた言語の表示を取得する。</summary>
    public string RecognizedLanguageText
        => TextRecognitionDocument is { } document ? TextRecognitionTexts.Language(document.LanguageTag) : "";

    /// <summary>文字認識を実行できる状態かどうか。</summary>
    /// <value>画像がある・OCR の言語がある・実行中でない場合に <see langword="true"/>。</value>
    public bool CanRecognizeText => PreviewImage is not null && IsTextRecognitionAvailable && !IsTextRecognizing;

    /// <summary>ツールバーの文字認識ボタンを押せるかどうか。</summary>
    /// <value>重ね表示中（隠す操作）か、認識を実行できる場合に <see langword="true"/>。</value>
    /// <remarks>
    /// <b>重ね表示中は常に押せる</b>: 認識できない状態で読み込んだ結果も、ボタンで隠せるようにするため
    /// （<see cref="CanRecognizeText"/> だけではボタンが無効のままになる）。
    /// </remarks>
    public bool CanToggleTextRecognition => IsTextRecognitionVisible || CanRecognizeText;

    /// <summary>文字認識（OCR）の操作が失敗したときに発生する。</summary>
    /// <remarks>
    /// 認識の失敗と結果の保存の失敗を通知する（アプリは処理を続ける）。 記録（ログ）はホスト（アプリ）が行う。
    /// </remarks>
    public event EventHandler<TextRecognitionFailedEventArgs>? TextRecognitionFailed;

    /// <summary>文字認識のコントロールへ渡す、エンジンを選ぶ仕組みを取得する。</summary>
    /// <value>null の場合はコントロール経由の認識を行わない（本クラスが直接コアを呼ぶ）。</value>
    /// <remarks>
    /// <b>本クラスと同じインスタンスを渡す</b>: 設定でエンジンを変えると本クラスが <c>Engine</c> を書き換えるため、
    /// 別のインスタンスを渡すと選んだエンジンが効かない（各 UI 版はコントロールの <c>Factory</c> へ渡す）。
    /// </remarks>
    public TextRecognizerFactory? TextRecognizerFactory => _textRecognizerFactory;

    /// <summary>画面（UI 層）が設定する、コントロール経由の認識の入口を取得または設定する。</summary>
    /// <value>null の場合は本クラスが直接コアを呼ぶ（テスト向け）。</value>
    /// <remarks>
    /// <b>認識の指示は UI コントロールを通す</b>: 画像の取得・前処理・エンジンの選択・結果の組み立ては
    /// <c>EsUtil.Ui.&lt;UI&gt;.TextRecognition</c> のコントロールが持ち、本クラスは結果だけを受け取る。
    /// </remarks>
    public Func<CancellationToken, Task<TextRecognitionDocument?>>? RecognizeViaControl { get; set; }

    /// <summary>現在のプレビュー画像を文字認識する。</summary>
    /// <remarks>
    /// <b>結果がある場合は認識し直さない</b>: 同じ画像の結果を表示するだけにする（画像を差し替えると結果は消える）。<br/>
    /// <b>文字が 1 行も無い場合は表示しない</b>（全面を覆うだけになるため）。<br/>
    /// <b>保存済みの画像なら結果を書き出す</b>（<c>&lt;画像名&gt;.ocr.json</c>）。
    /// </remarks>
    [RelayCommand]
    public async Task RecognizeTextAsync()
    {
        if (PreviewImage is not { } image)
        {
            return;
        }

        if (_textRecognition is null || !IsTextRecognitionAvailable)
        {
            StatusMessage = StatusMessages.TextRecognitionUnavailable();
            return;
        }

        if (TextRecognitionDocument is { } existing && IsSameSize(existing, image))
        {
            IsTextRecognitionVisible = true;
            return;
        }

        CancelTextRecognition();
        var cancellation = new CancellationTokenSource();
        _textRecognitionCancellation = cancellation;
        IsTextRecognizing = true;
        StatusMessage = StatusMessages.TextRecognitionStarted();

        try
        {
            var document = RecognizeViaControl is { } viaControl
                ? await viaControl(cancellation.Token)
                : await _textRecognition.RecognizeAsync(image, cancellationToken: cancellation.Token);
            if (cancellation.IsCancellationRequested || !ReferenceEquals(PreviewImage, image))
            {
                return;
            }

            if (document is null)
            {
                StatusMessage = StatusMessages.TextRecognitionFailed();
                return;
            }

            if (document.Lines.IsDefaultOrEmpty)
            {
                TextRecognitionDocument = null;
                IsTextRecognitionVisible = false;
                StatusMessage = StatusMessages.TextRecognitionNoText();
                return;
            }

            TextRecognitionDocument = document;
            IsTextRecognitionVisible = true;
            StatusMessage = StatusMessages.TextRecognitionCompleted(document.Lines.Length);
            TrySaveTextRecognition();
        }
        catch (OperationCanceledException)
        {
            // 画像の差し替え・終了による取り消しは通知しない
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 原因はイベントでホストへ渡す（記録はログの所有者であるアプリが行う）
            StatusMessage = StatusMessages.TextRecognitionFailed();
            RaiseTextRecognitionFailed(ex, "認識");
        }
        finally
        {
            IsTextRecognizing = false;
            if (ReferenceEquals(_textRecognitionCancellation, cancellation))
            {
                _textRecognitionCancellation = null;
            }

            cancellation.Dispose();
        }
    }

    /// <summary>認識結果の重ね表示を閉じる（結果は保持する）。</summary>
    [RelayCommand]
    public void CloseTextRecognition() => IsTextRecognitionVisible = false;

    /// <summary>ツールバーの文字認識ボタンの操作（重ね表示中は隠し、隠れている間は表示する）。</summary>
    /// <remarks>
    /// <b>結果があれば認識し直さない</b>（<see cref="RecognizeTextAsync"/> が同じ画像の結果を再表示する）。<br/>
    /// <b>結果が無ければ認識する</b>（初回の押下）。 ボタンの選択表示は <see cref="IsTextRecognitionVisible"/> に従う。
    /// </remarks>
    [RelayCommand]
    public async Task ToggleTextRecognitionAsync()
    {
        if (IsTextRecognitionVisible)
        {
            CloseTextRecognition();
            return;
        }

        await RecognizeTextAsync();
    }

    /// <summary>認識した文字列（選択があればその範囲）をクリップボードへコピーする。</summary>
    /// <returns>コピーできたかどうか。</returns>
    /// <remarks>
    /// <b>選択を優先する</b>: 画像の上で文字を選んでいればその範囲だけを、選んでいなければ全体を取り出す
    /// （Snipping Tool の「コピー」と同じ振る舞い）。<br/>
    /// <b>全体は言語に応じた規則で組み立てる</b>（英語はエンジンの区切り、日本語は詰めて連結）。
    /// </remarks>
    [RelayCommand]
    public Task<bool> CopyRecognizedTextAsync()
        => CopyRecognizedTextCoreAsync(ResolveCopyText());

    /// <summary>認識した文字列を改行を空白へ畳んでコピーする（1 行モード）。</summary>
    /// <returns>コピーできたかどうか。</returns>
    [RelayCommand]
    public Task<bool> CopyRecognizedTextSingleLineAsync()
        => CopyRecognizedTextCoreAsync(_textRecognition is not null && TextRecognitionDocument is { } singleDocument
            ? TextRecognitionCore.FormatText(singleDocument, TextRecognitionMode.SingleLine)
            : "");

    /// <summary>認識した文字列を表としてコピーする（タブ区切り。 Excel へ貼れる）。</summary>
    /// <returns>コピーできたかどうか。</returns>
    [RelayCommand]
    public Task<bool> CopyRecognizedTextTableAsync()
        => CopyRecognizedTextCoreAsync(_textRecognition is not null && TextRecognitionDocument is { } tableDocument
            ? TextRecognitionCore.FormatText(tableDocument, TextRecognitionMode.Table)
            : "");

    /// <summary>結果の文字の地図を作り直す（選択の判定に使う）。</summary>
    /// <param name="value">結果（null の場合は地図を捨てる）。</param>
    partial void OnTextRecognitionDocumentChanged(TextRecognitionDocument? value)
    {
        _textRecognitionPresenter.SetDocument(value);
        TextRecognitionSelection = null;
    }

    /// <summary>選択の範囲が変わったときに提示層へ反映する。</summary>
    /// <param name="value">新しい選択範囲。</param>
    partial void OnTextRecognitionSelectionChanged(TextRecognitionTextRange? value)
    {
        _textRecognitionPresenter.Selection = value;
    }

    /// <summary>矩形選択の範囲が変わったときに提示層へ反映する。</summary>
    /// <param name="value">新しい矩形選択の範囲（元画像ピクセル）。</param>
    partial void OnTextRecognitionRectangleSelectionChanged(EsRectInt? value)
    {
        _textRecognitionPresenter.RectangleSelection = value;
    }

    /// <summary>選択方式が変わったときに設定へ保存し、提示層へ反映する。</summary>
    /// <param name="value">新しい選択方式。</param>
    /// <remarks>
    /// <b>選択は解除する</b>: 前の方式の選択範囲が残ると、見た目とコピーする範囲が食い違う。<br/>
    /// 変更の通知は <c>TextRecognitionSelectionMode</c> の変更として画面へ届き、各 UI 版は重ね表示の
    /// コントロールへ同じ方式を設定する。
    /// </remarks>
    partial void OnTextRecognitionSelectionModeChanged(TextRecognitionSelectionMode value)
    {
        _settingsService.Current.TextRecognitionSelectionMode = value;
        _textRecognitionPresenter.SelectionMode = value;
        TextRecognitionSelection = null;
        TextRecognitionRectangleSelection = null;
    }

    /// <summary>選択の起点を決める（ドラッグの開始）。</summary>
    /// <param name="position">起点の文字の間。</param>
    public void BeginTextSelection(TextRecognitionTextPosition position)
    {
        _textRecognitionPresenter.BeginSelection(position);
        TextRecognitionSelection = _textRecognitionPresenter.Selection;
    }

    /// <summary>選択の終点を動かす（ドラッグ中）。</summary>
    /// <param name="position">終点の文字の間。</param>
    public void ExtendTextSelection(TextRecognitionTextPosition position)
    {
        _textRecognitionPresenter.ExtendSelection(position);
        TextRecognitionSelection = _textRecognitionPresenter.Selection;
    }

    /// <summary>指定した位置の語を選ぶ（ダブルクリック）。</summary>
    /// <param name="position">位置。</param>
    public void SelectWordAt(TextRecognitionTextPosition position)
    {
        // 語を選べなかった場合（認識結果が無い）も提示層の選択へ合わせる
        _ = _textRecognitionPresenter.TrySelectWord(position);
        TextRecognitionSelection = _textRecognitionPresenter.Selection;
    }

    /// <summary>認識した文字をすべて選ぶ。</summary>
    public void SelectAllRecognizedText()
    {
        _textRecognitionPresenter.SelectAll();
        TextRecognitionSelection = _textRecognitionPresenter.Selection;
    }

    /// <summary>選択を解除する。</summary>
    public void ClearTextSelection()
    {
        _textRecognitionPresenter.ClearSelection();
        TextRecognitionSelection = _textRecognitionPresenter.Selection;
    }

    /// <summary>表示座標の位置が認識した文字の上かを判定し、指している文字の間を返す。</summary>
    /// <param name="displayPoint">表示座標（DIP）の位置。</param>
    /// <param name="imageDisplayRect">画像の表示矩形（DIP）。</param>
    /// <param name="position">指している文字の間（文字の上でない場合は既定値）。</param>
    /// <returns>文字の上を指している場合は <see langword="true"/>。</returns>
    /// <remarks>
    /// <b>行の矩形の内側だけを「文字の上」とする</b>: 文字の無い余白を押したときは選択を始めず、
    /// プレビューのパン（従来の操作）をそのまま行えるようにするため。<br/>
    /// <b>表示座標から元画像の座標へ戻す</b>: 拡大していても同じ文字を指す。
    /// </remarks>
    public bool TryHitTestRecognizedText(
        EsPoint displayPoint, EsRect imageDisplayRect, out TextRecognitionTextPosition position)
    {
        if (!IsTextRecognitionVisible || TextRecognitionDocument is null)
        {
            position = default;
            return false;
        }

        _textRecognitionPresenter.ImageDisplayRect = imageDisplayRect;
        _textRecognitionPresenter.Measurer = TextRecognitionMeasurer;
        return _textRecognitionPresenter.TryHitTest(displayPoint, out position);
    }

    /// <summary>コピーする文字列を決める（選択があればその範囲、無ければ全体）。</summary>
    /// <returns>コピーする文字列。</returns>
    private string ResolveCopyText()
    {
        return _textRecognitionPresenter.GetText();
    }

    /// <summary>文字列をクリップボードへコピーし、結果をステータスへ反映する。</summary>
    /// <param name="text">コピーする文字列。</param>
    /// <returns>コピーできたかどうか。</returns>
    private Task<bool> CopyRecognizedTextCoreAsync(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            StatusMessage = StatusMessages.TextRecognitionCopyFailed();
            return Task.FromResult(false);
        }

        var copied = _textClipboard.TryWriteText(text);
        StatusMessage = copied
            ? StatusMessages.TextRecognitionCopied()
            : StatusMessages.TextRecognitionCopyFailed();
        return Task.FromResult(copied);
    }

    /// <summary>文字認識のエンジンを取得または設定する（設定へ保存し、認識器を作り直す）。</summary>
    /// <value>既定は <see cref="TextRecognitionEngine.Auto"/>（OneOCR → RapidOCR → Windows の OCR の順に試す）。</value>
    /// <remarks>
    /// <b>変更はすぐに効く</b>（結果と実行中の認識を捨て、選んだエンジンで認識器を作り直す）。<br/>
    /// <b>モデルが無いエンジンを選んだ場合</b>は「利用できない」として扱い、理由を設定画面とツールチップへ出す。
    /// </remarks>
    [ObservableProperty]
    private TextRecognitionEngine _textRecognitionEngine = TextRecognitionEngine.Auto;

    /// <summary>RapidOCR のモデルと DLL を取得中かどうか。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadRapidOcrAssets))]
    private bool _isRapidOcrAssetsDownloading;

    /// <summary>RapidOCR のモデルと DLL の状態の説明を取得または設定する（設定画面に出す）。</summary>
    [ObservableProperty]
    private string _rapidOcrAssetsText = string.Empty;

    /// <summary>RapidOCR のモデルと DLL を取得できるかどうか。</summary>
    /// <value>取得の手段があり、取得中でない場合に <see langword="true"/>。</value>
    public bool CanDownloadRapidOcrAssets => _textRecognizerFactory is not null && !IsRapidOcrAssetsDownloading;

    /// <summary>エンジンが変わったときに認識器を作り直す。</summary>
    /// <param name="value">新しいエンジン。</param>
    /// <remarks>
    /// <b>選び直したら可用性を測り直す</b>（Snipping Tool を入れた直後・モデルを取得した直後でも反映される）。
    /// </remarks>
    partial void OnTextRecognitionEngineChanged(TextRecognitionEngine value)
    {
        _settingsService.Current.TextRecognitionEngine = value;
        if (_textRecognizerFactory is null)
        {
            return;
        }

        CancelTextRecognition();
        TextRecognitionDocument = null;
        IsTextRecognitionVisible = false;

        _textRecognizerFactory.Engine = value;
        var engine = _textRecognizerFactory.Create();
        engine.RefreshAvailability();
        _textRecognizerEngine = engine;
        ApplyTextRecognizer(engine);
        NotifyTextRecognitionAvailabilityChanged();
        UpdateRapidOcrAssetsText();
    }

    /// <summary>RapidOCR のモデルとネイティブ DLL を取得する（利用者の指示で実行する）。</summary>
    /// <remarks>
    /// <b>取得しても自動では切り替えない</b>（選んだエンジンは変えない）。 取得の後は可用性を測り直すため、
    /// 自動を選んでいれば次の認識から RapidOCR も候補になる。
    /// </remarks>
    [RelayCommand]
    public async Task DownloadRapidOcrAssetsAsync()
    {
        if (_textRecognizerFactory is null || IsRapidOcrAssetsDownloading)
        {
            return;
        }

        IsRapidOcrAssetsDownloading = true;
        StatusMessage = StatusMessages.TextRecognitionDownloading();
        try
        {
            var status = await _textRecognizerFactory.DownloadRapidOcrAsync().ConfigureAwait(true);
            UpdateRapidOcrAssetsText(status);

            // 取得したモデルを次の認識から使えるようにする（自動の場合は鎖の各エンジンも測り直す）
            _textRecognizerEngine?.RefreshAvailability();
            NotifyTextRecognitionAvailabilityChanged();
            StatusMessage = status.IsReady
                ? StatusMessages.TextRecognitionDownloadCompleted()
                : StatusMessages.TextRecognitionDownloadFailed();
        }
        catch (OperationCanceledException)
        {
            // 取り消しは利用者の指示であり、失敗として通知しない
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 原因はイベントでホストへ渡す（記録はログの所有者であるアプリが行う）
            StatusMessage = StatusMessages.TextRecognitionDownloadFailed();
            RaiseTextRecognitionFailed(ex, "モデルの取得");
        }
        finally
        {
            IsRapidOcrAssetsDownloading = false;
        }
    }

    /// <summary>RapidOCR の状態の説明を更新する（取得の手段が無い場合は空にする）。</summary>
    /// <param name="status">状態。 null の場合は今の状態を測る。</param>
    private void UpdateRapidOcrAssetsText(RapidOcrAssetStatus? status = null)
    {
        if (_textRecognizerFactory is null)
        {
            RapidOcrAssetsText = string.Empty;
            return;
        }

        var current = status ?? _textRecognizerFactory.GetRapidOcrStatus();
        RapidOcrAssetsText = current.IsReady
            ? TextRecognitionTexts.RapidOcrReady
            : TextRecognitionTexts.RapidOcrMissing(current.MissingCount);
    }

    /// <summary>可用性が変わったことを画面へ通知する。</summary>
    private void NotifyTextRecognitionAvailabilityChanged()
    {
        OnPropertyChanged(nameof(IsTextRecognitionAvailable));
        OnPropertyChanged(nameof(TextRecognitionUnavailableReason));
        OnPropertyChanged(nameof(CanRecognizeText));
        OnPropertyChanged(nameof(CanToggleTextRecognition));
        OnPropertyChanged(nameof(CanDownloadRapidOcrAssets));
    }

    /// <summary>選んだエンジンの認識器を設定する。</summary>
    /// <param name="recognizer">認識器。 利用できない場合は null。</param>
    private void ApplyTextRecognizer(ITextRecognizer? recognizer)
    {
        _textRecognition = recognizer is null
            ? null
            : new TextRecognitionCore(recognizer, _textRecognitionLogger);
        _textRecognitionAvailability = recognizer?.GetAvailability() ?? TextRecognitionAvailability.CreateUnavailable();
    }

    /// <summary>画像の差し替えに合わせて、結果と実行中の認識を捨てる。</summary>
    private void ResetTextRecognition()
    {
        CancelTextRecognition();
        TextRecognitionDocument = null;
        IsTextRecognitionVisible = false;
    }

    /// <summary>実行中の認識を取り消す（次の結果は捨てられる）。</summary>
    private void CancelTextRecognition() => _textRecognitionCancellation?.Cancel();

    /// <summary>保存した画像に対応する結果を書き出す（保存済みでない場合は何もしない）。</summary>
    private void TrySaveTextRecognition()
    {
        if (_textRecognition is null
            || TextRecognitionDocument is not { } document
            || !IsSaved
            || _lastSavedFilePath is not { Length: > 0 } imagePath)
        {
            return;
        }

        try
        {
            _textRecognition.SaveForImage(imagePath, document);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 原因はイベントでホストへ渡す（記録はログの所有者であるアプリが行う）
            StatusMessage = StatusMessages.TextRecognitionResultSaveFailed();
            RaiseTextRecognitionFailed(ex, "保存");
        }
    }

    /// <summary>開いた画像に対応する結果を読み込んで重ね表示する。</summary>
    /// <param name="imagePath">開いた画像のパス。</param>
    private void TryLoadTextRecognition(string imagePath)
    {
        if (_textRecognition is null || PreviewImage is not { } image)
        {
            return;
        }

        if (!_textRecognition.TryLoadForImage(imagePath, out var document)
            || !IsSameSize(document, image))
        {
            // 結果が無い・別の大きさの画像の結果は重ねない（後者は位置がずれる）
            return;
        }

        if (document.Lines.IsDefaultOrEmpty)
        {
            return;
        }

        TextRecognitionDocument = document;
        IsTextRecognitionVisible = true;
    }

    /// <summary>結果の位置が現在の画像と同じ大きさかを返す。</summary>
    /// <param name="document">判定する結果。</param>
    /// <param name="image">現在の画像。</param>
    /// <returns>一致する場合 <see langword="true"/>。</returns>
    private static bool IsSameSize(TextRecognitionDocument document, EsReadOnlyBitmap image)
        => document.ImageWidth == image.Width && document.ImageHeight == image.Height;

    /// <summary><see cref="TextRecognitionFailed"/> を発火する。</summary>
    /// <param name="exception">失敗の原因。</param>
    /// <param name="operation">失敗した操作の名前。</param>
    private void RaiseTextRecognitionFailed(Exception exception, string operation)
        => TextRecognitionFailed?.Invoke(this, new TextRecognitionFailedEventArgs(exception, operation));
}
