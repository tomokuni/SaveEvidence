using EsUtil.Platform.Core.Geometry;
namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;

/// <summary>外部提供矩形をルーペ画像へ描画する幾何を単一所有する。</summary>
/// <remarks>
/// 対象座標からルーペ画像ピクセルへの変換、ルーペ面へのクリップ、破線の区間列挙、枠線の太さを本クラスへ集約する。<br/>
/// 各 UI は本クラスが返した矩形と色を自 UI の塗り APIへ写すだけにする。
/// </remarks>
public static class OverlayRectLoupeLayout
{
    /// <summary>矩形をルーペへ描く可視セグメントへ分解する。</summary>
    /// <param name="rect">対象座標の矩形と外観。</param>
    /// <param name="captureTopLeft">ルーペの切り出し領域の左上（対象座標）。</param>
    /// <param name="zoomLevel">対象座標からルーペ画像ピクセルへの拡大率。</param>
    /// <param name="pixelSize">ルーペ画像の一辺（ピクセル）。</param>
    /// <returns>ルーペ面内にクリップ済みの描画矩形と色。</returns>
    public static IReadOnlyList<OverlayRectLoupeSegment> EnumerateVisibleSegments(
        OverlayRect rect, EsPoint captureTopLeft, double zoomLevel, int pixelSize)
    {
        if (rect.Bounds.Width <= 0
            || rect.Bounds.Height <= 0
            || pixelSize <= 0
            || zoomLevel <= 0
            || double.IsNaN(zoomLevel)
            || double.IsInfinity(zoomLevel))
        {
            return [];
        }

        var thickness = OverlayRectLayout.EffectiveThickness(rect.Thickness);
        var dashed = OverlayLineDash.IsDashed(rect.Style);
        var (dashLengthValue, gapLengthValue) = OverlayLineDash.Get(rect.Style);
        var loupeSegments = EsLoupeOverlayRasterizer.EnumerateVisibleSegments(
            new EsRect(
                rect.Bounds.X,
                rect.Bounds.Y,
                rect.Bounds.Width,
                rect.Bounds.Height,
                EsRectInterval.Closed),
            captureTopLeft,
            zoomLevel,
            pixelSize,
            thickness,
            dashed,
            (int)dashLengthValue,
            (int)gapLengthValue);

        var result = new List<OverlayRectLoupeSegment>(loupeSegments.Count);
        foreach (var segment in loupeSegments)
        {
            result.Add(new OverlayRectLoupeSegment(
                segment.Bounds,
                segment.IsForeground ? rect.Foreground : rect.Background));
        }

        return result;
    }
}
