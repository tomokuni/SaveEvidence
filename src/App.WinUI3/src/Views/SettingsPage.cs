using EsUtil.Platform.Core;
using EsUtil.Feature.StyledText.Core.Defaults;
using EsUtil.Feature.Annotation.Core.Defaults;
using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Input;
using EsUtil.SaveEvidence.App.Core.Enums;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.SaveEvidence.App.WinUI3.Logging;
using EsUtil.Ui.WinUI3.ColorSelector;
using EsUtil.Ui.WinUI3.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace EsUtil.SaveEvidence.App.WinUI3.Views;

/// <summary>設定ページ（WinUI 3 版）。</summary>
/// <remarks>
/// 設定は変更のたびに即時保存する（保存ボタンを持たない）。 セクションと項目の構成は他の UI 版と同じにする。<br/>
/// <b>セクション</b>: テーマ / 保存 / 画像 / キャプチャ / 矩形選択範囲の制限 / ホットキー / 外観 / ログ。<br/>
/// <b>外観の入力</b>: 真偽値はチェック ボックス、数値は増減入力、色は色ピッカー（現在値の表示付き）を使う。<br/>
/// <b>ファイル名テンプレート</b>はキャプチャ ページのツールバーで編集する（設定ページには置かない）。
/// </remarks>
internal static class SettingsPage
{
    /// <summary>外観設定のカテゴリ名の最大幅（DIP）。 狭いウィンドウでは折り返す。</summary>
    private const double CategoryNameMaxWidth = 220;

    /// <summary>「撮影中の枠を消す」が使えない理由（ツールチップに出す）。</summary>
    private const string BorderControlUnsupportedReason =
        "この環境では撮影中の枠を消せません（Windows 11 / ビルド 22000 以降が必要です）";

    /// <summary>「撮影中の枠を消す」が他の設定に依存して使えない理由（ツールチップに出す）。</summary>
    private const string BorderRequiresWgcReason =
        "「画面の取得に Windows.Graphics.Capture を使う」がオンのときだけ使えます";

    /// <summary>「撮影中の枠を消す」を置く行の段下げ（DIP）。</summary>
    private const double BorderRowIndent = 20;

    /// <summary>設定できない項目の淡色の不透明度。</summary>
    private const double DisabledOpacity = 0.45;

    /// <summary>外観設定の項目名の最大幅（DIP）。 狭いウィンドウでは折り返す。</summary>
    private const double ItemNameMaxWidth = 190;

    /// <summary>別名の表の「名前（別名はカンマ区切り）」列の幅（DIP）。</summary>
    private const double NamesColumnWidth = 170;

    /// <summary>別名の表の「展開先」列の幅（DIP）。</summary>
    private const double TargetColumnWidth = 160;

    /// <summary>別名の表の「既定パスの目安」列の幅（DIP）。</summary>
    private const double PathColumnWidth = 250;

    /// <summary>ロガー（保存先の選択などの失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(SettingsPage));

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <param name="window">設定の対象ウィンドウ（保存先の選択とテーマの適用に使う）。</param>
    /// <returns>ページの内容。</returns>
    public static PageContent Build(AppServices services, MainWindow window)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(window);

        var settings = services.Settings.Current;
        var viewModel = services.Main;

        // 上端はタイトル バーの分だけ空ける（他の UI 版と同じ）。 余白は **ScrollViewer の外側**へ置く
        // （内側の余白にすると、スクロールしたときに内容がタイトル バー相当の位置へ食い込む）
        // 文字サイズは AvaloniaUI 版と同じ 14 DIP（SettingsMetrics が単一所有する）。
        // 各コントロールの既定はテーマ依存のため、行・ラベル・見出しの生成時に明示する
        var root = new StackPanel
        {
            Spacing = 12,
            Padding = new Thickness(12),
        };

        root.Children.Add(BuildThemeSection(window, settings));
        root.Children.Add(BuildSaveSection(window, services));
        root.Children.Add(BuildTextRecognitionSection(viewModel));
        root.Children.Add(BuildHotKeySection(settings));
        root.Children.Add(BuildCaptureSection(settings, viewModel));
        root.Children.Add(BuildAppearanceSection(settings));
        root.Children.Add(BuildAnnotationSection(settings));
        root.Children.Add(BuildImageSection(settings));
        root.Children.Add(BuildSelectionLimitSection(settings));
        root.Children.Add(BuildLogSection(settings));

        var page = new Grid
        {
            Margin = new Thickness(0, AppStyles.TitleBarHeight, 0, 0),
        };
        page.Children.Add(new ScrollViewer
        {
            Content = root,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });

        return new PageContent(page);
    }

    /// <summary>テーマのセクションを生成する。</summary>
    /// <param name="window">テーマを適用するウィンドウ。</param>
    /// <param name="settings">設定。</param>
    /// <returns>生成したセクション。</returns>
    /// <remarks>テーマの変更は即時に反映する（再起動を要しない）。</remarks>
    private static FrameworkElement BuildThemeSection(MainWindow window, Settings settings)
    {
        var modes = MainViewModel.ThemeModes;
        var options = modes.Select(GetThemeText).ToArray();
        var selected = Math.Max(0, modes.ToList().IndexOf(settings.ThemeMode));

        var choice = ChoiceRow(options, selected, index =>
        {
            settings.ThemeMode = modes[index];
            AppStyles.ApplyTheme(window.Content as FrameworkElement, settings.ThemeMode);
        });

        var formats = ColorTextFormatDisplay.All;
        var formatOptions = formats.Select(ColorTextFormatDisplay.Get).ToArray();
        var formatChoice = ChoiceRow(
            formatOptions,
            Math.Max(0, formats.ToList().IndexOf(settings.ColorTextFormat)),
            index => settings.ColorTextFormat = formats[index]);

        return Section(
            "外観テーマ設定",
            Row("テーマ", choice),
            Row("色の表記", formatChoice));
    }

    /// <summary>テーマの表示名を取得する。</summary>
    /// <param name="mode">テーマ。</param>
    /// <returns>表示名。</returns>
    private static string GetThemeText(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => "ライト",
        ThemeMode.Dark => "ダーク",
        _ => "システム",
    };

    /// <summary>保存先のセクションを生成する（フォルダの別名のアコーディオンを含む）。</summary>
    /// <param name="window">フォルダ選択のオーナー ウィンドウ。</param>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <returns>生成したセクション。</returns>
    private static FrameworkElement BuildSaveSection(MainWindow window, AppServices services)
    {
        var settings = services.Settings.Current;
        var viewModel = services.Main;
        var box = new TextBox { Text = settings.SaveFolderPath, HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 120, FontSize = SettingsMetrics.FontSize };
        box.TextChanged += (_, _) => settings.SaveFolderPath = box.Text;

        var browse = new Button { Content = "参照...", Margin = new Thickness(4, 0, 0, 0), FontSize = SettingsMetrics.FontSize };
        browse.Click += (_, _) => _ = BrowseFolderAsync(window, box);

        // 保存先の欄は残り幅いっぱいに広げ、ウィンドウ幅へ追従させる（横並びの StackPanel は引き伸ばさない）
        var pathRow = new Grid { VerticalAlignment = VerticalAlignment.Center };
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(browse, 1);
        pathRow.Children.Add(box);
        pathRow.Children.Add(browse);

        // 解決できない保存先は赤枠で知らせる
        void ApplyValidity()
        {
            if (viewModel.HasInvalidSaveFolder)
            {
                box.BorderBrush = new SolidColorBrush(Colors.Red);
                return;
            }

            box.ClearValue(Control.BorderBrushProperty);
        }

        ApplyValidity();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.HasInvalidSaveFolder), StringComparison.Ordinal))
            {
                ApplyValidity();
            }
        };

        // プレースホルダの説明（文言は SettingsMetrics（App.Core）が単一所有する）
        var hint = new TextBlock
        {
            Text = SettingsMetrics.SaveFolderHint,
            FontSize = SettingsMetrics.HintFontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return Section(
            "保存設定",
            Row("保存先フォルダ", pathRow),
            new StackPanel { Margin = new Thickness(0, 0, 0, 2), Children = { hint } },
            BuildFolderAliasExpander(services));
    }

    /// <summary>保存先フォルダの別名（<c>{名前}</c> の展開先）のアコーディオンを生成する。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <returns>生成した要素。</returns>
    /// <remarks>
    /// <b>初期表示は閉じる</b>（表が長いため、保存設定の他の項目を隠さない）。<br/>
    /// <b>表</b>: 名前（別名はカンマ区切り。 先頭が名前）と展開先をセルで直接編集する
    /// （削除は行のボタン、追加は下のボタン）。<br/>
    /// <b>組み直しの契機</b>: 行の追加・削除だけ（セルの書き換えで組み直すと、入力の途中で焦点が外れる）。
    /// セルの書き換えは項目の変更通知で保存する。
    /// </remarks>
    private static FrameworkElement BuildFolderAliasExpander(AppServices services)
    {
        var settingsService = services.Settings;
        var aliases = settingsService.Current.FolderAliases;

        var table = new StackPanel { Spacing = 4 };

        // 表の 1 行分（ヘッダーと入力行で同じ列幅を使う。 幅は固定にする:
        // 画面幅いっぱいに広げると、入力のたびに列が動き、ページの横幅も内容に合わせて広がる）
        Grid CreateRow(params FrameworkElement[] cells)
        {
            var grid = new Grid { ColumnSpacing = 4 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(NamesColumnWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TargetColumnWidth) });
            // 「既定パスの目安」は固定幅にする（可変にすると列の内容に合わせて行が伸び、削除ボタンが画面の外へ出る）
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PathColumnWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (var i = 0; i < cells.Length; i++)
            {
                Grid.SetColumn(cells[i], i);
                grid.Children.Add(cells[i]);
            }

            return grid;
        }

        TextBlock Header(string text) => new()
        {
            Text = text,
            FontSize = SettingsMetrics.HintFontSize,
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center,
        };

        TextBox Cell(string text, Action<string> apply)
        {
            var box = new TextBox
            {
                Text = text,
                FontSize = SettingsMetrics.HintFontSize,
                VerticalAlignment = VerticalAlignment.Center,
            };
            box.TextChanged += (_, _) => apply(box.Text);
            return box;
        }

        void Rebuild()
        {
            table.Children.Clear();
            table.Children.Add(CreateRow(
                Header("名前（別名はカンマ区切り）"),
                Header("shell コマンド"),
                Header("既定パスの目安（shell コマンドが無効なときだけ入力）"),
                Header("削除")));

            foreach (var alias in aliases.ToList())
            {
                // 「既定パスの目安」は shell コマンドが有効なときは解決結果（入力不可）、無効なときは入力欄
                var pathText = new TextBlock
                {
                    Text = alias.PathDisplayText,
                    FontSize = SettingsMetrics.HintFontSize,
                    Opacity = 0.75,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var pathInput = new TextBox
                {
                    Text = alias.Path ?? "",
                    FontSize = SettingsMetrics.HintFontSize,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                pathInput.TextChanged += (_, _) => alias.Path = pathInput.Text;

                var pathCell = new Grid();
                pathCell.Children.Add(pathText);
                pathCell.Children.Add(pathInput);

                void ApplyPathState()
                {
                    var editable = alias.IsPathEditable;
                    pathText.Visibility = editable ? Visibility.Collapsed : Visibility.Visible;
                    pathInput.Visibility = editable ? Visibility.Visible : Visibility.Collapsed;
                    if (editable)
                    {
                        if (!string.Equals(pathInput.Text, alias.Path ?? "", StringComparison.Ordinal))
                        {
                            pathInput.Text = alias.Path ?? "";
                        }
                    }
                    else
                    {
                        pathText.Text = alias.PathDisplayText;
                    }
                }

                ApplyPathState();
                alias.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(FolderAlias.IsPathEditable)
                        or nameof(FolderAlias.PathDisplayText)
                        or nameof(FolderAlias.Path))
                    {
                        ApplyPathState();
                    }
                };

                var remove = new Button
                {
                    Content = "削除",
                    FontSize = SettingsMetrics.HintFontSize,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                remove.Click += (_, _) => aliases.Remove(alias);

                table.Children.Add(CreateRow(
                    Cell(alias.NamesText, text => alias.NamesText = text),
                    Cell(alias.Target, text => alias.Target = text),
                    pathCell,
                    remove));
            }
        }

        var add = new Button
        {
            Content = "追加",
            FontSize = SettingsMetrics.HintFontSize,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        add.Click += (_, _) => aliases.Add(new FolderAlias("", ""));

        var hint = new TextBlock
        {
            Text = SettingsMetrics.FolderAliasHint,
            FontSize = SettingsMetrics.HintFontSize,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 640,
            HorizontalAlignment = HorizontalAlignment.Left,
            Opacity = 0.75,
        };

        // 行の追加・削除で表を組み直し、内容の変更（セルの書き換えを含む）で保存する
        aliases.CollectionChanged += (_, _) => Rebuild();
        aliases.Changed += (_, _) => settingsService.SaveDeferred();
        Rebuild();

        // 初期表示は閉じる（開閉できるアコーディオン。 表が長いため、保存設定の他の項目を隠さない）
        return new Expander
        {
            Header = "フォルダの別名",
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 8, 0, 0),
            Content = new StackPanel { Spacing = 4, Children = { table, add, hint } },
        };
    }

    /// <summary>初期画像設定のセクションを生成する。</summary>
    /// <param name="settings">設定。</param>
    /// <returns>生成したセクション（初期表示は閉じる）。</returns>
    private static FrameworkElement BuildImageSection(Settings settings)
    {
        // 起動直後の画像の選択肢（表示名は列挙の説明属性が単一所有する）
        var modes = MainViewModel.StartupPreviewModes;
        var options = modes.Select(EnumDisplayNames.Get).ToArray();
        var selected = Math.Max(0, modes.ToList().IndexOf(settings.StartupPreview));

        return Accordion(
            "初期画像設定",
            CheckRow(settings.CenterAlign, value => settings.CenterAlign = value, "画像を中央に配置"),
            Row("起動時の画像", ChoiceRow(options, selected, index => settings.StartupPreview = modes[index])));
    }

    /// <summary>文字認識（OCR）のセクションを生成する。</summary>
    /// <param name="viewModel">アプリのメイン ViewModel（エンジンの変更を設定へ反映する単一の入口）。</param>
    /// <returns>生成したセクション。</returns>
    /// <remarks>エンジンの変更は次の認識から反映する（再起動を要しない）。</remarks>
    private static FrameworkElement BuildTextRecognitionSection(MainViewModel viewModel)
    {
        // 選べるエンジンの選択肢（表示名は列挙の説明属性が単一所有する）
        var engines = MainViewModel.TextRecognitionEngineOptions;
        var options = engines.Select(EnumDisplayNames.Get).ToArray();
        var selected = Math.Max(0, engines.ToList().IndexOf(viewModel.TextRecognitionEngine));

        // 補足（文言は SettingsMetrics（App.Core）が単一所有する）
        var hint = new TextBlock
        {
            Text = SettingsMetrics.TextRecognitionEngineHint,
            FontSize = SettingsMetrics.HintFontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // 取得の状態は ViewModel が単一所有する（利用者の指示でモデルと DLL を取得する）
        var status = new TextBlock
        {
            Text = viewModel.RapidOcrAssetsText,
            FontSize = SettingsMetrics.HintFontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
            Opacity = 0.75,
        };
        viewModel.PropertyChanged += (_, args) =>
        {
            if (string.Equals(args.PropertyName, nameof(MainViewModel.RapidOcrAssetsText), StringComparison.Ordinal))
            {
                status.Text = viewModel.RapidOcrAssetsText;
            }
        };

        var download = new Button
        {
            Content = "RapidOCR のモデルと DLL を取得",
            FontSize = SettingsMetrics.FontSize,
        };
        download.Click += (_, _) => viewModel.DownloadRapidOcrAssetsCommand.Execute(null);

        // 選択方式（文字の上の右クリック メニューと同じ ViewModel のプロパティを編集して同期する）
        var modes = MainViewModel.TextRecognitionSelectionModeOptions;
        var modeCombo = new ComboBox { MinWidth = 120, FontSize = SettingsMetrics.FontSize };
        foreach (var mode in modes)
        {
            modeCombo.Items.Add(new ComboBoxItem { Content = TextRecognitionSelectionModeDisplay.Get(mode) });
        }

        modeCombo.SelectedIndex = Math.Max(0, modes.ToList().IndexOf(viewModel.TextRecognitionSelectionMode));
        modeCombo.SelectionChanged += (_, _) =>
        {
            if (modeCombo.SelectedIndex >= 0)
            {
                viewModel.TextRecognitionSelectionMode = modes[modeCombo.SelectedIndex];
            }
        };
        viewModel.PropertyChanged += (_, args) =>
        {
            if (!string.Equals(args.PropertyName, nameof(MainViewModel.TextRecognitionSelectionMode), StringComparison.Ordinal))
            {
                return;
            }

            var index = Math.Max(0, modes.ToList().IndexOf(viewModel.TextRecognitionSelectionMode));
            if (modeCombo.SelectedIndex != index)
            {
                modeCombo.SelectedIndex = index;
            }
        };

        var selectionHint = new TextBlock
        {
            Text = TextRecognitionSelectionModeDisplay.Hint,
            FontSize = SettingsMetrics.HintFontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return Section(
            "文字認識設定",
            Row("エンジン", ChoiceRow(options, selected, index => viewModel.TextRecognitionEngine = engines[index])),
            Row("選択方式", modeCombo),
            selectionHint,
            Row("RapidOCR", download),
            status,
            hint);
    }

    /// <summary>キャプチャのセクションを生成する。</summary>
    /// <param name="settings">設定。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（タスク バーの設定の単一の入口）。</param>
    /// <returns>生成したセクション。</returns>
    private static FrameworkElement BuildCaptureSection(Settings settings, MainViewModel viewModel)
    {
        // キャプチャ ページのツールバーと同じ項目を編集するため、値は ViewModel を通す
        // （変更通知でツールバーのチェック表示も追従する）
        var hideTaskbar = new CheckBox
        {
            IsChecked = viewModel.HideTaskbarOnCapture,
            Content = "キャプチャ時にタスク バーを隠す（撮影画像に写さない）",
            FontSize = SettingsMetrics.FontSize,
        };
        hideTaskbar.Checked += (_, _) => viewModel.HideTaskbarOnCapture = true;
        hideTaskbar.Unchecked += (_, _) => viewModel.HideTaskbarOnCapture = false;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.HideTaskbarOnCapture), StringComparison.Ordinal)
                && hideTaskbar.IsChecked != viewModel.HideTaskbarOnCapture)
            {
                hideTaskbar.IsChecked = viewModel.HideTaskbarOnCapture;
            }
        };

        var useWindowsGraphicsCapture = GatedCheckRow(
            settings.UseWindowsGraphicsCapture,
            value => settings.UseWindowsGraphicsCapture = value,
            "画面の取得に Windows.Graphics.Capture を使う",
            WindowsGraphicsCaptureSupport.IsSupported,
            WindowsGraphicsCaptureSupport.DescribeUnsupportedReason());
        var hideCaptureBorder = GatedCheckRow(
            settings.HideCaptureBorder,
            value => settings.HideCaptureBorder = value,
            "撮影中の枠を消す",
            IsBorderAvailable(),
            BorderUnavailableReason());

        // 画面の取得方式に依存することを示すため段下げする
        hideCaptureBorder.Row.Margin = new Thickness(BorderRowIndent, 0, 0, 0);

        // 枠を消せるのは Windows.Graphics.Capture のときだけなので、取得方式の選択へ追従させる
        useWindowsGraphicsCapture.Box.Checked += (_, _) => ApplyBorderAvailability();
        useWindowsGraphicsCapture.Box.Unchecked += (_, _) => ApplyBorderAvailability();

        return Section(
            "キャプチャ設定",
            CheckRow(settings.HideMainWindowOnCapture, value => settings.HideMainWindowOnCapture = value, "キャプチャ時にメイン ウィンドウを隠す"),
            hideTaskbar,
            useWindowsGraphicsCapture.Row,
            hideCaptureBorder.Row);

        bool IsBorderAvailable()
            => WindowsGraphicsCaptureSupport.IsBorderControlSupported && settings.UseWindowsGraphicsCapture;

        string BorderUnavailableReason()
            => WindowsGraphicsCaptureSupport.IsBorderControlSupported ? BorderRequiresWgcReason : BorderControlUnsupportedReason;

        void ApplyBorderAvailability()
        {
            var isAvailable = IsBorderAvailable();
            hideCaptureBorder.Box.IsEnabled = isAvailable;
            hideCaptureBorder.Hint.Text = BorderUnavailableReason();
            hideCaptureBorder.Hint.Visibility = isAvailable ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>矩形選択範囲の制限のセクションを生成する。</summary>
    /// <param name="settings">設定。</param>
    /// <returns>生成したセクション（初期表示は閉じる）。</returns>
    private static FrameworkElement BuildSelectionLimitSection(Settings settings)
        => Accordion(
            "矩形選択範囲の制限",
            CheckRow(settings.ClampToSourceBounds, value => settings.ClampToSourceBounds = value, "画像外の選択を禁止"));

    /// <summary>ホットキーのセクションを生成する。</summary>
    /// <param name="settings">設定。</param>
    /// <returns>生成したセクション。</returns>
    /// <remarks>変更は次回起動時に反映する（OS への登録は起動時に 1 度だけ行う）。</remarks>
    private static FrameworkElement BuildHotKeySection(Settings settings)
        => Section(
            "ホットキー設定",
            HotKeyRow("スクリーン選択", () => settings.SelectScreenHotKey, value => settings.SelectScreenHotKey = value),
            HotKeyRow("ウィンドウ選択", () => settings.WindowSelectHotKey, value => settings.WindowSelectHotKey = value),
            HotKeyRow("範囲選択", () => settings.AreaSelectHotKey, value => settings.AreaSelectHotKey = value));

    /// <summary>外観のセクションを生成する。</summary>
    /// <param name="settings">設定。</param>
    /// <returns>生成したセクション（初期表示は閉じる）。</returns>
    /// <remarks>中身の先頭に「デフォルト値に戻す」を置く（見出しは開閉のボタンであるため、中に置かない）。</remarks>
    private static FrameworkElement BuildAppearanceSection(Settings settings)
    {
        // 数値の幅は色選択の幅へ揃える（同じ列で幅が変わると行の右端がずれて見える）
        var numberWidth = ResolveColorSelectorWidth();
        var reset = new Button { Content = "デフォルト値に戻す", FontSize = SettingsMetrics.FontSize };
        reset.Click += (_, _) => settings.ResetAppearanceToDefaults();

        (string Category, (string Name, FrameworkElement Control)[] Items)[] categories =
        [
            ("ラベル設定",
            [
                ("", CheckRow(settings.SizeLabelVisible, value => settings.SizeLabelVisible = value, "選択矩形のサイズを表示")),
                ("", CheckRow(settings.ShowSubLines, value => settings.ShowSubLines = value, "矩形操作を矩形内に表示")),
                ("", CheckRow(settings.InfoLabelVisible, value => settings.InfoLabelVisible = value, "選択中のウィンドウのタイトルを表示")),
                ("", CheckRow(settings.ShowCoordLabel, value => settings.ShowCoordLabel = value, "矩形操作時にカーソル位置の座標をカーソル横に表示")),
                ("", CheckRow(settings.LoupeShowCoordLabel, value => settings.LoupeShowCoordLabel = value, "ルーペの中心座標をルーペ上部に表示")),
            ]),
            ("選択枠・暗転",
            [
                ("選択枠の色", ColorRow(settings, settings.CaptureBorderColor, value => settings.CaptureBorderColor = value)),
                ("選択枠の太さ", NumberRow(settings.CaptureBorderThickness, 0.5, 8.0, 0.5, false, value => settings.CaptureBorderThickness = value, numberWidth)),
                ("選択矩形の最小サイズ", NumberRow(settings.MinSelectionSize, 1, 100, 1, true, value => settings.MinSelectionSize = (int)value, numberWidth)),
                ("暗転オーバーレイの色", ColorRow(settings, settings.CaptureOverlayColor, value => settings.CaptureOverlayColor = value)),
            ]),
            ("ドラッグハンドル・マーカー",
            [
                ("ハンドルの色", ColorRow(settings, settings.HandleColor, value => settings.HandleColor = value)),
                ("ハンドルのサイズ", NumberRow(settings.HandleSize, 2, 30, 1, false, value => settings.HandleSize = value, numberWidth)),
                ("ハンドル判定半径", NumberRow(settings.HandleHitRadius, 2, 40, 1, false, value => settings.HandleHitRadius = value, numberWidth)),
                ("マーカーの色", ColorRow(settings, settings.MarkerColor, value => settings.MarkerColor = value)),
                ("マーカーの長さ", NumberRow(settings.MarkerLength, 8, 40, 2, false, value => settings.MarkerLength = value, numberWidth)),
            ]),
            ("ルーペ",
            [
                ("枠色", ColorRow(settings, settings.LoupeFrameColor, value => settings.LoupeFrameColor = value)),
                ("枠の太さ", NumberRow(settings.LoupeFrameWidth, 1, 10, 1, true, value => settings.LoupeFrameWidth = (int)value, numberWidth)),
                ("十字線色", ColorRow(settings, settings.LoupeCrossColor, value => settings.LoupeCrossColor = value)),
                ("画像外の色", ColorRow(settings, settings.LoupePasteboardColor, value => settings.LoupePasteboardColor = value)),
                ("選択矩形破線の色A", ColorRow(settings, settings.LoupeSelectionRectColorA, value => settings.LoupeSelectionRectColorA = value)),
                ("選択矩形破線の色B", ColorRow(settings, settings.LoupeSelectionRectColorB, value => settings.LoupeSelectionRectColorB = value)),
                ("拡大率", NumberRow(settings.LoupeZoomLevel, 4, 32, 2, true, value => settings.LoupeZoomLevel = (int)value, numberWidth)),
                ("サイズ", NumberRow(settings.LoupeSize, 64, 512, 8, true, value => settings.LoupeSize = (int)value, numberWidth)),
                ("カーソルからのオフセット", NumberRow(settings.LoupeOffset, 0, 200, 4, false, value => settings.LoupeOffset = value, numberWidth)),
            ]),
            ("選択矩形内のラベル",
            [
                ("1 行目 テキスト色", ColorRow(settings, settings.CaptureTextColor, value => settings.CaptureTextColor = value)),
                ("1 行目 背景色", ColorRow(settings, settings.SizeLabelBackgroundColor, value => settings.SizeLabelBackgroundColor = value)),
                ("1 行目 フォントサイズ", NumberRow(settings.SizeLabelFontSize, 8, 32, 1, false, value => settings.SizeLabelFontSize = value, numberWidth)),
                ("2 行目 テキスト色", ColorRow(settings, settings.SubLineColor, value => settings.SubLineColor = value)),
                ("2 行目 背景色", ColorRow(settings, settings.SubLineBackgroundColor, value => settings.SubLineBackgroundColor = value)),
                ("2 行目 フォントサイズ", NumberRow(settings.SubLineFontSize, 8, 32, 1, false, value => settings.SubLineFontSize = value, numberWidth)),
                ("3 行目 テキスト色", ColorRow(settings, settings.InfoLabelColor, value => settings.InfoLabelColor = value)),
                ("3 行目 背景色", ColorRow(settings, settings.InfoLabelBackgroundColor, value => settings.InfoLabelBackgroundColor = value)),
                ("3 行目 フォントサイズ", NumberRow(settings.InfoLabelFontSize, 8, 32, 1, false, value => settings.InfoLabelFontSize = value, numberWidth)),
            ]),
            ("カーソル位置の座標ラベル",
            [
                ("テキスト色", ColorRow(settings, settings.CoordLabelColor, value => settings.CoordLabelColor = value)),
                ("背景色", ColorRow(settings, settings.CoordLabelBackgroundColor, value => settings.CoordLabelBackgroundColor = value)),
                ("フォントサイズ", NumberRow(settings.CoordLabelFontSize, 6, 48, 1, false, value => settings.CoordLabelFontSize = value, numberWidth)),
            ]),
            ("ルーペの中心座標ラベル",
            [
                ("座標ラベルのテキスト色", ColorRow(settings, settings.LoupeCoordLabelColor, value => settings.LoupeCoordLabelColor = value)),
                ("座標ラベルの背景色", ColorRow(settings, settings.LoupeCoordLabelBackgroundColor, value => settings.LoupeCoordLabelBackgroundColor = value)),
                ("座標ラベルのフォントサイズ", NumberRow(settings.LoupeCoordLabelFontSize, 6, 48, 1, false, value => settings.LoupeCoordLabelFontSize = value, numberWidth)),
            ]),
        ];

        reset.HorizontalAlignment = HorizontalAlignment.Right;
        return Accordion("外観設定（キャプチャページ）", reset, BuildAppearanceGrid(categories));
    }

    /// <summary>外観設定のカテゴリと項目を 3 列のグリッドへ並べる。</summary>
    /// <param name="categories">カテゴリと項目（項目名が空の項目はチェック ボックスとして 2 列分を使う）。</param>
    /// <returns>グリッド。</returns>
    /// <remarks>
    /// 3 列（カテゴリ / 項目名 / 設定値）のグリッドにし、列幅を全カテゴリで共有する。<br/>
    /// カテゴリ名は左列を縦に結合して右寄せし、カテゴリの切れ目には全列をまたぐ 1 DIP の水平線を入れる。
    /// </remarks>
    private static FrameworkElement BuildAppearanceGrid(
        (string Category, (string Name, FrameworkElement Control)[] Items)[] categories)
    {
        var grid = new Grid { ColumnSpacing = 5, RowSpacing = 5 };

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // 行番号は RowDefinitions の追加と必ず 1 対 1 にする
        // （定義より大きい行番号を指定すると最後の行へ寄せられ、項目が重なる）
        var row = 0;
        for (var c = 0; c < categories.Length; c++)
        {
            var category = categories[c];
            if (c > 0)
            {
                var separator = new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(Color.FromArgb(64, 128, 128, 128)),
                    Margin = new Thickness(0, 5, 0, 5),
                };
                Grid.SetRow(separator, row);
                Grid.SetColumn(separator, 0);
                Grid.SetColumnSpan(separator, 3);
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.Children.Add(separator);
                row++;
            }

            var startRow = row;
            foreach (var (name, control) in category.Items)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                if (string.IsNullOrEmpty(name))
                {
                    // 項目名が無い項目（チェック ボックス）は 2 列分を使って文言を表示する
                    Grid.SetRow(control, row);
                    Grid.SetColumn(control, 1);
                    Grid.SetColumnSpan(control, 2);
                    grid.Children.Add(control);
                }
                else
                {
                    var label = new TextBlock
                    {
                        Text = name,
                        VerticalAlignment = VerticalAlignment.Center,
                        MaxWidth = ItemNameMaxWidth,
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = SettingsMetrics.FontSize,
                    };
                    Grid.SetRow(label, row);
                    Grid.SetColumn(label, 1);
                    Grid.SetRow(control, row);
                    Grid.SetColumn(control, 2);
                    grid.Children.Add(label);
                    grid.Children.Add(control);
                }

                row++;
            }

            var categoryLabel = new TextBlock
            {
                Text = category.Category,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right,
                // ウィンドウが狭いときは列が縮む。 折り返して読めるようにし、右端を揃える
                MaxWidth = CategoryNameMaxWidth,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(0, 5, 0, 0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            };
            Grid.SetRow(categoryLabel, startRow);
            Grid.SetColumn(categoryLabel, 0);
            Grid.SetRowSpan(categoryLabel, row - startRow);
            grid.Children.Add(categoryLabel);
        }

        return grid;
    }

    /// <summary>注釈設定のセクションを構築する。</summary>
    /// <param name="settings">アプリ設定。</param>
    /// <returns>セクション。</returns>
    /// <remarks>
    /// 新しく追加する枠線・吹き出し・本文へ適用する（既存の注釈は変えない）。 項目は AvaloniaUI 版と同じ並びにする。<br/>
    /// 「選択時の枠線」だけは既存の注釈にも適用する（レイヤーが 1 つだけ持つ表示の設定）。
    /// </remarks>
    private static FrameworkElement BuildAnnotationSection(Settings settings)
    {
        var hint = new TextBlock
        {
            Text = "新しく追加する枠線・吹き出し・本文へ適用します（既存の注釈は変わりません）。 「選択時の枠線」だけは既存の注釈にも適用します。",
            FontSize = SettingsMetrics.HintFontSize,
            Opacity = DisabledOpacity,
            TextWrapping = TextWrapping.Wrap,
        };

        // 数値の幅は色選択の幅へ揃える（同じ列で幅が変わると行の右端がずれて見える）
        var numberWidth = ResolveColorSelectorWidth();

        return Accordion(
            "外観設定（注釈）",
            hint,
            Row("枠線の色", ColorRow(settings, settings.AnnotationFrameBorderColor, value => settings.AnnotationFrameBorderColor = value)),
            Row("枠線の太さ", NumberRow(settings.AnnotationFrameBorderThickness, AnnotationLimits.BorderThicknessMin, AnnotationLimits.BorderThicknessMax, 1, false, value => settings.AnnotationFrameBorderThickness = value, numberWidth)),
            Row("枠線の内側の色", ColorRow(settings, settings.AnnotationFrameFillColor, value => settings.AnnotationFrameFillColor = value)),
            Row("角丸", NumberRow(settings.AnnotationFrameCornerRadius, 0, AnnotationLimits.CornerRadiusMax, 1, false, value => settings.AnnotationFrameCornerRadius = value, numberWidth)),
            Row("吹き出しの枠線の色", ColorRow(settings, settings.AnnotationBubbleBorderColor, value => settings.AnnotationBubbleBorderColor = value)),
            Row("吹き出しの内側の色", ColorRow(settings, settings.AnnotationBubbleFillColor, value => settings.AnnotationBubbleFillColor = value)),
            Row("本文の文字サイズ", NumberRow(settings.AnnotationTextFontSize, TextLimits.FontSizeMin, TextLimits.FontSizeMax, 1, false, value => settings.AnnotationTextFontSize = value, numberWidth)),
            Row("本文の文字色", ColorRow(settings, settings.AnnotationTextColor, value => settings.AnnotationTextColor = value)),
            Row("本文の余白", NumberRow(settings.AnnotationBodyPadding, 0, AnnotationLimits.BodyPaddingMax, 1, false, value => settings.AnnotationBodyPadding = value, numberWidth)),
            Row("しっぽの幅", NumberRow(settings.AnnotationTailWidth, AnnotationLimits.TailWidthMin, AnnotationLimits.TailWidthMax, 1, false, value => settings.AnnotationTailWidth = value, numberWidth)),
            Row("選択時の枠線", ColorRow(settings, settings.AnnotationSelectionBorderColor, value => settings.AnnotationSelectionBorderColor = value)));
    }

    /// <summary>ログ設定のセクションを構築する。</summary>
    /// <param name="settings">アプリ設定。</param>
    /// <returns>生成したセクション（初期表示は閉じる）。</returns>
    /// <remarks>
    /// 出力ログレベルを選ぶと、以後の記録の下限が変わる（切り替えは <c>AppLogging</c> が単一所有する）。<br/>
    /// 「ログファイルを表示」は当日のログ ファイルを既定のアプリで開く
    /// （手順（当日分が無いときにフォルダを開く）は <see cref="LogFileActions.ShowCurrentLogFile"/> が単一所有する）。<br/>
    /// 「ログフォルダを表示」はログ フォルダをエクスプローラーで開く（手順は <see cref="LogFileActions.ShowLogFolder"/> が単一所有する）。
    /// </remarks>
    private static FrameworkElement BuildLogSection(Settings settings)
    {
        var levels = MainViewModel.LogOutputLevels;
        var options = levels.Select(EnumDisplayNames.Get).ToArray();
        var selected = Math.Max(0, levels.ToList().IndexOf(settings.LogOutputLevel));

        var show = new Button { Content = "ログファイルを表示", FontSize = SettingsMetrics.FontSize };
        show.Click += (_, _) => ShowLogFile();
        var showFolder = new Button { Content = "ログフォルダを表示", FontSize = SettingsMetrics.FontSize };
        showFolder.Click += (_, _) => ShowLogFolder();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { show, showFolder },
        };

        var hint = new TextBlock
        {
            Text = SettingsMetrics.LogFileHint,
            FontSize = SettingsMetrics.HintFontSize,
            Opacity = DisabledOpacity,
            TextWrapping = TextWrapping.Wrap,
        };

        return Accordion(
            "ログ",
            Row("出力ログレベル", ChoiceRow(options, selected, index => settings.LogOutputLevel = levels[index])),
            buttons,
            hint);
    }

    /// <summary>当日のログ ファイルを既定のアプリで開く。</summary>
    /// <remarks>失敗はログへ記録して続行する（ボタンの操作で他の設定を壊さない）。</remarks>
    private static void ShowLogFile()
    {
        try
        {
            LogFileActions.ShowCurrentLogFile(AppLog.AssemblyName);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogOpenLogFileError(ex);
        }
    }

    /// <summary>ログ フォルダをエクスプローラーで開く。</summary>
    /// <remarks>失敗はログへ記録して続行する（ボタンの操作で他の設定を壊さない）。</remarks>
    private static void ShowLogFolder()
    {
        try
        {
            LogFileActions.ShowLogFolder();
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogOpenFolderError(ex, AppIdentity.LogsFolder);
        }
    }

    /// <summary>セクション（枠付きの見出しと行）を生成する。</summary>
    /// <param name="title">見出し。</param>
    /// <param name="rows">行の並び。</param>
    /// <returns>生成したセクション。</returns>
    private static FrameworkElement Section(string title, params FrameworkElement[] rows) => SectionCore(title, null, rows);

    /// <summary>初期表示を閉じた、開閉できるセクション（アコーディオン）を生成する。</summary>
    /// <param name="title">見出し。</param>
    /// <param name="rows">行の並び（見出しの下に置く操作ボタンも行として渡す）。</param>
    /// <returns>生成したセクション。</returns>
    /// <remarks>
    /// <b>カードの枠 1 本に寄せる理由</b>: <see cref="Expander"/> は自分で枠（見出しの<b>角丸</b>の枠と中身の枠）を<br/>
    /// 描くため、カードの枠と重なって 2 重に見える。 見出しと中身の枠・背景・余白をすべて消し、<br/>
    /// ほかのセクション（<see cref="SectionCore"/>）と同じ<b>四角い 1 本の枠</b>にする<br/>
    /// （枠の色もほかのセクションと同じ `#40808080` になる。 実測 2026-12-13）。<br/>
    /// <b>初期表示を閉じる理由</b>: 項目の多いセクションを開いたままにすると、ほかのセクションが画面の外へ押し出される。<br/>
    /// <b>操作ボタンを見出しへ置かない理由</b>: 見出しは開閉のボタンであるため、中にボタンを置くと<br/>
    /// そのボタンを押したときにも開閉してしまう（開閉と操作を取り違えないよう、中身の先頭へ置く）。
    /// </remarks>
    private static FrameworkElement Accordion(string title, params FrameworkElement[] rows)
    {
        var header = new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = AppStyles.SectionHeaderFontSize,
        };

        var content = new StackPanel
        {
            Spacing = 5,

            // 中身は横幅いっぱいに広げる（既定のままだと中身が使える幅へ縮み、
            // 中央寄せに見える。 実測 2026-12-13）
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        foreach (var row in rows)
        {
            content.Children.Add(row);
        }

        var expander = new Expander
        {
            Header = header,
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = content,

            // 中身を左寄せで広げる（既定の中央寄せだと行が中央へ寄る）
            HorizontalContentAlignment = HorizontalAlignment.Stretch,

            // 中身の枠・余白と背景は消す（カードの枠 1 本に寄せる）
            BorderThickness = new Thickness(0),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            Background = new SolidColorBrush(Colors.Transparent),
            Padding = new Thickness(0),
        };

        // 見出し側の枠・背景・余白も消す（見出しは角丸の枠を自分で描くため）
        expander.Resources["ExpanderHeaderBackground"] = new SolidColorBrush(Colors.Transparent);
        expander.Resources["ExpanderHeaderBorderBrush"] = new SolidColorBrush(Colors.Transparent);
        expander.Resources["ExpanderHeaderBorderThickness"] = new Thickness(0);
        expander.Resources["ExpanderHeaderPadding"] = new Thickness(0);
        expander.Resources["ExpanderContentBackground"] = new SolidColorBrush(Colors.Transparent);
        expander.Resources["ExpanderContentBorderBrush"] = new SolidColorBrush(Colors.Transparent);
        expander.Resources["ExpanderContentBorderThickness"] = new Thickness(0);

        return new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(64, 128, 128, 128)),
            Padding = new Thickness(8),
            Child = expander,
        };
    }

    /// <summary>セクションの共通の組み立てを行う。</summary>
    /// <param name="title">見出し。</param>
    /// <param name="action">見出しの右端に置く操作。 null の場合は置かない。</param>
    /// <param name="rows">行の並び。</param>
    /// <returns>生成したセクション。</returns>
    /// <remarks>カードは背景を持たず 1 DIP の枠だけを描く（他の UI 版と同じ）。</remarks>
    private static FrameworkElement SectionCore(string title, FrameworkElement? action, params FrameworkElement[] rows)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleText = new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            // グループ名は他の UI 版と同じく太字にする（見出しと項目の区別を付ける）
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = AppStyles.SectionHeaderFontSize,
        };
        Grid.SetColumn(titleText, 0);
        header.Children.Add(titleText);

        if (action is not null)
        {
            Grid.SetColumn(action, 1);
            header.Children.Add(action);
        }

        var content = new StackPanel { Spacing = 5, Margin = new Thickness(0, 6, 0, 0) };
        content.Children.Add(header);
        foreach (var row in rows)
        {
            content.Children.Add(row);
        }

        return new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(64, 128, 128, 128)),
            Padding = new Thickness(8),
            Child = content,
        };
    }

    /// <summary>ラベルと設定値の行を生成する。</summary>
    /// <param name="label">項目名。</param>
    /// <param name="control">設定値の入力。</param>
    /// <returns>生成した行。</returns>
    /// <remarks>
    /// 真偽値の項目は本メソッドを使わず、<see cref="CheckRow"/> の文言として項目名を渡す
    /// （チェック ボックスの印が文言の左へ来る。 他の UI 版と同じ並びになる）。
    /// </remarks>
    private static FrameworkElement Row(string label, FrameworkElement control)
    {
        var grid = new Grid { ColumnSpacing = 5 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var labelText = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 170,
            FontSize = SettingsMetrics.FontSize,
        };
        Grid.SetColumn(labelText, 0);
        Grid.SetColumn(control, 1);
        grid.Children.Add(labelText);
        grid.Children.Add(control);
        return grid;
    }

    /// <summary>実行環境や他の設定に依存して無効にするチェック ボックスを生成する。</summary>
    /// <param name="initial">初期値。</param>
    /// <param name="apply">変更を設定へ反映する処理。</param>
    /// <param name="text">チェック ボックスの文言。</param>
    /// <param name="isAvailable">この時点で設定できるか。</param>
    /// <param name="reason">使えない理由。 使える場合は表示しない。</param>
    /// <returns>チェック ボックス・使えない理由・両者を並べた行。</returns>
    /// <remarks>
    /// 使えない項目は<b>値も読み取り専用にする</b>（無効に見えるのに保存値が変わると、次の起動で
    /// 効いているように見える）。 <b>理由は文言の右へ淡色で書く</b>（無効にした要素はポインター入力を受けないため、
    /// ツールチップは表示されない）。
    /// </remarks>
    private static (CheckBox Box, TextBlock Hint, FrameworkElement Row) GatedCheckRow(
        bool initial, Action<bool> apply, string text, bool isAvailable, string reason)
    {
        var check = CheckRow(initial, apply, text);
        check.IsEnabled = isAvailable;

        var hint = new TextBlock
        {
            Text = reason,
            FontSize = SettingsMetrics.HintFontSize,
            Opacity = DisabledOpacity,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            Visibility = isAvailable ? Visibility.Collapsed : Visibility.Visible,
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(check);
        row.Children.Add(hint);
        return (check, hint, row);
    }

    /// <summary>チェック ボックスの行を生成する。</summary>
    /// <param name="initial">初期値。</param>
    /// <param name="apply">変更を設定へ反映する処理。</param>
    /// <param name="text">チェック ボックスの文言。 null の場合は空。</param>
    /// <returns>生成したチェック ボックス。</returns>
    /// <remarks>項目名を文言として渡すと、チェック ボックスの印が文言の左へ来る（他の UI 版と同じ並び）。</remarks>
    private static CheckBox CheckRow(bool initial, Action<bool> apply, string? text)
    {
        var check = new CheckBox
        {
            IsChecked = initial,
            Content = text ?? string.Empty,
            FontSize = SettingsMetrics.FontSize,
        };
        check.Checked += (_, _) => apply(true);
        check.Unchecked += (_, _) => apply(false);
        return check;
    }

    /// <summary>数値入力の行を生成する。</summary>
    /// <param name="initial">初期値。</param>
    /// <param name="minimum">最小値。</param>
    /// <param name="maximum">最大値。</param>
    /// <param name="step">増減の単位。</param>
    /// <param name="isInteger">整数のみを受け付ける場合は true。</param>
    /// <param name="apply">変更を設定へ反映する処理。</param>
    /// <param name="width">幅（DIP）。 省略時は最小幅（120）のまま。 色選択の幅へ揃えるときに渡す。</param>
    /// <returns>生成した数値入力。</returns>
    /// <remarks>範囲外の値は入力できない（増減の範囲を制限する）。</remarks>
    private static FrameworkElement NumberRow(
        double initial, double minimum, double maximum, double step, bool isInteger, Action<double> apply, double? width = null)
    {
        var box = new NumberBox
        {
            Value = initial,
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = step,
            LargeChange = step * 5,
            // 増減ボタンは入力欄の中へ常時表示する（Compact はポップアップを開くため、
            // 設定画面をスクロールするとポップアップが取り残されてウィンドウ外に見える。 実測 2026-10-24）
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 120,
            FontSize = SettingsMetrics.FontSize,
        };

        // 幅を指定されたときは固定する（色選択の幅へ揃える。 指定が無ければ最小幅のまま）
        if (width is { } fixedWidth)
        {
            box.Width = fixedWidth;
        }

        box.ValueChanged += (_, e) =>
        {
            if (double.IsNaN(e.NewValue))
            {
                return;
            }

            var value = isInteger ? Math.Round(e.NewValue) : e.NewValue;
            apply(value);
        };

        return box;
    }

    /// <summary>色入力の行を生成する。</summary>
    /// <param name="settings">設定（表記の取得元）。</param>
    /// <param name="initial">初期値（<c>#AARRGGBB</c>）。</param>
    /// <param name="apply">変更を設定へ反映する処理。</param>
    /// <returns>色選択コントロール。</returns>
    /// <remarks>
    /// 色の入力・一覧・カラーピッカーは <see cref="ColorSelectorControl"/>（EsUtil.Ui.WinUI3.ColorSelector）が担う。<br/>
    /// 受理する入力と保存値の形式はコア（<c>EsUtil.Platform.Core.Palette</c>）が単一所有するため、
    /// 設定画面は値を受け渡すだけでよい（4 つの UI 版で同じ解釈になる）。<br/>
    /// タブは標準の「代表」と「Picker」だけを出す（カスタム・色名・テーマのタブは出さない）。<br/>
    /// 幅は <see cref="SettingsColorSelectorMetrics"/> が決める（入力欄を横幅いっぱいへ広げない）。<br/>
    /// 入力欄の表記は <c>Models.Settings.ColorTextFormat</c> に従い、設定の変更へ追従する
    /// （設定画面を作り直さずに全行の表記が変わる）。
    /// </remarks>
    private static FrameworkElement ColorRow(Settings settings, string initial, Action<string> apply)
    {
        var control = new ColorSelectorControl
        {
            SelectedColor = initial,
            TextFormat = settings.ColorTextFormat,
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = ResolveColorSelectorWidth(),
        };
        ConfigureColorSelectorTabs(control);
        control.SelectedColorChanged += (_, _) => apply(control.SelectedColor);

        settings.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.ColorTextFormat), StringComparison.Ordinal))
            {
                control.TextFormat = settings.ColorTextFormat;
            }
        };

        return control;
    }

    /// <summary>設定ページの色選択のタブを標準の「代表」と「Picker」だけにする。</summary>
    /// <param name="selector">構成する色選択。</param>
    private static void ConfigureColorSelectorTabs(ColorSelectorControl selector)
    {
        selector.TabSettingsGroup = ColorSelectorTabSettingsGroup.Value;
        selector.ShowCustomTabs = false;
        selector.CustomTabs = [];
        selector.ShowRepresentativeTab = true;
        selector.ShowNamedColorTab = false;
        selector.ShowThemeColorTab = false;
        selector.ShowPickerTab = true;
        selector.ShowTabTitles = true;
    }

    /// <summary>色選択の幅（DIP）を求める。</summary>
    /// <returns>幅（DIP）。</returns>
    /// <remarks>
    /// 規則（基準の文字列と余白）は <see cref="SettingsColorSelectorMetrics"/>（App.Core）が単一所有する。
    /// 文字の送り幅は文字整形の実装で決まるため、測るのは UI の仕事である。
    /// </remarks>
    private static double ResolveColorSelectorWidth()
    {
        var probe = new TextBlock { FontSize = SettingsMetrics.FontSize };
        return SettingsColorSelectorMetrics.ResolveWidth(text =>
        {
            probe.Text = text;
            probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width;
        });
    }

    /// <summary>選択肢の行を生成する。</summary>
    /// <param name="options">選択肢の表示名。</param>
    /// <param name="selectedIndex">初期の選択位置。</param>
    /// <param name="apply">変更を設定へ反映する処理。</param>
    /// <returns>生成した選択入力。</returns>
    private static FrameworkElement ChoiceRow(string[] options, int selectedIndex, Action<int> apply)
    {
        var combo = new ComboBox { MinWidth = 120, FontSize = SettingsMetrics.FontSize };
        foreach (var option in options)
        {
            combo.Items.Add(new ComboBoxItem { Content = option });
        }

        combo.SelectedIndex = selectedIndex;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0)
            {
                apply(combo.SelectedIndex);
            }
        };

        return combo;
    }

    /// <summary>ホットキーの行を生成する。</summary>
    /// <param name="label">項目名。</param>
    /// <param name="get">現在値の取得。</param>
    /// <param name="set">変更を設定へ反映する処理。</param>
    /// <returns>生成した行。</returns>
    /// <remarks>
    /// 入力欄へフォーカスして修飾キー付きのキーを押すと設定する。 テキストで入力した場合も解釈する。<br/>
    /// クリア ボタンで割り当てを解除する。
    /// </remarks>
    private static FrameworkElement HotKeyRow(string label, Func<HotKeySetting> get, Action<HotKeySetting> set)
    {
        var box = new TextBox
        {
            Text = get().ToString(),
            MinWidth = 200,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = SettingsMetrics.FontSize,
        };

        var clear = new Button { Content = "クリア", Margin = new Thickness(4, 0, 0, 0), FontSize = SettingsMetrics.FontSize };

        void Apply(HotKeySetting setting)
        {
            set(setting);
            box.Text = setting.ToString();
        }

        // 修飾キー付きのキーを押した場合は、その組み合わせを設定する
        box.KeyDown += (_, e) =>
        {
            if (e.Key is Windows.System.VirtualKey.Control
                or Windows.System.VirtualKey.Shift
                or Windows.System.VirtualKey.Menu
                or Windows.System.VirtualKey.LeftWindows
                or Windows.System.VirtualKey.RightWindows)
            {
                return;
            }

            var modifiers = ReadModifiers();
            var key = e.Key.ToEsKey();
            if (modifiers == HotKeyModifiers.None || key == EsKey.None)
            {
                return;
            }

            Apply(EsInput.CreateHotKey(modifiers, key));
            e.Handled = true;
        };

        // テキストで入力された場合も解釈する（"Ctrl + Shift + Q" 等）
        box.LostFocus += (_, _) =>
        {
            if (EsInput.TryParseHotKey(box.Text, out var parsed))
            {
                Apply(parsed);
                return;
            }

            box.Text = get().ToString();
        };

        clear.Click += (_, _) => Apply(EsInput.NoHotKey);

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(box);
        row.Children.Add(clear);
        return Row(label, row);
    }

    /// <summary>現在押されている修飾キーを読み取る。</summary>
    /// <returns>押されている修飾キー（ビットの合成）。</returns>
    private static HotKeyModifiers ReadModifiers()
    {
        var modifiers = HotKeyModifiers.None;
        if (IsDown(Windows.System.VirtualKey.Control))
        {
            modifiers |= HotKeyModifiers.Control;
        }

        if (IsDown(Windows.System.VirtualKey.Shift))
        {
            modifiers |= HotKeyModifiers.Shift;
        }

        if (IsDown(Windows.System.VirtualKey.Menu))
        {
            modifiers |= HotKeyModifiers.Alt;
        }

        if (IsDown(Windows.System.VirtualKey.LeftWindows) || IsDown(Windows.System.VirtualKey.RightWindows))
        {
            modifiers |= HotKeyModifiers.Windows;
        }

        return modifiers;
    }

    /// <summary>指定されたキーが押されているかどうかを判定する。</summary>
    /// <param name="key">判定するキー。</param>
    /// <returns>押されている場合は true。</returns>
    /// <remarks>フラグの判定はビット演算で行う（<c>HasFlag</c> はボックス化する）。</remarks>
    private static bool IsDown(Windows.System.VirtualKey key)
        => (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;

    /// <summary>保存先フォルダを選択して入力欄へ反映する。</summary>
    /// <param name="window">フォルダ選択のオーナー ウィンドウ。</param>
    /// <param name="box">反映先の入力欄。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>取り消された場合は何もしない。 選択できない場合（権限等）は入力欄を変更しない。</remarks>
    private static async Task BrowseFolderAsync(MainWindow window, TextBox box)
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FolderPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, window.ToEsPlatformHandle().Handle);

            var folder = await picker.PickSingleFolderAsync();
            if (folder is not null)
            {
                box.Text = folder.Path;
            }
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogSettingsApplyError(ex, nameof(Settings.SaveFolderPath));
        }
    }
}


