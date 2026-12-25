using EsUtil.Platform.Core;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Feature.Thumbnail;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.SaveEvidence.App.WinUI3.Logging;
using EsUtil.SaveEvidence.App.WinUI3.Services;
using EsUtil.Ui.WinUI3.Thumbnail;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Storage;
using Windows.System;

namespace EsUtil.SaveEvidence.App.WinUI3.Views;

/// <summary>保存フォルダ ページ（WinUI 3 版）。</summary>
/// <remarks>
/// 保存先フォルダの画像をサムネイルで一覧表示する。 サムネイルの生成は背景で行い（<see cref="IThumbnailGenerationScheduler"/>）、<br/>
/// 一覧の表示を生成時間で待たせない。 表示モード（特大 / 大 / 中）とソート順は設定へ保存し、<br/>
/// ページを表示するたびに復元する。<br/>
/// <b>配置</b>: WinUI 3 の標準パネルに折り返しパネルが無いため、列数を 共通コントロール で<br/>
/// 計算して <c>Grid</c> へ配置する（幅の変化で並べ直す）。
/// </remarks>
internal static class FolderViewPage
{
    /// <summary>ロガー（一覧の読み込みの失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(FolderViewPage));

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <returns>ページの内容。</returns>
    /// <remarks>
    /// 1. ツールバー（表示モード・ソート順・最新の情報に更新）と一覧、ステータス バーを組み立てる。<br/>
    /// 2. 一覧は表示のたび（<c>OnActivated</c>）と起動後の先読み（<c>OnWarmUp</c>）で再構築する。<br/>
    /// 3. 表示中だけサムネイルの生成を全力にする（<c>OnActivated</c> / <c>OnDeactivated</c>）。
    /// </remarks>
    public static PageContent Build(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var main = services.Main;
        var settingsService = services.Settings;
        var viewModel = services.FolderView;
        var thumbnails = ThumbnailBackground.CreateScheduler();
        var folderWatcher = new FolderImageListWatcher();

        // 表示モードとソート順は設定から復元する
        viewModel.SelectedViewModeIndex = ViewModeDisplay.ClampIndex(settingsService.Current.FolderViewModeIndex);
        viewModel.IsSortAscending = settingsService.Current.FolderViewSortAscending;

        // 一覧は 履歴と同じ共通コントロール（EsUtil.Feature.Thumbnail）を使う。
        // 画像と項目数の変化を記録できるようにする（サムネイルが出ない原因をログだけで追えるようにする）
        var list = new ThumbnailControl
        {
            Logger = s_logger,
            LogPrefix = "[Thumbnail]",
        };

        // 一覧の下地は 4 UI 版で同じ色にする（テーマの変更にも追随させる）
        void ApplyListBackground() => list.Background = AppStyles.ListBackground;
        ApplyListBackground();
        AppStyles.ThemeChanged += (_, _) => ApplyListBackground();

        // 生成中の要求と、その項目の一覧内の位置（見え方の変化で優先度を付け直す）
        var pending = new List<(IThumbnailGenerationScheduler.ThumbnailRequest Request, int Index)>();

        // 直前に並べた内容（同じ内容を並べ直さないための記録）
        var builtFiles = new List<string>();
        var builtIconSize = -1;

        var itemCountText = CreateStatusLabel(viewModel.ItemCountText);
        var modeText = CreateStatusLabel(viewModel.ViewModeText);
        var sortText = CreateStatusLabel(viewModel.SortStatusText);
        var folderText = CreateStatusLabel(viewModel.FolderPathText);
        folderText.HorizontalAlignment = HorizontalAlignment.Right;
        folderText.TextTrimming = TextTrimming.CharacterEllipsis;
        // 保存先フォルダは青字 + 下線で表示し、クリックでエクスプローラーを開く
        folderText.Foreground = AppStyles.LinkForeground;
        folderText.TextDecorations = Windows.UI.Text.TextDecorations.Underline;
        ToolTipService.SetToolTip(folderText, "クリックでエクスプローラーを開く（右クリックでメニュー）");
        folderText.Tapped += (_, _) => OpenFolderInExplorer();

        // 保存先フォルダをエクスプローラーで開く
        void OpenFolderInExplorer()
        {
            var folderPath = viewModel.FolderPathText;
            if (string.IsNullOrEmpty(folderPath))
            {
                return;
            }

            try
            {
                FileSystemActions.OpenInExplorer(folderPath);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                s_logger.LogOpenFolderError(ex, folderPath);
            }
        }

        var modeButtons = new ToggleButton[ViewModeDisplay.Count];
        var sortButtons = new ToggleButton[2];

        // 表示モードの切り替え（解除は許さない。 常に 1 つを選択状態に保つ）
        void OnModeChanged(int index, bool isChecked)
        {
            if (!isChecked)
            {
                if (index == viewModel.SelectedViewModeIndex)
                {
                    modeButtons[index].IsChecked = true;
                }

                return;
            }

            if (index == viewModel.SelectedViewModeIndex)
            {
                return;
            }

            viewModel.SelectedViewModeIndex = index;
            settingsService.Current.FolderViewModeIndex = index;
            settingsService.SaveDeferred();
            SynchronizeChecks(modeButtons, index);
            Rebuild();
        }

        for (var i = 0; i < ViewModeDisplay.Count; i++)
        {
            var index = i;
            var button = new ToggleButton
            {
                Content = ViewModeDisplay.GetText(index),
                FontSize = AppStyles.ToolbarFontSize,
                IsChecked = index == viewModel.SelectedViewModeIndex,
                MinWidth = 48,
                Height = AppStyles.ToolbarButtonHeight,
                Margin = new Thickness(1),
            };
            button.Checked += (_, _) => OnModeChanged(index, true);
            button.Unchecked += (_, _) => OnModeChanged(index, false);
            modeButtons[i] = button;
        }

        // ソート順の切り替え（解除は許さない）
        void OnSortChanged(bool ascending, bool isChecked)
        {
            if (!isChecked)
            {
                if (ascending == viewModel.IsSortAscending)
                {
                    sortButtons[ascending ? 0 : 1].IsChecked = true;
                }

                return;
            }

            if (ascending == viewModel.IsSortAscending)
            {
                return;
            }

            viewModel.IsSortAscending = ascending;
            settingsService.Current.FolderViewSortAscending = ascending;
            settingsService.SaveDeferred();
            SynchronizeChecks(sortButtons, ascending ? 0 : 1);
            Rebuild();
        }

        for (var i = 0; i < 2; i++)
        {
            var ascending = i == 0;
            var button = new ToggleButton
            {
                Content = ascending ? "▲ 昇順" : "▼ 降順",
                FontSize = AppStyles.ToolbarFontSize,
                IsChecked = ascending == viewModel.IsSortAscending,
                Height = AppStyles.ToolbarButtonHeight,
                Margin = new Thickness(1),
            };
            button.Checked += (_, _) => OnSortChanged(ascending, true);
            button.Unchecked += (_, _) => OnSortChanged(ascending, false);
            sortButtons[i] = button;
        }

        var refresh = new Button
        {
            Content = "最新の情報に更新",
            FontSize = AppStyles.ToolbarFontSize,
            Height = AppStyles.ToolbarButtonHeight,
            Margin = new Thickness(1),
        };
        refresh.Click += (_, _) => Rebuild();

        var toolbarItems = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };

        // 4 UI 版で同じ並びにする（最新の情報に更新 / 表示モード / 並べ替え）
        toolbarItems.Children.Add(refresh);
        toolbarItems.Children.Add(AppStyles.CreateToolbarSeparator());

        foreach (var button in modeButtons)
        {
            toolbarItems.Children.Add(button);
        }

        toolbarItems.Children.Add(AppStyles.CreateToolbarSeparator());

        foreach (var button in sortButtons)
        {
            toolbarItems.Children.Add(button);
        }

        var status = BuildStatusBar(itemCountText, modeText, sortText, folderText);
        var page = new Grid();
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var toolbar = new ScrollViewer
        {
            Content = toolbarItems,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(AppStyles.ToolbarPaddingX, AppStyles.ToolbarPaddingY, AppStyles.ToolbarPaddingX, AppStyles.ToolbarPaddingY),
            Margin = new Thickness(0, AppStyles.ToolbarMarginTop, 0, AppStyles.ToolbarMarginBottom),
        };


        Grid.SetRow(toolbar, 0);
        Grid.SetRow(list, 1);
        Grid.SetRow(status, 2);
        page.Children.Add(toolbar);
        page.Children.Add(list);
        page.Children.Add(status);

        // 見え方（スクロール・サイズ変更・行数の変化）が変わったら優先度を付け直す
        void UpdatePriorities()
        {
            if (pending.Count == 0)
            {
                return;
            }

            var range = list.VisibleRange;
            if (range.IsEmpty && pending.Count > 0)
            {
                range = new ThumbnailRange(0, pending.Count - 1);
            }

            var top = list.GetSlotBounds(range.First).Y;
            var bottom = list.GetSlotBounds(range.Last).Bottom;

            foreach (var (request, index) in pending)
            {
                var bounds = list.GetSlotBounds(index);
                if (bounds.IsEmpty)
                {
                    continue;
                }

                thumbnails.TryReprioritize(
                    request, ThumbnailPriority.FromRange(bounds.Y, bounds.Bottom, top, bottom, index));
            }
        }

        // 右クリックのメニュー: 一覧は「コピー」「削除」、保存先パスは「エクスプローラで表示」
        // （左クリックの操作はそのまま残す。 Delete キーの削除も維持する）
        var copyItem = new MenuFlyoutItem { Text = "コピー" };
        copyItem.Click += (_, _) => CopySelected();
        var deleteItem = new MenuFlyoutItem { Text = "削除" };
        deleteItem.Click += (_, _) => _ = DeleteSelectedAsync();
        list.ContextFlyout = new MenuFlyout { Items = { copyItem, deleteItem } };

        var openFolderItem = new MenuFlyoutItem { Text = "エクスプローラで表示" };
        openFolderItem.Click += (_, _) => OpenFolderInExplorer();
        folderText.ContextFlyout = new MenuFlyout { Items = { openFolderItem } };

        list.ScrollChanged += (_, _) => UpdatePriorities();
        list.ItemActivated += (_, e) =>
        {
            if (e.Tag is string filePath)
            {
                _ = OpenInDefaultAppAsync(filePath);
            }
        };
        list.SizeChanged += (_, _) => UpdatePriorities();

        void Rebuild()
        {
            var iconSize = settingsService.Current.GetIconSize(viewModel.SelectedViewModeIndex);

            var folderPath = main.SaveFolderPathResolved;
            viewModel.FolderPathText = folderPath;
            folderText.Text = folderPath;
            folderWatcher.Start(folderPath, viewModel.IsSortAscending);

            var files = ReadFiles(folderPath, viewModel.IsSortAscending, s_logger);
            folderWatcher.UpdateSnapshot(files);

            // 同じ内容なら並べ直さない: 並べ直すと項目の要素とサムネイルの生成（復号）を作り直すため、
            // ページを表示するたびに作り直すと切り替えが待たされる（実測 2026-10-25: 31 件で目視できる遅さ）。
            // フォルダの列挙は残すため、新しいキャプチャは次に表示したときに反映される
            var unchanged = iconSize == builtIconSize
                && files.Count == builtFiles.Count
                && files.SequenceEqual(builtFiles, StringComparer.OrdinalIgnoreCase);
            if (unchanged)
            {
                UpdateStatusTexts(files.Count);
                return;
            }

            builtIconSize = iconSize;
            builtFiles.Clear();
            builtFiles.AddRange(files);

            thumbnails.Clear();
            pending.Clear();
            list.ClearItems();
            list.ImageWidth = iconSize;
            var capacity = Math.Max(AppStyles.ThumbnailCacheCapacity, files.Count);

            for (var index = 0; index < files.Count; index++)
            {
                var file = files[index];

                // 高さは一覧が元画像の縦横比から決める（生成後に大きさを変えない）
                list.Add(
                    ThumbnailCore.GetPlaceholder(iconSize),
                    Path.GetFileName(file),
                    toolTip: file,
                    tag: file);

                // 生成が終わるまでは代替画像を表示し、生成は背景へ依頼する
                // （見えている項目の優先度は、レイアウトの確定後に付け直す）
                pending.Add((
                    thumbnails.Enqueue(
                        ThumbnailPriority.Background(index),
                        MakeThumbnailWork(list, index, file, iconSize, capacity)),
                    index));
            }

            UpdateStatusTexts(files.Count);
        }

        void UpdateStatusTexts(int count)
        {
            viewModel.ItemCount = count;
            itemCountText.Text = viewModel.ItemCountText;
            modeText.Text = viewModel.ViewModeText;
            sortText.Text = viewModel.SortStatusText;
        }

        var folderDispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        // ファイルシステム変更と保存フォルダー変更はUIキューへ戻して一覧へ反映する
        folderWatcher.Changed += (_, _) =>
        {
            if (folderDispatcherQueue?.HasThreadAccess == true)
            {
                Rebuild();
            }
            else
            {
                folderDispatcherQueue?.TryEnqueue(Rebuild);
            }
        };
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.SaveFolderPathResolved)
                or nameof(MainViewModel.SaveFolderPath))
            {
                if (folderDispatcherQueue?.HasThreadAccess == true)
                {
                    Rebuild();
                }
                else
                {
                    folderDispatcherQueue?.TryEnqueue(Rebuild);
                }
            }
        };

        return new PageContent(
            page,
            OnActivated: () =>
            {
                thumbnails.IsActive = true;
                SynchronizeChecks(modeButtons, viewModel.SelectedViewModeIndex);
                SynchronizeChecks(sortButtons, viewModel.IsSortAscending ? 0 : 1);
                Rebuild();
            },
            OnDeactivated: () =>
            {
                thumbnails.IsActive = false;
                folderWatcher.Stop();
            },
            OnWarmUp: () =>
            {
                // 表示前に一覧を構築し、低負荷で生成を始める（キャプチャ ページの操作は妨げない）
                Rebuild();
                s_logger.LogThumbnailWarmUp("保存フォルダ", list.ItemCount);
            },
            // Delete キーで選択中の画像をごみ箱へ移動する（確認ダイアログあり）。 Ctrl+C はコピーする
            OnKeyDown: args =>
            {
                if (args.Key == VirtualKey.C && IsControlDown())
                {
                    args.Handled = true;
                    CopySelected();
                    return;
                }

                if (args.Key != VirtualKey.Delete)
                {
                    return;
                }

                args.Handled = true;
                _ = DeleteSelectedAsync();
            });

        // 選択中の画像をクリップボードへコピーする
        void CopySelected()
        {
            var index = list.SelectedIndex;
            if (index < 0 || index >= builtFiles.Count)
            {
                return;
            }

            var filePath = builtFiles[index];

            // キャプチャ ページのコピーと同じ実装（PNG を WinRT のクリップボードへ置く）を使う。
            // 一覧はサムネイルしか持たないため、ファイルから等倍で読み込む
            try
            {
                using var image = EsReadOnlyBitmap.Load(filePath);
                _ = WinClipboardImage.TryWrite(image, IntPtr.Zero);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                s_logger.LogClipboardCopyError(ex, filePath);
            }
        }

        // 選択中の画像をごみ箱へ移動する（確認ダイアログあり）
        async Task DeleteSelectedAsync()
        {
            var index = list.SelectedIndex;
            if (index < 0 || index >= builtFiles.Count)
            {
                return;
            }

            var filePath = builtFiles[index];
            if (page.XamlRoot is not { } xamlRoot)
            {
                return;
            }

            var confirmed = await ConfirmDialog.ShowAsync(
                xamlRoot, "削除の確認", $"「{Path.GetFileName(filePath)}」をごみ箱へ移動しますか？");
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
                // 移動できなかったファイルは一覧に残す（原因はログへ残す）
                s_logger.LogFileDeleteError(ex, filePath);
                return;
            }

            Rebuild();
        }
    }

    /// <summary>Ctrl キーが押されているかどうかを取得する。</summary>
    /// <returns>押されている場合は true。</returns>
    private static bool IsControlDown()
        => (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
    /// <summary>画像ファイルを名前順で列挙する。</summary>
    /// <param name="folderPath">対象のフォルダ パス。</param>
    /// <param name="isSortAscending">true の場合は昇順。</param>
    /// <param name="logger">ロガー（読み込みの失敗を記録する）。</param>
    /// <returns>画像ファイルのパスの一覧。 読み込めない場合は空。</returns>
    private static IReadOnlyList<string> ReadFiles(string folderPath, bool isSortAscending, ILogger logger)
    {
        try
        {
            return FolderFileListReader.Read(folderPath, isSortAscending);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            logger.LogFolderLoadError(ex, folderPath);
            return [];
        }
    }

    /// <summary>サムネイルを背景で生成し、UI スレッドで表示へ反映する処理を作る。</summary>
    /// <param name="list">反映先の一覧。</param>
    /// <param name="index">項目の添字。</param>
    /// <param name="filePath">対象のファイル パス。</param>
    /// <param name="iconSize">サムネイルの一辺（ピクセル）。</param>
    /// <param name="capacity">サムネイル キャッシュの最大保持数。</param>
    /// <returns>背景で実行する処理。</returns>
    /// <remarks>
    /// 表示要素の大きさは一覧が決めるため、ここでは画像だけを差し替える。
    /// </remarks>
    private static Func<CancellationToken, ValueTask> MakeThumbnailWork(
        ThumbnailControl list, int index, string filePath, int iconSize, int capacity)
        => _ =>
        {
            var thumbnail = ThumbnailCore.Load(filePath, iconSize, capacity);
            if (thumbnail is not null)
            {
                ThumbnailBackground.Post(() => list.SetImage(index, thumbnail));
            }

            return ValueTask.CompletedTask;
        };

    /// <summary>ファイルを OS の既定アプリで開く。</summary>
    /// <param name="filePath">対象のファイル パス。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>失敗しても一覧の表示は継続する（利用者には通知しない。 原因はログへ残す）。</remarks>
    private static async Task OpenInDefaultAppAsync(string filePath)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(filePath);
            _ = await Windows.System.Launcher.LaunchFileAsync(file);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogFolderLoadError(ex, filePath);
        }
    }

    /// <summary>トグル ボタンの選択状態を 1 つだけ true に揃える。</summary>
    /// <param name="buttons">対象のボタン。</param>
    /// <param name="selectedIndex">選択する位置。</param>
    private static void SynchronizeChecks(ToggleButton[] buttons, int selectedIndex)
    {
        for (var i = 0; i < buttons.Length; i++)
        {
            buttons[i].IsChecked = i == selectedIndex;
        }
    }

    /// <summary>ステータス バーを組み立てる。</summary>
    /// <param name="itemCountText">アイテム数の表示。</param>
    /// <param name="modeText">表示モードの表示。</param>
    /// <param name="sortText">ソート状態の表示。</param>
    /// <param name="folderText">フォルダ パスの表示。</param>
    /// <returns>組み立てたステータス バー。</returns>
    private static FrameworkElement BuildStatusBar(
        TextBlock itemCountText, TextBlock modeText, TextBlock sortText, TextBlock folderText)
    {
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(itemCountText);
        left.Children.Add(modeText);
        left.Children.Add(sortText);

        var grid = new Grid
        {
            Padding = new Thickness(AppStyles.StatusPaddingX, AppStyles.ListStatusPaddingY, AppStyles.StatusPaddingX, AppStyles.ListStatusPaddingY),
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(folderText, 1);
        grid.Children.Add(left);
        grid.Children.Add(folderText);
        return grid;
    }

    /// <summary>ステータス バーのラベルを生成する。</summary>
    /// <param name="text">表示する文字列。</param>
    /// <returns>生成したラベル。</returns>
    private static TextBlock CreateStatusLabel(string text)
        => new() { Text = text, FontSize = AppStyles.StatusFontSize, VerticalAlignment = VerticalAlignment.Center };
}









