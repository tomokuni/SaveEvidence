using System.Globalization;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>ステータスバーへ出す通知メッセージ（操作の結果）の文言。</summary>
/// <remarks>
/// 文言は本クラスが単一所有する（UI 版ごとに文言・有無がずれないようにする）。<br/>
/// 実際の設定は <see cref="ViewModels.MainViewModel"/> が行い、UI 層は結果の表示だけを担う。<br/>
/// 表記は全 UI 版で共通（例: <c>キャプチャしました（640 x 480）</c>）。
/// </remarks>
public static class StatusMessages
{
    /// <summary>撮影が確定したことを通知する文言を取得する。</summary>
    /// <param name="width">確定した画像の幅（ピクセル）。</param>
    /// <param name="height">確定した画像の高さ（ピクセル）。</param>
    /// <returns>通知の文言。</returns>
    public static string CaptureCompleted(int width, int height) => $"キャプチャしました（{Size(width, height)}）";

    /// <summary>切り出しが確定したことを通知する文言を取得する。</summary>
    /// <param name="width">切り出した範囲の幅（ピクセル）。</param>
    /// <param name="height">切り出した範囲の高さ（ピクセル）。</param>
    /// <returns>通知の文言。</returns>
    public static string CropCompleted(int width, int height) => $"切り出しました（{Size(width, height)}）";

    /// <summary>クリップボードから画像を貼り付けたことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string PasteCompleted() => "クリップボードの画像を貼り付けました。";

    /// <summary>クリップボードに画像が無いことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string PasteUnavailable() => "クリップボードに画像がありません。";

    /// <summary>画像を保存したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言（<c>保存しました</c>）。</returns>
    /// <remarks>
    /// 保存後のステータスは撮影の通知（<see cref="CaptureCompleted"/>）を置き換える<br/>
    /// （「キャプチャしました」と「保存しました」が並ぶと、どちらが現在の状態か読めない）。<br/>
    /// 日時は出さない（保存したファイル名はステータスバーへ別に出ており、日時はファイル名から読める）。
    /// </remarks>
    public static string SaveCompleted() => "保存しました";

    /// <summary>画像の保存に失敗したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string SaveFailed() => "保存できませんでした（保存先フォルダを確認してください）。";

    /// <summary>自動保存を中止したこと（同名のファイルがある）を通知する文言を取得する。</summary>
    /// <param name="fileName">保存しようとしたファイル名。</param>
    /// <returns>通知の文言。</returns>
    /// <remarks>
    /// 自動保存は確認ダイアログを出さないため、同名のファイルは上書きせずに中止する<br/>
    /// （利用者のファイルを無言で壊さない）。
    /// </remarks>
    public static string AutoSaveSkipped(string fileName)
        => $"自動保存しませんでした（同名のファイルがあります: {fileName}）。";

    /// <summary>保存を実行できない状態であることを通知する文言を取得する。</summary>
    /// <param name="hasInvalidTemplate">ファイル名テンプレートが無効かどうか。</param>
    /// <param name="validationMessage">テンプレートの検証結果（有効時は null）。</param>
    /// <returns>通知の文言。</returns>
    public static string SaveUnavailable(bool hasInvalidTemplate, string? validationMessage)
        => hasInvalidTemplate
            ? $"ファイル名テンプレートが無効です: {validationMessage}"
            : "保存できる状態ではありません（画像が無い・初期画像・保存済み（画像が変わっていない）・保存先が不正）。";

    /// <summary>自動切り出しで矩形を検出したことを通知する文言を取得する。</summary>
    /// <param name="count">検出した矩形の数。</param>
    /// <returns>通知の文言。</returns>
    public static string AutoCropDetected(int count)
        => $"自動切り出し: {count} 個のウィンドウを検出しました。ダブルクリックで確定してください。";

    /// <summary>自動切り出しで矩形を検出できなかったことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string AutoCropNotFound() => "自動切り出し: ウィンドウを検出できませんでした。";

    /// <summary>自動切り出しをキャンセルしたことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string AutoCropCanceled() => "自動切り出しをキャンセルしました。";

    /// <summary>注釈を削除したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    /// <remarks>
    /// 削除は取り消せる（<c>Ctrl+Z</c>）ため、それを添えて操作の結果だけでなく戻し方も伝える。
    /// </remarks>
    public static string AnnotationDeleted() => "注釈を削除しました（Ctrl+Z で元に戻せます）。";

    /// <summary>文字認識を開始したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionStarted() => "文字を認識しています…";

    /// <summary>文字認識が完了したことを通知する文言を取得する。</summary>
    /// <param name="lineCount">認識した行の数。</param>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionCompleted(int lineCount)
        => string.Create(CultureInfo.InvariantCulture, $"文字を認識しました（{lineCount} 行）");

    /// <summary>文字が見つからなかったことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionNoText() => "文字が見つかりませんでした。";

    /// <summary>文字認識を利用できないことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    /// <remarks>Windows の OCR 言語が入っていない環境で使う（設定への導線は文言で示す）。</remarks>
    public static string TextRecognitionUnavailable()
        => "文字認識を利用できません（Windows の OCR 言語がインストールされていません）。";

    /// <summary>RapidOCR のモデルを取得していることを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionDownloading() => "RapidOCR のモデルを取得しています…";

    /// <summary>RapidOCR のモデルの取得が完了したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionDownloadCompleted() => "RapidOCR のモデルを取得しました。";

    /// <summary>RapidOCR のモデルを取得できなかったことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionDownloadFailed()
        => "RapidOCR のモデルを取得できませんでした（ネットワークをご確認ください）。";

    /// <summary>文字認識に失敗したことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionFailed() => "文字認識に失敗しました。";

    /// <summary>文字認識の結果を保存できなかったことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    /// <remarks>画像の保存は成功しているため、結果が残らないことだけを伝える。</remarks>
    public static string TextRecognitionResultSaveFailed() => "文字認識の結果を保存できませんでした。";

    /// <summary>認識した文字をコピーしたことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionCopied() => "文字をコピーしました。";

    /// <summary>認識した文字をコピーできなかったことを通知する文言を取得する。</summary>
    /// <returns>通知の文言。</returns>
    public static string TextRecognitionCopyFailed() => "文字をコピーできませんでした。";

    /// <summary>「幅 x 高さ」の表記を取得する（カルチャに依存させない）。</summary>
    /// <param name="width">幅（ピクセル）。</param>
    /// <param name="height">高さ（ピクセル）。</param>
    /// <returns>表記。</returns>
    private static string Size(int width, int height)
        => string.Create(CultureInfo.InvariantCulture, $"{width} x {height}");
}
