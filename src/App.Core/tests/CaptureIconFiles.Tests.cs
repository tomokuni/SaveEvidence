using EsUtil.SaveEvidence.App.Core.Icons;
using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="CaptureIconFiles"/> の仕様テスト。</summary>
public class CaptureIconFilesTests
{
    [Fact]
    internal void All_埋め込みリソースに存在する()
    {
        var resources = AppIcons.Source.EnumerateKeys();

        Assert.Contains(CaptureIconFiles.CaptureNavigation, resources);
        Assert.NotEqual(AppIdentity.IconFileName, CaptureIconFiles.CaptureNavigation);
        Assert.Contains(CaptureIconFiles.Save, resources);
        Assert.Contains(CaptureIconFiles.ScreenSelect, resources);
        Assert.Contains(CaptureIconFiles.WindowSelect, resources);
        Assert.Contains(CaptureIconFiles.AreaSelect, resources);
        Assert.Contains(CaptureIconFiles.Crop, resources);
    }
}
