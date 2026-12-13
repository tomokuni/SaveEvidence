using Avalonia;
using Avalonia.Headless;
using EsUtil.SaveEvidence.App.AvaloniaUI.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Tests;

/// <summary>Avalonia ヘッドレステストのアプリケーションビルダー（アセンブリ属性方式）。</summary>
/// <remarks>
/// <c>[AvaloniaFact]</c> / <c>[AvaloniaTheory]</c> のテストは本クラスが提供する AppBuilder で<br/>
/// Avalonia を初期化する（<see cref="Avalonia.Headless.AvaloniaTestApplicationAttribute"/> アセンブリ属性）。<br/>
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
