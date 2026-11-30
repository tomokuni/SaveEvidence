using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="AnnotationSelectionColor"/> の解析を検証するテスト。</summary>
public class AnnotationSelectionColorTests
{
    /// <summary>8 桁の 16 進を ARGB として解析することを検証する。</summary>
    [Fact]
    public void 八桁の十六進をARGBとして解析する()
    {
        var color = AnnotationSelectionColor.Resolve("#FF102030");

        Assert.Equal(0xFF, color.A);
        Assert.Equal(0x10, color.R);
        Assert.Equal(0x20, color.G);
        Assert.Equal(0x30, color.B);
    }

    /// <summary>解析できない文字列は透明になることを検証する。</summary>
    /// <param name="text">解析できない文字列。</param>
    /// <remarks>設定の色は「解析できない場合は透明」として扱う（<c>CaptureSettingsMapper</c> と同じ）。</remarks>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#12345")]
    [InlineData("ZZZZZZZZ")]
    public void 解析できない文字列は透明になる(string? text)
    {
        var color = AnnotationSelectionColor.Resolve(text);

        Assert.Equal(0, color.A);
    }

    /// <summary>設定を新しく作ったときの選択枠の色が透明であることを検証する。</summary>
    /// <remarks>既定は <c>#00000000</c>（色を選ぶまで選択枠の線が見えない）。</remarks>
    [Fact]
    public void 設定の初期値は透明になる()
    {
        var settings = new Settings();

        Assert.Equal(AnnotationSelectionColor.Default, settings.AnnotationSelectionBorderColor);
        Assert.Equal(0, AnnotationSelectionColor.Resolve(settings.AnnotationSelectionBorderColor).A);
    }
}
