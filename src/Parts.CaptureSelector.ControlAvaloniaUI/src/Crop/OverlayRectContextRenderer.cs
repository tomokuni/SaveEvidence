using Avalonia;
using Avalonia.Media;
using EsUtil.Platform.Core.Geometry;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Overlay;
using EsUtil.Ui.AvaloniaUI.Interop.Imaging;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI.Crop;

/// <summary>オーバーレイ矩形（<see cref="OverlayRect"/>）を Avalonia の描画コンテキストへ描画するレンダラー。</summary>
/// <remarks>
/// ルーペの拡大表示に重ねる矩形（自動切り出しの検出矩形等）を、ルーペの描画面へ直接描く。<br/>
/// <b>破線の幾何・可視クリップ・太さはコアが単一所有する</b>（<see cref="OverlayRectLoupeLayout"/>）ため、<br/>
/// 本クラスは列挙された矩形を Avalonia のブラシへ写すだけである（他の UI 版も同じセグメントを使う）。
/// </remarks>
internal static class OverlayRectContextRenderer
{
    /// <summary>矩形をルーペへ描く可視セグメントへ解決して描画する。</summary>
    /// <param name="context">描画先の描画コンテキスト（描画中のみ有効）。 null 不可。</param>
    /// <param name="rect">描画する矩形（対象座標）とスタイル。</param>
    /// <param name="captureTopLeft">ルーペの切り出し領域の左上（対象座標系）。</param>
    /// <param name="scale">対象座標 → ルーペ画像ピクセル座標の変換係数。</param>
    /// <param name="pixelSize">ルーペ画像の一辺のサイズ（ピクセル）。 切り出し領域との交差判定に使用する。</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> が null の場合。</exception>
    /// <remarks>
    /// 矩形が描画範囲外の場合は何もせずに戻る（共有レイアウトが可視セグメントを空へする）。<br/>
    /// 対象座標からルーペ画像ピクセルへの変換とクリップはコアへ委ねる。
    /// </remarks>
    public static void Draw(
        DrawingContext context, OverlayRect rect, EsPoint captureTopLeft, double scale, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var segment in OverlayRectLoupeLayout.EnumerateVisibleSegments(
                     rect, captureTopLeft, scale, pixelSize))
        {
            var bounds = segment.Bounds;
            context.FillRectangle(
                ResolveBrush(segment.Color),
                new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height));
        }
    }

    /// <summary>色に対応するブラシを取得する（半透明は不透明度を保持したブラシにする）。</summary>
    /// <param name="color">描画色（透明度を含む）。</param>
    /// <returns>描画に使うブラシ。</returns>
    /// <remarks>
    /// 半透明は共有キャッシュの対象にしない（不透明度ごとのブラシを無限に作らないため、その都度生成する）。<br/>
    /// 不透明は <see cref="SolidColorBrushCache"/> が共有する。
    /// </remarks>
    private static IBrush ResolveBrush(DrawingColor color)
        => color.A == 255
            ? SolidColorBrushCache.GetOrCreate(color)
            : new SolidColorBrush(Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B));
}
