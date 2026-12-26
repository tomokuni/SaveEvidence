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
        Assert.Equal("ic_fluent_image_alt_text_24_filled.svg", CaptureIconFiles.CaptureNavigation);
        Assert.NotEqual(AppIdentity.IconFileName, CaptureIconFiles.CaptureNavigation);
        Assert.Contains(CaptureIconFiles.Save, resources);
        Assert.Contains(CaptureIconFiles.ScreenSelect, resources);
        Assert.Contains(CaptureIconFiles.WindowSelect, resources);
        Assert.Contains(CaptureIconFiles.AreaSelect, resources);
        Assert.Contains(CaptureIconFiles.Crop, resources);
    }

    [Fact]
    internal void キャプチャナビアイコン_は4つのUI版で共有定数を使う()
    {
        var root = FindRepositoryRoot();
        var avalonia = File.ReadAllText(
            Path.Combine(root, "src", "App.AvaloniaUI", "src", "Views", "MainWindow.axaml.cs"),
            System.Text.Encoding.UTF8);
        var mew = File.ReadAllText(
            Path.Combine(root, "src", "App.MewUI", "src", "Views", "MainWindow.cs"),
            System.Text.Encoding.UTF8);
        var winForms = File.ReadAllText(
            Path.Combine(root, "src", "App.WinForms", "src", "Views", "MainForm.cs"),
            System.Text.Encoding.UTF8);
        var winFormsIconLoader = File.ReadAllText(
            Path.Combine(root, "src", "App.WinForms", "src", "Icons", "IconLoader.cs"),
            System.Text.Encoding.UTF8);
        var winUi3 = File.ReadAllText(
            Path.Combine(root, "src", "App.WinUI3", "src", "Views", "MainWindow.cs"),
            System.Text.Encoding.UTF8);

        Assert.Contains("CaptureIconFiles.CaptureNavigation", avalonia, StringComparison.Ordinal);
        Assert.Contains("CaptureIconFiles.CaptureNavigation", mew, StringComparison.Ordinal);
        Assert.Contains("AppIcon.CaptureNavigation", winForms, StringComparison.Ordinal);
        Assert.Contains("AppIcon.CaptureNavigation => CaptureIconFiles.CaptureNavigation", winFormsIconLoader, StringComparison.Ordinal);
        Assert.Contains("CaptureIconFiles.CaptureNavigation", winUi3, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SaveEvidence.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("リポジトリのルートが見つかりません。");
    }
}
