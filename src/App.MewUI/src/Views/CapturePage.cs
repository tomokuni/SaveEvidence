using MewUIColor = Aprillz.MewUI.Color;
using Aprillz.MewUI;
using EsUtil.Feature.Thumbnail;
using AnnotationCore = EsUtil.Feature.Annotation.AnnotationCore;
using Aprillz.MewUI.Controls;
using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Coord;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core;
using EsUtil.SaveEvidence.App.Core.Icons;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Feature.TextRecognition;
using EsUtil.SaveEvidence.App.MewUI.Icons;
using EsUtil.SaveEvidence.App.MewUI.Logging;
using EsUtil.SaveEvidence.App.MewUI.Services;
using EsUtil.Ui.MewUI.Annotation;
using EsUtil.Ui.MewUI.ColorSelector;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;
using EsUtil.Ui.MewUI.TextRecognition;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;
using EsUtil.Feature.ZoomView;
using EsUtil.SaveEvidence.Parts.CaptureSelector.MewUI;
using EsUtil.SaveEvidence.Parts.CaptureSelector.MewUI.Session;
using EsUtil.Ui.MewUI.Interop;
using Microsoft.Extensions.Logging;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.App.MewUI.Views;

/// <summary>キャプチャページ（MewUI 版）。</summary>
/// <remarks>
/// Avalonia 版 <c>CapturePage.axaml</c> に相当する。<br/>
/// プレビュー（ズーム・パン・矩形オーバーレイ）・ルーペ（カーソル追従）・切り出し・撮影・履歴操作・注釈を担う。<br/>
/// 書き出し形式の判定は <see cref="IImageWriter"/>（<see cref="EsBitmapImageWriter"/>。 コアの保存）が担い、撮影は <see cref="CaptureFlow"/>、
/// 切り出しは <see cref="CaptureSessionControl"/>（Facade）、履歴は <see cref="EditHistory"/> へ委譲する。
/// </remarks>
internal static class CapturePage
{
    /// <summary>ロガー（Avalonia 版と同じ書式のログへ出力する。 ファイルは UI 版ごとに分かれる）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(CapturePage));

    /// <summary>ツールバーのアイコンの一辺（DIP）。</summary>
    private const double IconSize = ToolbarMetrics.IconSize;

    /// <summary>ツールバーのアイコンを生成する解像度（ピクセル）。</summary>
    private const int IconRasterSize = 32;

    /// <summary>ズームスライダの最小値（%）。</summary>
    private const double ZoomSliderMinimum = 10;

    /// <summary>ズームスライダの最大値（%）。</summary>
    private const double ZoomSliderMaximum = 500;

    /// <summary>テーマ変更時に描き直すアイコン（画像と元の SVG ファイル名）。</summary>
    /// <param name="Image">描き直す対象の画像要素。</param>
    /// <param name="File">元の SVG ファイル名。</param>
    /// <remarks>アイコンは SVG を指定色でラスタライズするため、テーマ変更時は同じファイルから描き直す。</remarks>
    private sealed record IconImage(Image Image, string File);

    /// <summary>テーマに合わせてアイコンを描き直す。</summary>
    /// <param name="icons">描き直す対象（<see cref="IconImage"/> の一覧）。</param>
    private static void RefreshIcons(List<IconImage> icons)
    {
        var color = IconLoader.ForegroundColor();
        foreach (var entry in icons)
        {
            entry.Image.Source = IconLoader.LoadImage(entry.File, IconRasterSize, color);
        }
    }

    /// <summary>ファイル名テンプレートの最小幅（DIP）。 Avalonia 版と同じ値。</summary>
    private const double TemplateMinWidth = 100;

    /// <summary>ファイル名テンプレートの幅に足す左右の余白（DIP・枠とカーソル分）。 Avalonia 版と同じ値。</summary>
    private const double TemplateHorizontalPadding = 24;

    /// <summary>折り返しの判定に残す余裕（DIP。 合計が利用幅と同じでも WrapPanel は折り返すため）。</summary>
    private const double ToolbarWrapReserve = 12;

    /// <summary>テキストボックスをこれ以上狭くしない幅（DIP。 狭すぎると入力できないため折り返しを選ぶ）。</summary>
    private const double TemplateCompactWidth = 48;

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト。</param>
    /// <returns>ページの内容。</returns>
    /// <remarks>
    /// 1. 3 行の Grid（ツールバー / プレビュー / ステータス）を組み立てる。<br/>
    /// 2. プレビューは Star 行に置き、内容領域の残余全体を占めさせる（ズームビュー）。<br/>
    /// 3. プレビューの上へルーペ（カーソル追従）と切り出しのオーバーレイを重ねる。<br/>
    /// 4. 各コマンドは ViewModel へ直接接続する（キャプチャ開始は <see cref="CaptureFlow"/>、切り出しは
    ///    <see cref="CaptureSessionControl"/>（Facade）、履歴は <see cref="EditHistory"/> へ委譲する）。<br/>
    /// 5. 表示のたびの更新は不要（ViewModel の変更通知で追従する）。
    /// </remarks>
    public static PageContent Build(AppServices services)
    {
        var viewModel = services.Main;
        var settings = services.Settings.Current;
        var preview = BuildPreview(services, viewModel, settings, out var crop, out var captureSession, out var annotation);

        // 注釈の付随ファイル（*.annotations.json / *.annotated.*）の書き出しは UI が担う（コアは順序と可否だけを決める）
        viewModel.SaveCompanionFilesAsync = path => SaveAnnotationFilesAsync(annotation, path);

        // グローバルホットキーからの開始経路も同じ Facade を通す（撮影と切り出しの排他を 1 箇所で効かせる）
        viewModel.StartSelectionMode = type => CaptureFlow.Start(type, captureSession);

        // 切り出しの開始・確定・キャンセルの判断は 1 つの窓口へ集約する
        // （ボタン・キー・メニューの 3 経路で同じ規則を使う。 Avalonia 版と同じ）
        void ToggleCrop() => ToggleCropSession(captureSession, crop, viewModel, services, annotation);

        // 撮影結果の反映（Undo 退避・プレビュー差し替え・ステータス通知）は CaptureCompleted（同期）で行う。
        // イベントはオーナーの再表示より前に発行されるため、画像を差し替えてからアプリが再表示される
        // （フロー: APP 非表示 → 撮影 → 画像変更（イベント受信） → APP 表示。 Avalonia 版と同じ）
        captureSession.CaptureCompleted += (_, e) => ApplyCaptureResult(services, viewModel, e);

        // ズーム率の表示はホストの都合（書式）で決まるため、コントロールのイベントから文字列化する
        var zoomText = new ObservableValue<string>(viewModel.ZoomDisplayText);
        var canZoomIn = new ObservableValue<bool>(crop.CanZoomIn);
        var canZoomOut = new ObservableValue<bool>(crop.CanZoomOut);

        // ズームスライダはステータスバーで生成する（ズーム率の変化をここから反映する）
        Slider? zoomSlider = null;
        var syncingZoomSlider = false;

        crop.ZoomChanged += (_, e) =>
        {
            zoomText.Value = $"{e.ZoomPercent:0}%";
            canZoomIn.Value = crop.CanZoomIn;
            canZoomOut.Value = crop.CanZoomOut;

            // スライダ → ズームの同期中はループを防ぐため戻さない
            if (zoomSlider is not null && !syncingZoomSlider)
            {
                syncingZoomSlider = true;
                zoomSlider.Value = crop.ZoomPercent;
                syncingZoomSlider = false;
            }
        };

        // 画像操作の可否は画像の有無に追従させる（Avalonia 版と同じ判定）
        var hasImage = new ObservableValue<bool>(viewModel.HasPreviewImage);
        var canSave = new ObservableValue<bool>(viewModel.CanSave);
        var canCopy = new ObservableValue<bool>(viewModel.CanCopy);
        var canToggleTextRecognition = new ObservableValue<bool>(viewModel.CanToggleTextRecognition);
        var hasTextRecognition = new ObservableValue<bool>(viewModel.HasTextRecognition);

        // 保存アイコンは可否に応じて色を差し替える（生成はツールバーの組み立て時）
        IconImage? saveIcon = null;
        void ApplySaveIcon()
        {
            if (saveIcon is null)
            {
                return;
            }

            saveIcon.Image.Source = IconLoader.LoadImage(
                saveIcon.File,
                IconRasterSize,
                canSave.Value ? IconLoader.ForegroundColor() : DisabledIconColor());
        }

        viewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.HasPreviewImage):
                    hasImage.Value = viewModel.HasPreviewImage;
                    break;
                case nameof(MainViewModel.CanSave):
                    canSave.Value = viewModel.CanSave;
                    ApplySaveIcon();
                    break;
                case nameof(MainViewModel.CanCopy):
                    canCopy.Value = viewModel.CanCopy;
                    break;
                case nameof(MainViewModel.CanToggleTextRecognition):
                    canToggleTextRecognition.Value = viewModel.CanToggleTextRecognition;
                    break;
                case nameof(MainViewModel.HasTextRecognition):
                    hasTextRecognition.Value = viewModel.HasTextRecognition;
                    break;
            }
        };

        // メニューの外側をクリックしたら閉じるための覆い。
        // メニューより背面・ページより前面に置き、開いている間だけ表示する
        // （MewUI のイベントは親へ伝播しないため、外側のクリックを拾うには専用の面が要る）。
        var dismissLayer = new Border
        {
            Background = MewUIColor.Transparent,
            IsVisible = false,
        };

        // テーマ変更時に描き直すアイコン（画像と元の SVG ファイル名）
        var iconImages = new List<IconImage>();

        // ── メニュー（☰ の下へ出すプルダウン。 Avalonia 版の MenuFlyout に相当）──
        // 項目を選んで閉じたときも覆いを隠す（隠さないと次のクリックが覆いに吸われる）
        var menuPanel = BuildMenu(
            viewModel, services, captureSession, ToggleCrop, annotation, iconImages, () => dismissLayer.IsVisible = false);

        // ── 拡大率メニュー（% 表示のクリックで出す。 Avalonia 版のフライアウトに相当）──
        var zoomMenu = BuildZoomMenu(crop);

        // メニューの開閉。 メニューを開いているときに同じボタンを押すと、押下は覆い（dismissLayer）が受け取り、
        // その後に届くマウス アップで ClickableToolTip の補完（ClickableToolTip のコメント参照）が走って
        // 「閉じた直後に開き直す」ため、覆いで閉じた直後のクリックは無視する（実測 2026-10-18）。
        var suppressMenuToggleUntil = DateTime.MinValue;

        // メニュー・拡大率メニューを閉じる（外側のクリック・ページの切り替え・ウィンドウが非アクティブになったとき）
        void CloseMenus()
        {
            menuPanel.IsVisible = false;
            zoomMenu.IsVisible = false;
            dismissLayer.IsVisible = false;
            suppressMenuToggleUntil = DateTime.UtcNow.AddMilliseconds(300);
        }

        dismissLayer.OnMouseDown(_ => CloseMenus());

        // メニュー・拡大率メニューの表示を切り替え、覆いの表示も合わせる
        void ShowMenu(bool show)
        {
            menuPanel.IsVisible = show;
            if (show)
            {
                zoomMenu.IsVisible = false;
            }

            dismissLayer.IsVisible = show || zoomMenu.IsVisible;
        }

        void ShowZoomMenu(bool show)
        {
            zoomMenu.IsVisible = show;
            if (show)
            {
                menuPanel.IsVisible = false;
            }

            dismissLayer.IsVisible = show || menuPanel.IsVisible;
        }

        // ── ツールバー（Avalonia 版と同じアイコン配置）──
        // ウィンドウ幅が狭い・ファイル名テンプレートが長い場合はアイコンがウィンドウ操作ボタンへ重なるため、
        // 横方向へ折り返す（Avalonia 版のツールバーも WrapPanel）。
        // メニューのアイコンは他の UI 版と同じ SVG を使う（ベクターグリフの三本線は
        // 描画時に縦横比が崩れて歪んで見える。 実測 2026-11-12）
        var menuButton = new Button
        {
            Content = new Image
            {
                Source = IconLoader.LoadImage(CaptureIconFiles.Menu, IconRasterSize, IconLoader.ForegroundColor()),
                Width = IconSize,
                Height = IconSize,
            }.Center(),
            Padding = new Thickness(AppStyles.ToolbarPaddingX, AppStyles.ToolbarPaddingY),
            Margin = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Height = AppStyles.ToolbarButtonHeight,
            StyleName = AppStyles.ToolbarButton,
        };
        menuButton.Cursor(CursorType.Hand);
        menuButton.WithToolTip("メニュー", () =>
        {
            if (DateTime.UtcNow < suppressMenuToggleUntil)
            {
                return;
            }

            ShowMenu(!menuPanel.IsVisible);
        });

        // 保存するファイル名テンプレート（保存ボタンの左）
        // 幅はテキストの実測に合わせ、ツールバーが折り返さない幅を上限にする（下の UpdateTemplateWidth）。
        // **MinWidth は与えない**: 与えると計算した幅より広く配置され、折り返しを防ぐために縮められなく
        // なる（実測 2026-11-22: 93.6 を指定しても 100 で配置された）。 下限は ResolveTemplateWidth が決める
        var template = new TextBox
        {
            Text = viewModel.FileNameTemplateText,
            Height = AppStyles.ToolbarButtonHeight,
            Margin = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        template.FontSize(AppStyles.ToolbarFontSize);
        // ツールチップの文言はコアが単一所有する（4 UI 版で同じ説明を出す）
        template.ToolTip(FileNameTemplate.BuildHelpText());
        template.OnTextChanged(value => viewModel.FileNameTemplateText = value);

        // 保存後のインクリメント等、ViewModel 側で変わったテンプレートを入力欄へ戻す
        // （戻さないと、次に入力した文字列で古い値が上書きされ、番号が戻る）
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.FileNameTemplateText), StringComparison.Ordinal)
                && !string.Equals(template.Text, viewModel.FileNameTemplateText, StringComparison.Ordinal))
            {
                template.Text = viewModel.FileNameTemplateText;
            }
        };

        var save = IconButton(CaptureIconFiles.Save, "画像を保存", () => _ = viewModel.SaveImageAsync(), iconImages);
        save.BindIsEnabled(canSave);

        // MewUI のツールバー ボタンは無効時も内容（アイコン画像）の色を落とさないため、
        // 保存できない間はアイコンをグレーへ差し替える（Avalonia 版・WinUI 3 版と同じ見え方）
        saveIcon = iconImages[^1];
        ApplySaveIcon();

        var screenSelect = IconButton(
            CaptureIconFiles.ScreenSelect, "スクリーン選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.ScreenSelect, captureSession), iconImages);
        var windowSelect = IconButton(
            CaptureIconFiles.WindowSelect, "ウィンドウ選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.WindowSelect, captureSession), iconImages);
        var areaSelect = IconButton(
            CaptureIconFiles.AreaSelect, "領域選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.AreaSelect, captureSession), iconImages);

        var cropButton = IconButton(CaptureIconFiles.Crop, "切り出し（切出しモード開始/終了）", ToggleCrop, iconImages);
        cropButton.BindIsEnabled(hasImage);

        // 文字認識（OCR）。 結果は画像へ重ねて描き、認識した文字をその場に表示する。
        // 重ね表示中は選択中と分かる見た目にし、押すたびに表示と非表示を切り替える
        var textRecognitionButton = IconButton(
            CaptureIconFiles.TextRecognition,
            viewModel.IsTextRecognitionAvailable ? TextRecognitionTexts.ToolTip : TextRecognitionTexts.UnavailableToolTip,
            () => _ = viewModel.ToggleTextRecognitionAsync(),
            iconImages,
            isSelected: () => viewModel.IsTextRecognitionVisible);
        textRecognitionButton.BindIsEnabled(canToggleTextRecognition);
        var textRecognitionIcon = iconImages[^1];

        // 重ね表示の状態をツールバーのボタンへ反映する（選択中の面と、その上で読めるアイコンの色）
        void ApplyTextRecognitionSelection()
        {
            var selected = viewModel.IsTextRecognitionVisible;
            textRecognitionButton.StyleName = selected
                ? AppStyles.ToolbarIconButtonSelected
                : AppStyles.ToolbarIconButton;
            textRecognitionIcon.Image.Source = IconLoader.LoadImage(
                textRecognitionIcon.File,
                IconRasterSize,
                selected ? AppStyles.CurrentCheckedButtonForeground : IconLoader.ForegroundColor());
        }

        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.IsTextRecognitionVisible), StringComparison.Ordinal))
            {
                ApplyTextRecognitionSelection();
            }
        };

        // 認識した文字のコピー（結果があるときだけ押せる）
        var textRecognitionCopyButton = IconButton(
            CaptureIconFiles.Copy,
            TextRecognitionTexts.CopyToolTip,
            () => _ = viewModel.CopyRecognizedTextAsync(),
            iconImages);
        textRecognitionCopyButton.BindIsEnabled(hasTextRecognition);

        // 自動保存のトグル（保存ボタンの右。 有効な間は画像が変わるたびに保存する）。
        // 高さは 4 UI 版で揃える（既定の最小高に負けないよう MinHeight も同じ値にする）。
        // ツールヒントは付けない（MewUI はツールヒント表示中の押下を取り消すため、
        // トグルが反応しないことがある。 文言は自己説明的な「自動保存」にする）
        var autoSaveButton = new ToggleButton()
            .StyleName(AppStyles.ToolbarToggle)
            .Content("自動保存")
            .Height(ToolbarMetrics.AutoSaveHeight)
            .MinHeight(ToolbarMetrics.AutoSaveHeight)
            .Padding(new Thickness(6, 0, 6, 0))
            .Margin(new Thickness(1))
            .IsChecked(viewModel.AutoSave);
        autoSaveButton.FontSize(11);
        autoSaveButton.VerticalAlignment = VerticalAlignment.Center;
        autoSaveButton.Cursor(CursorType.Hand);
        autoSaveButton.OnCheckedChanged(isChecked => viewModel.AutoSave = isChecked);

        // キャプチャ時にタスク バーを隠す（設定ページの同じ項目と連動する）。
        // ツールヒントは付けない（MewUI はツールヒント表示中の押下を取り消すため）
        var hideTaskbar = new CheckBox()
            .Content("タスクバーを隠す")
            .IsChecked(viewModel.HideTaskbarOnCapture);
        hideTaskbar.FontSize(ToolbarMetrics.FontSize);
        hideTaskbar.VerticalAlignment = VerticalAlignment.Center;
        hideTaskbar.Margin(new Thickness(1, 0, 1, 0));
        hideTaskbar.OnCheckedChanged(isChecked => viewModel.HideTaskbarOnCapture = isChecked);

        // 設定ページからの変更を表示へ反映する（設定は ViewModel が単一の入口）
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.HideTaskbarOnCapture), StringComparison.Ordinal)
                && hideTaskbar.IsChecked != viewModel.HideTaskbarOnCapture)
            {
                hideTaskbar.IsChecked = viewModel.HideTaskbarOnCapture;
            }
        };

        var toolbar = new WrapPanel()
            .Margin(new Thickness(2, AppStyles.ToolbarMarginTop, AppStyles.ToolbarMarginRight, AppStyles.ToolbarMarginBottom))
            .Children(
                menuButton,
                AppStyles.CreateToolbarDivider(),
                template,
                save,
                autoSaveButton,
                AppStyles.CreateToolbarDivider(),
                screenSelect,
                windowSelect,
                areaSelect,
                AppStyles.CreateToolbarDivider(),
                cropButton,
                textRecognitionButton,
                textRecognitionCopyButton,
                AppStyles.CreateToolbarDivider(),
                hideTaskbar);
        // ファイル名テンプレートの幅をテキストの実測に合わせる（上限は折り返さない幅）。
        // ツールバーの幅が変わったら計算し直す
        var measureText = new TextBlock().FontSize(template.FontSize);
        void UpdateTemplateWidth()
        {
            measureText.Text(template.Text ?? string.Empty);
            measureText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var textWidth = measureText.DesiredSize.Width + TemplateHorizontalPadding;
            template.Width = ResolveTemplateWidth(textWidth);
        }

        // レイアウトの後に決め直す（レイアウト中に幅を変えても再配置されないため）。
        // レイアウト中に変えてはいけない: SizeChanged は配置の最中に通知されるため、その中で幅を
        // 変えても無効化が捨てられ、画面が古い幅のまま残る（実測 2026-11-22: 幅を 93.6 にしても
        // 222 のまま 2 段だった）。 次のレイアウト機会へ回す。
        // 同じ値なら何もしない: 呼び直しで無限にレイアウトが続くのを防ぐ。
        void ScheduleTemplateWidth()
        {
            if (Application.Current?.Dispatcher is not { } dispatcher)
            {
                UpdateTemplateWidth();
                return;
            }

            dispatcher.BeginInvoke(DispatcherPriority.Layout, () =>
            {
                var previous = template.Width;
                UpdateTemplateWidth();
                if (Math.Abs(template.Width - previous) > 0.01)
                {
                    toolbar.InvalidateMeasure();
                }
            });
        }

        // テンプレートへ与える幅を決める（折り返さないことを最優先にする）
        double ResolveTemplateWidth(double textWidth)
        {
            var limit = ResolveTemplateLimit();
            if (double.IsNaN(limit))
            {
                // まだ配置されていない（入れ物の実幅が無い）。 レイアウト後に決め直す
                return Math.Max(TemplateMinWidth, textWidth);
            }

            // **折り返しの判定に残す余裕**: 合計が利用幅と「ちょうど同じ」でも WrapPanel は折り返す
            // （実測 2026-11-22: 105.6 + 他の項目 457.6 + 余白 2 = 565.2 が利用幅 565.2 と一致し、
            // 2 段になった）。 丸めの分だけ残す。
            var room = limit - ToolbarWrapReserve;

            // **最小幅を守れないときは最小幅を諦める**: 余地が最小幅より狭いのに最小幅を守ると、
            // 合計が必ず余地を超えて折り返す（実測 2026-11-22: 初期表示で 2 段になった）
            var max = Math.Max(0, room);
            if (max < TemplateCompactWidth)
            {
                // 余地が小さすぎる（入力欄が使い物にならない）。 ここだけは折り返しを受け入れる
                return TemplateMinWidth;
            }

            var min = Math.Min(TemplateMinWidth, max);
            return Math.Clamp(textWidth, min, max);
        }

        // テンプレートに割り当てられる幅（DIP）を求める（まだ配置されていない場合は NaN）。
        // 入れ物（ページ）の実幅から引く（WrapPanel の Bounds は中身の合計幅になることがある）。
        // 余白は二重に引かない: ツールバーの右余白（ToolbarMarginRight）がシステム ボタンの領域を
        // 確保しているため、さらに安全余白を引くと最小幅でも収まらず必ず折り返す
        // （実測 2026-11-22: ページ 707 DIP・他の項目 457.6 DIP・最小幅 100 DIP で 18 DIP 超えた）。
        double ResolveTemplateLimit()
        {
            if (toolbar.Parent is not FrameworkElement host || host.ActualWidth <= 1)
            {
                return double.NaN;
            }

            var available = host.ActualWidth - toolbar.Margin.Left - toolbar.Margin.Right;
            var others = 0.0;
            foreach (var child in toolbar.Children)
            {
                if (ReferenceEquals(child, template) || child is not FrameworkElement element)
                {
                    continue;
                }

                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                others += child.DesiredSize.Width + element.Margin.Left + element.Margin.Right;
            }

            return available - others - template.Margin.Left - template.Margin.Right;
        }

        // 入力に合わせて幅を計算し直す（テキスト変更・ツールバーの幅の変更）
        template.OnTextChanged(value =>
        {
            viewModel.FileNameTemplateText = value;
            ScheduleTemplateWidth();
        });
        toolbar.SizeChanged += _ => ScheduleTemplateWidth();
        UpdateTemplateWidth();

        // ── ステータスバー ──
        // 左: ポインタ座標（固定幅） | 画像サイズ（固定幅） | 保存ファイル名 | 通知
        // バインドはプロパティ名を推定するためインライン式で指定する
        // 幅 = 基準の文字列（「pt: 8888, 8888」「size: 8888 x 8888」）+ 「W」
        // （規則は StatusBarMetrics が単一所有する）
        // 内部余白を持たない TextBlock で測る（Label の推奨幅は内部余白を含み、右の空きが広がる）
        var statusMeasureTight = new TextBlock().FontSize(AppStyles.StatusFontSize);
        double MeasureTight(string text)
        {
            statusMeasureTight.Text(text);
            statusMeasureTight.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return statusMeasureTight.DesiredSize.Width;
        }

        var statusFieldWidths = StatusBarMetrics.ResolveFieldWidths(MeasureTight);

        // 文字は左寄せ。 幅に空きを含めてあるため、余白（Margin・Padding）は 0 にする
        var pointerLabel = new Label
        {
            Width = statusFieldWidths.Position,
        };
        pointerLabel.FontSize(AppStyles.StatusFontSize);

        pointerLabel.TextAlignment(TextAlignment.Left);
        pointerLabel.VerticalAlignment = VerticalAlignment.Center;
        pointerLabel.Bind(Label.TextProperty, viewModel, static x => x.PointerDisplayText);
        pointerLabel.ToolTip("マウスポインタ位置（対象座標 = 画像ピクセル）");

        var imageSizeLabel = new Label
        {
            Width = statusFieldWidths.ImageSize,
        };
        imageSizeLabel.FontSize(AppStyles.StatusFontSize);

        imageSizeLabel.TextAlignment(TextAlignment.Left);
        imageSizeLabel.VerticalAlignment = VerticalAlignment.Center;
        imageSizeLabel.Bind(Label.TextProperty, viewModel, static x => x.ImageSizeDisplayText);
        imageSizeLabel.ToolTip("画像サイズ（対象座標 = 元画像ピクセル）");

        var savedFileLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
        savedFileLabel.FontSize(AppStyles.StatusFontSize);
        savedFileLabel.Bind(Label.TextProperty, viewModel, static x => x.SavedFileName);

        var messageLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
        messageLabel.FontSize(AppStyles.StatusFontSize);
        messageLabel.Foreground(AnnounceColor());
        messageLabel.Bind(Label.TextProperty, viewModel, static x => x.StatusMessage);

        // ファイル名と通知の間は全角 1 文字分の空きにする（幅は App.Core が単一所有する）
        var nameMessageGap = new Border { Width = StatusBarMetrics.NameMessageGapWidth };

        var nameAndMessage = new StackPanel()
            .Horizontal()
            .Spacing(0)
            .Children(savedFileLabel, nameMessageGap, messageLabel);

        var statusLeft = new StackPanel()
            .Horizontal()
            .Spacing(0)
            .Children(pointerLabel, imageSizeLabel, nameAndMessage);

        // 右: 拡大率（⊖ / ⊕ / Fit / % 表示。 % はクリックで拡大率メニューを出す）
        var zoomOut = StatusIconButton("ic_fluent_subtract_circle_24_regular.svg", "ズームアウト", crop.ZoomOut, iconImages);
        zoomOut.BindIsEnabled(canZoomOut);
        var zoomIn = StatusIconButton("ic_fluent_add_circle_24_regular.svg", "ズームイン", crop.ZoomIn, iconImages);
        zoomIn.BindIsEnabled(canZoomIn);

        var fit = new Button
        {
            Content = new TextBlock().Text("Fit").FontSize(AppStyles.StatusFontSize).Center(),
            Padding = new Thickness(4, 0),
            Margin = new Thickness(1),
            Height = AppStyles.StatusButtonHeight,
            MinWidth = 30,
            VerticalAlignment = VerticalAlignment.Center,
            StyleName = AppStyles.StatusButton,
        };
        fit.Cursor(CursorType.Hand);
        fit.WithToolTip("ウィンドウに合わせて表示（Fit）", crop.ZoomFit);

        // ズームスライダ（10〜500%）。 Avalonia 版と同じ範囲・幅・高さを使う
        zoomSlider = new Slider
        {
            Minimum = ZoomSliderMinimum,
            Maximum = ZoomSliderMaximum,
            Width = 120,
            Height = AppStyles.StatusSliderHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Value = crop.ZoomPercent
        };
        zoomSlider.ValueChanged += value =>
        {
            // スライダ → ズームの同期中はループを防ぐため無視する
            if (syncingZoomSlider)
            {
                return;
            }

            crop.ZoomPercent = value;
        };

        var zoomPercentText = new TextBlock().FontSize(AppStyles.StatusFontSize);
        zoomPercentText.VerticalAlignment = VerticalAlignment.Center;
        zoomPercentText.HorizontalAlignment = HorizontalAlignment.Center;
        zoomPercentText.BindText(zoomText);

        var zoomPercentButton = new Button
        {
            Content = zoomPercentText.Center(),
            Padding = new Thickness(0),
            Width = 56,
            Height = AppStyles.StatusButtonHeight,
            VerticalAlignment = VerticalAlignment.Center,
            StyleName = AppStyles.StatusButton,
        };
        zoomPercentButton.Cursor(CursorType.Hand);
        zoomPercentButton.WithToolTip("クリックで拡大率を選択", () => ShowZoomMenu(!zoomMenu.IsVisible));

        var statusRight = new StackPanel()
            .Horizontal()
            .Spacing(4)
            .Children(zoomOut, zoomSlider, zoomIn, fit, zoomPercentButton);

        var statusGrid = new Grid().Columns("*,Auto").Rows("Auto");
        statusLeft.VerticalAlignment = VerticalAlignment.Center;
        statusRight.VerticalAlignment = VerticalAlignment.Center;
        statusGrid.Add(statusLeft.Column(0));
        statusRight.HorizontalAlignment = HorizontalAlignment.Right;
        statusGrid.Add(statusRight.Column(1));

        // ステータスバーの高さは 3 ページ共通（テキストとボタンが収まる最小の高さ）
        var status = new Grid().Columns("*").Rows("Auto");
        status.Add(statusGrid);

        // ツールバー / プレビュー（残余） / ステータスの 3 段。 余白は Avalonia 版と同じく付けない
        var statusBar = new Border()
            .Padding(AppStyles.StatusPaddingX, AppStyles.StatusPaddingY)
            .StyleName(AppStyles.StatusBar)
            .Child(status);

        var page = new Grid()
            .Rows("Auto,*,Auto")
            .Columns("*")
            .Children(toolbar, preview, statusBar);

        // **入れ物（ページ）の幅が確定したら決め直す**: ツールバー自身の大きさは中身で決まるため、
        // ページの幅が変わっても通知されないことがある（実測 2026-11-22: 初期表示でテキスト幅の
        // まま 2 段になった）。
        page.SizeChanged += _ => ScheduleTemplateWidth();

        // ページの左上へメニューのプルダウンを重ねる（ツールバーの直下に出す）
        menuPanel.HorizontalAlignment = HorizontalAlignment.Left;
        menuPanel.VerticalAlignment = VerticalAlignment.Top;
        menuPanel.Margin = new Thickness(6, AppStyles.MenuTop, 0, 0);

        // 拡大率メニューはステータスバーの % の上へ重ねる（Avalonia 版のフライアウトと同じ位置）
        zoomMenu.HorizontalAlignment = HorizontalAlignment.Right;
        zoomMenu.VerticalAlignment = VerticalAlignment.Bottom;
        zoomMenu.Margin = new Thickness(0, 0, 8, AppStyles.StatusButtonHeight + 12);

        var root = new Grid().Columns("*").Rows("*");
        root.Add(page.Column(0));

        // 覆いはページの上・メニューの下へ置く（開いている間だけ表示する）
        root.Add(dismissLayer.Column(0));
        root.Add(menuPanel.Column(0));
        root.Add(zoomMenu.Column(0));

        // テーマが変わったらスタイルで表せない値（アイコンの色）を描き直す
        AppStyles.ThemeChanged += (_, _) =>
        {
            RefreshIcons(iconImages);

            // 保存アイコンは可否に応じた色を持つため、描き直した後に上書きする
            ApplySaveIcon();

            // 文字認識のボタンも選択状態に応じた色を持つため、描き直した後に上書きする
            ApplyTextRecognitionSelection();
        };

        ApplyTextRecognitionSelection();

        return new PageContent(
            root,
            OnKeyDown: e =>
            {
                // Ctrl+S / Ctrl+C / Ctrl+V（Avalonia 版と同じ操作）
                // 保存は文字編集のショートカットではないため、テンプレート入力中でも行う。
                // コピー・貼り付けはテンプレート入力中の文字編集を優先する
                if (e.ControlKey && e.Key == Key.S)
                {
                    _ = viewModel.SaveImageAsync();
                    e.Handled = true;
                    return;
                }

                var focused = (template.FindVisualRoot() as Window)?.FocusManager.FocusedElement;

                // **注釈の入力中は画像のコピー・貼り付けを行わない**: 色の入力はコンボボックスと
                // 文字入力を重ねて作るため、フォーカスの要素だけでは判断できない（実測 2026-11-23:
                // 色の欄で Ctrl+V しても画像の貼り付けになった）。 注釈を編集している間・
                // 右クリックのフライアウトを出している間は、文字の編集を優先する。
                var isTextInput = focused is TextBox or ComboBox
                    || annotation.IsEditing
                    || annotation.IsStylePanelOpen;

                // 元に戻す・やり直すは、注釈の履歴を先に戻し、尽きたら画像の履歴を戻す
                // （本文の入力中は入力欄の標準の動作へ任せる）
                if (e.ControlKey && e.Key is Key.Z or Key.Y)
                {
                    if (isTextInput)
                    {
                        return;
                    }

                    if (e.Key == Key.Z)
                    {
                        UndoEdit(annotation, services);
                    }
                    else
                    {
                        RedoEdit(annotation, services);
                    }

                    e.Handled = true;
                    return;
                }

                if (e.ControlKey && !isTextInput)
                {
                    if (e.Key == Key.C)
                    {
                        // 文字認識の結果があるときは、選択した文字（未選択なら全体）をコピーする
                        _ = viewModel.HasTextRecognition
                            ? viewModel.CopyRecognizedTextAsync()
                            : viewModel.CopyToClipboardAsync();
                        e.Handled = true;
                        return;
                    }

                    if (e.Key == Key.V)
                    {
                        _ = viewModel.PasteFromClipboardAsync();
                        e.Handled = true;
                        return;
                    }
                }

                // 切り出しの開始・確定・キャンセルを Ctrl+R でも操作できるようにする
                // （Avalonia 版はメニュー項目の InputGesture が同じ役割を担う）
                if (e.ControlKey && e.Key == Key.R)
                {
                    ToggleCrop();
                    e.Handled = true;
                    return;
                }

                // Escape でメニューを閉じる
                if (e.Key == Key.Escape && (menuPanel.IsVisible || zoomMenu.IsVisible))
                {
                    CloseMenus();
                    e.Handled = true;
                }
            },
            // ページを離れたとき・ウィンドウが非アクティブになったときにメニューを閉じる
            // （メニューを開いたままナビゲーションを操作しても閉じない、との指摘への対応）
            OnDeactivated: CloseMenus,
            OnWindowDeactivated: CloseMenus);
    }

    /// <summary>メニューのプルダウン（ツールバーの ☰ から開く）を生成する。</summary>
    /// <param name="viewModel">アプリのメイン ViewModel（各コマンドの接続先）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト。</param>
    /// <param name="captureSession">撮影・切り出しの Facade（切り出しメニューの接続先）。</param>
    /// <param name="toggleCrop">切り出しの開始・確定・キャンセルを行う窓口（ツールバー・キーと同じもの）。</param>
    /// <param name="annotation">注釈の編集コントロール（注釈を開く操作の接続先）。</param>
    /// <param name="icons">テーマに応じて再生成するメニュー アイコン。</param>
    /// <param name="onClosed">項目の選択でメニューを閉じたときに呼ぶ処理（外側クリック用の覆いを隠す）。</param>
    /// <returns>初期状態で非表示のプルダウン。</returns>
    /// <remarks>
    /// Avalonia 版の <c>MenuFlyout</c> と同じ項目・同じ区切り・同じショートカット表記で並べる。<br/>
    /// ショートカットは表示のみ（Avalonia 版も <c>MenuItem.InputGesture</c> の表示であり、キー操作は受け付けない）。
    /// </remarks>
    private static Border BuildMenu(
        MainViewModel viewModel,
        AppServices services,
        CaptureSessionControl captureSession,
        Action toggleCrop,
        AnnotationEditorPanel annotation,
        List<IconImage> icons,
        Action? onClosed = null)
    {
        var panel = new StackPanel().Vertical().Spacing(0).Padding(new Thickness(4));
        Border? menu = null;

        // 可否を後から更新するための項目（メニューは表示のたびに作り直さないため）
        var entries = new List<(Button Button, Func<bool> CanExecute)>();

        // 項目を選んだらメニューを閉じる（Avalonia 版の MenuFlyout と同じ振る舞い）。
        // 覆い（外側クリックの受け皿）も一緒に隠す（隠さないと次のクリックが覆いに吸われる）
        void Close()
        {
            if (menu is not null)
            {
                menu.IsVisible = false;
            }

            onClosed?.Invoke();
        }

        void Add(string text, Action action, Func<bool>? canExecute = null, string? gesture = null, string? iconFile = null)
        {
            var content = new Grid().Columns("Auto,*,Auto");
            if (iconFile is not null)
            {
                var image = new Image
                {
                    Source = IconLoader.LoadImage(iconFile, IconRasterSize, IconLoader.ForegroundColor()),
                    Width = IconSize,
                    Height = IconSize,
                    Margin = new Thickness(4, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                icons.Add(new IconImage(image, iconFile));
                content.Add(image.Column(0));
            }

            content.Add(new TextBlock().Text(text).FontSize(12).VerticalAlignment(VerticalAlignment.Center).Column(1));

            if (gesture is not null)
            {
                var key = new TextBlock().Text(gesture).FontSize(11);
                key.HorizontalAlignment = HorizontalAlignment.Right;
                key.VerticalAlignment = VerticalAlignment.Center;
                key.Margin = new Thickness(24, 0, 0, 0);
                content.Add(key.Column(2));
            }

            var button = new Button
            {
                Content = content,
                Padding = new Thickness(10, 6, 10, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                CornerRadius = 0,
                StyleName = AppStyles.FlatButton,
            };

            // 可否は呼び出しのたびに評価する（メニューは 1 度だけ組み立てるため、
            // 構築時の値で固定すると「保存済み」等の変化が反映されない）
            if (canExecute is not null)
            {
                entries.Add((button, canExecute));
                button.IsEnabled(canExecute());
            }

            button.Cursor(CursorType.Hand);
            button.OnClick(() =>
            {
                Close();
                action();
            });
            panel.Add(button);
        }

        // 項目群の区切り線（Avalonia 版 <Separator/> と同じ位置）
        void AddSeparator()
            => panel.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(6, 4, 6, 4),
                StyleName = AppStyles.Divider,
            });

        Add("File - 画像を保存", () => _ = viewModel.SaveImageAsync(), () => viewModel.CanSave, "Ctrl+S", CaptureIconFiles.Save);
        Add("File - 注釈を開く", () => _ = OpenAnnotationsAsync(annotation, viewModel, viewModel.SaveFolderPathResolved));
        Add("Annotation - 選択中の削除", () =>
        {
            if (annotation.Layer.TryDeleteSelected())
            {
                viewModel.StatusMessage = StatusMessages.AnnotationDeleted();
            }
        }, () => annotation.Layer.Selected is not null, "Delete");
        AddSeparator();
        Add("Clipboard - コピー", () => _ = viewModel.CopyToClipboardAsync(), () => viewModel.CanCopy, "Ctrl+C");
        Add("Clipboard - 貼り付け", () => _ = viewModel.PasteFromClipboardAsync(), () => viewModel.CanPaste, "Ctrl+V");
        AddSeparator();
        Add("Image - 元に戻す", () => UndoEdit(annotation, services), () => viewModel.HasPreviewImage, "Ctrl+Z");
        Add("Image - 元に戻すを取り消す", () => RedoEdit(annotation, services), () => viewModel.HasPreviewImage, "Ctrl+Y");
        AddSeparator();
        // 撮影のショートカットはグローバル ホットキーの設定を表示する（キー処理はホットキーが担う）
        var hotKeys = services.Settings.Current;
        Add("Capture - スクリーン選択", () => CaptureFlow.Start(CaptureType.ScreenSelect, captureSession),
            gesture: hotKeys.SelectScreenHotKey.ToString(), iconFile: CaptureIconFiles.ScreenSelect);
        Add("Capture - ウィンドウ選択", () => CaptureFlow.Start(CaptureType.WindowSelect, captureSession),
            gesture: hotKeys.WindowSelectHotKey.ToString(), iconFile: CaptureIconFiles.WindowSelect);
        Add("Capture - 範囲選択", () => CaptureFlow.Start(CaptureType.AreaSelect, captureSession),
            gesture: hotKeys.AreaSelectHotKey.ToString(), iconFile: CaptureIconFiles.AreaSelect);
        AddSeparator();
        Add("Crop - 切り出し", toggleCrop, () => viewModel.CanCopy, "Ctrl+R", CaptureIconFiles.Crop);
        Add("Text - 文字認識", () => _ = viewModel.RecognizeTextAsync(), () => viewModel.CanRecognizeText, iconFile: CaptureIconFiles.TextRecognition);
        Add("Text - 認識した文字をコピー", () => _ = viewModel.CopyRecognizedTextAsync(), () => viewModel.HasTextRecognition, iconFile: CaptureIconFiles.Copy);
        Add("Text - 表としてコピー", () => _ = viewModel.CopyRecognizedTextTableAsync(), () => viewModel.HasTextRecognition);
        Add("Text - 1 行にまとめてコピー", () => _ = viewModel.CopyRecognizedTextSingleLineAsync(), () => viewModel.HasTextRecognition);
        Add("Text - 重ね表示を終了", () => viewModel.CloseTextRecognitionCommand.Execute(null), () => viewModel.IsTextRecognitionVisible);

        // 可否（保存済み・画像の有無・テンプレートの妥当性）に追従させる
        void RefreshEnabled()
        {
            foreach (var (button, canExecute) in entries)
            {
                button.IsEnabled(canExecute());
            }
        }

        viewModel.PropertyChanged += (_, _) => RefreshEnabled();
        annotation.Layer.SelectionChanged += (_, _) => RefreshEnabled();

        menu = new Border
        {
            Child = panel,
            IsVisible = false,
            StyleName = AppStyles.MenuSurface,
        };

        return menu;
    }

    /// <summary>ツールバーなどのアイコンボタンを生成する。</summary>
    /// <param name="icon">アイコンの SVG ファイル名。</param>
    /// <param name="toolTip">ツールヒント文字列。</param>
    /// <param name="onClick">クリック時の処理。</param>
    /// <param name="icons">生成したアイコン画像の登録先（テーマ変更時の描き直しに使う）。</param>
    /// <param name="isSelected">選択中の見た目にするかどうか（省略時は常に通常の見た目）。</param>
    /// <returns>アイコンだけを表示するボタン。</returns>
    /// <remarks>
    /// 選択中はホバー・押下の背景に重ねない（選択色を保つ）。 MewUI はツールヒントを閉じる際に<br/>
    /// 押下状態を失うため、押下は状態ではなくスタイル名の差し替えで表す（<see cref="ClickableToolTip"/> 参照）。
    /// </remarks>
    private static Button IconButton(
        string icon, string toolTip, Action onClick, List<IconImage> icons, Func<bool>? isSelected = null)
    {
        var image = new Image
        {
            Source = IconLoader.LoadImage(icon, IconRasterSize, IconLoader.ForegroundColor()),
            Width = IconSize,
            Height = IconSize
        };
        icons.Add(new IconImage(image, icon));

        var button = new Button
        {
            // 内容は領域の中央へ置く（MewUI の Button は内容を左上へ置く）
            Content = image.Center(),
            Padding = new Thickness(0),
            Margin = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = AppStyles.ToolbarButtonHeight,
            Height = AppStyles.ToolbarButtonHeight,
            StyleName = AppStyles.ToolbarIconButton,
        };
        button.Cursor(CursorType.Hand);
        button.WithToolTip(toolTip, onClick);

        // 押している間は背景を濃くする（ホバーより濃い）。 選択中は押しても選択色を保つ
        button.MouseDown += e =>
        {
            if (e.Button == MouseButton.Left && isSelected?.Invoke() != true)
            {
                button.StyleName = AppStyles.ToolbarIconButtonPressed;
            }
        };
        button.MouseUp += _ => RestoreIdleStyle();
        button.MouseLeave += _ => RestoreIdleStyle();

        void RestoreIdleStyle()
            => button.StyleName = isSelected?.Invoke() == true
                ? AppStyles.ToolbarIconButtonSelected
                : AppStyles.ToolbarIconButton;

        return button;
    }

    /// <summary>ステータスバーのアイコンボタンを生成する。</summary>
    /// <param name="icon">アイコンの SVG ファイル名。</param>
    /// <param name="toolTip">ツールヒント文字列。</param>
    /// <param name="onClick">クリック時の処理。</param>
    /// <param name="icons">テーマ変更時に描き直すための登録先。</param>
    /// <returns>ステータスバーの寸法に揃えたアイコンボタン。</returns>
    /// <remarks>
    /// ツールバーのアイコンより小さい寸法（高さ 20 / アイコン 14）にし、周囲の文字と縦位置を揃える。<br/>
    /// 内容は領域の中央へ置く。
    /// </remarks>
    private static Button StatusIconButton(string icon, string toolTip, Action onClick, List<IconImage> icons)
    {
        var image = new Image
        {
            Source = IconLoader.LoadImage(icon, IconRasterSize, IconLoader.ForegroundColor()),
            Width = AppStyles.StatusIconSize,
            Height = AppStyles.StatusIconSize
        };
        icons.Add(new IconImage(image, icon));

        var button = new Button
        {
            Content = image.Center(),
            Padding = new Thickness(2, 0),
            Margin = new Thickness(1),
            Height = AppStyles.StatusButtonHeight,
            MinWidth = AppStyles.StatusButtonMinWidth,
            VerticalAlignment = VerticalAlignment.Center,
            StyleName = AppStyles.StatusButton,
        };
        button.Cursor(CursorType.Hand);
        button.WithToolTip(toolTip, onClick);
        return button;
    }

    /// <summary>拡大率メニュー（% 表示のクリックで出すプルダウン）を生成する。</summary>
    /// <param name="crop">ズーム率の適用先。</param>
    /// <returns>初期状態で非表示のプルダウン。</returns>
    /// <remarks>
    /// Avalonia 版のフライアウトと同じ選択肢（自動 + 12 段階）を同じ順序で並べる。<br/>
    /// 項目を選んだらメニューを閉じる（フライアウトと同じ振る舞い）。<br/>
    /// 「自動」は Fit（ウィンドウに合わせる）へ戻すため <see cref="CaptureSelectorControl.ZoomFit"/> を使う<br/>
    /// （<c>ZoomPercent = 0</c> は 0 以下のため無視され、Fit へは戻らない）。
    /// </remarks>
    private static Border BuildZoomMenu(CaptureSelectorControl crop)
    {
        var panel = new StackPanel().Vertical().Spacing(0).Padding(new Thickness(4));
        Border? menu = null;

        void Add(string text, Action apply)
        {
            var button = new Button
            {
                Content = new TextBlock().Text(text).FontSize(12),
                Padding = new Thickness(10, 6, 10, 6),
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = 0,
                StyleName = AppStyles.FlatButton,
            };
            button.Cursor(CursorType.Hand);
            button.OnClick(() =>
            {
                menu?.IsVisible = false;

                apply();
            });
            panel.Add(button);
        }

        // 0（自動）は Fit へ戻す
        Add("自動", crop.ZoomFit);

        // 選択肢と並びは App.Core（ZoomMenuLevels）が単一所有する（Avalonia 版のフライアウトと同じ）
        foreach (var level in ZoomMenuLevels.All)
        {
            var zoom = level;
            Add($"{zoom:0}%", () => crop.ZoomPercent = zoom);
        }

        menu = new Border
        {
            Child = panel,
            IsVisible = false,
            StyleName = AppStyles.MenuSurface,
        };

        return menu;
    }

    /// <summary>通知メッセージの色を取得する（Avalonia 版と同じ色調）。</summary>
    /// <returns>文字色。</returns>
    private static MewUIColor AnnounceColor()
        => DrawingColor.FromArgb(255, 0, 122, 204).ToMewUIColor();

    /// <summary>無効なアイコンの色を取得する（Avalonia 版・WinUI 3 版と同じ色調）。</summary>
    /// <returns>アイコンの色。</returns>
    private static MewUIColor DisabledIconColor()
    {
        var argb = AppPalette.DisabledForeground(IconLoader.IsDarkTheme());
        return DrawingColor.FromArgb(
            (byte)(argb >> 24),
            (byte)(argb >> 16),
            (byte)(argb >> 8),
            (byte)argb).ToMewUIColor();
    }

    /// <summary>プレビュー（クロップビュー）と切り出しのオーバーレイを重ねた領域を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（履歴の所有者）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="settings">設定（切り出しの外観）。</param>
    /// <param name="crop">生成したクロップビュー（ツールバーから操作するため返す）。</param>
    /// <param name="captureSession">生成した撮影・切り出しの Facade（ツールバーのボタン・メニューから開始する）。</param>
    /// <param name="annotation">生成した注釈エディター（保存・追加メニューから操作する）。</param>
    /// <returns>プレビューと切り出しを重ねた要素。</returns>
    /// <remarks>
    /// プレビューは MewUI 版の <see cref="CaptureSelectorControl"/> を使う（内部でズームビューを内包する）。<br/>
    /// ルーペは切り出しセッションが所有し、<b>切り出し中のみ</b>カーソルへ追従する（Avalonia 版と同じ）。<br/>
    /// 切り出しのオーバーレイはセッションの開始時に最上層へ加え、終了時に取り外す（Facade が担う）。
    /// </remarks>
    private static FrameworkElement BuildPreview(
        AppServices services,
        MainViewModel viewModel,
        Settings settings,
        out CaptureSelectorControl crop,
        out CaptureSessionControl captureSession,
        out AnnotationEditorPanel annotation)
    {
        crop = new CaptureSelectorControl();

        // out パラメーターはラムダ内で参照できないため、ローカル変数へコピーして使う
        var cropView = crop;
        CaptureSessionControl? cropSession = null;

        // ズーム操作ログは Avalonia 版と同じくズームビューへ注入する
        cropView.Logger = s_logger;

        var host = new Grid()
            .Columns("*")
            .Rows("*");
        host.Children(cropView);

        // 文字認識（OCR）の重ね表示（画像の上・注釈の下）。 入力は受け取らない
        // エンジンを選ぶ仕組みは本アプリの MainViewModel と同じインスタンスを渡す（設定の変更を反映するため）
        var textRecognition = new TextRecognitionControl(viewModel.TextRecognizerFactory);
        host.Children(textRecognition);
        textRecognition.Source = viewModel.PreviewImage;

        // 押した位置がどの文字かの判定にも、重ねて描く文字と同じ実測を使う
        viewModel.TextRecognitionMeasurer = textRecognition;
        viewModel.RecognizeViaControl = viewModel.TextRecognizerFactory is null
            ? null
            : ct => textRecognition.RecognizeAsync(ct);
        textRecognition.Changed += (_, _) =>
        {
            viewModel.TextRecognitionSelection = textRecognition.Selection;
            viewModel.TextRecognitionRectangleSelection = textRecognition.RectangleSelection;
        };

        // 文字の選択をドラッグで行っているかどうか
        var isSelectingText = false;

        void UpdateTextRecognition()
        {
            if (!viewModel.IsTextRecognitionVisible || viewModel.TextRecognitionDocument is not { } document)
            {
                textRecognition.Document = null;
                return;
            }

            var rect = cropView.ResolveImageRectViewport();
            var imageDisplayRect = new EsRect(rect.X, rect.Y, rect.Width, rect.Height);
            // 結果は画像に属する。 毎回設定し直すと選択が消える（SetDocument は選択を捨てる）ため、
            // 結果が差し替わったときだけ設定する
            if (!ReferenceEquals(textRecognition.Document, document))
            {
                textRecognition.Document = document;
            }

            textRecognition.ImageDisplayRect = imageDisplayRect;
            textRecognition.SelectionMode = viewModel.TextRecognitionSelectionMode;
            textRecognition.Selection = viewModel.TextRecognitionSelection;
            textRecognition.RectangleSelection = viewModel.TextRecognitionRectangleSelection;
        }

        // 文字の選択を開始する（文字の上を押したとき）
        bool TryBeginTextSelection(EsPoint position)
        {
            if (!textRecognition.TryBeginSelection(position))
            {
                return false;
            }

            isSelectingText = true;
            return true;
        }

        // 文字の選択を更新する（ドラッグ中）
        void ExtendTextSelection(EsPoint position)
        {
            textRecognition.ExtendSelection(position);
        }

        // 押した位置の語を選ぶ（ダブルクリック）
        bool TrySelectTextWord(EsPoint position)
        {
            return textRecognition.TrySelectWordAt(position);
        }

        cropView.ViewportChanged += (_, _) => UpdateTextRecognition();
        cropView.SizeChanged += _ => UpdateTextRecognition();
        viewModel.TextRecognitionFailed += (_, e) => s_logger.LogTextRecognitionError(e.Exception, e.Operation);

        viewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.PreviewImage):
                    cropView.Source = viewModel.PreviewImage;
                    // 認識する画像は画像ごとに差し替える（結果は画像に属するため、差し替えると破棄される）
                    textRecognition.Source = viewModel.PreviewImage;
                    break;
                case nameof(MainViewModel.TextRecognitionDocument):
                case nameof(MainViewModel.IsTextRecognitionVisible):
                case nameof(MainViewModel.TextRecognitionSelection):
                case nameof(MainViewModel.TextRecognitionRectangleSelection):
                case nameof(MainViewModel.TextRecognitionSelectionMode):
                    UpdateTextRecognition();
                    break;
            }
        };

        cropView.Source = viewModel.PreviewImage;
        ApplyPreviewBackground(cropView);
        cropView.CenterAlign = settings.CenterAlign;
        // 注釈の編集モード（トグルで表示する）。 画像の上へレイヤーを重ね、本文のその場編集と書式バーをまとめて持つ。
        // out パラメーターはラムダ内で参照できないため、ローカル変数へコピーして使う
        var annotationEditor = new AnnotationEditorPanel
        {
            ColorTextFormat = settings.ColorTextFormat,
            ConfigureColorSelector = ConfigureAnnotationColorSelectorTabs,
        };

        // 選択枠の色は新規作成の既定値とは違い、既存の注釈にも適用する（レイヤーが 1 つだけ持つ表示の設定）
        ApplyAnnotationSelectionColor(settings, annotationEditor.Layer);

        // 新規作成する注釈の既定値を設定から反映する（設定ページの「注釈」が効かないと既定色で作られる）
        ApplyAnnotationDraftSettings(settings, annotationEditor.Layer);

        // プレビュー画像の上のダブルクリックや右クリック メニューから切り出しを開始する
        void StartCropFromPreview()
        {
            if (cropSession is not { IsCropping: false } session || !viewModel.HasPreviewImage)
            {
                return;
            }

            ToggleCropSession(session, cropView, viewModel, services, annotationEditor);
        }

        // 右クリック位置へ画像のメニュー（切り出し・注釈の追加）を出す（プレビューと同じ座標系の host へ重ねる）
        Border? annotationAddMenu = null;
        long annotationAddMenuOpenedAt = 0;

        void ShowAnnotationMenu(Point position)
        {
            CloseAnnotationMenu();

            var items = new StackPanel().Vertical().Spacing(0).Padding(new Thickness(4));
            Border? menu = null;

            void AddItem(string text, Action action)
            {
                var button = new Button
                {
                    Content = new TextBlock().Text(text).FontSize(12),
                    Padding = new Thickness(10, 6, 10, 6),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    CornerRadius = 0,
                    StyleName = AppStyles.FlatButton,
                };

                button.OnClick(() =>
                {
                    CloseAnnotationMenu();
                    action();
                });
                items.Add(button);
            }

            void AddCheckItem(string text, bool isChecked, Action action)
            {
                var check = new TextBlock().Text(isChecked ? "✔" : "").FontSize(12);
                check.Width(16);
                var content = new StackPanel().Horizontal().Spacing(4)
                    .Children(check, new TextBlock().Text(text).FontSize(12));
                var button = new Button
                {
                    Content = content,
                    Padding = new Thickness(10, 6, 10, 6),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    CornerRadius = 0,
                    StyleName = AppStyles.FlatButton,
                };

                button.OnClick(() =>
                {
                    CloseAnnotationMenu();
                    action();
                });
                items.Add(button);
            }

            // 文字認識の結果を表示している間は画像のメニュー（切り出し・注釈の追加）を出さない。
            // 文字の上で右クリックしたときだけ、選択方式の切り替えを出す（文字の無い場所では何も出さない）
            if (viewModel.IsTextRecognitionVisible)
            {
                var imageRect = cropView.ResolveImageRectViewport();
                if (!viewModel.TryHitTestRecognizedText(
                        new EsPoint(position.X, position.Y),
                        new EsRect(imageRect.X, imageRect.Y, imageRect.Width, imageRect.Height),
                        out _))
                {
                    return;
                }

                AddCheckItem(
                    TextRecognitionSelectionModeDisplay.LineMenuText,
                    viewModel.TextRecognitionSelectionMode == TextRecognitionSelectionMode.Line,
                    () => viewModel.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Line);
                AddCheckItem(
                    TextRecognitionSelectionModeDisplay.RectangleMenuText,
                    viewModel.TextRecognitionSelectionMode == TextRecognitionSelectionMode.Rectangle,
                    () => viewModel.TextRecognitionSelectionMode = TextRecognitionSelectionMode.Rectangle);
            }
            else
            {
                AddItem("切り出し", StartCropFromPreview);
                AddItem("枠線を追加", () => annotationEditor.Layer.AddFrameAt(new EsPoint(position.X, position.Y)));
                AddItem("吹き出しを追加", () => annotationEditor.Layer.AddBubbleAt(new EsPoint(position.X, position.Y)));
            }

            menu = new Border
            {
                Child = items,
                StyleName = AppStyles.MenuSurface,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(position.X, position.Y, 0, 0),
            };

            annotationAddMenu = menu;
            annotationAddMenuOpenedAt = Environment.TickCount64;
            host.Add(menu);
        }

        void CloseAnnotationMenu()
        {
            if (annotationAddMenu is { } open)
            {
                annotationAddMenu = null;
                host.Remove(open);
            }
        }

        // メニューの表示中に外側を押したら閉じる（開いた押下そのものでは閉じない）。
        // 押下は注釈レイヤーが受け取り、Press としてここへ届く。
        bool CloseAnnotationMenuOnOutsidePress()
        {
            if (annotationAddMenu is null)
            {
                return false;
            }

            if (Environment.TickCount64 - annotationAddMenuOpenedAt < 300)
            {
                return false;
            }

            CloseAnnotationMenu();
            return true;
        }
        // 注釈はプレビューの上へ重ねる（画像・影はプレビューが描く）。 ズーム・パンへ追従させる
        annotationEditor.Layer.ShowImage = false;
        annotation = annotationEditor;
        host.Children(annotationEditor);

        void SyncAnnotation()
        {
            // **画像の表示矩形を取り直す**: 画像を差し替えると縦横比が変わり、表示矩形も変わる。
            // 取り直さないと前の画像の矩形のまま注釈がずれる（実測 2026-11-20）。
            // 座標はズーム ビューから注釈レイヤーへ写す（内部の余白・枠の分のずれを吸収する）
            annotationEditor.Layer.ImageRectProvider = () => ResolveOverlayRect(
                cropView.ResolveImageRectViewport(), cropView, annotationEditor.Layer);

            var layer = annotationEditor.Layer;
            if (viewModel.PreviewImage is { } image)
            {
                layer.Source = image;
                layer.SourcePixelWidth = image.Size.Width;
                layer.SourcePixelHeight = image.Size.Height;
                layer.Document = layer.CreateDocument(image.Size.Width, image.Size.Height);
            }
            else
            {
                layer.Source = null;
                layer.Document = new AnnotationDocument(1, 1);
            }

            viewModel.HasPendingAnnotationSave = false;
        }

        SyncAnnotation();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.PreviewImage), StringComparison.Ordinal))
            {
                SyncAnnotation();
            }
        };

        annotationEditor.Layer.DocumentChanged += (_, _) => viewModel.HasPendingAnnotationSave = true;

        // プレビューのズーム・パンへ注釈を追従させる（out パラメーターはラムダ内で参照できないためローカルへコピーする）
        var cropForAnnotation = crop;
        void SyncAnnotationOverlay()
        {
            // **ズーム ビューの座標を注釈レイヤーの座標へ写す**: 2 つは同じ領域を覆うが、
            // 内部の余白・枠の分だけ原点がずれることがある。 写さないと注釈が画像の左上へ
            // ずれてはみ出す（実測 2026-11-21）。
            annotationEditor.Layer.ImageRectProvider = () => ResolveOverlayRect(
                cropForAnnotation.ResolveImageRectViewport(), cropForAnnotation, annotationEditor.Layer);
        }

        SyncAnnotationOverlay();
        cropForAnnotation.ZoomChanged += (_, _) => SyncAnnotationOverlay();
        cropForAnnotation.ViewportChanged += (_, _) => SyncAnnotationOverlay();

        // **寸法が変わったときも取り直す**: 画像の差し替えやウィンドウの大きさの変更では
        // ZoomChanged / ViewportChanged が出ない。 取り直さないと、前の画像の表示矩形のまま
        // 注釈がずれる（実測 2026-11-20: 縦長の画像で枠が画像の左・上へはみ出した）
        cropForAnnotation.SizeChanged += _ => SyncAnnotationOverlay();
        settings.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.ColorTextFormat), StringComparison.Ordinal))
            {
                annotationEditor.ColorTextFormat = settings.ColorTextFormat;
            }
            else if (string.Equals(e.PropertyName, nameof(Settings.AnnotationSelectionBorderColor), StringComparison.Ordinal))
            {
                ApplyAnnotationSelectionColor(settings, annotationEditor.Layer);
            }
            else if (AnnotationDraftSettings.IsSource(e.PropertyName))
            {
                ApplyAnnotationDraftSettings(settings, annotationEditor.Layer);
            }
        };

        // 画像の 4 辺・4 隅の影（幅・濃さは EsUtil の ThumbnailShadowPlan が単一所有する）。
        // 画像と同じ描画面へ先に描く（重ねると画像の端の混色の下地が背景になり、白い線として見える）
        cropView.SurroundRenderer = ShadowRenderer.Render;

        // テーマが変わったら下地色（テーマの背景色）を描き直す
        AppStyles.ThemeChanged += (_, _) => ApplyPreviewBackground(cropView);

        // マウス移動はヒットテスト対象の要素（ズームビュー）だけが受け取るため、ズームビューへ購読する
        // （祖先の CaptureSelectorControl へは移動イベントが届かない）。 ズームビューはプレビュー領域全体を占めるため、
        // 座標系は CaptureSelectorControl と一致する。
        // マウス操作はヒットテストされた要素から親へ伝わる（兄弟へは伝わらない）。 注釈レイヤーはヒットテストを
        // 透過するため、実際の宛先は注釈レイヤー・切り出しビューのいずれかになる。 どちらでも受け取れるよう、
        // 共通の親（プレビューと同じ座標系の host）で受ける。
        // 注釈の無い場所の操作は、注釈レイヤーが受け取ってここへ渡す（入力の所有者は注釈レイヤー）
        annotationEditor.Layer.PreviewGestureRequested += (_, e) => ForwardAnnotationGesture(e);
        // 追加メニューは画像の上（枠線・注釈を描く範囲）を右クリックしたときだけ出す
        // 追加メニューを出すかの判断（画像の内側か）は注釈レイヤーが行う（規則はコアが単一所有する）
        annotationEditor.Layer.AddMenuRequested += (_, e) =>
        {
            // 注釈レイヤーの座標を host の座標へ写す（重なりの余白・配置の違いでずれないようにする）
            var inHost = annotationEditor.Layer.TranslatePoint(new Point(e.X, e.Y), host);
            ShowAnnotationMenu(inHost);
        };

        // 注釈の無い場所の操作（パン・ズーム・ホバー・ダブルクリック）は、注釈レイヤーが受け取って
        // ここへ渡す（入力の所有者は注釈レイヤー。 座標系はプレビューと同じ）。
        void ForwardAnnotationGesture(AnnotationPreviewGestureEventArgs e)
        {
            // 追加メニューの表示中の押下は、閉じるだけにする（メニューの外を押したら消える）
            if (e.Gesture == AnnotationPreviewGesture.Press && CloseAnnotationMenuOnOutsidePress())
            {
                return;
            }

            // 外観フライアウトは独立したウィンドウなので、外側の押下でウィンドウが非アクティブになって閉じる
            var point = new EsPoint(e.X, e.Y);

            // 文字認識の結果を表示している間は、文字の上のドラッグを選択に使う（文字の無い場所は従来どおりパン）
            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.DragStart when TryBeginTextSelection(point):
                    return;
                case AnnotationPreviewGesture.DragMove when isSelectingText:
                    ExtendTextSelection(point);
                    return;
                case AnnotationPreviewGesture.DragEnd when isSelectingText:
                    isSelectingText = false;
                    return;
                case AnnotationPreviewGesture.DoubleClick when TrySelectTextWord(point):
                    return;
                case AnnotationPreviewGesture.DoubleClick when cropSession is { IsCropping: false }
                    && viewModel.HasPreviewImage
                    && cropView.ResolveImageRectViewport().Contains(point):
                    StartCropFromPreview();
                    return;
            }

            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.DragStart:
                    cropView.BeginPan(point);
                    break;
                case AnnotationPreviewGesture.DragMove:
                    cropView.PanTo(point);
                    break;
                case AnnotationPreviewGesture.DragEnd:
                    cropView.EndPan();
                    break;
                case AnnotationPreviewGesture.Wheel:
                    var panAxis = e.IsShiftDown ? EsAxis.X : EsAxis.Y;
                    var zoomDirection = e.IsControlDown
                        ? (e.WheelDelta > 0 ? ZoomDirection.In : ZoomDirection.Out)
                        : (ZoomDirection?)null;
                    if (e.IsShiftDown)
                    {
                        zoomDirection = null;
                    }
                    cropView.ForwardWheel(
                        new Vector(0, e.WheelDelta), panAxis, zoomDirection, point);
                    break;
                case AnnotationPreviewGesture.Hover:
                    HandleHover(point.X, point.Y);
                    break;
                case AnnotationPreviewGesture.Leave:
                    viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
                    break;
            }
        }

        void HandleHover(double x, double y)
        {
            var point = new EsPoint(x, y);
            UpdatePointerText(viewModel, cropView, point);
        }
        // 中央寄せを変えたときにプレビューへ即時反映する
        settings.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.CenterAlign), StringComparison.Ordinal))
            {
                cropView.CenterAlign = settings.CenterAlign;
            }
        };

        // 撮影・切り出しの Facade。 撮影と切り出しの排他（同時に 1 つだけ）とセッションの寿命を単一所有する。
        // 撮影に必要なサービス（キャプチャ・要素検出・ウィンドウ操作）の生成は Facade が担う（ホストは組み立てない）。
        // ログは Facade 自身のカテゴリで記録する（ページのログと混ざらないようにする）
        captureSession = new CaptureSessionControl(
            CaptureSettingsMapper.From(settings, ResolveRenderScaling(cropView)),
            AppLog.CreateLogger(nameof(CaptureSessionControl)));
        cropSession = captureSession;
        ApplyCaptureSource(captureSession, settings);

        // 設定変更を Facade へ即時反映する（部分更新・検証・同値スキップ・適用ログはコアが単一所有する）。
        // ページは 1 度だけ生成されるため、購読しないと設定画面での変更が切り出し・撮影へ届かない。
        // 検証（範囲外の値）で例外になっても UI を壊さないよう例外保護付きで行う（Avalonia 版と同じ扱い）。
        // out パラメーターはラムダ内で参照できないため、ローカル変数へコピーして使う
        var session = captureSession;
        settings.PropertyChanged += (_, e) =>
        {
            try
            {
                session.AppearanceSettings = CaptureSettingsMapper.From(
                    settings, ResolveRenderScaling(cropView));
                ApplyCaptureSource(session, settings);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                s_logger.LogSettingsApplyError(ex, e.PropertyName ?? string.Empty);
            }
        };
        // ── プレビューは画像エリアの全面を使う（文字認識の結果は画像へ重ねて描く）──
        var previewHost = new Grid().Columns("*").Rows("*");
        previewHost.Add(host.Column(0));
        return previewHost;
    }

    /// <summary>保存済みの注釈ファイルを開く（元画像と注釈を読み直す）。</summary>
    /// <param name="annotation">注釈の編集コントロール。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="saveFolder">既定のフォルダ（保存フォルダ）。</param>
    /// <returns>開く処理の非同期タスク。</returns>
    /// <remarks>
    /// <b>元画像も読み直す</b>: 注釈は元画像に属するため、注釈だけを差し替えると別の画像の注釈になる。<br/>
    /// <b>元画像が見つからない場合は開かない</b>: 注釈だけを開いても表示できないため、理由を利用者へ伝える。
    /// </remarks>
    private static Task OpenAnnotationsAsync(AnnotationEditorPanel annotation, MainViewModel viewModel, string saveFolder)
    {
        var dialog = Application.Current?.PlatformServices.FileDialog;
        if (dialog is null)
        {
            return Task.CompletedTask;
        }

        var selected = dialog.OpenFile(new OpenFileDialogOptions
        {
            // ネイティブのダイアログはオーナー未指定だと既定のフォルダを無視することがある
            Owner = Application.Current?.MainWindow,
            PreferNative = true,
            Title = "注釈を開く",
            InitialDirectory = Directory.Exists(saveFolder) ? saveFolder : null,
            Filters =
            [
                new FileFilter("注釈ファイル (*.annotations.json)", ["*.annotations.json"]),
                new FileFilter("すべてのファイル (*.*)", ["*.*"]),
            ],
        });

        if (selected is not { Length: > 0 } || selected[0] is not { Length: > 0 } documentPath)
        {
            return Task.CompletedTask;
        }

        try
        {
            var document = annotation.Layer.LoadDocument(documentPath);
            var imagePath = AnnotationCore.ResolveImagePath(documentPath, document);
            if (imagePath is null)
            {
                viewModel.StatusMessage = "注釈に対応する元画像が見つかりません。";
                return Task.CompletedTask;
            }

            using (var bitmap = EsUtil.Platform.Core.Imaging.EsBitmap.Load(imagePath))
            {
                viewModel.SetPreviewImage(bitmap);
            }

            annotation.Layer.Document = document;
            viewModel.MarkImageSaved(imagePath);
            viewModel.StatusMessage = "注釈を開きました。";
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogAnnotationOpenError(ex, documentPath);
            viewModel.StatusMessage = "注釈ファイルを開けませんでした。";
        }

        return Task.CompletedTask;
    }

    /// <summary>注釈の付随ファイル（<c>*.annotations.json</c> / <c>*.annotated.*</c>）を書き出す。</summary>
    /// <param name="annotation">注釈エディター。</param>
    /// <param name="imagePath">保存した画像のパス（付随ファイルの名前の基になる）。</param>
    /// <returns>書き出しの非同期処理。</returns>
    /// <remarks>
    /// 注釈が無いときは既存の付随ファイルを消す（画像だけの状態と一致させる）。 判断はコアが単一所有する
    /// （<see cref="AnnotationCore.SaveOrRemoveCompanionFiles"/>）。 本メソッドは合成画像の描画だけを持つ。
    /// </remarks>
    private static Task SaveAnnotationFilesAsync(AnnotationEditorPanel annotation, string imagePath)
    {
        annotation.Layer.SaveOrRemoveCompanionFiles(imagePath, annotation.Layer.Document, () =>
        {
            using var composed = annotation.Layer.RenderComposedImage();
            composed?.Save(AnnotationCore.GetComposedPath(imagePath));
        });
        return Task.CompletedTask;
    }

    /// <summary>画面の取得方式と枠の設定を撮影セッションへ反映する。</summary>
    /// <param name="session">撮影セッション。</param>
    /// <param name="settings">アプリ設定。</param>
    /// <remarks>使える方式かどうかの判定は撮影セッション（<c>CaptureServiceFactory</c>）が行う。</remarks>
    private static void ApplyCaptureSource(CaptureSessionControl session, Settings settings)
    {
        session.CaptureMethod = CaptureSettingsMapper.ToCaptureMethod(settings);
        session.ShouldHideCaptureBorder = settings.HideCaptureBorder;
    }

    /// <summary>プレビューを表示している画面の描画倍率を求める（100% = 1.0）。</summary>
    /// <param name="element">倍率を求める要素（表示中の画面の DPI を使う）。</param>
    /// <returns>描画倍率。 取得できない場合は基準値（1.0）。</returns>
    /// <remarks>
    /// <b>要素の DPI を使う理由</b>: 座標 (0, 0) のモニターの倍率で固定すると、ウィンドウを別の倍率の
    /// モニターへ移したときにルーペの拡大・サイズラベルの表示倍率が実際と食い違う（ルーペの拡大画像が
    /// 実際と違う大きさで見える。 実測 2026-10-24）。
    /// </remarks>
    private static double ResolveRenderScaling(FrameworkElement element)
        => DpiScaler.NormalizeScaling(DpiScaler.ToScaling(element.GetDpi()));
    /// <summary>元に戻す（注釈の履歴を先に戻し、尽きたら画像の履歴を戻す）。</summary>
    /// <param name="annotation">注釈の編集コントロール（履歴の保持者）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（画像の履歴の所有者）。</param>
    /// <remarks>
    /// <b>1 つの Ctrl+Z で連続して戻せる</b>ように、注釈の履歴を先に扱う（注釈は画像に属する）。
    /// 注釈の履歴は注釈コントロール（EsUtil）が保持し、画像の複製を持たない（履歴を軽く保つ）。
    /// </remarks>
    private static void UndoEdit(AnnotationEditorPanel annotation, AppServices services)
    {
        if (annotation.Layer.CanUndo && annotation.Layer.TryUndo())
        {
            return;
        }

        EditHistory.Undo(services.Main, services.UndoHistory);
    }

    /// <summary>やり直す（注釈の履歴を先に戻し、尽きたら画像の履歴を戻す）。</summary>
    /// <param name="annotation">注釈の編集コントロール（履歴の保持者）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（画像の履歴の所有者）。</param>
    private static void RedoEdit(AnnotationEditorPanel annotation, AppServices services)
    {
        if (annotation.Layer.CanRedo && annotation.Layer.TryRedo())
        {
            return;
        }

        EditHistory.Redo(services.Main, services.UndoHistory);
    }

    /// <summary>撮影結果をプレビューへ反映する（CaptureCompleted イベントのハンドラ）。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（履歴の所有者）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（画像の所有者）。</param>
    /// <param name="e">撮影結果。 キャンセル時は結果が空。</param>
    /// <remarks>
    /// 1. 撮影前に表示していた画像を Undo 履歴へ積む（撮影前の状態へ戻せるようにする）。<br/>
    /// 2. 撮影結果をプレビューへ設定する（所有権は ViewModel へ移る）。<br/>
    /// 3. 結果（サイズ）をステータスへ通知する。<br/>
    /// キャンセル時は何もしない（プレビュー・Undo・ステータスとも変更しない）。
    /// </remarks>
    private static void ApplyCaptureResult(AppServices services, MainViewModel viewModel, CaptureCompletedEventArgs e)
    {
        if (e.Result?.Image is not { } captured)
        {
            return;
        }

        services.UndoHistory.Push(viewModel.PreviewImage);
        viewModel.SetPreviewImage(captured);
        // 通知の文言はコアが単一所有する（キャプチャ結果は画像の差し替えより後に通知する）
        viewModel.StatusMessage = StatusMessages.CaptureCompleted(captured.Width, captured.Height);

        // 撮影した画像をクリップボードへコピーする（結果をすぐ他のアプリへ貼れるようにする）
        _ = viewModel.CopyResultToClipboardAsync();
    }

    /// <summary>切り出しの開始・確定・キャンセルを 1 つの操作で切り替える（ボタン・キー・メニュー共通）。</summary>
    /// <param name="captureSession">撮影・切り出しの Facade。</param>
    /// <param name="cropView">切り出しを行う複合コントロール（表示中の画像が切り出しの対象）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（切り出しの適用先）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（履歴の所有者）。</param>
    /// <param name="annotation">注釈の編集コントロール（切り出し中は隠す）。</param>
    /// <remarks>
    /// どの操作を行うかの判断はコア（<c>CropSessionActions.Resolve</c>）が単一所有する<br/>
    /// （未開始なら開始 / 選択済みなら確定 / 未選択ならキャンセル）。 Avalonia 版の切り出しボタンと同じ規則を使う。
    /// </remarks>
    private static void ToggleCropSession(
        CaptureSessionControl captureSession, CaptureSelectorControl cropView, MainViewModel viewModel, AppServices services,
        AnnotationEditorPanel annotation)
    {
        switch (captureSession.ResolveCropAction())
        {
            case CropSessionAction.Start:
                _ = StartCropSessionAsync(captureSession, cropView, viewModel, services, annotation);
                break;
            case CropSessionAction.Confirm:
                // 開始済み・矩形あり → 現在の選択矩形で確定（既に待機しているタスクが完了する）
                captureSession.Confirm();
                break;
            default:
                // 開始済み・矩形なし → キャンセル（矩形選択前に操作した場合の抜け道）
                if (captureSession.IsCropping)
                {
                    captureSession.Cancel();
                }

                break;
        }
    }

    /// <summary>切り出しセッションを開始し、確定した範囲で画像を切り出す。</summary>
    /// <param name="captureSession">撮影・切り出しの Facade。</param>
    /// <param name="cropView">切り出しを行う複合コントロール（表示中の画像が切り出しの対象）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（切り出しの適用先）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（履歴の所有者）。</param>
    /// <param name="annotation">注釈の編集コントロール（切り出し中は隠す）。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>
    /// 切り出しの対象画像は表示中の画像（<see cref="CaptureSelectorControl.Source"/>）から解決されるため、画像を別引数で渡さない。<br/>
    /// 確定（Enter / ダブルクリック / 確定操作）で切り出し範囲（コア型）、キャンセルで 0x0 の空矩形が返る。<br/>
    /// 開始できなかった場合（他のセッションが実行中）は結果 null が即時返る（無駄な待機をしない）。
    /// </remarks>
    private static async Task StartCropSessionAsync(
        CaptureSessionControl captureSession, CaptureSelectorControl cropView, MainViewModel viewModel, AppServices services,
        AnnotationEditorPanel annotation)
    {
        if (Application.Current?.MainWindow is not { } hostWindow)
        {
            return;
        }

        // 切り出し中は注釈を隠す（注釈が切り出し範囲の選択を妨げないようにする）
        annotation.IsVisible = false;
        EsRectInt? bounds;
        try
        {
            bounds = await captureSession.StartCropAsync(cropView, hostWindow).ConfigureAwait(true);
        }
        finally
        {
            annotation.IsVisible = true;
        }

        // 確定時のみ切り出す（開始できなかった場合は null、キャンセルは空の矩形。
        // 空の判定はコアの契約（EsRectInt.IsEmpty）が単一所有する）
        if (bounds is not { } rect || rect.IsEmpty)
        {
            return;
        }

        // 切り出し前の画像へ戻せるように履歴へ積む（画像の差し替えは ViewModel が単一所有する）
        if (viewModel.PreviewImage is { } source)
        {
            services.UndoHistory.Push(source);
        }

        viewModel.CropPreviewCommand.Execute(rect);
    }

    /// <summary>マウスポインタ位置の対象座標（画像ピクセル）をステータスバーへ表示する。</summary>
    /// <param name="viewModel">アプリのメイン ViewModel（表示文字列の保持元）。</param>
    /// <param name="view">プレビュー（座標変換と画像矩形の取得元）。</param>
    /// <param name="cursorDip">カーソル位置（プレビューのローカル DIP）。 null の場合は "-" を表示する。</param>
    /// <remarks>
    /// 1. 画像が無い・カーソルが無い場合は "-" を表示する。<br/>
    /// 2. カーソルが画像の表示矩形の外にある場合は "-" を表示する（画像外の余白を座標として扱わない）。<br/>
    /// 3. 表示座標を対象座標（元画像ピクセル）へ変換し、画像の範囲内へクランプして表示する。
    /// </remarks>
    private static void UpdatePointerText(
        MainViewModel viewModel,
        EsUtil.SaveEvidence.Parts.CaptureSelector.MewUI.CaptureSelectorControl view,
        EsPoint? cursorDip)
    {
        if (viewModel.PreviewImage is not { } image || cursorDip is not { } position)
        {
            viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            return;
        }

        // 画像の表示矩形（ビューポート座標）で内外を判定する
        var imageRect = view.ResolveImageRectViewport();
        var x = position.X - imageRect.X;
        var y = position.Y - imageRect.Y;

        if (x < 0 || y < 0 || x >= imageRect.Width || y >= imageRect.Height)
        {
            viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            return;
        }

        var content = view.ClientToSource(position);
        viewModel.PointerDisplayText = StatusBarTexts.FormatPointer(
            (int)Math.Clamp(content.X, 0, image.Width - 1), (int)Math.Clamp(content.Y, 0, image.Height - 1));
    }

    /// <summary>注釈の選択枠の色を設定から反映する。</summary>
    /// <param name="settings">アプリ設定。</param>
    /// <param name="layer">注釈レイヤー。</param>
    /// <remarks>
    /// <b>既存の注釈にも適用する</b>: 新規作成の既定値ではなく、レイヤーが 1 つだけ持つ表示の設定である
    /// （ハンドルの色は変えない）。 文字列の解釈は <see cref="AnnotationSelectionColor"/> が単一所有する。
    /// </remarks>
    private static void ApplyAnnotationSelectionColor(Settings settings, AnnotationLayerControl layer)
        => layer.SelectionAppearance = layer.SelectionAppearance with
        {
            BorderColor = AnnotationSelectionColor.Resolve(settings.AnnotationSelectionBorderColor),
        };

    /// <summary>新規作成する注釈の既定値を設定から反映する（既存の注釈は変わらない）。</summary>
    /// <param name="settings">アプリ設定。</param>
    /// <param name="layer">注釈レイヤー。</param>
    /// <remarks>設定の項目から既定値への対応付けは <see cref="AnnotationDraftSettings"/> が単一所有する。</remarks>
    private static void ApplyAnnotationDraftSettings(Settings settings, AnnotationLayerControl layer)
        => layer.DraftDefaults = AnnotationDraftSettings.Resolve(settings);

    /// <summary>画像の表示矩形を、注釈レイヤーの座標へ写す。</summary>
    /// <param name="rect">ズーム ビューの座標での画像の表示矩形。</param>
    /// <param name="view">ズーム ビュー。</param>
    /// <param name="target">写す先（注釈レイヤー）。</param>
    /// <returns>注釈レイヤーの座標での画像の表示矩形。</returns>
    /// <remarks>
    /// <b>同じ視覚ツリーに無い場合はそのまま返す</b>: 生成の途中ではまだ重なっていないため
    /// <c>TranslatePoint</c> が例外になる（実測 2026-11-21）。 その場合も矩形そのものは正しいので
    /// そのまま使う（重なった後の再計算で直る）。
    /// </remarks>
    private static EsRect ResolveOverlayRect(
        EsRect rect,
        EsUtil.SaveEvidence.Parts.CaptureSelector.MewUI.CaptureSelectorControl view,
        AnnotationLayerControl target)
    {
        // **MewUI の Bounds はウィンドウの絶対座標**である（親からの相対ではない）。 したがって
        // 差を取るだけで写せる。 <c>TranslatePoint</c> は対象が同じ視覚ツリーに無い場合に変換せず
        // 元の値を返すことがあり、注釈が画像からずれる（実測 2026-11-21: 右上方向へずれた）。
        var offsetX = view.Bounds.X - target.Bounds.X;
        var offsetY = view.Bounds.Y - target.Bounds.Y;
        return new EsRect(rect.X + offsetX, rect.Y + offsetY, rect.Width, rect.Height);
    }

    /// <summary>注釈の色選択のタブを標準の「代表」と「Picker」だけにする。</summary>
    /// <param name="selector">構成する色選択。</param>
    private static void ConfigureAnnotationColorSelectorTabs(ColorSelectorControl selector)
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

    /// <summary>プレビューの下地色（画像領域の背景色）を反映する。</summary>
    /// <param name="cropView">対象のクロップビュー。</param>
    /// <remarks>
    /// 画像が無い部分（ペーストボード）はこの色の単色になる（市松模様は描かない）。<br/>
    /// 色は <see cref="AppStyles.CurrentImageAreaBackground"/>（実体は <see cref="AppPalette"/>（App.Core））が単一所有する。
    /// </remarks>
    private static void ApplyPreviewBackground(CaptureSelectorControl cropView)
    {
        var background = AppStyles.CurrentImageAreaBackground;

        // 下地は画像領域の背景色（S / R / G / B の並びは設定の #AARRGGBB と同じ）
        // Fit は影も含めて収める（画像の周囲に影を描くため、その分だけ内側へ収めた大きさで計算する）
        cropView.Appearance = ZoomViewAppearance.Default with
        {
            BackgroundColor = System.Drawing.Color.FromArgb(background.A, background.R, background.G, background.B),
            FitInset = ThumbnailShadowPlan.Default.BlurRadius,
        };
    }

}
