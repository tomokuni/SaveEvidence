using EsUtil.Feature.Annotation.Presenter.Editor;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>設定ページの色選択（ColorSelector）の幅を求める。</summary>
/// <remarks>
/// <b>横幅いっぱいへ広げない</b>: 入力欄が広いと、右側に押せない余白が空いて行の右端が揃わない。<br/>
/// <b>幅は表記から決める</b>: <c>#FFFFFFFF</c>（カラーコード）と、代表色の色名のうち最も長い語 + <c>+100%</c>
/// （色名 + 不透明度）の広いほうが描画できる幅にする（代表色の定義は <see cref="AnnotationPaletteCatalog"/> が
/// 単一所有する）。<br/>
/// <b>文字の実寸は UI が測る</b>: 送り幅はフォントと文字整形の実装で決まるため、コアは測れない
/// （<see cref="StatusBarMetrics.ResolveFieldWidths"/> と同じ分担）。
/// </remarks>
public static class SettingsColorSelectorMetrics
{
    /// <summary>幅を決める基準のカラーコード（カラーコード表記の最も長い形）。</summary>
    public const string HexReferenceText = "#FFFFFFFF";

    /// <summary>色名の後ろに付く不透明度の最も長い形。</summary>
    public const string OpacitySuffix = "+100%";

    /// <summary>色の四角・展開ボタン・入力欄の内部余白の見込み（DIP）。</summary>
    /// <remarks>
    /// <b>文字の実寸だけでは足りない</b>: 入力欄は左に現在色の四角（24 DIP）、右に展開ボタン（34 DIP）を持ち、
    /// 文字の左右にも内部余白がある。 見込まないと末尾が切れる（内訳は EsUtil の色選択のレイアウト。
    /// 書式バーが同じコントロールで同じ値を使っている）。
    /// </remarks>
    private const double AdornmentAllowance = 24 + 34 + 14;

    /// <summary>色名のうち最も長い語に不透明度を付けた基準の文字列を取得する。</summary>
    /// <value>例: <c>薄い灰色+100%</c>。</value>
    public static string NameReferenceText { get; } = ResolveNameReferenceText();

    /// <summary>色選択の幅（DIP）を求める。</summary>
    /// <param name="measureAdvance">文字の送り幅（= 実際に描画される文字の幅。 内部余白を含めない）を測る関数（DIP）。</param>
    /// <returns>幅（DIP）。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measureAdvance"/> が null の場合。</exception>
    /// <remarks>幅 = 基準の文字列（カラーコード / 最も長い色名 + 不透明度）の広いほう + 四角と展開ボタンの分。</remarks>
    public static double ResolveWidth(Func<string, double> measureAdvance)
    {
        ArgumentNullException.ThrowIfNull(measureAdvance);

        var hexWidth = measureAdvance(HexReferenceText);
        var nameWidth = measureAdvance(NameReferenceText);
        return Math.Ceiling(Math.Max(hexWidth, nameWidth) + AdornmentAllowance);
    }

    /// <summary>代表色のうち最も長い色名に不透明度を付けた文字列を作る。</summary>
    /// <returns>基準の文字列。</returns>
    private static string ResolveNameReferenceText()
    {
        var longest = string.Empty;
        foreach (var color in AnnotationPaletteCatalog.RepresentativeColors)
        {
            if (color.Name.Length > longest.Length)
            {
                longest = color.Name;
            }
        }

        return string.Concat(longest, OpacitySuffix);
    }
}
