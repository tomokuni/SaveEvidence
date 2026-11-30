using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="AnnotationDraftSettings"/> の写しと判定を検証するテスト。</summary>
/// <remarks>
/// 3 つの UI 版で既定値の適用が抜けていた（設定ページの「注釈」が効かず、新規作成が常にコアの既定値だった）。
/// ここでは「設定の項目名を拾えること」と「設定の値が既定値へ写ること」を確かめる。
/// </remarks>
public class AnnotationDraftSettingsTests
{
    /// <summary>注釈の既定値の元になる設定の項目名を拾うことを検証する。</summary>
    /// <param name="propertyName">設定の項目名。</param>
    [Theory]
    [InlineData(nameof(Settings.AnnotationFrameBorderColor))]
    [InlineData(nameof(Settings.AnnotationFrameBorderThickness))]
    [InlineData(nameof(Settings.AnnotationFrameFillColor))]
    [InlineData(nameof(Settings.AnnotationFrameCornerRadius))]
    [InlineData(nameof(Settings.AnnotationBubbleBorderColor))]
    [InlineData(nameof(Settings.AnnotationBubbleFillColor))]
    [InlineData(nameof(Settings.AnnotationTextColor))]
    [InlineData(nameof(Settings.AnnotationTextFontSize))]
    [InlineData(nameof(Settings.AnnotationBodyPadding))]
    [InlineData(nameof(Settings.AnnotationTailWidth))]
    public void 既定値の元になる項目を拾う(string propertyName)
        => Assert.True(AnnotationDraftSettings.IsSource(propertyName));

    /// <summary>既定値の元にならない項目は拾わないことを検証する。</summary>
    /// <param name="propertyName">設定の項目名。 null も含む。</param>
    [Theory]
    [InlineData(null)]
    [InlineData(nameof(Settings.ColorTextFormat))]
    [InlineData(nameof(Settings.ThemeMode))]
    [InlineData(nameof(Settings.AnnotationSelectionBorderColor))]
    public void 既定値の元にならない項目は拾わない(string? propertyName)
        => Assert.False(AnnotationDraftSettings.IsSource(propertyName));

    /// <summary>設定の値が新規作成の既定値へ写ることを検証する。</summary>
    [Fact]
    public void 設定の値を既定値へ写す()
    {
        var settings = new Settings
        {
            AnnotationFrameBorderColor = "#FF102030",
            AnnotationFrameBorderThickness = 5,
            AnnotationFrameFillColor = "#40102030",
            AnnotationFrameCornerRadius = 12,
            AnnotationBubbleBorderColor = "#FF203040",
            AnnotationBubbleFillColor = "#FFEEEEEE",
            AnnotationTextColor = "#FF010203",
            AnnotationTextFontSize = 20,
            AnnotationBodyPadding = 8,
            AnnotationTailWidth = 16,
        };

        var defaults = AnnotationDraftSettings.Resolve(settings);

        Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0x10, 0x20, 0x30), defaults.FrameAppearance.Border);
        Assert.Equal(5, defaults.FrameAppearance.BorderThickness);
        Assert.Equal(System.Drawing.Color.FromArgb(0x40, 0x10, 0x20, 0x30), defaults.FrameAppearance.Fill);
        Assert.Equal(12, defaults.FrameAppearance.CornerRadius);
        Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0x20, 0x30, 0x40), defaults.BubbleAppearance.Border);
        Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0xEE, 0xEE, 0xEE), defaults.BubbleAppearance.Fill);
        Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0x01, 0x02, 0x03), defaults.TextStyle.Color);
        Assert.Equal(20, defaults.TextStyle.FontSize);
        Assert.Equal(8, defaults.BodyPadding);
        Assert.Equal(16, defaults.TailWidth);
    }

    /// <summary>設定が null の場合は例外になることを検証する。</summary>
    [Fact]
    public void 設定がnullの場合は例外になる()
        => Assert.Throws<ArgumentNullException>(() => AnnotationDraftSettings.Resolve(null!));
}
