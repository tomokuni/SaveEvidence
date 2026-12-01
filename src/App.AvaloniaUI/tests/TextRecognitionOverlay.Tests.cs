using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Geometry;
using EsUtil.SaveEvidence.App.AvaloniaUI.Controls;
using Xunit;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Tests;

/// <summary>文字認識の重ね表示（マスクと文字）が実際に描かれることを検証する。</summary>
/// <remarks>
/// <b>描画計画の幾何だけでは足りない</b>: 計画が正しくても UI が矩形と文字を描かなければ利用者には見えない。
/// Skia のヘッドレス描画で画素を読み、文字の位置の外が覆われ、文字の位置に文字が描かれることを確かめる。
/// </remarks>
public sealed class TextRecognitionOverlayTests
{
    /// <summary>文字の位置の外がマスク色で覆われ、文字の位置は行の下地で塗られることを確認する。</summary>
    [AvaloniaFact]
    internal void Overlay_paints_mask_around_text()
    {
        const int size = 100;
        const int stride = size * 4;
        var overlay = new TextRecognitionOverlay
        {
            Width = size,
            Height = size,
            Appearance = TextRecognitionAppearance.Default with
            {
                MaskColor = DrawingColor.FromArgb(255, 255, 0, 0),
                LineBackgroundColor = DrawingColor.FromArgb(255, 0, 255, 0),
            },
            Plan = new TextRecognitionDrawPlan(
                [new EsRect(0, 0, 100, 30), new EsRect(0, 50, 100, 50)],
                [new TextRecognitionDrawLine(new EsRect(0, 30, 100, 20), "", 14)],
                [],
                0),
        };

        overlay.Measure(new Size(size, size));
        overlay.Arrange(new Rect(0, 0, size, size));

        using var target = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        target.Render(overlay);

        var buffer = Marshal.AllocHGlobal(stride * size);
        try
        {
            target.CopyPixels(new PixelRect(0, 0, size, size), buffer, stride * size, stride);

            // BGRA（乗算済み）。 マスクの画素は不透明の赤、行の下地は不透明の緑
            var masked = ReadPixel(buffer, stride, x: 50, y: 10);
            Assert.True(masked.Alpha > 200, $"masked pixel alpha={masked.Alpha}");
            Assert.True(masked.Red > 200, $"masked pixel red={masked.Red}");

            var line = ReadPixel(buffer, stride, x: 50, y: 40);
            Assert.Equal(255, line.Alpha);
            Assert.True(line.Green > 200, $"line pixel green={line.Green}");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// 実際の認識結果に近い行の並びで、行の位置に文字が描かれ、それ以外が覆われることを確認する
    /// （Snipping Tool と同じく、認識した文字を画像の上の同じ位置へ重ねる）。
    /// </summary>
    [AvaloniaFact]
    internal void Overlay_draws_recognized_text_in_place()
    {
        const int imageWidth = 400;
        const int imageHeight = 300;
        const int displayWidth = imageWidth * 2;
        const int displayHeight = imageHeight * 2;
        const int stride = displayWidth * 4;

        // 元画像 400x300 を 800x600（2 倍）で表示した想定。 行は 3 行
        var document = new TextRecognitionDocument(
            imageWidth,
            imageHeight,
            "ja",
            "test",
            [
                Line("1 行目", 20, 30, 200, 30),
                Line("2 行目", 20, 100, 120, 24),
                Line("3 行目", 20, 200, 300, 30),
            ]);

        var presenter = new TextRecognitionPresenter();
        var plan = presenter.ResolveDrawPlan(document, new EsRect(0, 0, displayWidth, displayHeight));
        var overlay = new TextRecognitionOverlay
        {
            Width = displayWidth,
            Height = displayHeight,
            Appearance = presenter.Appearance with { MaskColor = DrawingColor.FromArgb(255, 0, 0, 255) },
            Plan = plan,
        };

        overlay.Measure(new Size(displayWidth, displayHeight));
        overlay.Arrange(new Rect(0, 0, displayWidth, displayHeight));

        using var target = new RenderTargetBitmap(new PixelSize(displayWidth, displayHeight), new Vector(96, 96));
        target.Render(overlay);
        var buffer = Marshal.AllocHGlobal(stride * displayHeight);
        try
        {
            target.CopyPixels(new PixelRect(0, 0, displayWidth, displayHeight), buffer, stride * displayHeight, stride);

            // 行の無い場所（余白）は覆われる
            Assert.True(ReadPixel(buffer, stride, 600, 20).Alpha > 200);
            Assert.True(ReadPixel(buffer, stride, 20, 500).Alpha > 200);

            // 行の位置には文字が描かれる（下地の白とは違う濃い画素が 1 つ以上ある）
            var hasInk = false;
            for (var x = 40; x < 440 && !hasInk; x++)
            {
                for (var y = 60; y < 120 && !hasInk; y++)
                {
                    var pixel = ReadPixel(buffer, stride, x, y);
                    if (pixel.Red < 128 && pixel.Green < 128 && pixel.Blue < 128)
                    {
                        hasInk = true;
                    }
                }
            }

            Assert.True(hasInk, "行の位置に文字が描かれていない");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        static TextRecognitionDocumentLine Line(string text, int x, int y, int width, int height)
        {
            var bounds = new EsRectInt(x, y, width, height);
            return new TextRecognitionDocumentLine(
                text,
                bounds,
                [new EsUtil.Platform.Core.Ocr.TextRecognitionWord(text, bounds)]);
        }
    }

    /// <summary>選択した文字の範囲が選択色で覆われることを確認する（文字の下へ描く）。</summary>
    [AvaloniaFact]
    internal void Overlay_paints_selection_under_text()
    {
        const int width = 100;
        const int height = 40;
        const int stride = width * 4;
        var overlay = new TextRecognitionOverlay
        {
            Width = width,
            Height = height,
            Appearance = TextRecognitionAppearance.Default with
            {
                LineBackgroundColor = DrawingColor.FromArgb(255, 255, 255, 255),
                SelectionColor = DrawingColor.FromArgb(255, 0, 255, 0),
            },
            Plan = new TextRecognitionDrawPlan(
                [],
                [new TextRecognitionDrawLine(new EsRect(0, 0, width, height), "", 14)],
                [new EsRect(10, 0, 30, height)],
                0),
        };

        overlay.Measure(new Size(width, height));
        overlay.Arrange(new Rect(0, 0, width, height));

        using var target = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        target.Render(overlay);
        var buffer = Marshal.AllocHGlobal(stride * height);
        try
        {
            target.CopyPixels(new PixelRect(0, 0, width, height), buffer, stride * height, stride);

            // 選択の範囲は緑、外は白（行の下地）
            var selected = ReadPixel(buffer, stride, 20, 20);
            Assert.True(selected.Green > 200, $"selected pixel green={selected.Green}");
            var plain = ReadPixel(buffer, stride, 70, 20);
            Assert.True(plain.Red > 200 && plain.Green > 200, $"plain pixel={plain}");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
    /// <summary>画素を 1 つ読む（BGRA の並び）。</summary>
    /// <param name="buffer">画素の先頭。</param>
    /// <param name="stride">1 行のバイト数。</param>
    /// <param name="x">X 座標。</param>
    /// <param name="y">Y 座標。</param>
    /// <returns>読み取った画素。</returns>
    private static (byte Blue, byte Green, byte Red, byte Alpha) ReadPixel(IntPtr buffer, int stride, int x, int y)
    {
        var offset = (y * stride) + (x * 4);
        return (
            Marshal.ReadByte(buffer, offset),
            Marshal.ReadByte(buffer, offset + 1),
            Marshal.ReadByte(buffer, offset + 2),
            Marshal.ReadByte(buffer, offset + 3));
    }
}
