using EsUtil.Feature.TextRecognition;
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

    /// <summary>文字認識エンジンの既定が自動であることを検証する。</summary>
    /// <remarks>自動は OneOCR → RapidOCR → Windows の OCR の順に、利用できるものを試す。</remarks>
    [Fact]
    public void 文字認識エンジンの既定は自動()
    {
        Assert.Equal(TextRecognitionEngine.Auto, new Settings().TextRecognitionEngine);
    }

    /// <summary>文字認識の選択方式の既定が行選択方式であることを検証する。</summary>
    [Fact]
    public void 文字認識の選択方式の既定は行選択方式()
    {
        Assert.Equal(EsUtil.Feature.TextRecognition.TextRecognitionSelectionMode.Line, new Settings().TextRecognitionSelectionMode);
    }

    /// <summary>保存先フォルダの別名の既定が 18 件であることを検証する。</summary>
    /// <remarks>設定ファイルにキーが無い（または設定ファイルが無い）場合はこの一覧が使われる。</remarks>
    [Fact]
    public void 保存先フォルダの別名の既定は18件()
    {
        var aliases = new Settings().FolderAliases;

        Assert.Equal(18, aliases.Count);
        Assert.Contains(aliases, alias => alias.Aliases.Contains("MyPictures", StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>注釈の吹き出しの既定が赤の枠線とクリーム色の内側であることを検証する。</summary>
    /// <remarks>設定ファイルにキーが無い場合はこの値が使われる。</remarks>
    [Fact]
    public void 注釈の吹き出しの既定は赤の枠線とクリーム色の内側()
    {
        var settings = new Settings();

        Assert.Equal("#FFDC2626", settings.AnnotationBubbleBorderColor);
        Assert.Equal("#FFFEFCE8", settings.AnnotationBubbleFillColor);
    }
}
