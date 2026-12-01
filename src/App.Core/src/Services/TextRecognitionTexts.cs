using System.Globalization;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>文字認識（OCR）の重ね表示・操作の文言。</summary>
/// <remarks>
/// <b>結果は画像へ重ねて描く</b>（右側のパネルは持たない）。 文言は本クラスが単一所有する
/// （4 つの UI 版で同じ表記にする）。
/// </remarks>
internal static class TextRecognitionTexts
{
    /// <summary>ツールバーのボタンの説明。</summary>
    internal const string ToolTip = "画像から文字を認識し、画像へ重ねて表示します";

    /// <summary>文字認識を利用できないときの説明。</summary>
    internal const string UnavailableToolTip = "文字認識を利用できません（選んだエンジンを使えません。 設定の「文字認識設定」をご確認ください）";

    /// <summary>認識した文字をコピーするボタンの説明。</summary>
    internal const string CopyToolTip = "認識した文字をコピーします";

    /// <summary>メニューの文字認識の項目。</summary>
    internal const string MenuRecognize = "Text - 文字認識";

    /// <summary>メニューの認識した文字をコピーする項目。</summary>
    internal const string MenuCopy = "Text - 認識した文字をコピー";

    /// <summary>メニューの重ね表示を終了する項目。</summary>
    internal const string MenuHide = "Text - 重ね表示を終了";

    /// <summary>RapidOCR のモデルと DLL が揃っているときの説明。</summary>
    internal const string RapidOcrReady = "RapidOCR のモデルと DLL は揃っています";

    /// <summary>RapidOCR のモデルと DLL が不足しているときの説明を取得する。</summary>
    /// <param name="missingCount">不足しているファイルの数。</param>
    /// <returns>説明。</returns>
    internal static string RapidOcrMissing(int missingCount)
        => string.Create(CultureInfo.InvariantCulture, $"RapidOCR はモデルと DLL が {missingCount} 個不足しています（取得できます）");

    /// <summary>使われた言語の表示を取得する。</summary>
    /// <param name="languageTag">言語のタグ（例: <c>ja-JP</c>）。</param>
    /// <returns>表示用の文言。</returns>
    internal static string Language(string languageTag) => $"言語: {languageTag}";
}
