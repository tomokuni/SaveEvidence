using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(EsUtil.SaveEvidence.App.AvaloniaUI.Tests.TestAppBuilder))]
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]
[assembly: Xunit.TestFramework(typeof(EsUtil.SaveEvidence.App.AvaloniaUI.Tests.AvaloniaTestFramework))]

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Tests;

/// <summary>Avalonia ヘッドレステストのアプリケーションビルダー（MTPカスタムフレームワーク方式）。</summary>
/// <remarks>
/// <c>[Fact]</c> / <c>[Theory]</c> のテストは本クラスが提供する AppBuilder で<br/>
/// カスタムフレームワークがテスト本体を Avalonia のヘッドレスセッションへディスパッチしてセットアップする。<br/>
/// Skia を有効化し、ヘッドレスのダミー描画を使わない（<c>UseHeadlessDrawing = false</c>）ことで、
/// <see cref="Avalonia.Media.Imaging.RenderTargetBitmap"/> の画素を実際に描いて読めるようにする
/// （ダミー描画では描画呼び出しが捨てられ、画素がすべて透明になる。 実測 2026-11-30）。
/// </remarks>
public static class TestAppBuilder
{
    /// <summary>Avalonia アプリケーションビルダーを構成する。</summary>
    /// <returns>構成済みの AppBuilder。</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Application>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
