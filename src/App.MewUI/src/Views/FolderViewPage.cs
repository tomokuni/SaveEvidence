using System.Diagnostics;
using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using EsUtil.Feature.Thumbnail;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.SaveEvidence.App.MewUI.Logging;
using EsUtil.Ui.MewUI.Thumbnail;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.MewUI.Views;

/// <summary>保存先フォルダの画像一覧を表示するページ（MewUI 版）。</summary>
/// <remarks>
/// Avalonia 版 <c>FolderViewPage.axaml</c> に相当する。<br/>
/// <br/>
/// <b>一覧</b>: 保存先フォルダの画像をサムネイル + ファイル名で並べる。 ウィンドウ幅に合わせて折り返す。<br/>
/// <b>表示モード</b>: 特大 / 大 / 中。<c>Settings.FolderViewModeIndex</c> へ保存し、次回起動時に復元する。<br/>
/// <b>ソート順</b>: 名前の昇順 / 降順。<c>Settings.FolderViewSortAscending</c> へ保存する。<br/>
/// <b>サムネイル</b>: 文字列とした画像の縮小デコードとキャッシュは <see cref="ThumbnailCore"/>（コア）が所有する。<br/>
/// <b>画像の抽出</b>: 一覧に含める拡張子の判定は <see cref="EsImageFileExtensions"/>（コア）が単一所有する。<br/>
/// <b>ダブルクリック</b>: ファイルを OS の既定アプリで開く（Avalonia 版と同一の挙動）。
/// </remarks>
internal static class FolderViewPage
{
    /// <summary>ロガー（一覧の読み込み失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(FolderViewPage));

    /// <summary>サムネイルのキャッシュの最小保持数。</summary>
    /// <remarks>一覧が表示する件数がこれより少ない場合でも、この数までは保持する（一覧間の行き来で再デコードしない）。</remarks>
    private const int CacheCapacity = 100;

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト。</param>
    /// <returns>ページの内容と、表示のたびに実行する処理。</returns>
    /// <remarks>
    /// 1. 3 行の Grid（ツールバー / 一覧 / ステータス）を組み立てる。<br/>
    /// 2. 一覧はスクロールビュー内の折り返しパネルへサムネイルを並べる。<br/>
    /// 3. 表示モード・ソート順の切り替えで設定を保存し、一覧を再構築する。<br/>
    /// 4. 表示のたびに保存済みの表示モード・ソート順を復元し、一覧を再構築する<br/>
    ///    （他 UI がファイルを増やした場合にも追従する）。<br/>
    /// 5. 保存先フォルダの解決結果が変わった時も一覧を再構築する。
    /// </remarks>
    public static PageContent Build(AppServices services)
    {
        var main = services.Main;
        var settingsService = services.Settings;
        var viewModel = services.FolderView;

        // 一覧は 履歴と同じ共通コントロール（EsUtil.Feature.Thumbnail）を使う
        var list = new ThumbnailControl();

        // サムネイルの生成は背景で行う（表示中は並列・非表示では 1 件ずつ）
        var thumbnails = ThumbnailBackground.CreateScheduler();

        // 保存フォルダーのファイル変更を監視し、実差分だけ一覧へ反映する
        var folderWatcher = new FolderImageListWatcher();

        // 生成中の要求と、その項目の要素（一覧の位置は上方が小さい）
        var requested = new List<(IThumbnailGenerationScheduler.ThumbnailRequest Request, int Index)>();

        // 一覧に並べたファイルのパス（一覧の位置と対応する。 選択項目の削除に使う）
        var currentFiles = new List<string>();

        // 同じフォルダー・並び・サイズなら再構築しないための直前の組み立て条件
        var builtFiles = new List<string>();
        var builtFolderPath = "";
        var builtIconSize = -1;
        var builtAscending = true;

        // 最後に優先度を付けた可視領域（変わっていなければ付け直さない）
        var lastViewportTop = double.NaN;
        var lastViewportBottom = double.NaN;

        // 見え方が変わったら（スクロール・サイズ変更・行数の変化）優先度を付け直す
        // 可視領域はスクロールの位置と高さから求め、行の位置は要素の配置から取る
        // （一覧は折り返しパネルで全件を実体化するため、行の配置がそのまま内容の座標になる）。
        void UpdatePriorities()
        {
            if (requested.Count == 0) return;

            var range = list.VisibleRange;
            if (range.IsEmpty && requested.Count > 0)
            {
                range = new ThumbnailRange(0, requested.Count - 1);
            }

            var top = list.GetSlotBounds(range.First).Y;
            var bottom = list.GetSlotBounds(range.Last).Bottom;
            if (top == lastViewportTop && bottom == lastViewportBottom) return;

            lastViewportTop = top;
            lastViewportBottom = bottom;

            for (var i = 0; i < requested.Count; i++)
            {
                var (request, index) = requested[i];
                var bounds = list.GetSlotBounds(index);
                if (bounds.IsEmpty) continue;

                thumbnails.TryReprioritize(
                    request, ThumbnailPriority.FromRange(bounds.Y, bounds.Bottom, top, bottom, i));
            }
        }

        // 一覧を再構築する（表示モード・ソート変更時、更新ボタン、ページ表示時に呼ぶ）
        void Rebuild()
        {
            var folderPath = main.SaveFolderPathResolved;
            viewModel.FolderPathText = folderPath;
            folderWatcher.Start(folderPath, viewModel.IsSortAscending);
            var files = LoadFiles(folderPath, viewModel.IsSortAscending);
            folderWatcher.UpdateSnapshot(files);
            var iconSize = settingsService.Current.GetIconSize(viewModel.SelectedViewModeIndex);

            if (string.Equals(folderPath, builtFolderPath, StringComparison.Ordinal)
                && iconSize == builtIconSize
                && viewModel.IsSortAscending == builtAscending
                && files.SequenceEqual(builtFiles, StringComparer.OrdinalIgnoreCase))
            {
                viewModel.ItemCount = files.Count;
                return;
            }

            // 前回の生成要求を破棄する（別のフォルダ・別の寸法向けの生成を残さない）
            thumbnails.Clear();
            requested.Clear();

            list.ClearItems();
            list.ImageWidth = iconSize;

            currentFiles.Clear();
            currentFiles.AddRange(files);
            builtFolderPath = folderPath;
            builtIconSize = iconSize;
            builtAscending = viewModel.IsSortAscending;
            builtFiles.Clear();
            builtFiles.AddRange(files);

            // 保持数は表示する件数以上にする（生成の途中で表示中のサムネイルが破棄されないようにする）
            var capacity = Math.Max(CacheCapacity, files.Count);

            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];

                // 生成が終わるまでは代替画像を表示し、生成は背景へ依頼する
                var index = list.Add(
                    ThumbnailCore.GetPlaceholder(iconSize), Path.GetFileName(file), toolTip: file, tag: file);

                // 位置は一覧の並び（上方が小さい）。 見えている帯は可視領域が確定した後に付け直す
                requested.Add((thumbnails.Enqueue(
                    ThumbnailPriority.Background(index), MakeThumbnailWork(list, index, file, iconSize, capacity)), index));
            }

            viewModel.ItemCount = files.Count;
        }

        // ファイルシステム変更は監視スレッドから届くため、要素への反映だけUIディスパッチへ戻す
        folderWatcher.Changed += (_, _) =>
        {
            if (Application.IsRunning && Application.Current is { } app && app.Dispatcher is { } dispatcher)
            {
                dispatcher.BeginInvoke(DispatcherPriority.Input, Rebuild);
            }
            else
            {
                Rebuild();
            }
        };

        // 表示モードの切り替え（解除は許さない。 常に 1 つを選択状態に保つ）
        var modeButtons = new ToggleButton[ViewModeDisplay.Count];
        void OnModeChanged(int index, bool isChecked)
        {
            if (isChecked)
            {
                if (index == viewModel.SelectedViewModeIndex)
                {
                    return;
                }

                viewModel.SelectedViewModeIndex = index;
                SaveSettings(settingsService, viewModel);
                SyncToggles(modeButtons, viewModel.SelectedViewModeIndex);
                Rebuild();
                return;
            }

            if (index == viewModel.SelectedViewModeIndex)
            {
                modeButtons[index].IsChecked = true;
            }
        }

        for (var i = 0; i < modeButtons.Length; i++)
        {
            var index = i;
            modeButtons[i] = new ToggleButton()
                .StyleName(AppStyles.ToolbarToggle)
                .Content(ViewModeDisplay.GetText(index))
                .Height(AppStyles.ToolbarButtonHeight)
                .Margin(new Thickness(1));
            modeButtons[i].OnCheckedChanged(isChecked => OnModeChanged(index, isChecked));
        }

        // ソート順の切り替え（解除は許さない）
        var sortButtons = new ToggleButton[2];
        void OnSortChanged(bool ascending, bool isChecked)
        {
            if (isChecked)
            {
                if (ascending == viewModel.IsSortAscending)
                {
                    return;
                }

                viewModel.IsSortAscending = ascending;
                SaveSettings(settingsService, viewModel);
                SyncToggles(sortButtons, ascending ? 0 : 1);
                Rebuild();
                return;
            }

            if (ascending == viewModel.IsSortAscending)
            {
                sortButtons[ascending ? 0 : 1].IsChecked = true;
            }
        }

        for (var i = 0; i < sortButtons.Length; i++)
        {
            var ascending = i == 0;
            sortButtons[i] = new ToggleButton()
                .StyleName(AppStyles.ToolbarToggle)
                .Content(ascending ? "▲ 昇順" : "▼ 降順")
                .Height(AppStyles.ToolbarButtonHeight)
                .Margin(new Thickness(1));
            sortButtons[i].OnCheckedChanged(isChecked => OnSortChanged(ascending, isChecked));
        }

        var refresh = new Button()
            .StyleName(AppStyles.ToolbarButton)
            .Content("最新の情報に更新")
            .Height(AppStyles.ToolbarButtonHeight)
            .MinWidth(AppStyles.ToolbarButtonHeight)
            .Margin(new Thickness(1));
        refresh.Cursor(CursorType.Hand);
        refresh.OnClick(Rebuild);

        Element[] toolbarItems =
        [
            refresh,
            AppStyles.CreateToolbarDivider(),
            .. modeButtons,
            AppStyles.CreateToolbarDivider(),
            .. sortButtons,
        ];

        // ステータスバーは 4 項目。 保存先フォルダのみ右端へ寄せる（Avalonia 版と同じ配置）
        var status = new StackPanel()
            .Horizontal()
            .Spacing(12)
            .VerticalAlignment(VerticalAlignment.Center)
            .Children(
                new TextBlock().Bind(TextBlock.TextProperty, viewModel, static x => x.ItemCountText).FontSize(AppStyles.StatusFontSize),
                new TextBlock().Bind(TextBlock.TextProperty, viewModel, static x => x.ViewModeText).FontSize(AppStyles.StatusFontSize),
                new TextBlock().Bind(TextBlock.TextProperty, viewModel, static x => x.SortStatusText).FontSize(AppStyles.StatusFontSize));

        var folderText = new TextBlock().Bind(TextBlock.TextProperty, viewModel, static x => x.FolderPathText).FontSize(AppStyles.StatusFontSize);
        folderText.HorizontalAlignment = HorizontalAlignment.Right;
        folderText.VerticalAlignment = VerticalAlignment.Center;
        folderText.Foreground(AppStyles.CurrentLinkForeground);

        // パスは青字 + 下線で表示し、クリックでエクスプローラーを開く（下線は下端の枠線で描く）。
        // 入力は Button で受ける（MewUI の Border・TextBlock はマウス ヒット テストの対象にならない）
        var folderButton = new Button
        {
            Content = folderText,
            Padding = new Thickness(0),
            CornerRadius = 0,
            VerticalAlignment = VerticalAlignment.Center,
            StyleName = AppStyles.FlatButton,
        };
        folderButton.Cursor(CursorType.Hand);
        folderButton.ToolTip("クリックでエクスプローラーを開く（右クリックでメニュー）");
        folderButton.OnClick(OpenFolderInExplorer);

        var folderLink = new Border()
            .Child(folderButton)
            .Background(AppStyles.CurrentPageBackground)
            .BorderBrush(AppStyles.CurrentLinkForeground)
            .BorderThickness(new Thickness(0, 0, 0, 1))
            .Padding(new Thickness(0))
            .VerticalAlignment(VerticalAlignment.Center);

        // 保存先フォルダをエクスプローラーで開く
        void OpenFolderInExplorer()
        {
            var folderPath = viewModel.FolderPathText;
            if (string.IsNullOrEmpty(folderPath)) return;

            try
            {
                FileSystemActions.OpenInExplorer(folderPath);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                s_logger.LogOpenFolderError(ex, folderPath);
            }
        }

        var statusGrid = new Grid().Columns("*,Auto");
        statusGrid.Add(status.Column(0));
        statusGrid.Add(folderLink.Column(1));

        // 右クリックのメニュー: 一覧は「コピー」「削除」、保存先パスは「エクスプローラで表示」
        // （左クリックの操作はそのまま残す。 Delete キーの削除も維持する）
        var copyCommand = new Command("folderView.copy", "コピー", null);
        list.Commands.Register(copyCommand, () => CopySelected(list, currentFiles), static () => true);
        var deleteCommand = new Command("folderView.delete", "削除", null);
        list.Commands.Register(deleteCommand, () => _ = DeleteSelectedAsync(list, currentFiles, Rebuild), static () => true);
        list.ContextMenu = new ContextMenu();
        list.ContextMenu.AddItem("コピー", copyCommand);
        list.ContextMenu.AddItem("削除", deleteCommand);

        var openFolderCommand = new Command("folderView.openInExplorer", "エクスプローラで表示", null);
        folderButton.Commands.Register(openFolderCommand, OpenFolderInExplorer, static () => true);
        // 右クリックのメニューは「背景を持つ要素」に付ける必要がある（MewUI はマウス位置の要素から
        // 親をたどって ContextMenu を探すが、背景が無い要素はヒット テストの対象にならない）
        var folderMenu = new ContextMenu();
        folderMenu.AddItem("エクスプローラで表示", openFolderCommand);
        folderLink.ContextMenu = folderMenu;
        folderButton.ContextMenu = folderMenu;

        // 見え方が変わったら優先度を付け直す（スクロールと、ウィンドウの大きさの変化）
        list.ScrollChanged += (_, _) => UpdatePriorities();
        list.ItemActivated += (_, e) =>
        {
            if (e.Tag is string filePath)
            {
                OpenInDefaultApp(filePath);
            }
        };
        list.SizeChanged += _ => UpdatePriorities();

        // 保存先フォルダの解決結果が変わったら一覧を追従させる
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.SaveFolderPathResolved)
                or nameof(MainViewModel.SaveFolderPath))
            {
                Rebuild();
            }
        };

        // 設定から表示モード・ソート順を復元し、トグルと一覧を追従させる（ページ表示のたびに呼ぶ）
        // 生成の負荷（表示中は並列 / 非表示では 1 件ずつ）は本メソッドでは決めない（OnActivated / OnDeactivated が持つ）
        void Restore()
        {
            viewModel.SelectedViewModeIndex = ViewModeDisplay.ClampIndex(settingsService.Current.FolderViewModeIndex);
            viewModel.IsSortAscending = settingsService.Current.FolderViewSortAscending;
            SyncToggles(modeButtons, viewModel.SelectedViewModeIndex);
            SyncToggles(sortButtons, viewModel.IsSortAscending ? 0 : 1);
            Rebuild();
            UpdatePriorities();
        }

        // 表示されるたび: 生成を全力にする（隠れている間は 1 件ずつ）
        void Activate()
        {
            thumbnails.IsActive = true;
            Restore();
        }

        // 起動後に一度だけ: ページを表示せずに一覧を構築し、サムネイルを低負荷で生成しておく
        // （最初の切り替えで生成済みのサムネイルが並ぶ。 キャプチャページの操作は妨げない）
        void WarmUp()
        {
            Restore();
            s_logger.LogThumbnailWarmUp("保存フォルダ", viewModel.ItemCount);
        }

        // ツールバー（上端 6 DIP。 タイトルバー領域の下） / 一覧（残余） / ステータスの 3 段。
        // ツールバーはタイトルバー領域に重ねて置き、一覧はタイトルバー領域の下から始める（Avalonia 版と同じ）
        var toolbar = new StackPanel()
            .Horizontal()
            .Spacing(2)
            .Margin(new Thickness(2, AppStyles.ToolbarMarginTop, AppStyles.ToolbarMarginRight, AppStyles.ToolbarMarginBottom))
            .Children(toolbarItems);

        FrameworkElement content = new Grid()
            .Rows("Auto,*,Auto")
            .Columns("*")
            .Children(
                toolbar,
                new Border()
                    .StyleName(AppStyles.ListSurface)
                    .Child(new Grid().Rows("*").Columns("*").Children(list)),
                new Border()
                    .Padding(AppStyles.StatusPaddingX, AppStyles.ListStatusPaddingY)
                    .StyleName(AppStyles.StatusBar)
                    .Child(new Grid().Rows("Auto").Columns("*").Children(statusGrid)));

        Restore();
        return new PageContent(
            content, Activate,
            OnDeactivated: () =>
            {
                thumbnails.IsActive = false;
                folderWatcher.Stop();
            },
            OnWarmUp: WarmUp,
            // Delete キーで選択中の画像をごみ箱へ移動する（確認ダイアログあり）。 Ctrl+C はコピーする
            OnKeyDown: e =>
            {
                if (e.ControlKey && e.Key == Key.C)
                {
                    e.Handled = true;
                    CopySelected(list, currentFiles);
                    return;
                }

                if (e.Key != Key.Delete) return;

                e.Handled = true;
                _ = DeleteSelectedAsync(list, currentFiles, Rebuild);
            });
    }

    /// <summary>選択中の画像をクリップボードへコピーする。</summary>
    /// <param name="list">選択状態を持つ一覧。</param>
    /// <param name="files">一覧に並べたファイルのパス（一覧の位置と対応する）。</param>
    /// <remarks>
    /// 画像はファイルから等倍で読み込み、4 UI 版で共通の <see cref="WinClipboardImage"/>（<c>CF_DIB</c>）へ書き込む。
    /// </remarks>
    private static void CopySelected(ThumbnailControl list, IReadOnlyList<string> files)
    {
        var index = list.SelectedIndex;
        if (index < 0 || index >= files.Count) return;
        if (list.FindVisualRoot() is not Window owner) return;

        var filePath = files[index];
        if (!WinClipboardImage.TryWriteFile(filePath, owner.Handle))
        {
            s_logger.LogClipboardCopyError(filePath);
        }
    }

    /// <summary>選択中の画像をごみ箱へ移動する（確認ダイアログあり）。</summary>
    /// <param name="list">選択状態を持つ一覧。</param>
    /// <param name="files">一覧に並べたファイルのパス（一覧の位置と対応する）。</param>
    /// <param name="onDeleted">移動できたときに一覧を読み直す処理。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>
    /// 移動できなかった場合は一覧を変えない（原因はログへ残す）。
    /// </remarks>
    private static async Task DeleteSelectedAsync(
        ThumbnailControl list, IReadOnlyList<string> files, Action onDeleted)
    {
        var index = list.SelectedIndex;
        if (index < 0 || index >= files.Count)
        {
            return;
        }

        var filePath = files[index];
        if (list.FindVisualRoot() is not Window owner)
        {
            return;
        }

        var confirmed = await ConfirmDialog.ShowAsync(
            owner, "削除の確認", $"「{Path.GetFileName(filePath)}」をごみ箱へ移動しますか？");
        if (!confirmed)
        {
            return;
        }

        try
        {
            FileSystemActions.DeleteToRecycleBin(filePath);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogFileDeleteError(ex, filePath);
            return;
        }

        onDeleted();
    }

    /// <summary>1 件分のサムネイル生成の処理を生成する。</summary>
    /// <param name="list">結果を設定する一覧（UI スレッドでのみ書き換える）。</param>
    /// <param name="index">項目の添字。</param>
    /// <param name="filePath">対象のファイルパス。</param>
    /// <param name="iconSize">サムネイルの一辺のサイズ（DIP）。</param>
    /// <param name="capacity">サムネイルのキャッシュの最大保持数（一覧が表示する件数）。</param>
    /// <returns>生成処理。</returns>
    /// <remarks>
    /// 縮小デコード（ファイル読み込み）は背景スレッドで行い、一覧への設定だけを
    /// UI スレッドで行う。<br/>
    /// 一覧が差し替わった後（<see cref="IThumbnailGenerationScheduler.Clear"/> の後）の結果は反映しない
    /// （消えた行へ画像を入れない）。
    /// </remarks>
    private static Func<CancellationToken, ValueTask> MakeThumbnailWork(
        ThumbnailControl list, int index, string filePath, int iconSize, int capacity)
        => token =>
        {
            token.ThrowIfCancellationRequested();

            // 読み込めない画像は null で返る（その場合は代替画像のまま表示する）
            var thumbnail = ThumbnailCore.Load(filePath, iconSize, capacity);
            var fallback = ThumbnailCore.GetPlaceholder(iconSize);

            ThumbnailBackground.Post(() =>
            {
                if (token.IsCancellationRequested) return;

                list.SetImage(index, thumbnail ?? fallback);
            });

            return ValueTask.CompletedTask;
        };

    /// <summary>表示モード・ソート順を設定へ保存する。</summary>
    /// <param name="settingsService">設定サービス。</param>
    /// <param name="viewModel">現在の表示状態を持つ ViewModel。</param>
    /// <remarks>切り替え操作のたびに呼び出し、設定ファイルへ反映する（Avalonia 版と同一のタイミング）。</remarks>
    private static void SaveSettings(ISettingsService settingsService, FolderViewViewModel viewModel)
    {
        settingsService.Current.FolderViewModeIndex = viewModel.SelectedViewModeIndex;
        settingsService.Current.FolderViewSortAscending = viewModel.IsSortAscending;
        settingsService.SaveDeferred();
    }

    /// <summary>トグルボタンの選択状態を選択中のインデックスへ揃える。</summary>
    /// <param name="buttons">対象のボタン群。</param>
    /// <param name="selectedIndex">選択中のインデックス。</param>
    private static void SyncToggles(ToggleButton[] buttons, int selectedIndex)
    {
        for (var i = 0; i < buttons.Length; i++)
        {
            buttons[i].IsChecked = i == selectedIndex;
        }
    }

    /// <summary>保存先フォルダの画像ファイルを読み込む。</summary>
    /// <param name="folderPath">対象のフォルダパス。 未解決の場合は空文字。</param>
    /// <param name="ascending">true の場合は名前の昇順、false の場合は降順。</param>
    /// <returns>並べ替え済みのファイルパス。 フォルダが無い・読めない場合は空。</returns>
    /// <remarks>
    /// フォルダ列挙で失敗してもページを表示できるよう、例外は空の一覧として扱う<br/>
    /// （アクセス拒否のフォルダを指定した場合にページごと落ちるのを防ぐ）。
    /// </remarks>
    private static List<string> LoadFiles(string folderPath, bool ascending)
        => [.. FolderImageListReader.Read(folderPath, ascending)];

    /// <summary>ファイルを OS の既定アプリで開く。</summary>
    /// <param name="filePath">対象のファイルパス。</param>
    /// <remarks>関連付けが無い等で開けない場合でも操作を妨げない（失敗は無視する）。</remarks>
    private static void OpenInDefaultApp(string filePath)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 関連付けが無い・アクセス拒否などの場合は何もしない
        }
    }
}




