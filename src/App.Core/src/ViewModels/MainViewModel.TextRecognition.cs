using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.Core.Services;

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
    /// <summary>認識の窓口（認識器が注入されていない場合は null）。</summary>
    private readonly TextRecognitionCore? _textRecognition;

    /// <summary>認識を実行できるかどうかと使える言語（起動時に 1 回だけ取得する）。</summary>
    private readonly TextRecognitionAvailability _textRecognitionAvailability;

    /// <summary>認識した文字をクリップボードへ書く手段。</summary>
    private readonly IClipboardService _textClipboard;

    /// <summary>実行中の認識の取り消し（実行していない場合は null）。</summary>
    private CancellationTokenSource? _textRecognitionCancellation;

    /// <summary>文字認識の結果（未認識の場合は null）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTextRecognition))]
    [NotifyPropertyChangedFor(nameof(RecognizedText))]
    [NotifyPropertyChangedFor(nameof(RecognizedLanguageText))]
    private TextRecognitionDocument? _textRecognitionDocument;

    /// <summary>認識を実行中かどうか。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRecognizeText))]
    private bool _isTextRecognizing;

    /// <summary>認識結果を画像へ重ねて表示するかどうか。</summary>
    [ObservableProperty]
    private bool _isTextRecognitionVisible;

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

    /// <summary>文字認識（OCR）の操作が失敗したときに発生する。</summary>
    /// <remarks>
    /// 認識の失敗と結果の保存の失敗を通知する（アプリは処理を続ける）。 記録（ログ）はホスト（アプリ）が行う。
    /// </remarks>
    public event EventHandler<TextRecognitionFailedEventArgs>? TextRecognitionFailed;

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
            var document = await _textRecognition.RecognizeAsync(image, cancellation.Token);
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

    /// <summary>認識した文字列をクリップボードへコピーする。</summary>
    /// <returns>コピーできたかどうか。</returns>
    [RelayCommand]
    public Task<bool> CopyRecognizedTextAsync()
    {
        var text = RecognizedText;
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

        var document = _textRecognition.TryLoadForImage(imagePath);
        if (document is null || !IsSameSize(document, image))
        {
            // 別の大きさの画像の結果は重ねない（位置がずれる）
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
