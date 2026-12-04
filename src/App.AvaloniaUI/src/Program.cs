using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;
using System.Reflection;
using Avalonia;
using Avalonia.Threading;
using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Native;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core.Ocr;
using EsUtil.SaveEvidence.App.AvaloniaUI.Logging;
using EsUtil.SaveEvidence.App.AvaloniaUI.Services;
using EsUtil.SaveEvidence.App.AvaloniaUI.Views;
using EsUtil.SaveEvidence.App.Core.Logging;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace EsUtil.SaveEvidence.App.AvaloniaUI;

/// <summary>アプリケーションのエントリポイント。</summary>
/// <remarks>
/// Avalonia のデスクトップアプリケーションとして起動する。<br/>
/// Microsoft.Extensions.DependencyInjection を使用した DI コンテナを構築し、
/// 各 ViewModel および View の依存関係を管理する。<br/>
/// ログ出力は Serilog により %LOCALAPPDATA%\SaveEvidence\logs\SaveEvidence.AvaloniaUI.&lt;yyyyMMdd&gt;.log（日次ローテーション・7日で自動削除）へ出力される。<br/>
/// </remarks>
internal static class Program
{
    /// <summary>アプリケーション全体で使用する DI サービスプロバイダー。</summary>
    public static ServiceProvider ServiceProvider { get; private set; } = null!;

    /// <summary>設定サービスを DI コンテナから取得する。</summary>
    /// <returns>設定サービス（シングルトン）。</returns>
    public static SettingsService SettingsService
        => (SettingsService)ServiceProvider.GetRequiredService<ISettingsService>();

    /// <summary>メインエントリポイント。</summary>
    [STAThread]
    private static void Main(string[] args)
    {
        // タスク バーのグループ分けを 4 つの UI 版で揃える（ウィンドウを作る前に設定する）
        // 撮影中に強制終了するとタスク バーが隠れたまま残るため、起動時に一度だけ戻す（コアが単一所有）。
        CaptureTaskbarScope.EnsureVisible();
        TaskbarIdentity.Apply();
        // Serilog を初期化（ファイル出力先は AppLog.CreateLoggingConfiguration と整合させる）。
        // グローバル例外ハンドラの即時ログ出力に使用するため、Log.Logger を設定する。
        var appLog = AppLog.CreateLogger("App");
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "(unknown)";
        appLog.LogAppStart(version);

        // グローバル例外ハンドラを登録（未処理の例外をすべて補足・記録してクラッシュ原因を特定できるようにする）
        // ① AppDomain レベルの未処理例外（アプリ全体。 スタックトレースを含む Critical で記録）
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is not Exception ex)
            {
                Log.Fatal("AppDomain.UnhandledException (例外オブジェクトを取得できません)");
            }
            else
            {
                appLog.LogUnhandledException(ex, "AppDomain.UnhandledException");
                Log.Fatal(ex, "AppDomain.UnhandledException");
            }
        };

        // ② Task の未観測例外（fire-and-forget のタスクで発生する例外。 ルーペの非同期生成などが対象）
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            appLog.LogUnhandledException(e.Exception, "TaskScheduler.UnobservedTaskException");
            Log.Fatal(e.Exception, "TaskScheduler.UnobservedTaskException");
            e.SetObserved();
        };

        // ③ Avalonia UI スレッド（Dispatcher）の未処理例外（UI 操作・描画・ルーペ更新・ナビゲーションの例外を補足）
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            appLog.LogUnhandledException(e.Exception, "Dispatcher.UIThread.UnhandledException");
            Log.Fatal(e.Exception, "Dispatcher.UIThread.UnhandledException");
            e.Handled = true; // UI スレッドを黙って死亡させず、ウィンドウの表示を維持する（クラッシュ抑止）
        };

        // ④ 例外が最初に投げられた時点を記録する（破棄済みピクセルなどの「最初の例外」を捉える）。
        // 握りつぶされる例外も含むためログ量が膨大になる。 次回の不具合調査時のみ、
        // ビルド時に <DefineConstants>FirstChanceLogging</DefineConstants> を付けて有効化する。
#if FirstChanceLogging
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
            appLog.LogFirstChanceException(e.Exception, e.Exception.Message);
#endif

        try
        {
            // DI コンテナを構築
            var services = new ServiceCollection();
            ConfigureServices(services);
            ServiceProvider = services.BuildServiceProvider();

            // 設定の出力ログレベルをログの構成へ反映する（起動後に設定ページで変えた分は
            // AppLogging が変更通知を購読して切り替える。 再起動は要らない）
            AppLogging.ApplySettings(SettingsService.Current);

            // Avalonia アプリケーションを起動（戻り値 = 終了コード）
            var exitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            appLog.LogAppExit(exitCode);
        }
        catch (Exception ex)
        {
            appLog.LogUnhandledException(ex, "Main で未処理の例外");
            Log.Fatal(ex, "Main で未処理の例外");
            throw;
        }
    }

    /// <summary>Avalonia アプリケーションビルダーを構成する。</summary>
    /// <returns>Avalonia アプリケーションビルダー</returns>
    private static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    /// <summary>DI コンテナにサービスを登録する。</summary>
    /// <param name="services">サービスコレクション</param>
    private static void ConfigureServices(IServiceCollection services)
    {
        // Settings（シングルトンとして共有インスタンスを管理）。
        // JSON ソース生成コンテキストを注入する: 反射ベースのシリアル化は Native AOT / トリミングで
        // 公開プロパティが削除され、保存時に設定が空（{}）になる（実測。 AOT 配布で設定が全損した）。
        services.AddSingleton<ISettingsService>(_ => new SettingsService(SettingsJsonContext.Default));

        // OS 依存サービスの登録（実装はホストが直接生成する。 アクション識別子は CaptureType）
        // ホットキーの登録・解除の失敗は OS 操作の失敗としてアプリのログ基盤へ記録する
        services.AddSingleton<IGlobalHotKeyService<CaptureType>>(
            _ => new WinGlobalHotKeyService<CaptureType>());

        // 画像の書き込み（両 UI 共通の実装を MainViewModel（App.Core）へ注入する）
        services.AddSingleton<IImageWriter, EsBitmapImageWriter>();

        // 文字認識（OCR）と、認識した文字のクリップボードへの書き込み（Windows の実装を注入する）
        services.AddSingleton<ITextRecognizer>(_ => new WinOcrTextRecognizer());
        services.AddSingleton(_ => new EsUtil.Feature.TextRecognition.Engines.TextRecognizerFactory(AppLog.CreateLogger("TextRecognizerFactory")));
        services.AddSingleton<IClipboardService>(_ => new WinClipboard());
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger>(_ => AppLog.CreateLogger(nameof(MainViewModel)));

        // ViewModels
        // MainViewModel はシングルトン（ナビゲーションページ（FolderViewPage / UndoPage 等）が
        // DI から同一インスタンスを取得し、PreviewImage 等の現在状態を共有するため）
        services.AddSingleton<MainViewModel>();
        services.AddTransient<FolderViewViewModel>();
        services.AddTransient<UndoViewModel>();

        // Models
        // UndoHistory はシングルトン（CapturePage と UndoPage が同一の Undo / Redo 履歴を共有するため）
        services.AddSingleton<UndoHistory>();

        // Views（ウィンドウ）
        services.AddTransient<MainWindow>();
        // サブウィンドウ（Settings / Hotkey / FolderView）はナビゲーションページ（Pages 配下の UserControl）として実装
    }
}
