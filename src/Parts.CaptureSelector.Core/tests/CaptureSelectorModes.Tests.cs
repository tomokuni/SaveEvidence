using EsUtil.Feature.AreaSelector;
using EsUtil.Platform.Core.Capture;
using Xunit;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.Core.Tests;

/// <summary><see cref="CaptureSelectorModes"/> の写像のテスト。</summary>
public class CaptureSelectorModesTests
{
    /// <summary>キャプチャ種別から 4 値モードへ写像することを検証する。</summary>
    [Fact]
    internal void FromCaptureType_キャプチャ種別を4値モードへ写像する()
    {
        Assert.Equal(CaptureSelectorMode.AreaSelect, CaptureSelectorModes.FromCaptureType(CaptureType.AreaSelect));
        Assert.Equal(CaptureSelectorMode.ScreenSelect, CaptureSelectorModes.FromCaptureType(CaptureType.ScreenSelect));
        Assert.Equal(CaptureSelectorMode.WindowSelect, CaptureSelectorModes.FromCaptureType(CaptureType.WindowSelect));
    }

    /// <summary>4 値モードからキャプチャ種別へ写像し、切り出しは null になることを検証する。</summary>
    [Fact]
    internal void ToCaptureType_切り出しはnullを返す()
    {
        Assert.Equal(CaptureType.AreaSelect, CaptureSelectorModes.ToCaptureType(CaptureSelectorMode.AreaSelect));
        Assert.Equal(CaptureType.ScreenSelect, CaptureSelectorModes.ToCaptureType(CaptureSelectorMode.ScreenSelect));
        Assert.Equal(CaptureType.WindowSelect, CaptureSelectorModes.ToCaptureType(CaptureSelectorMode.WindowSelect));
        Assert.Null(CaptureSelectorModes.ToCaptureType(CaptureSelectorMode.Crop));
    }

    /// <summary>4 値モードから領域選択の動作モードへ写像することを検証する。</summary>
    [Fact]
    internal void ToAreaSelectorMode_4値モードを領域選択の動作モードへ写像する()
    {
        Assert.Equal(AreaSelectorMode.Select, CaptureSelectorModes.ToAreaSelectorMode(CaptureSelectorMode.Crop));
        Assert.Equal(AreaSelectorMode.Select, CaptureSelectorModes.ToAreaSelectorMode(CaptureSelectorMode.AreaSelect));
        Assert.Equal(AreaSelectorMode.Highlight, CaptureSelectorModes.ToAreaSelectorMode(CaptureSelectorMode.ScreenSelect));
        Assert.Equal(AreaSelectorMode.Highlight, CaptureSelectorModes.ToAreaSelectorMode(CaptureSelectorMode.WindowSelect));
    }

    /// <summary>ハイライト型と切り出しの判定を検証する。</summary>
    [Fact]
    internal void IsHighlighted_IsCrop_判定する()
    {
        Assert.True(CaptureSelectorModes.IsHighlighted(CaptureSelectorMode.ScreenSelect));
        Assert.True(CaptureSelectorModes.IsHighlighted(CaptureSelectorMode.WindowSelect));
        Assert.False(CaptureSelectorModes.IsHighlighted(CaptureSelectorMode.AreaSelect));
        Assert.False(CaptureSelectorModes.IsHighlighted(CaptureSelectorMode.Crop));

        Assert.True(CaptureSelectorModes.IsCrop(CaptureSelectorMode.Crop));
        Assert.False(CaptureSelectorModes.IsCrop(CaptureSelectorMode.AreaSelect));
    }
}
