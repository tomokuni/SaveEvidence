using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Imaging;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.SaveEvidence.App.MewUI.Views;
using Aprillz.MewUI;
using Aprillz.MewUI.Headless;
using Xunit;

namespace EsUtil.SaveEvidence.App.MewUI.Tests;

/// <summary>MewUI版の文字認識設定とキャプチャページを組み立てるUiUnitテスト。</summary>
public sealed class TextRecognitionUiTests
{
    /// <summary>MewUI Headless で文字認識設定ページを組み立てられることを検証します。</summary>
    [Fact]
    internal void HeadlessSession_文字認識設定ページを組み立てる()
    {
        GdiBackend.Register();

        using var session = HeadlessSession.Start(new HeadlessOptions
        {
            Rendering = HeadlessRendering.MeasureOnly,
            Dpi = 96,
            Clock = HeadlessClock.Virtual,
        });

        var content = session.Run(() =>
        {
            var services = CreateServices();
            var page = SettingsPage.Build(services);
            return page.Content;
        });

        Assert.NotNull(content);
    }

    /// <summary>文字認識設定のエンジン選択に自動・個別指定が揃うことを検証する。</summary>
    [Fact]
    internal void SettingsPage_Build_文字認識のエンジン選択を組み立てる()
    {
        var services = CreateServices();
        var page = SettingsPage.Build(services);

        Assert.NotNull(page.Content);
        Assert.Contains(TextRecognitionEngine.Auto, MainViewModel.TextRecognitionEngineOptions);
        Assert.Contains(TextRecognitionEngine.OneOcr, MainViewModel.TextRecognitionEngineOptions);
        Assert.Contains(TextRecognitionEngine.RapidOcr, MainViewModel.TextRecognitionEngineOptions);
        Assert.Contains(TextRecognitionEngine.WindowsOcr, MainViewModel.TextRecognitionEngineOptions);
    }

    /// <summary>キャプチャページに文字認識の状態と配線を組み立てられることを検証する。</summary>
    [Fact]
    internal void CapturePage_Build_文字認識の表示と操作を組み立てる()
    {
        var services = CreateServices();
        var page = CapturePage.Build(services);

        Assert.NotNull(page.Content);
        Assert.False(services.Main.HasTextRecognition);
    }

    /// <summary>テスト用のアプリサービス束を作る。</summary>
    private static AppServices CreateServices()
    {
        var settings = new TestSettingsService();
        var main = new MainViewModel(settings, new TestImageWriter());
        return new AppServices(
            main,
            settings,
            new UndoHistory(),
            new FolderViewViewModel(),
            new UndoViewModel());
    }

    /// <summary>設定をメモリだけで保持するテスト用サービス。</summary>
    private sealed class TestSettingsService : ISettingsService
    {
        public Settings Current { get; } = new();

        private EventHandler<SaveFailedEventArgs>? _saveFailed;

        public event EventHandler<SaveFailedEventArgs>? SaveFailed
        {
            add => _saveFailed += value;
            remove => _saveFailed -= value;
        }

        public void Save()
        {
            if (_saveFailed is null)
            {
                return;
            }
        }
    }

    /// <summary>画像の保存をテスト用に受けるだけのライター。</summary>
    private sealed class TestImageWriter : IImageWriter
    {
        public void Save(EsReadOnlyBitmap image, string filePath)
        {
            ArgumentNullException.ThrowIfNull(image);
            ArgumentNullException.ThrowIfNull(filePath);
        }
    }
}
