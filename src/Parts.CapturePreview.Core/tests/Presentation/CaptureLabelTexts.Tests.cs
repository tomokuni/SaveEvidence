using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;
using EsUtil.SaveEvidence.Parts.CaptureSelector.Core;
using Xunit;

namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Tests.Presentation;

/// <summary><see cref="CaptureLabelTexts"/> の単体テスト（操作ラベル・情報ラベル）。</summary>
/// <remarks>
/// キャプチャ固有の文言は本クラスが単一所有するため、4 UI のホストが使う文言と表示可否をここで固定する。<br/>
/// 文言は UI 非依存のため、UI 初期化なしの <c>[Fact]</c> で並列検証できる。
/// </remarks>
public class CaptureLabelTextsTests
{
    // ====================================================================
    // 操作ラベル
    // ====================================================================

    /// <summary>スクリーン選択・ウィンドウ選択は Enter 系の操作ラベルを返すことを検証する。</summary>
    [Fact]
    internal void GetOperationText_ScreenSelectとWindowSelectはEnter系を返す()
    {
        Assert.Equal(
            "Enter / クリック: 確定  Esc: キャンセル",
            CaptureLabelTexts.GetOperationText(CaptureSelectorMode.ScreenSelect));
        Assert.Equal(
            "Enter / クリック: 確定  Esc: キャンセル",
            CaptureLabelTexts.GetOperationText(CaptureSelectorMode.WindowSelect));
    }

    /// <summary>範囲選択・切出しはダブルクリック系の操作ラベルを返すことを検証する。</summary>
    [Fact]
    internal void GetOperationText_AreaSelectとCropはダブルクリック系を返す()
    {
        Assert.Equal(
            "ダブルクリック: 確定  Esc / 矩形外クリック: キャンセル",
            CaptureLabelTexts.GetOperationText(CaptureSelectorMode.AreaSelect));
        Assert.Equal(
            "ダブルクリック: 確定  Esc / 矩形外クリック: キャンセル",
            CaptureLabelTexts.GetOperationText(CaptureSelectorMode.Crop));
    }

    // ====================================================================
    // 情報ラベル
    // ====================================================================

    /// <summary>ウィンドウ選択ではウィンドウタイトルをそのまま返すことを検証する。</summary>
    [Fact]
    internal void GetInfoText_WindowSelectはウィンドウタイトルを返す()
        => Assert.Equal(
            "メモ帳", CaptureLabelTexts.GetInfoText(CaptureSelectorMode.WindowSelect, "メモ帳"));

    /// <summary>ウィンドウ選択以外では情報ラベルを返さないことを検証する。</summary>
    /// <param name="mode">動作モード。</param>
    [Theory]
    [InlineData(CaptureSelectorMode.Crop)]
    [InlineData(CaptureSelectorMode.AreaSelect)]
    [InlineData(CaptureSelectorMode.ScreenSelect)]
    internal void GetInfoText_WindowSelect以外はnullを返す(CaptureSelectorMode mode)
        => Assert.Null(CaptureLabelTexts.GetInfoText(mode, "メモ帳"));
}
