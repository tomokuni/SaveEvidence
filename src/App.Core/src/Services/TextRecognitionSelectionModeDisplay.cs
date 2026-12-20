using EsUtil.Feature.TextRecognition;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>文字認識の結果を選択する方式の表示名とメニューの文言（4 つの UI 版で共通）。</summary>
/// <remarks>
/// 選択方式は EsUtil（UI 非依存のライブラリ）の型であり表示名を持たないため、アプリ側の文言を本クラスが単一所有する。<br/>
/// 設定ページの選択肢と、認識結果の文字の上の右クリック メニューの項目は同じ文言を使う。
/// </remarks>
public static class TextRecognitionSelectionModeDisplay
{
    /// <summary>行選択方式の表示名。</summary>
    public const string LineName = "行選択方式";

    /// <summary>矩形選択方式の表示名。</summary>
    public const string RectangleName = "矩形選択方式";

    /// <summary>右クリック メニューの行選択方式の項目。</summary>
    public const string LineMenuText = "行選択方式で選択";

    /// <summary>右クリック メニューの矩形選択方式の項目。</summary>
    public const string RectangleMenuText = "矩形選択方式で選択";

    /// <summary>設定ページの選択肢の説明。</summary>
    public const string Hint =
        "行選択方式は、ドラッグの始点と終点の行の間を行単位で選びます（中間の行は行全体）。 矩形選択方式は、ドラッグの始点と終点を対角とする矩形と重なる文字を選びます。 文字の上の右クリック メニューからも切り替えられます";

    /// <summary>選択できる方式の一覧を取得する。</summary>
    /// <remarks>設定ページの選択肢の並びである（先頭が既定の行選択方式）。</remarks>
    public static IReadOnlyList<TextRecognitionSelectionMode> Options { get; } =
        [TextRecognitionSelectionMode.Line, TextRecognitionSelectionMode.Rectangle];

    /// <summary>選択方式の表示名を取得する。</summary>
    /// <param name="mode">選択方式。</param>
    /// <returns>表示名。</returns>
    public static string Get(TextRecognitionSelectionMode mode)
        => mode == TextRecognitionSelectionMode.Rectangle ? RectangleName : LineName;
}
