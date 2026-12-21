using EsUtil.Platform.Core.Geometry;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;

namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Overlay;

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
        var segments = new List<OverlayRectLoupeSegment>();
        if (rect.Bounds.Width <= 0
            || rect.Bounds.Height <= 0
            || pixelSize <= 0
            || zoomLevel <= 0
            || double.IsNaN(zoomLevel)
            || double.IsInfinity(zoomLevel))
        {
            return segments;
        }

        var x = (rect.Bounds.X - captureTopLeft.X) * zoomLevel;
        var y = (rect.Bounds.Y - captureTopLeft.Y) * zoomLevel;
        var width = (rect.Bounds.Width + 1) * zoomLevel;
        var height = (rect.Bounds.Height + 1) * zoomLevel;
        if (x + width < 0
            || y + height < 0
            || x > pixelSize
            || y > pixelSize)
        {
            return segments;
        }

        var thickness = CropBoundsMath.RoundToPixel(OverlayRectLayout.EffectiveThickness(rect.Thickness));
        var half = Math.Max(0, thickness / 2.0);
        var dashed = OverlayLineDash.IsDashed(rect.Style);
        var (dashLengthValue, gapLengthValue) = OverlayLineDash.Get(rect.Style);
        var dashLength = CropBoundsMath.RoundToPixel(dashLengthValue);
        var gapLength = CropBoundsMath.RoundToPixel(gapLengthValue);

        void AddSpan(OverlayDashWalk.Span span)
        {
            var fixedPixel = CropBoundsMath.RoundToPixel(span.FixedCoord);
            EsRect bounds = span.Horizontal
                ? new EsRect(span.From, fixedPixel - half, (span.To - span.From) + 1, (half * 2) + 1)
                : new EsRect(fixedPixel - half, span.From, (half * 2) + 1, (span.To - span.From) + 1);

            var left = Math.Clamp(bounds.X, 0, pixelSize);
            var top = Math.Clamp(bounds.Y, 0, pixelSize);
            var right = Math.Clamp(bounds.Right, 0, pixelSize);
            var bottom = Math.Clamp(bounds.Bottom, 0, pixelSize);
            if (right <= left || bottom <= top)
            {
                return;
            }

            var color = dashed && span.Index % 2 == 1 ? rect.Background : rect.Foreground;
            segments.Add(new OverlayRectLoupeSegment(
                new EsRect(left, top, right - left, bottom - top),
                color));
        }

        OverlayDashWalk.ForEach(
            new EsPoint(x, y),
            new EsPoint(x + width, y),
            dashed,
            dashLength,
            gapLength,
            AddSpan);
        OverlayDashWalk.ForEach(
            new EsPoint(x, y + height),
            new EsPoint(x + width, y + height),
            dashed,
            dashLength,
            gapLength,
            AddSpan);
        OverlayDashWalk.ForEach(
            new EsPoint(x, y),
            new EsPoint(x, y + height),
            dashed,
            dashLength,
            gapLength,
            AddSpan);
        OverlayDashWalk.ForEach(
            new EsPoint(x + width, y),
            new EsPoint(x + width, y + height),
            dashed,
            dashLength,
            gapLength,
            AddSpan);

        return segments;
    }
}
