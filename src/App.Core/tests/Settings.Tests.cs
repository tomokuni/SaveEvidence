using EsUtil.SaveEvidence.App.Core.Models;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="Settings"/> の既定値を検証するテスト。</summary>
/// <remarks>既定値は保存ファイルに値が無いときに使われる（設定ファイルのキーが欠けた場合を含む）。</remarks>
public class SettingsTests
{
    /// <summary>出力ログレベルの既定が「情報」であることを検証する。</summary>
    [Fact]
    public void 出力ログレベルの既定は情報()
    {
        Assert.Equal(Enums.LogOutputLevel.Information, new Settings().LogOutputLevel);
    }

    /// <summary>文字認識エンジンの既定が Windows の OCR であることを検証する。</summary>
    /// <remarks>RapidOCR はモデルを同梱した場合だけ使えるため、既定にしてはならない。</remarks>
    [Fact]
    public void 文字認識エンジンの既定はWindowsのOCR()
    {
        Assert.Equal(Enums.TextRecognitionEngine.WindowsOcr, new Settings().TextRecognitionEngine);
    }
}
