using EsUtil.SaveEvidence.App.Core.Logging;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.SaveEvidence.App.WinUI3.Logging;
using EsUtil.SaveEvidence.App.WinUI3.Services;
using EsUtil.SaveEvidence.App.WinUI3.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.WinUI3;

/// <summary>アプリの合成ルート（サービスとメイン ウィンドウの生成・共有）。</summary>
/// <remarks>
/// <b>役割</b>: 起動時に 1 度だけ呼ばれ、DI コンテナへ共有オブジェクトを登録して組み立てる。<br/>
/// 生成した <see cref="AppServices"/> と <see cref="MainWindow"/> はアプリの生存期間で共有する。<br/>
/// <br/>
/// <b>DI コンテナを使う理由</b>: ページとコア オブジェクトの対応（共有 / 都度生成）を宣言で表し、<br/>
/// 生成順の誤り（履歴より先にページを作る等）を起動時の解決で検出する。<br/>
/// <b>共有の範囲</b>: メイン ViewModel・設定サービス・編集履歴は共有（複数ページが同じ状態を見る）。<br/>
/// 保存フォルダの表示状態も、ページを再利用するため 1 つだけ生成して共有する。
/// </remarks>
internal static class AppHost
{
    /// <summary>ロガー（保存の失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(AppHost));

    /// <summary>組み立て済みのサービス束。</summary>
    private static AppServices? s_services;

    /// <summary>DI コンテナ（アプリの生存期間で保持する。 破棄すると共有サービスが破棄されるため保持し続ける）。</summary>
    private static ServiceProvider? s_provider;

    /// <summary>アプリのメイン ウィンドウ。</summary>
    private static MainWindow? s_mainWindow;

    /// <summary>アプリ全体で共有するコアオブジェクトを取得する。</summary>
    /// <value>組み立て済みのサービス束。</value>
    /// <exception cref="InvalidOperationException"><see cref="Compose"/> より前に参照した場合。</exception>
    public static AppServices Services
        => s_services ?? throw new InvalidOperationException("AppHost.Compose を先に呼ぶ必要があります。");

    /// <summary>アプリのメイン ウィンドウを取得する。</summary>
    /// <value>生成済みのメイン ウィンドウ。</value>
    /// <exception cref="InvalidOperationException"><see cref="Compose"/> より前に参照した場合。</exception>
    public static MainWindow MainWindow
        => s_mainWindow ?? throw new InvalidOperationException("AppHost.Compose を先に呼ぶ必要があります。");

    /// <summary>サービスを組み立てる（メイン ウィンドウは生成しない）。</summary>
    /// <remarks>
    /// <b>ウィンドウをここで生成しない理由</b>: UI 要素の生成は XAML のディスパッチャ（UI スレッド）を<br/>
    /// 必要とする。 本メソッドは <c>Application.Start</c> より前に呼ぶため、ここでウィンドウを作ると<br/>
    /// 別スレッドからの呼び出しになり失敗する（<see cref="CreateMainWindow"/> が担う）。<br/>
    /// <b>手順</b>:<br/>
    /// 1. DI コンテナへ共有オブジェクトを登録する。<br/>
    /// 2. 設定サービスを解決する（JSON のソース生成コンテキストを渡す）。<br/>
    /// 3. メイン ViewModel を生成し、編集の直前に現在の画像を履歴へ積む配線を行う。<br/>
    /// 4. ページへ渡すサービス束を組み立てる。
    /// </remarks>
    public static void Compose()
    {
        var collection = new ServiceCollection();
        collection.AddSingleton<ISettingsService>(_ => new SettingsService(AppJsonContext.Default));
        collection.AddSingleton<IImageWriter, EsBitmapImageWriter>();
        collection.AddSingleton<EsUtil.Platform.Core.Ocr.ITextRecognizer>(_ => new EsUtil.Platform.Core.Native.Win.WinOcrTextRecognizer());
        collection.AddSingleton<EsUtil.SaveEvidence.App.Core.Services.ITextRecognizerFactory, EsUtil.SaveEvidence.App.Core.Services.TextRecognizerFactory>();
        collection.AddSingleton<EsUtil.Platform.Core.Native.IClipboardService>(_ => new EsUtil.Platform.Core.Native.Win.WinClipboard());
        collection.AddSingleton<Microsoft.Extensions.Logging.ILogger>(_ => AppLog.CreateLogger(nameof(MainViewModel)));
        collection.AddSingleton<MainViewModel>();
        collection.AddSingleton<UndoHistory>();
        collection.AddSingleton<FolderViewViewModel>();
        collection.AddSingleton<UndoViewModel>();

        // コンテナはアプリの生存期間で保持する（破棄すると共有サービスも破棄される）
        var provider = collection.BuildServiceProvider();
        s_provider = provider;

        var settings = provider.GetRequiredService<ISettingsService>();

        // 設定の出力ログレベルをログの構成へ反映する（起動後に設定ページで変えた分は
        // AppLogging が変更通知を購読して切り替える。 再起動は要らない）
        AppLogging.ApplySettings(settings.Current);

        var viewModel = provider.GetRequiredService<MainViewModel>();
        var undoHistory = provider.GetRequiredService<UndoHistory>();
        var folderView = provider.GetRequiredService<FolderViewViewModel>();

        // Undo 履歴は画像編集の直前に現在の画像を積む（撮影・切り出しの前の状態へ戻せるようにする）
        viewModel.BeforeEditAction = () => undoHistory.Push(viewModel.PreviewImage);

        s_services = new AppServices(viewModel, settings, undoHistory, folderView, provider.GetRequiredService<UndoViewModel>());

        // 保存の失敗はコアがイベントで通知する（記録はログの所有者であるアプリが行う）
        settings.SaveFailed += (_, e) => s_logger.LogSettingsSaveFailed(e.Error, e.FilePath);
        viewModel.SaveFailed += (_, e) => s_logger.LogImageSaveFailed(e.Error, e.FilePath);
        viewModel.TextRecognitionFailed += (_, e) => s_logger.LogTextRecognitionError(e.Exception, e.Operation);
    }

    /// <summary>メイン ウィンドウを生成する（UI スレッドから呼ぶ）。</summary>
    /// <remarks>XAML のディスパッチャが用意された後に呼ぶ（<c>Application.Start</c> の初期化コールバック）。</remarks>
    public static void CreateMainWindow()
    {
        if (s_mainWindow is not null)
        {
            return;
        }

        s_mainWindow = new MainWindow(Services);
    }

    /// <summary>背景処理へ UI スレッドのディスパッチャ キューを渡す（UI スレッドから呼ぶ）。</summary>
    /// <remarks>
    /// <b>ウィンドウの生成より前に呼ぶ</b>: ページの先読みはウィンドウの生成中に始まるため、<br/>
    /// キューが未設定のままだと生成結果を UI スレッドへ戻せない（背景スレッドのまま UI を触って例外になる）。
    /// </remarks>
    public static void InitializeDispatcher()
        => ThumbnailBackground.SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread());

    /// <summary>アプリ終了時に DI コンテナを破棄する。</summary>
    /// <remarks>メッセージ ループを抜けた後に呼ぶ（共有サービスを確実に解放する）。</remarks>
    public static void Shutdown()
    {
        s_provider?.Dispose();
        s_provider = null;
    }
}
