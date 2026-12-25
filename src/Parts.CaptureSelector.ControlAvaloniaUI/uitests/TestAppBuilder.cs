using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI.Tests.TestAppBuilder))]
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]
[assembly: Xunit.TestFramework(typeof(EsUtil.SaveEvidence.App.AvaloniaUI.Tests.AvaloniaTestFramework))]

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI.Tests;

/// <summary>Avalonia ヘッドレステストのアプリケーションビルダー（MTPカスタムフレームワーク方式）。</summary>
/// <remarks>
/// <c>[Fact]</c> / <c>[Theory]</c> のテストは本クラスが提供する AppBuilder で
/// カスタムフレームワークがテスト本体を Avalonia のヘッドレスセッションへディスパッチしてセットアップする。<br/>
/// Skia を有効化し、<b>ヘッドレス描画を無効化</b>（<c>UseHeadlessDrawing = false</c>）することで、
/// WriteableBitmap のピクセル操作（書き込み・読み取り）と実 Skia の描画（ウィンドウのフレーム）が動作する。<br/>
/// 既定（無効化しない場合）は描画がスタブになり、描画結果の画素を読めない（フレームが得られない）。
/// </remarks>
public static class TestAppBuilder
{
    /// <summary>Avalonia アプリケーションビルダーを構成する。</summary>
    /// <returns>構成済みの AppBuilder。</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Application>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
