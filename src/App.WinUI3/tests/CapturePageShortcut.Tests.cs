using EsUtil.SaveEvidence.App.WinUI3.Views;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;
using Windows.System;
using Xunit;

namespace EsUtil.SaveEvidence.App.WinUI3.Tests;

/// <summary><see cref="CapturePage.ResolveCropSessionKeyAction"/> の単体テスト。</summary>
/// <remarks>
/// 切り出し中の Enter / Escape がフォーカスの状態に依存せず確定 / キャンセルへ写ることを固定する。
/// </remarks>
public class CapturePageShortcutTests
{
    /// <summary>Enter は確定へ、Escape はキャンセルへ写る。</summary>
    [Theory]
    [InlineData(VirtualKey.Enter, CropSessionAction.Confirm)]
    [InlineData(VirtualKey.Escape, CropSessionAction.Cancel)]
    internal void ResolveCropSessionKeyAction_切り出しキーを動作へ写す(VirtualKey key, CropSessionAction action)
    {
        Assert.Equal(action, CapturePage.ResolveCropSessionKeyAction(key));
    }

    /// <summary>切り出し以外のキーには動作を割り当てない。</summary>
    [Theory]
    [InlineData(VirtualKey.R)]
    [InlineData(VirtualKey.Space)]
    internal void ResolveCropSessionKeyAction_切り出し以外は動作なし(VirtualKey key)
    {
        Assert.Null(CapturePage.ResolveCropSessionKeyAction(key));
    }
}
