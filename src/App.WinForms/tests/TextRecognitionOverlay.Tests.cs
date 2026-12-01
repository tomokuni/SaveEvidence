using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Geometry;
using EsUtil.SaveEvidence.App.WinForms.Views;
using Xunit;

namespace EsUtil.SaveEvidence.App.WinForms.Tests;

/// <summary>文字認識の重ね表示（行の下地と文字）が実際に描かれることを検証する。</summary>
/// <remarks>
/// <b>描画計画の幾何だけでは足りない</b>: 計画が正しくても UI が矩形と文字を描かなければ利用者には見えない。
/// GDI+ のビットマップへ描いて画素を読み、<b>行の位置だけが塗られ、それ以外は透明のまま</b>であることと、
/// 行の位置に文字が描かれることを確かめる。<br/>
/// 描画は <see cref="Bitmap"/> と <c>Graphics.FromImage</c> だけで完結するため、ウィンドウを必要としない。
/// </remarks>
public class TextRecognitionOverlayTests
{
    /// <summary>行の位置だけが下地で塗られ、それ以外は背景のままであることを検証する。</summary>
    [Fact]
    public void 行の位置だけを塗りそれ以外は覆わない()
    {
        using var overlay = CreateOverlay(
            new TextRecognitionDrawPlan(
                [new TextRecognitionDrawLine(new EsRect(0, 30, 100, 20), "", 14)],
                [],
                0));

        using var bitmap = Paint(overlay);

        // 行の外は画像エリアの背景のまま（灰色の覆いを描かない）
        var outside = bitmap.GetPixel(50, 10);
        Assert.Equal(AppStyles.ImageAreaBackground.ToArgb(), outside.ToArgb());

        // 行の下地は不透明の緑
        var line = bitmap.GetPixel(50, 40);
        Assert.Equal(255, line.A);
        Assert.Equal(255, line.G);
        Assert.Equal(0, line.R);
    }

    /// <summary>行の位置に認識した文字が描かれることを検証する。</summary>
    [Fact]
    public void 行の位置に文字を描く()
    {
        using var overlay = CreateOverlay(
            new TextRecognitionDrawPlan(
                [new TextRecognitionDrawLine(new EsRect(0, 30, 200, 40), "文字認識", 24)],
                [],
                0));

        using var bitmap = Paint(overlay);

        // 行の下地（白）とは違う濃い画素が 1 つ以上ある
        var hasInk = false;
        for (var x = 0; x < 200 && !hasInk; x++)
        {
            for (var y = 30; y < 70 && !hasInk; y++)
            {
                var pixel = bitmap.GetPixel(x, y);
                hasInk = pixel.R < 128 && pixel.G < 128 && pixel.B < 128;
            }
        }

        Assert.True(hasInk, "行の位置に文字が描かれていない");
    }

    /// <summary>テスト用の重ね表示を作る（行の下地を緑にする）。</summary>
    /// <param name="plan">描画する計画。</param>
    /// <returns>重ね表示。 破棄は呼び出し側。</returns>
    private static TextRecognitionOverlay CreateOverlay(TextRecognitionDrawPlan plan)
    {
        var overlay = new TextRecognitionOverlay();
        overlay.SetAppearance(TextRecognitionAppearance.Default with
        {
            LineBackgroundColor = Color.FromArgb(255, 0, 255, 0),
            TextColor = Color.FromArgb(255, 0, 0, 0),
        });
        overlay.SetPlan(plan, null);
        return overlay;
    }

    /// <summary>重ね表示をビットマップへ描く。</summary>
    /// <param name="overlay">描く重ね表示。</param>
    /// <returns>描いたビットマップ。 破棄は呼び出し側。</returns>
    private static Bitmap Paint(TextRecognitionOverlay overlay)
    {
        const int size = 200;

        // 透明で初期化する（行の外が本当に覆われていないことを確かめる）
        var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            overlay.PaintTo(graphics, new Size(size, size), 1);
        }

        return bitmap;
    }
}
