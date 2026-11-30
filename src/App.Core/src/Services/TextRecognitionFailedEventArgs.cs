namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>文字認識（OCR）の操作が失敗したときに渡す引数。</summary>
/// <remarks>
/// <b>例外にせずイベントで通知する</b>: 認識の失敗・結果の保存の失敗はアプリを止めない。
/// 記録（ログ）はホスト（各 UI の <c>AppLog</c>）が行う。
/// </remarks>
public sealed class TextRecognitionFailedEventArgs(Exception exception, string operation) : EventArgs
{
    /// <summary>失敗の原因を取得する。</summary>
    public Exception Exception { get; } = exception;

    /// <summary>失敗した操作の名前を取得する。</summary>
    /// <value>例: <c>認識</c> / <c>保存</c>。</value>
    public string Operation { get; } = operation;
}
