using EsUtil.Platform.Core.Geometry;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;
using Xunit;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Tests.Presentation;

/// <summary><see cref="OverlayRectLoupeLayout"/> のルーペ矩形幾何テスト。</summary>
public class OverlayRectLoupeLayoutTests
{
    [Fact]
    internal void EnumerateVisibleSegments_実線は前景色のセグメントを返す()
    {
        var rect = new OverlayRect(
            new EsRect(10, 10, 10, 10),
            OverlayLineStyle.Solid,
            DrawingColor.Red,
            DrawingColor.Blue,
            2);

        var segments = OverlayRectLoupeLayout.EnumerateVisibleSegments(rect, new EsPoint(0, 0), 2, 64);

        Assert.NotEmpty(segments);
        Assert.All(segments, segment => Assert.Equal(DrawingColor.Red, segment.Color));
        Assert.All(segments, segment =>
        {
            Assert.True(segment.Bounds.X >= 0);
            Assert.True(segment.Bounds.Y >= 0);
            Assert.True(segment.Bounds.Right <= 64);
            Assert.True(segment.Bounds.Bottom <= 64);
        });
    }

    [Fact]
    internal void EnumerateVisibleSegments_破線は前景と背景を交互に返す()
    {
        var rect = new OverlayRect(
            new EsRect(10, 10, 10, 10),
            OverlayLineStyle.Dashed,
            DrawingColor.Red,
            DrawingColor.Blue,
            2);

        var segments = OverlayRectLoupeLayout.EnumerateVisibleSegments(rect, new EsPoint(0, 0), 2, 64);

        Assert.Contains(segments, segment => segment.Color == DrawingColor.Red);
        Assert.Contains(segments, segment => segment.Color == DrawingColor.Blue);
    }

    [Fact]
    internal void EnumerateVisibleSegments_ルーペ面外の矩形は空を返す()
    {
        var rect = new OverlayRect(
            new EsRect(100, 100, 10, 10),
            OverlayLineStyle.Solid,
            DrawingColor.Red,
            DrawingColor.Blue,
            2);

        var segments = OverlayRectLoupeLayout.EnumerateVisibleSegments(rect, new EsPoint(0, 0), 1, 64);

        Assert.Empty(segments);
    }

    [Fact]
    internal void EnumerateVisibleSegments_画像座標をルーペ座標へ拡大する()
    {
        var rect = new OverlayRect(
            new EsRect(10, 10, 1, 1),
            OverlayLineStyle.Solid,
            DrawingColor.Red,
            DrawingColor.Blue,
            2);

        var segments = OverlayRectLoupeLayout.EnumerateVisibleSegments(rect, new EsPoint(8, 8), 2, 64);

        Assert.NotEmpty(segments);
        Assert.All(segments, segment =>
        {
            Assert.True(segment.Bounds.X >= 4 - 1);
            Assert.True(segment.Bounds.Y >= 4 - 1);
            Assert.True(segment.Bounds.Right <= 64);
            Assert.True(segment.Bounds.Bottom <= 64);
        });
    }
}
