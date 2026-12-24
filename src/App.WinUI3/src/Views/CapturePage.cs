using System.ComponentModel;
using EsUtil.Platform.Core.Capture;
using EsUtil.Feature.Thumbnail;
using AnnotationCore = EsUtil.Feature.Annotation.AnnotationCore;
using EsUtil.Feature.ZoomView;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core;
using EsUtil.SaveEvidence.App.Core.Icons;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Feature.TextRecognition;
using EsUtil.SaveEvidence.App.WinUI3.Icons;
using EsUtil.SaveEvidence.App.WinUI3.Logging;
using EsUtil.SaveEvidence.App.WinUI3.Services;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;
using EsUtil.SaveEvidence.Parts.CaptureSelector.WinUI3;
using EsUtil.SaveEvidence.Parts.CaptureSelector.WinUI3.Session;
using EsUtil.Ui.WinUI3.TextRecognition;
using EsUtil.Ui.WinUI3.Annotation;
using EsUtil.Ui.WinUI3.ColorSelector;
using EsUtil.Ui.WinUI3.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using DrawingColor = System.Drawing.Color;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace EsUtil.SaveEvidence.App.WinUI3.Views;

/// <summary>キャプチャ ページ（WinUI 3 版）。</summary>
/// <remarks>
/// プレビュー（ズーム・パン・矩形オーバーレイ）・ルーペ（カーソル追従）・切り出し・撮影・履歴操作を担う。<br/>
/// 書き出し形式の判定と保存はコアの実装（<c>IImageWriter</c>）が担い、撮影は <see cref="CaptureFlow"/>、<br/>
/// 切り出しは <see cref="CaptureSessionControl"/>（撮影セッション）、履歴は <see cref="EditHistory"/> へ委譲する。<br/>
/// <br/>
/// <b>構成</b>: 3 行（ツールバー / プレビュー / ステータス バー）。 プレビューは残余の全体を占める。<br/>
/// <b>撮影結果の反映</b>: 撮影セッションの <c>CaptureCompleted</c>（同期）で Undo 退避とプレビューの<br/>
/// 差し替えを行う（画像変更の唯一の経路）。
/// </remarks>
internal static class CapturePage
{
    /// <summary>ロガー（設定の反映など、ホスト固有の失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(CapturePage));

    /// <summary>表示中の注釈の追加メニュー（外側のクリックで閉じるために保持する）。</summary>
    private static FrameworkElement? s_annotationAddMenu;

    /// <summary>追加メニューを開いた時刻（開いた押下で閉じないための猶予に使う）。</summary>
    private static long s_annotationAddMenuOpenedAt;

    /// <summary>追加メニューを開いた押下を、外側の押下と見なさない猶予（ミリ秒）。</summary>
    private const long OutsidePressGraceMs = 300;

    /// <summary>ズーム スライダの最小値（%）。</summary>
    private const double ZoomSliderMinimum = 10;

    /// <summary>ズーム スライダの最大値（%）。</summary>
    private const double ZoomSliderMaximum = 500;

    /// <summary>ファイル名テンプレートの最小幅（DIP）。 Avalonia 版と同じ値。</summary>
    private const double TemplateMinWidth = 100;

    /// <summary>ファイル名テンプレートの幅に足す左右の余白（DIP・枠とカーソル分）。 Avalonia 版と同じ値。</summary>
    private const double TemplateHorizontalPadding = 24;

    /// <summary>ステータスの通知メッセージの色。</summary>
    private static readonly Color s_announceColor = DrawingColor.FromArgb(255, 0, 122, 204).ToWinUIColor();

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <param name="window">オーナー ウィンドウ（撮影と切り出しの実行に使う）。</param>
    /// <returns>ページの内容。</returns>
    /// <remarks>
    /// 1. 3 行の Grid（ツールバー / プレビュー / ステータス）を組み立てる。<br/>
    /// 2. 各コマンドはメイン ViewModel へ直接接続する（撮影は <see cref="CaptureFlow"/>、切り出しは撮影セッション、<br/>
    ///    履歴は <see cref="EditHistory"/> へ委譲する）。<br/>
    /// 3. 表示のたびの更新は不要（変更通知の購読で追従する）。
    /// </remarks>
    public static PageContent Build(AppServices services, MainWindow window)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(window);

        var viewModel = services.Main;
        var settings = services.Settings.Current;
        var preview = BuildPreview(
            services, window,
            out var cropView,
            out var captureSession,
            out var annotation,
            out var textOverlay);

        // 注釈の付随ファイル（*.annotations.json / *.annotated.*）の書き出しは UI が担う（コアは順序と可否だけを決める）
        viewModel.SaveCompanionFilesAsync = path => SaveAnnotationFilesAsync(annotation, path);

        // グローバル ホットキーからの開始経路も同じ撮影セッションを通す（撮影と切り出しの排他を 1 箇所で効かせる）
        viewModel.StartSelectionMode = type => CaptureFlow.Start(type, window, captureSession);

        void ToggleCrop()
            => ToggleCropSession(captureSession, cropView, viewModel, services, annotation, textOverlay);

        // 注釈モードの間は切り出しビューを隠す（入力の取り合いを避ける）
        // 撮影結果の反映（Undo 退避・プレビュー差し替え・ステータス通知）
        captureSession.CaptureCompleted += (_, e) => ApplyCaptureResult(services, viewModel, e);

        var synchronizingZoom = false;
        Slider? zoomSlider = null;

        // 幅は「pt: 8888, 8888」「size: 8888 x 8888」+「W」をステータス バーの文字で測って決める
        // （基準の文字列と規則は StatusBarMetrics が単一所有する）
        // TextBlock は文字の左右に内部余白を足さない（推奨幅 = 送り幅）ため、幅はそのまま使える
        var statusFieldWidths = StatusBarMetrics.ResolveFieldWidths(
            text => MeasureStatusText(text, AppStyles.StatusFontSize));

        // 幅には右側の「W」の空きが含まれる（規則は StatusBarMetrics が単一所有する）
        var zoomText = CreateLabel(viewModel.ZoomDisplayText, AppStyles.StatusFontSize);
        var pointerText = CreateLabel(viewModel.PointerDisplayText, AppStyles.StatusFontSize);
        // 幅 = 基準の文字列 + 「W」（規則は StatusBarMetrics が単一所有する）。 文字は左寄せ
        pointerText.Width = statusFieldWidths.Position;
        pointerText.TextAlignment = TextAlignment.Left;
        var imageSizeText = CreateLabel(viewModel.ImageSizeDisplayText, AppStyles.StatusFontSize);
        imageSizeText.Width = statusFieldWidths.ImageSize;
        imageSizeText.TextAlignment = TextAlignment.Left;
        var savedFileNameText = CreateLabel(viewModel.SavedFileName, AppStyles.StatusFontSize);
        var messageText = CreateLabel(viewModel.StatusMessage, AppStyles.StatusFontSize);
        messageText.Foreground = new SolidColorBrush(s_announceColor);

        var zoomOut = CreateIconButton("ic_fluent_subtract_circle_24_regular.svg", "ズームアウト", cropView.ZoomOut, AppStyles.StatusIconSize);
        var zoomIn = CreateIconButton("ic_fluent_add_circle_24_regular.svg", "ズームイン", cropView.ZoomIn, AppStyles.StatusIconSize);

        var fit = CreateTextButton("Fit", "ウィンドウに合わせて表示（Fit）", cropView.ZoomFit);
        var zoomPercent = CreateTextButton("100%", "クリックで拡大率を選択", null);
        zoomPercent.MinWidth = 56;
        zoomPercent.Content = zoomText;
        zoomPercent.Flyout = BuildZoomMenu(cropView);

        zoomSlider = new Slider
        {
            Minimum = ZoomSliderMinimum,
            Maximum = ZoomSliderMaximum,
            Width = 120,
            Height = AppStyles.StatusSliderHeight,
            Value = cropView.ZoomPercent,
            VerticalAlignment = VerticalAlignment.Center,
        };
        zoomSlider.ValueChanged += (_, e) =>
        {
            // スライダ → ズームの同期中はループを防ぐため無視する
            if (!synchronizingZoom)
            {
                cropView.ZoomPercent = e.NewValue;
            }
        };

        var toolbar = BuildToolbar(services, viewModel, ToggleCrop, captureSession, annotation, window);
        var statusLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        statusLeft.Children.Add(pointerText);
        statusLeft.Children.Add(imageSizeText);

        // ファイル名と通知の間は全角 1 文字分の空きにする（幅は App.Core が単一所有する）
        var nameAndMessage = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        nameAndMessage.Children.Add(savedFileNameText);
        nameAndMessage.Children.Add(new Border { Width = StatusBarMetrics.NameMessageGapWidth });
        nameAndMessage.Children.Add(messageText);
        statusLeft.Children.Add(nameAndMessage);

        var statusRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        statusRight.Children.Add(zoomOut);
        statusRight.Children.Add(zoomSlider);
        statusRight.Children.Add(zoomIn);
        statusRight.Children.Add(fit);
        statusRight.Children.Add(zoomPercent);

        var statusGrid = new Grid
        {
            // 行の高さを中身（スライダ 24）より少しだけ広げ、左右の要素を垂直方向中央へ置く
            Height = AppStyles.StatusBarRowHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(AppStyles.StatusPaddingX, 0, AppStyles.StatusPaddingX, 0),
        };
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(statusLeft, 0);
        Grid.SetColumn(statusRight, 1);
        statusGrid.Children.Add(statusLeft);
        statusGrid.Children.Add(statusRight);

        var page = new Grid();
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(toolbar, 0);
        Grid.SetRow(preview, 1);
        Grid.SetRow(statusGrid, 2);
        page.Children.Add(toolbar);
        page.Children.Add(preview);
        page.Children.Add(statusGrid);

        // ズーム率と可否の表示をコントロールの通知へ追従させる
        cropView.ZoomChanged += (_, e) =>
        {
            zoomText.Text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{e.ZoomPercent:0}%");
            zoomIn.IsEnabled = cropView.CanZoomIn;
            zoomOut.IsEnabled = cropView.CanZoomOut;

            if (!synchronizingZoom)
            {
                synchronizingZoom = true;
                zoomSlider.Value = cropView.ZoomPercent;
                synchronizingZoom = false;
            }
        };
        zoomIn.IsEnabled = cropView.CanZoomIn;
        zoomOut.IsEnabled = cropView.CanZoomOut;

        SubscribeViewModel(viewModel, settings, cropView, savedFileNameText, messageText, imageSizeText, pointerText, zoomText);

        // 注釈の本文を編集中は、本文のコピー・切り取り・貼り付けを優先する。
        // 編集中のフォーカスはテンプレートのテキスト ボックスに残るため、フォーカスより先に届く
        // プレビュー（トンネル）のキー入力で振り分ける。
        page.PreviewKeyDown += (_, args) =>
        {
            if (!IsControlDown() || annotation is not { IsEditing: true })
            {
                return;
            }

            switch (args.Key)
            {
                case VirtualKey.C:
                    _ = annotation.TryCopyAsync();
                    args.Handled = true;
                    return;
                case VirtualKey.X:
                    _ = annotation.TryCutAsync();
                    args.Handled = true;
                    return;
                case VirtualKey.V:
                    _ = annotation.PasteAsync();
                    args.Handled = true;
                    return;
            }
        };

        page.AddHandler(
            UIElement.KeyDownEvent,
            new Microsoft.UI.Xaml.Input.KeyEventHandler((_, args) =>
            {
                if (!captureSession.IsCropping)
                {
                    return;
                }

                if (ResolveCropSessionKeyAction(args.Key) is not { } cropKeyAction)
                {
                    return;
                }

                switch (cropKeyAction)
                {
                    case CropSessionAction.Confirm:
                        captureSession.Confirm();
                        break;
                    case CropSessionAction.Cancel:
                        captureSession.Cancel();
                        break;
                }

                args.Handled = true;
            }),
            handledEventsToo: true);

        return new PageContent(page, OnKeyDown: args =>
        {
            if (captureSession.IsCropping)
            {
                if (ResolveCropSessionKeyAction(args.Key) is { } cropKeyAction)
                {
                    switch (cropKeyAction)
                    {
                        case CropSessionAction.Confirm:
                            captureSession.Confirm();
                            break;
                        case CropSessionAction.Cancel:
                            captureSession.Cancel();
                            break;
                    }

                    args.Handled = true;
                    return;
                }
            }

            if (!IsControlDown())
            {
                return;
            }

            // 注釈の本文の入力中は、元に戻す・やり直すを入力欄（本文）の標準の動作へ任せる
            // （ここで受け取るとアプリの履歴が動き、本文の入力を戻せない）
            if (annotation is { IsEditing: true } && args.Key is VirtualKey.Z or VirtualKey.Y)
            {
                return;
            }

            switch (args.Key)
            {
                // 保存（文字編集のショートカットではないため、テンプレート入力中でも行う。
                // コピー・貼り付けは、注釈の本文を編集中でなければアプリの操作として扱う）
                case VirtualKey.S:
                    _ = viewModel.SaveImageAsync();
                    args.Handled = true;
                    return;
                case VirtualKey.Z:
                    UndoEdit(annotation, services);
                    args.Handled = true;
                    return;
                case VirtualKey.Y:
                    RedoEdit(annotation, services);
                    args.Handled = true;
                    return;
                // 文字認識の結果があるときは、選択した文字（未選択なら全体）をコピーする
                case VirtualKey.C when viewModel.HasTextRecognition:
                    _ = viewModel.CopyRecognizedTextAsync();
                    args.Handled = true;
                    return;
                case VirtualKey.C:
                    _ = viewModel.CopyToClipboardAsync();
                    args.Handled = true;
                    return;
                case VirtualKey.V:
                    _ = PasteAsync(services);
                    args.Handled = true;
                    return;
                // 切り出しの開始・確定・キャンセルを Ctrl+R でも操作できるようにする
                case VirtualKey.R:
                    ToggleCrop();
                    args.Handled = true;
                    return;
            }
        });
    }

    /// <summary>元に戻す（注釈の履歴を先に戻し、尽きたら画像の履歴を戻す）。</summary>
    /// <param name="annotation">注釈の編集コントロール（履歴の保持者）。</param>
    /// <param name="services">アプリ全体で共有するコア オブジェクト（画像の履歴の所有者）。</param>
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
    /// <param name="services">アプリ全体で共有するコア オブジェクト（画像の履歴の所有者）。</param>
    private static void RedoEdit(AnnotationEditorPanel annotation, AppServices services)
    {
        if (annotation.Layer.CanRedo && annotation.Layer.TryRedo())
        {
            return;
        }

        EditHistory.Redo(services.Main, services.UndoHistory);
    }

    /// <summary>ツールバーを組み立てる。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="toggleCrop">切り出しの開始・確定・キャンセルを行う窓口。</param>
    /// <param name="captureSession">撮影・切り出しの撮影セッション。</param>
    /// <param name="annotation">注釈の編集コントロール（ツールバーのトグルと操作から使う）。</param>
    /// <param name="window">ダイアログのオーナー ウィンドウ。</param>
    /// <returns>組み立てたツールバー。</returns>
    /// <remarks>
    /// 左端にメニュー（☰）、続いてファイル名テンプレート、右側にコマンドのボタンを並べる。<br/>
    /// 幅が足りない場合は横スクロールで到達できるようにする。
    /// </remarks>
    private static FrameworkElement BuildToolbar(
        AppServices services,
        MainViewModel viewModel,
        Action toggleCrop,
        CaptureSessionControl captureSession,
        AnnotationEditorPanel annotation,
        MainWindow window)
    {
        var items = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var menuButton = CreateMenuButton(services, viewModel, toggleCrop, captureSession, annotation, window);
        items.Children.Add(menuButton);
        items.Children.Add(AppStyles.CreateToolbarSeparator());

        var templateBox = new TextBox
        {
            Text = viewModel.FileNameTemplateText,
            FontSize = AppStyles.ToolbarFontSize,
            MinWidth = TemplateMinWidth,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1),
        };
        // ツールチップの文言はコアが単一所有する（4 UI 版で同じ説明を出す）
        ToolTipService.SetToolTip(templateBox, FileNameTemplate.BuildHelpText());
        templateBox.TextChanged += (_, _) => viewModel.FileNameTemplateText = templateBox.Text;
        items.Children.Add(templateBox);

        var save = CreateIconButton(CaptureIconFiles.Save, "画像を保存", () => _ = viewModel.SaveImageAsync(), AppStyles.ToolbarIconSize, out var saveIcon);
        var screen = CreateIconButton(
            CaptureIconFiles.ScreenSelect, "スクリーン選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.ScreenSelect, AppContext(), captureSession), AppStyles.ToolbarIconSize);
        var windowSelect = CreateIconButton(
            CaptureIconFiles.WindowSelect, "ウィンドウ選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.WindowSelect, AppContext(), captureSession), AppStyles.ToolbarIconSize);
        var area = CreateIconButton(
            CaptureIconFiles.AreaSelect, "領域選択キャプチャ",
            () => CaptureFlow.Start(CaptureType.AreaSelect, AppContext(), captureSession), AppStyles.ToolbarIconSize);
        var crop = CreateIconButton(CaptureIconFiles.Crop, "切り出し（切出しモード開始/終了）", toggleCrop, AppStyles.ToolbarIconSize);
        var textRecognition = CreateIconButton(
            CaptureIconFiles.TextRecognition,
            viewModel.IsTextRecognitionAvailable ? TextRecognitionTexts.ToolTip : TextRecognitionTexts.UnavailableToolTip,
            () => _ = viewModel.ToggleTextRecognitionAsync(),
            AppStyles.ToolbarIconSize,
            out var textRecognitionIcon);
        var textRecognitionCopy = CreateIconButton(
            CaptureIconFiles.Copy,
            TextRecognitionTexts.CopyToolTip,
            () => _ = viewModel.CopyRecognizedTextAsync(),
            AppStyles.ToolbarIconSize);

        // 自動保存のトグル（保存ボタンの右。 有効な間は画像が変わるたびに保存する）。
        // 高さは 4 UI 版で揃える（既定の最小高に負けないよう MinHeight も同じ値にする）
        var autoSave = new ToggleButton
        {
            Content = "自動保存",
            FontSize = 11,
            IsChecked = viewModel.AutoSave,
            Height = ToolbarMetrics.AutoSaveHeight,
            MinHeight = ToolbarMetrics.AutoSaveHeight,
            Padding = new Thickness(6, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(1),
        };
        ToolTipService.SetToolTip(autoSave, "画像が変わったら自動で保存する");
        autoSave.Checked += (_, _) => viewModel.AutoSave = true;
        autoSave.Unchecked += (_, _) => viewModel.AutoSave = false;

        // キャプチャ時にタスク バーを隠す（設定ページの同じ項目と連動する）。
        // 設定は ViewModel が単一の入口で、変更通知で表示を追従させる
        var hideTaskbar = new CheckBox
        {
            Content = "タスクバーを隠す",
            FontSize = AppStyles.ToolbarFontSize,
            IsChecked = viewModel.HideTaskbarOnCapture,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1),
        };
        ToolTipService.SetToolTip(hideTaskbar, "キャプチャ時にタスク バーを隠す（撮影画像に写さない）");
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

        // 並びと区切りは他の UI 版と同じにする（☰ | テンプレート | 保存 | 自動保存 | 撮影 3 種 | 切り出し | 文字認識 | コピー | タスクバーを隠す）。
        // 元に戻す・やり直しはメニューから実行する（ツールバーに置かない）
        items.Children.Add(save);
        items.Children.Add(autoSave);
        items.Children.Add(AppStyles.CreateToolbarSeparator());
        items.Children.Add(screen);
        items.Children.Add(windowSelect);
        items.Children.Add(area);
        items.Children.Add(AppStyles.CreateToolbarSeparator());
        items.Children.Add(crop);
        items.Children.Add(textRecognition);
        items.Children.Add(textRecognitionCopy);

        items.Children.Add(hideTaskbar);

        // 保存の可否に合わせて保存ボタンを灰色にする（アイコンはテーマの不透明度に追従しないため色で表す）
        void ApplySaveEnabled()
        {
            save.IsEnabled = viewModel.CanSave;
            saveIcon.Source = IconLoader.LoadImage(
                CaptureIconFiles.Save,
                AppStyles.IconRasterSize,
                viewModel.CanSave
                    ? IconLoader.ForegroundColor()
                    : AppPalette.DisabledForeground(AppStyles.IsDarkTheme));
        }
        AppStyles.ThemeChanged += (_, _) => ApplySaveEnabled();

        // 画像の状態とテンプレートの妥当性に追従して可否を更新する
        viewModel.PropertyChanged += (_, e) =>
        {
            ApplySaveEnabled();
            crop.IsEnabled = viewModel.HasPreviewImage;
            textRecognition.IsEnabled = viewModel.CanToggleTextRecognition;
            textRecognitionCopy.IsEnabled = viewModel.HasTextRecognition;

            // 重ね表示の切り替え（ツールバーのボタンの選択表示）に追従する
            if (string.Equals(e.PropertyName, nameof(MainViewModel.IsTextRecognitionVisible), StringComparison.Ordinal))
            {
                ApplyTextRecognitionState();
            }

            if (!string.Equals(e.PropertyName, nameof(MainViewModel.FileNameTemplateText), StringComparison.Ordinal))
            {
                return;
            }

            // 外部（設定）から変わった場合だけ入れ直す（入力中の変更でカーソルを動かさない）
            if (!string.Equals(templateBox.Text, viewModel.FileNameTemplateText, StringComparison.Ordinal))
            {
                templateBox.Text = viewModel.FileNameTemplateText;
            }
        };

        ApplySaveEnabled();
        crop.IsEnabled = viewModel.HasPreviewImage;
        textRecognitionCopy.IsEnabled = viewModel.HasTextRecognition;
        ApplyTextRecognitionState();

        // 重ね表示中は選択中と分かる見た目にする（面をアクセント色にし、アイコンの色を反転する）。
        // テーマが変わったらアイコンの色を描き直す（CreateIconButton の購読より後に登録する）
        void ApplyTextRecognitionState()
        {
            var visible = viewModel.IsTextRecognitionVisible;
            textRecognition.IsEnabled = viewModel.CanToggleTextRecognition;
            textRecognitionIcon.Source = IconLoader.LoadImage(
                CaptureIconFiles.TextRecognition,
                AppStyles.IconRasterSize,
                visible ? AppPalette.ButtonCheckedForeground(AppStyles.IsDarkTheme) : IconLoader.ForegroundColor());
            ApplyIconButtonColors(textRecognition, selected: visible);
        }
        AppStyles.ThemeChanged += (_, _) => ApplyTextRecognitionState();

        // 上書き確認で使う保存先をツールチップへ反映する
        UpdateSaveToolTip(save, viewModel);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.SaveFolderPathResolved), StringComparison.Ordinal))
            {
                UpdateSaveToolTip(save, viewModel);
            }
        };

        // テンプレートの妥当性は枠色で示す
        void ApplyTemplateValidity()
        {
            if (viewModel.HasInvalidTemplate)
            {
                templateBox.BorderBrush = new SolidColorBrush(Colors.Red);
                return;
            }

            // 妥当な場合は既定（テーマの枠色）へ戻す
            templateBox.ClearValue(Control.BorderBrushProperty);
        }

        ApplyTemplateValidity();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.HasInvalidTemplate), StringComparison.Ordinal))
            {
                ApplyTemplateValidity();
            }
        };

        var toolbar = new ScrollViewer
        {
            // 横スクロールは無効にする（スクロール バーを出さず、内容も動かさない）。
            // 有効のままだと、ツールバーの余白をクリックした操作で内容が横へ流れ、
            // 左端のメニュー ボタンが画面外へ隠れる（実測）
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            VerticalScrollMode = ScrollMode.Disabled,

            // 行の高さを中身（ボタン 30）より少しだけ広げ、中身を垂直方向中央へ置く
            Height = AppStyles.ToolbarRowHeight,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(AppStyles.ToolbarPaddingX, 0, AppStyles.ToolbarMarginRight, 0),
            Margin = new Thickness(0, AppStyles.ToolbarMarginTop, 0, AppStyles.ToolbarMarginBottom),
            Content = items,
        };

        // ファイル名テンプレートの幅をテキストの実測に合わせる（上限は右の要素が隠れない幅）。
        // ツールバーの幅が変わったら計算し直す
        var measureText = new TextBlock { FontSize = templateBox.FontSize, Text = templateBox.Text };
        void UpdateTemplateWidth()
        {
            measureText.Text = templateBox.Text;
            measureText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var width = measureText.DesiredSize.Width + TemplateHorizontalPadding;
            templateBox.Width = Math.Max(TemplateMinWidth, Math.Min(width, ResolveTemplateMaxWidth()));
        }

        double ResolveTemplateMaxWidth()
        {
            var available = toolbar.ActualWidth - toolbar.Padding.Left - toolbar.Padding.Right;
            if (available <= 1)
            {
                return TemplateMinWidth;
            }

            var others = 0.0;
            foreach (var child in items.Children)
            {
                if (ReferenceEquals(child, templateBox) || child is not FrameworkElement element)
                {
                    continue;
                }

                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                others += child.DesiredSize.Width + element.Margin.Left + element.Margin.Right;
            }

            // StackPanel の Spacing（要素間の余白）も差し引く
            others += items.Spacing * Math.Max(0, items.Children.Count - 1);
            return Math.Max(TemplateMinWidth, available - others - templateBox.Margin.Left - templateBox.Margin.Right);
        }

        toolbar.SizeChanged += (_, _) => UpdateTemplateWidth();
        templateBox.TextChanged += (_, _) => UpdateTemplateWidth();
        UpdateTemplateWidth();
        return toolbar;
    }

    /// <summary>メニュー（☰）のボタンを組み立てる。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="toggleCrop">切り出しの開始・確定・キャンセルを行う窓口。</param>
    /// <param name="captureSession">撮影・切り出しの撮影セッション。</param>
    /// <param name="annotation">注釈の編集コントロール（注釈を開く操作の接続先）。</param>
    /// <param name="window">ダイアログのオーナー ウィンドウ。</param>
    /// <returns>組み立てたボタン。</returns>
    /// <remarks>
    /// 他の UI 版と同じ項目・同じ区切り・同じショートカット表記で並べる。<br/>
    /// ショートカットは表示だけにする（<c>KeyboardAcceleratorTextOverride</c> は登録を行わない）。
    /// </remarks>
    private static Button CreateMenuButton(
        AppServices services,
        MainViewModel viewModel,
        Action toggleCrop,
        CaptureSessionControl captureSession,
        AnnotationEditorPanel annotation,
        MainWindow window)
    {
        var flyout = new MenuFlyout
        {
            // メニューはボタンの下へ開く（上へ開くと、ツールバーの上に何も無いぶん余計に視線が動く。
            // 他の UI 版はすべて下へ開く）
            Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
        };
        var save = CreateMenuItem("File - 画像を保存", "Ctrl+S", () => _ = viewModel.SaveImageAsync(), CaptureIconFiles.Save);
        var openAnnotations = CreateMenuItem("File - 注釈を開く", null, () => _ = OpenAnnotationsAsync(annotation, viewModel, window));
        var deleteAnnotation = CreateMenuItem("Annotation - 選択中の削除", "Delete", () =>
        {
            if (annotation.Layer.TryDeleteSelected())
            {
                viewModel.StatusMessage = StatusMessages.AnnotationDeleted();
            }
        });
        var copy = CreateMenuItem("Clipboard - コピー", "Ctrl+C", () => _ = viewModel.CopyToClipboardAsync());
        var paste = CreateMenuItem("Clipboard - 貼り付け", "Ctrl+V", () => _ = PasteAsync(services));
        var undo = CreateMenuItem("Image - 元に戻す", "Ctrl+Z", () => UndoEdit(annotation, services));
        var redo = CreateMenuItem("Image - 元に戻すを取り消す", "Ctrl+Y", () => RedoEdit(annotation, services));
        var screen = CreateMenuItem("Capture - スクリーン選択", "Ctrl+Shift+Q", () => CaptureFlow.Start(CaptureType.ScreenSelect, AppContext(), captureSession), CaptureIconFiles.ScreenSelect);
        var windowSelect = CreateMenuItem("Capture - ウィンドウ選択", "Ctrl+Shift+W", () => CaptureFlow.Start(CaptureType.WindowSelect, AppContext(), captureSession), CaptureIconFiles.WindowSelect);
        var area = CreateMenuItem("Capture - 範囲選択", "Ctrl+Shift+E", () => CaptureFlow.Start(CaptureType.AreaSelect, AppContext(), captureSession), CaptureIconFiles.AreaSelect);
        var crop = CreateMenuItem("Crop - 切り出し", "Ctrl+R", toggleCrop, CaptureIconFiles.Crop);
        var textRecognition = CreateMenuItem("Text - 文字認識", null, () => _ = viewModel.RecognizeTextAsync(), CaptureIconFiles.TextRecognition);
        var textRecognitionCopy = CreateMenuItem("Text - 認識した文字をコピー", null, () => _ = viewModel.CopyRecognizedTextAsync(), CaptureIconFiles.Copy);
        var textRecognitionTable = CreateMenuItem("Text - 表としてコピー", null, () => _ = viewModel.CopyRecognizedTextTableAsync());
        var textRecognitionSingleLine = CreateMenuItem("Text - 1 行にまとめてコピー", null, () => _ = viewModel.CopyRecognizedTextSingleLineAsync());
        var textRecognitionHide = CreateMenuItem("Text - 重ね表示を終了", null, () => viewModel.CloseTextRecognitionCommand.Execute(null));

        flyout.Items.Add(save);
        flyout.Items.Add(openAnnotations);
        flyout.Items.Add(deleteAnnotation);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(copy);
        flyout.Items.Add(paste);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(undo);
        flyout.Items.Add(redo);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(screen);
        flyout.Items.Add(windowSelect);
        flyout.Items.Add(area);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(crop);
        flyout.Items.Add(textRecognition);
        flyout.Items.Add(textRecognitionCopy);
        flyout.Items.Add(textRecognitionTable);
        flyout.Items.Add(textRecognitionSingleLine);
        flyout.Items.Add(textRecognitionHide);

        // 画像の状態に追従して可否を更新する
        void Apply()
        {
            save.IsEnabled = viewModel.CanSave;
            copy.IsEnabled = viewModel.CanCopy;
            paste.IsEnabled = viewModel.CanPaste;
            undo.IsEnabled = viewModel.HasPreviewImage;
            redo.IsEnabled = viewModel.HasPreviewImage;
            crop.IsEnabled = viewModel.HasPreviewImage;
            textRecognition.IsEnabled = viewModel.CanRecognizeText;
            textRecognitionCopy.IsEnabled = viewModel.HasTextRecognition;
            textRecognitionTable.IsEnabled = viewModel.HasTextRecognition;
            textRecognitionSingleLine.IsEnabled = viewModel.HasTextRecognition;
            textRecognitionHide.IsEnabled = viewModel.IsTextRecognitionVisible;
            deleteAnnotation.IsEnabled = annotation.Layer.Selected is not null;
        }

        Apply();
        viewModel.PropertyChanged += (_, _) => Apply();
        annotation.Layer.SelectionChanged += (_, _) => Apply();

        return new Button
        {
            Content = new TextBlock { Text = "☰", FontSize = 16, VerticalAlignment = VerticalAlignment.Center },
            Flyout = flyout,
            Width = AppStyles.ToolbarButtonHeight,
            Height = AppStyles.ToolbarButtonHeight,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1),
        };
    }


    /// <summary>拡大率メニュー（% 表示のクリックで開く）を組み立てる。</summary>
    /// <param name="cropView">対象のプレビュー。</param>
    /// <returns>組み立てたメニュー。</returns>
    private static MenuFlyout BuildZoomMenu(CaptureSelectorControl cropView)
    {
        var flyout = new MenuFlyout();
        // 選択肢と並びは App.Core（ZoomMenuLevels）が単一所有する（他の UI 版と同じ）
        foreach (var level in ZoomMenuLevels.All)
        {
            var item = new MenuFlyoutItem { Text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{level:0}%") };
            var percent = level;
            item.Click += (_, _) => cropView.ZoomPercent = percent;
            flyout.Items.Add(item);
        }

        flyout.Items.Add(new MenuFlyoutSeparator());
        var fit = new MenuFlyoutItem { Text = "ウィンドウに合わせる（Fit）" };
        fit.Click += (_, _) => cropView.ZoomFit();
        flyout.Items.Add(fit);
        return flyout;
    }

    /// <summary>プレビュー（切り出しビュー）を組み立て、撮影セッションを生成する。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <param name="window">オーナー ウィンドウ。</param>
    /// <param name="cropView">生成したプレビュー。</param>
    /// <param name="captureSession">生成した撮影セッション。</param>
    /// <param name="annotation">生成した注釈の編集コントロール（ツールバーと保存から使う）。</param>
    /// <param name="textOverlay">生成した文字認識の重ね表示（切り出し中は隠す）。</param>
    /// <returns>プレビューのホスト要素。</returns>
    /// <remarks>
    /// 1. 切り出しビューへ画像・中央寄せを与える。<br/>
    /// 2. カーソル移動でステータスの座標を更新する。<br/>
    /// 3. 設定の変更（外観・中央寄せ）を撮影セッションとプレビューへ反映する。
    /// </remarks>
    private static FrameworkElement BuildPreview(
        AppServices services,
        MainWindow window,
        out CaptureSelectorControl cropView,
        out CaptureSessionControl captureSession,
        out AnnotationEditorPanel annotation,
        out TextRecognitionControl textOverlay)
    {
        var viewModel = services.Main;
        var settings = services.Settings.Current;

        // out パラメーターはラムダ・ローカル関数の内部で参照できないため、ローカル変数へコピーして使う
        var crop = new CaptureSelectorControl();
        cropView = crop;
        crop.Logger = s_logger;

        // 画像の無い部分（プレビューの下地）の色を他の UI 版と同じにする。
        // 色は AppPalette（App.Core）が単一所有する。 テーマが変わったら塗り直す
        // （下地は Skia で描くため、テーマのリソースでは追随しない）
        ApplyImageAreaBackground(crop);
        AppStyles.ThemeChanged += (_, _) => ApplyImageAreaBackground(crop);

        // 撮影・切り出しの撮影セッション。 撮影と切り出しの排他とセッションの寿命を単一所有する
        var session = new CaptureSessionControl(
            CaptureSettingsMapper.From(settings, ReadRenderScaling(crop)),
            AppLog.CreateLogger(nameof(CaptureSessionControl)));
        captureSession = session;
        ApplyCaptureSource(session, settings);

        // 設定変更を撮影セッションへ即時反映する（部分更新・検証・同値スキップはコアが単一所有する）
        PropertyChangedEventHandler applyAppearance = (_, e) =>
        {
            try
            {
                session.AppearanceSettings = CaptureSettingsMapper.From(settings, ReadRenderScaling(crop));
                ApplyCaptureSource(session, settings);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                s_logger.LogSettingsApplyError(ex, e.PropertyName ?? string.Empty);
            }
        };
        settings.PropertyChanged += applyAppearance;

        // 中央寄せの変更をプレビューへ即時反映する
        PropertyChangedEventHandler applyCenterAlign = (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.CenterAlign), StringComparison.Ordinal))
            {
                crop.CenterAlign = settings.CenterAlign;
            }
        };
        settings.PropertyChanged += applyCenterAlign;

        var host = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
        host.Children.Add(crop);

        // 文字認識（OCR）の重ね表示（画像の上・注釈の下）。 入力は受け取らない
        // 文字の選択をドラッグで行っているかどうか（ページは静的メソッドで組み立てるためローカルに持つ）
        var isSelectingText = false;
        // エンジンを選ぶ仕組みは本アプリの MainViewModel と同じインスタンスを渡す（設定の変更を反映するため）
        textOverlay = new TextRecognitionControl(viewModel.TextRecognizerFactory);
        var textOverlayLocal = textOverlay;
        host.Children.Add(textOverlayLocal);
        textOverlayLocal.Source = viewModel.PreviewImage;

        // 押した位置がどの文字かの判定にも、重ねて描く文字と同じ実測を使う
        viewModel.TextRecognitionMeasurer = textOverlayLocal;
        viewModel.RecognizeViaControl = viewModel.TextRecognizerFactory is null
            ? null
            : ct => textOverlayLocal.RecognizeAsync(ct);
        textOverlayLocal.Changed += (_, _) =>
        {
            viewModel.TextRecognitionSelection = textOverlayLocal.Selection;
            viewModel.TextRecognitionRectangleSelection = textOverlayLocal.RectangleSelection;
        };

        viewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.PreviewImage):
                    crop.Source = viewModel.PreviewImage;
                    // 認識する画像は画像ごとに差し替える（結果は画像に属するため、差し替えると破棄される）
                    textOverlayLocal.Source = viewModel.PreviewImage;
                    break;
                default:
                    break;
            }
        };

        // カーソル移動はヒットテスト対象の要素（ズーム ビュー）だけが受け取るため、ズーム ビューへ購読する。
        // ズーム ビューはプレビュー領域全体を占めるため、座標系は切り出しビューと一致する
        // ポインタの移動・退出・ダブルクリックは注釈レイヤーが受け取って PreviewGestureRequested で通知する
        // （注釈レイヤーがプレビュー領域の入力の所有者である）。

        crop.Source = viewModel.PreviewImage;
        crop.CenterAlign = settings.CenterAlign;

        // 注釈の編集モード（トグルで表示する）。 画像の上へレイヤーを重ね、本文の編集と書式バーをまとめて持つ。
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

        // 注釈はプレビューの上へ重ねる（画像・影はプレビューが描く）。 ズーム・パンへ追従させる
        annotationEditor.Layer.ShowImage = false;

        // プレビュー画像の上のダブルクリックや右クリック メニューから切り出しを開始する
        void StartCropFromPreview()
        {
            if (session.IsCropping || !viewModel.HasPreviewImage)
            {
                return;
            }

            ToggleCropSession(session, crop, viewModel, services, annotationEditor, textOverlayLocal);
        }

        // 注釈の無い場所の操作（パン・ズーム・ホバー・ダブルクリック・右クリック）は、注釈レイヤーが
        // 受け取ってここへ渡す（入力の所有者は注釈レイヤー。 座標系はプレビューと同じ）。
        annotationEditor.Layer.PreviewGestureRequested += (_, e) => ForwardAnnotationGesture(e);
        // 追加メニューを出すかの判断（画像の内側か）は注釈レイヤーが行う（規則はコアが単一所有する）
        annotationEditor.Layer.AddMenuRequested += (_, e) =>
        {
            var imageRect = crop.ResolveImageRectViewport();
            ShowAnnotationAddMenu(
                annotationEditor,
                viewModel,
                new EsRect(imageRect.X, imageRect.Y, imageRect.Width, imageRect.Height),
                new Windows.Foundation.Point(e.X, e.Y),
                host,
                StartCropFromPreview);
        };

        void ForwardAnnotationGesture(AnnotationPreviewGestureEventArgs e)
        {
            // 追加メニューは押下でだけ閉じる（ポインタの移動で閉じない）。
            // 外観フライアウトは独立したウィンドウなので、外側の押下でウィンドウが非アクティブになって閉じる。
            if (e.Gesture == AnnotationPreviewGesture.Press)
            {
                if (CloseAnnotationAddMenuOnOutsidePress(new Windows.Foundation.Point(e.X, e.Y)))
                {
                    return;
                }
            }

            var position = new EsPoint(e.X, e.Y);

            // 文字認識の結果を表示している間は、文字の上のドラッグを選択に使う（文字の無い場所は従来どおりパン）
            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.DragStart when TryBeginTextSelection(position):
                    return;
                case AnnotationPreviewGesture.DragMove when isSelectingText:
                    ExtendTextSelection(position);
                    return;
                case AnnotationPreviewGesture.DragEnd when isSelectingText:
                    isSelectingText = false;
                    return;
                case AnnotationPreviewGesture.DoubleClick when TrySelectTextWord(position):
                    return;
                case AnnotationPreviewGesture.DoubleClick when !session.IsCropping
                    && viewModel.HasPreviewImage
                    && crop.ResolveImageRectViewport().Contains(position):
                    StartCropFromPreview();
                    return;
            }

            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.DragStart:
                    crop.BeginPan(position);
                    break;
                case AnnotationPreviewGesture.DragMove:
                    crop.PanTo(position);
                    break;
                case AnnotationPreviewGesture.DragEnd:
                    crop.EndPan();
                    break;
                case AnnotationPreviewGesture.Hover:
                    UpdatePointerText(viewModel, crop, position);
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
                    crop.ForwardWheel(
                        new EsVector(0, e.WheelDelta), panAxis, zoomDirection, position);
                    break;
            }
        }

        annotation = annotationEditor;

        // プレビューのズーム・パンへ注釈を追従させる
        // **毎回取り直す**: レイアウトの途中で取得した値を保持すると、ツール バーや余白の寸法が
        // 変わった後で注釈だけが画像からずれる（実測 2026-11-21）。
        annotationEditor.Layer.ImageRectProvider = () => crop.ResolveImageRectViewport();
        void SyncAnnotationOverlay() => annotationEditor.Layer.InvalidateRender();
        SyncAnnotationOverlay();
        crop.ZoomChanged += (_, _) => SyncAnnotationOverlay();
        crop.ViewportChanged += (_, _) => SyncAnnotationOverlay();
        host.Children.Add(annotationEditor);

        void SyncAnnotation()
        {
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
        annotationEditor.Layer.DocumentChanged += (_, _) => viewModel.HasPendingAnnotationSave = true;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.PreviewImage), StringComparison.Ordinal))
            {
                SyncAnnotation();
            }
        };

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

        // 画像の 4 辺・4 隅の影（ぼかしの広がりと濃さは EsUtil の ThumbnailShadowPlan が単一所有する）。
        // Composition の DropShadow を使うため、画像と同じ面に合成され、要素を増やさない
        crop.SetShadow(ThumbnailShadowPlan.Default.BlurRadius, ThumbnailShadowPlan.Default.ColorArgb);

        // 起動直後は XamlRoot が無くスケーリングを取得できないため、読み込み後に外観を反映し直す
        crop.Loaded += (_, _) => session.AppearanceSettings = CaptureSettingsMapper.From(settings, ReadRenderScaling(crop));

        // 終了時に購読を解除してから切り出しセッションを完了させる（待機中のタスクを残さない）。
        // **解除しないと終了時に例外になる**: 本ハンドラーは MainWindow の Closed より先に登録されるため
        // 最初に走る。 そこで破棄した後に MainWindow.OnWindowClosed が終了時の設定
        // （IsNavigationExpanded・MainWindowBounds）を書き込み、その PropertyChanged が破棄済みの
        // セッションへ届いて ObjectDisposedException になる（実測 2026-11-09 / 2026-11-10）
        window.Closed += (_, _) =>
        {
            settings.PropertyChanged -= applyAppearance;
            settings.PropertyChanged -= applyCenterAlign;
            session.Dispose();
        };

        // ── 文字認識の重ね表示（結果は画像へ重ねて描く）──
        void UpdateTextRecognition()
        {
            if (!viewModel.IsTextRecognitionVisible || viewModel.TextRecognitionDocument is not { } document)
            {
                textOverlayLocal.Document = null;
                return;
            }

            var rect = crop.ResolveImageRectViewport();
            var imageDisplayRect = new EsRect(rect.X, rect.Y, rect.Width, rect.Height);
            // 結果は画像に属する。 毎回設定し直すと選択が消える（SetDocument は選択を捨てる）ため、
            // 結果が差し替わったときだけ設定する
            if (!ReferenceEquals(textOverlayLocal.Document, document))
            {
                textOverlayLocal.Document = document;
            }

            textOverlayLocal.ImageDisplayRect = imageDisplayRect;
            textOverlayLocal.SelectionMode = viewModel.TextRecognitionSelectionMode;
            textOverlayLocal.Selection = viewModel.TextRecognitionSelection;
            textOverlayLocal.RectangleSelection = viewModel.TextRecognitionRectangleSelection;
        }

        // 文字の選択を開始する（文字の上を押したとき）。
        bool TryBeginTextSelection(EsPoint position)
        {
            if (!textOverlayLocal.TryBeginSelection(position))
            {
                return false;
            }

            isSelectingText = true;
            return true;
        }

        // 文字の選択を更新する（ドラッグ中）。
        void ExtendTextSelection(EsPoint position)
        {
            textOverlayLocal.ExtendSelection(position);
        }

        // 押した位置の語を選ぶ（ダブルクリック）。
        bool TrySelectTextWord(EsPoint position)
        {
            return textOverlayLocal.TrySelectWordAt(position);
        }

        crop.ViewportChanged += (_, _) => UpdateTextRecognition();
        crop.SizeChanged += (_, _) => UpdateTextRecognition();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionDocument), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.IsTextRecognitionVisible), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionSelection), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionRectangleSelection), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionSelectionMode), StringComparison.Ordinal))
            {
                UpdateTextRecognition();
            }
        };
        viewModel.TextRecognitionFailed += (_, e) => s_logger.LogTextRecognitionError(e.Exception, e.Operation);

        return host;
    }

    /// <summary>プレビューの右クリック位置へ画像のメニュー（切り出し・注釈の追加）を出す。</summary>
    /// <param name="annotation">注釈の編集コントロール。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（選択方式の読み書きに使う）。</param>
    /// <param name="imageDisplayRect">画像の表示矩形（プレビューの座標・DIP。 文字の上の判定に使う）。</param>
    /// <param name="position">右クリックした位置（プレビューの座標）。</param>
    /// <param name="target">メニューを載せる要素（プレビューと同じ座標系）。</param>
    /// <param name="startCrop">「切り出し」を選んだときの処理。</param>
    /// <remarks>
    /// <b>メニューは重ねた要素として出す</b>: <see cref="MenuFlyout"/> はウィンドウの制約を外すと項目を
    /// 押せなくなる（実測 2026-11-20）。 追加メニューは他の UI 版と同じく、押した場所へ重ねる。
    /// </remarks>
    private static void ShowAnnotationAddMenu(
        AnnotationEditorPanel annotation,
        MainViewModel viewModel,
        EsRect imageDisplayRect,
        Windows.Foundation.Point position,
        Panel target,
        Action startCrop)
    {
        CloseAnnotationAddMenu();

        var items = new StackPanel { Spacing = 0 };
        Border? menu = null;

        void AddContent(UIElement content, Action action)
        {
            var button = new Button
            {
                Content = content,
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
            };
            button.Click += (_, _) =>
            {
                CloseAnnotationAddMenu();
                action();
            };
            items.Children.Add(button);
        }

        void AddItem(string text, Action action)
            => AddContent(new TextBlock { Text = text, FontSize = 12 }, action);

        // チェックを付ける項目（選択中の方式の左へ ✔ を出す。 UI の標準のメニューを使わないため自前で描く）
        void AddCheckItem(string text, bool isChecked, Action action)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            content.Children.Add(new TextBlock
            {
                Text = isChecked ? "✔" : string.Empty,
                Width = 16,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            });
            content.Children.Add(new TextBlock { Text = text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            AddContent(content, action);
        }

        // 文字認識の結果を表示している間は画像のメニュー（切り出し・注釈の追加）を出さない。
        // 文字の上で右クリックしたときだけ、選択方式の切り替えを出す（文字の無い場所では何も出さない）
        if (viewModel.IsTextRecognitionVisible)
        {
            if (!viewModel.TryHitTestRecognizedText(new EsPoint(position.X, position.Y), imageDisplayRect, out _))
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
            AddItem("切り出し", startCrop);
            AddItem("枠線を追加", () => annotation.Layer.AddFrameAt(new EsPoint(position.X, position.Y)));
            AddItem("吹き出しを追加", () => annotation.Layer.AddBubbleAt(new EsPoint(position.X, position.Y)));
        }

        menu = new Border
        {
            Child = items,
            Background = (Brush)Application.Current.Resources["SystemControlBackgroundAltHighBrush"],
            BorderBrush = (Brush)Application.Current.Resources["SystemControlForegroundBaseMediumLowBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(position.X, position.Y, 0, 0),
        };

        s_annotationAddMenu = menu;
        s_annotationAddMenuOpenedAt = Environment.TickCount64;
        target.Children.Add(menu);
    }

    /// <summary>表示中の注釈の追加メニューを閉じる（表示中でなければ何もしない）。</summary>
    private static void CloseAnnotationAddMenu()
    {
        if (s_annotationAddMenu is not { } menu)
        {
            return;
        }

        s_annotationAddMenu = null;
        if (menu.Parent is Panel parent)
        {
            parent.Children.Remove(menu);
        }
    }

    /// <summary>外側の押下で追加メニューを閉じる（開いた押下そのものでは閉じない）。</summary>
    /// <returns>閉じた（押下を消費すべき）場合は <see langword="true"/>。</returns>
    /// <remarks>
    /// メニューを開いた押下は、メニューを開いた後に同じ入力としてホストへ届く。 時刻で区別しないと
    /// 開いた直後に閉じてしまい、メニューが一度も見えない（実測 2026-11-20）。
    /// </remarks>
    private static bool CloseAnnotationAddMenuOnOutsidePress(Windows.Foundation.Point position)
    {
        if (s_annotationAddMenu is not { } menu)
        {
            return false;
        }

        if (Environment.TickCount64 - s_annotationAddMenuOpenedAt < OutsidePressGraceMs)
        {
            return false;
        }

        // メニューの上の押下は閉じない（項目を作業させる）
        if (position.X >= menu.Margin.Left && position.Y >= menu.Margin.Top
            && position.X < menu.Margin.Left + menu.ActualWidth
            && position.Y < menu.Margin.Top + menu.ActualHeight)
        {
            return false;
        }

        CloseAnnotationAddMenu();
        return true;
    }
    /// <summary>保存済みの注釈ファイルを開く（元画像と注釈を読み直す）。</summary>
    /// <param name="annotation">注釈の編集コントロール。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="window">ダイアログのオーナー ウィンドウ（既定のフォルダの指定と表示に使う）。</param>
    /// <returns>開く処理の非同期タスク。</returns>
    /// <remarks>
    /// <b>元画像も読み直す</b>: 注釈は元画像に属するため、注釈だけを差し替えると別の画像の注釈になる。<br/>
    /// <b>元画像が見つからない場合は開かない</b>: 注釈だけを開いても表示できないため、理由を利用者へ伝える。<br/>
    /// <b>ダイアログはウィンドウを指定して出す</b>: <see cref="Windows.Storage.Pickers.FileOpenPicker"/> は
    /// オーナー ウィンドウを指定しないと表示されない（WinUI 3 のデスクトップ アプリの制約）。
    /// </remarks>
    private static async Task OpenAnnotationsAsync(
        AnnotationEditorPanel annotation, MainViewModel viewModel, MainWindow window)
    {
        string? filePath;
        try
        {
            // 既定のフォルダは保存フォルダ（WinRT の FileOpenPicker はフォルダを指定できないため COM を使う）
            filePath = WinFileDialog.ShowOpenFile(
                window.ToEsPlatformHandle().Handle,
                viewModel.SaveFolderPathResolved,
                "注釈を開く",
                "注釈ファイル (*.annotations.json)",
                "*.annotations.json");
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // ダイアログを出せない環境でもアプリを止めない
            s_logger.LogAnnotationOpenError(ex, string.Empty);
            viewModel.StatusMessage = "注釈を開くダイアログを表示できませんでした。";
            return;
        }

        if (string.IsNullOrEmpty(filePath))
        {
            return;
        }

        try
        {
            var document = annotation.Layer.LoadDocument(filePath);
            var imagePath = AnnotationCore.ResolveImagePath(filePath, document);
            if (imagePath is null)
            {
                viewModel.StatusMessage = "注釈に対応する元画像が見つかりません。";
                return;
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
            s_logger.LogAnnotationOpenError(ex, filePath);
            viewModel.StatusMessage = "注釈ファイルを開けませんでした。";
        }
    }

    /// <summary>注釈の付随ファイル（<c>*.annotations.json</c> / <c>*.annotated.*</c>）を書き出す。</summary>
    /// <param name="annotation">注釈の編集コントロール。</param>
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

    /// <summary>画面の取得方式と枠の設定を撮影セッションへ反映する。</summary>
    /// <param name="session">撮影セッション。</param>
    /// <param name="settings">アプリ設定。</param>
    /// <remarks>使える方式かどうかの判定は撮影セッション（<c>CaptureServiceFactory</c>）が行う。</remarks>
    private static void ApplyCaptureSource(CaptureSessionControl session, Settings settings)
    {
        session.CaptureMethod = CaptureSettingsMapper.ToCaptureMethod(settings);
        session.ShouldHideCaptureBorder = settings.HideCaptureBorder;
    }

    /// <summary>プレビューの下地色（画像領域の背景色）を反映する。</summary>
    /// <param name="crop">対象のプレビュー。</param>
    /// <remarks>
    /// 画像が無い部分はこの色の単色になる。 色は <see cref="AppPalette"/>（App.Core）が単一所有する。
    /// </remarks>
    private static void ApplyImageAreaBackground(CaptureSelectorControl crop)
    {
        // Fit は影も含めて収める（画像の周囲に影を描くため、その分だけ内側へ収めた大きさで計算する）
        crop.Appearance = crop.Appearance with
        {
            BackgroundColor = AppPalette.ImageAreaDrawingColor(AppStyles.IsDarkTheme),
            FitInset = ThumbnailShadowPlan.Default.BlurRadius,
        };
    }

    /// <summary>メイン ViewModel の変更通知をステータス バーの表示へ反映する。</summary>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="settings">設定。</param>
    /// <param name="cropView">プレビュー（中央寄せの反映先）。</param>
    /// <param name="savedFileNameText">保存ファイル名の表示。</param>
    /// <param name="messageText">通知メッセージの表示。</param>
    /// <param name="imageSizeText">画像サイズの表示。</param>
    /// <param name="pointerText">カーソル座標の表示。</param>
    /// <param name="zoomText">拡大率の表示。</param>
    private static void SubscribeViewModel(
        MainViewModel viewModel, Settings settings, CaptureSelectorControl cropView,
        TextBlock savedFileNameText, TextBlock messageText,
        TextBlock imageSizeText, TextBlock pointerText, TextBlock zoomText)
    {
        viewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.SavedFileName):
                    savedFileNameText.Text = viewModel.SavedFileName;
                    break;
                case nameof(MainViewModel.StatusMessage):
                    messageText.Text = viewModel.StatusMessage;
                    break;
                case nameof(MainViewModel.ImageSizeDisplayText):
                    imageSizeText.Text = viewModel.ImageSizeDisplayText;
                    break;
                case nameof(MainViewModel.PointerDisplayText):
                    pointerText.Text = viewModel.PointerDisplayText;
                    break;
                case nameof(MainViewModel.ZoomDisplayText):
                    zoomText.Text = viewModel.ZoomDisplayText;
                    break;
                default:
                    break;
            }
        };

        cropView.ZoomChanged += (_, _) => viewModel.ZoomDisplayText = string.Create(
            System.Globalization.CultureInfo.InvariantCulture, $"{cropView.ZoomPercent:0}%");

        // 設定の中央寄せは起動時にも反映する（上の購読は変更時だけを捉えるため）
        cropView.CenterAlign = settings.CenterAlign;
    }

    /// <summary>画像をクリップボードから貼り付ける。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>結果の通知（文言）はコア（<c>MainViewModel.PasteFromClipboardAsync</c>）が行う。</remarks>
    private static async Task PasteAsync(AppServices services) => await services.Main.PasteFromClipboardAsync();

    /// <summary>撮影結果をプレビューへ反映する（撮影完了イベントのハンドラ）。</summary>
    /// <param name="services">アプリ全体で共有するコア オブジェクト（履歴の所有者）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（画像の所有者）。</param>
    /// <param name="e">撮影結果。 キャンセル時は結果が空。</param>
    /// <remarks>
    /// 1. 撮影前に表示していた画像を Undo 履歴へ積む（撮影前の状態へ戻せるようにする）。<br/>
    /// 2. 撮影結果をプレビューへ設定する（所有権はメイン ViewModel へ移る）。<br/>
    /// 3. 結果（サイズ）をステータスへ通知する。<br/>
    /// キャンセル時は何もしない（プレビュー・履歴・ステータスとも変更しない）。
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
    /// <param name="captureSession">撮影・切り出しの撮影セッション。</param>
    /// <param name="cropView">切り出しを行う複合コントロール（表示中の画像が切り出しの対象）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（切り出しの適用先）。</param>
    /// <param name="services">アプリ全体で共有するコア オブジェクト（履歴の所有者）。</param>
    /// <param name="annotation">注釈の編集コントロール（切り出し中は隠す）。</param>
    /// <param name="textOverlay">文字認識の重ね表示（切り出し中は隠す）。</param>
    /// <remarks>
    /// どの操作を行うかの判断はコア（<c>CropSessionActions</c>）が単一所有する<br/>
    /// （未開始なら開始 / 選択済みなら確定 / 未選択ならキャンセル）。
    /// </remarks>
    private static void ToggleCropSession(
        CaptureSessionControl captureSession, CaptureSelectorControl cropView, MainViewModel viewModel, AppServices services,
        AnnotationEditorPanel annotation, TextRecognitionControl textOverlay)
    {
        switch (captureSession.ResolveCropAction())
        {
            case CropSessionAction.Start:
                _ = StartCropSessionAsync(captureSession, cropView, viewModel, services, annotation, textOverlay);
                break;
            case CropSessionAction.Confirm:
                captureSession.Confirm();
                break;
            default:
                if (captureSession.IsCropping)
                {
                    captureSession.Cancel();
                }

                break;
        }
    }

    /// <summary>切り出し中のキーを確定・キャンセル操作へ写す。</summary>
    /// <param name="key">押下されたキー。</param>
    /// <returns>Enter は確定、Escape はキャンセル、それ以外は null。</returns>
    internal static CropSessionAction? ResolveCropSessionKeyAction(VirtualKey key)
        => key switch
        {
            VirtualKey.Enter => CropSessionAction.Confirm,
            VirtualKey.Escape => CropSessionAction.Cancel,
            _ => null,
        };

    /// <summary>切り出しセッションを開始し、確定した範囲で画像を切り出す。</summary>
    /// <param name="captureSession">撮影・切り出しの撮影セッション。</param>
    /// <param name="cropView">切り出しを行う複合コントロール。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（切り出しの適用先）。</param>
    /// <param name="services">アプリ全体で共有するコア オブジェクト（履歴の所有者）。</param>
    /// <param name="annotation">注釈の編集コントロール（切り出し中は隠す）。</param>
    /// <param name="textOverlay">文字認識の重ね表示（切り出し中は隠す）。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>
    /// 確定（Enter / 確定操作）で切り出し範囲、キャンセルで空の矩形が返る。<br/>
    /// 開始できなかった場合（他のセッションが実行中）は結果 null が即時返る。
    /// </remarks>
    private static async Task StartCropSessionAsync(
        CaptureSessionControl captureSession, CaptureSelectorControl cropView, MainViewModel viewModel, AppServices services,
        AnnotationEditorPanel annotation, TextRecognitionControl textOverlay)
    {
        // 切り出し中は注釈と文字認識の重ね表示を隠し、ヒットテストから外す。
        // 範囲選択オーバーレイだけがポインターを受け、選択枠・ハンドル・サイズラベルを描く。
        var annotationVisibility = annotation.Visibility;
        var annotationHitTestVisible = annotation.IsHitTestVisible;
        var annotationLayerHitTestVisible = annotation.Layer.IsHitTestVisible;
        var textOverlayVisibility = textOverlay.Visibility;
        var textOverlayHitTestVisible = textOverlay.IsHitTestVisible;

        annotation.Visibility = Visibility.Collapsed;
        annotation.IsHitTestVisible = false;
        annotation.Layer.IsHitTestVisible = false;
        textOverlay.Visibility = Visibility.Collapsed;
        textOverlay.IsHitTestVisible = false;
        EsRectInt? bounds;
        try
        {
            bounds = await captureSession.StartCropAsync(cropView, AppContext());
        }
        finally
        {
            annotation.Visibility = annotationVisibility;
            annotation.IsHitTestVisible = annotationHitTestVisible;
            annotation.Layer.IsHitTestVisible = annotationLayerHitTestVisible;
            textOverlay.Visibility = textOverlayVisibility;
            textOverlay.IsHitTestVisible = textOverlayHitTestVisible;
        }
        if (bounds is not { } rect || rect.IsEmpty)
        {
            return;
        }

        // 切り出し前の画像へ戻せるように履歴へ積む
        if (viewModel.PreviewImage is { } source)
        {
            services.UndoHistory.Push(source);
        }

        viewModel.CropPreviewCommand.Execute(rect);
    }

    /// <summary>マウス ポインタ位置の対象座標（画像ピクセル）をステータス バーへ表示する。</summary>
    /// <param name="viewModel">アプリのメイン ViewModel（表示文字列の保持元）。</param>
    /// <param name="view">プレビュー（座標変換と画像矩形の取得元）。</param>
    /// <param name="cursorDip">カーソル位置（プレビューのローカル DIP）。</param>
    /// <remarks>
    /// 画像が無い・カーソルが画像の表示矩形の外にある場合は "-" を表示する。
    /// </remarks>
    private static void UpdatePointerText(
        MainViewModel viewModel,
        EsUtil.SaveEvidence.Parts.CaptureSelector.WinUI3.CaptureSelectorControl view,
        EsPoint cursorDip)
    {
        if (viewModel.PreviewImage is not { } image)
        {
            viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            return;
        }

        var imageRect = view.ResolveImageRectViewport();
        var x = cursorDip.X - imageRect.X;
        var y = cursorDip.Y - imageRect.Y;
        if (x < 0 || y < 0 || x >= imageRect.Width || y >= imageRect.Height)
        {
            viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            return;
        }

        var content = view.ClientToSource(cursorDip);
        viewModel.PointerDisplayText = StatusBarTexts.FormatPointer(
            (int)Math.Clamp(content.X, 0, image.Width - 1), (int)Math.Clamp(content.Y, 0, image.Height - 1));
    }

    /// <summary>ステータス バー・ツールバーのラベルを生成する。</summary>
    /// <param name="text">表示する文字列。</param>
    /// <param name="fontSize">文字サイズ。</param>
    /// <returns>生成したラベル。</returns>
    private static TextBlock CreateLabel(string text, double fontSize)
        => new() { Text = text, FontSize = fontSize, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>ステータス バーの文字で文字列の描画幅（DIP）を測る。</summary>
    /// <param name="text">測る文字列。</param>
    /// <param name="fontSize">文字サイズ（DIP）。</param>
    /// <returns>描画幅（DIP）。</returns>
    /// <remarks>
    /// 幅を決める基準の文字列はコアが単一所有する（<see cref="StatusBarMetrics.ResolveFieldWidths(Func{string, double})"/>）。
    /// 文字の送り幅はフォントと文字整形の実装で決まるため、測るのは UI の仕事である。
    /// </remarks>
    private static double MeasureStatusText(string text, double fontSize)
    {
        var probe = new TextBlock { Text = text, FontSize = fontSize };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }

    /// <summary>アイコン付きのボタンを生成する。</summary>
    /// <param name="icon">アイコンの SVG ファイル名。</param>
    /// <param name="toolTip">ツールチップの文言。</param>
    /// <param name="onClick">クリック時の処理。 null の場合は何もしない。</param>
    /// <param name="iconSize">アイコンの一辺（DIP）。</param>
    /// <returns>生成したボタン。</returns>
    private static Button CreateIconButton(string icon, string toolTip, Action? onClick, double iconSize)
        => CreateIconButton(icon, toolTip, onClick, iconSize, out _);

    /// <summary>アイコン付きのボタンを生成し、アイコンの画像要素も返す。</summary>
    /// <param name="icon">アイコンの SVG ファイル名。</param>
    /// <param name="toolTip">ツールチップの文言。</param>
    /// <param name="onClick">クリック時の処理。 null の場合は何もしない。</param>
    /// <param name="iconSize">アイコンの一辺（DIP）。</param>
    /// <param name="content">生成したアイコンの画像要素（無効時に灰色で描き直すために使う）。</param>
    /// <returns>生成したボタン。</returns>
    private static Button CreateIconButton(
        string icon, string toolTip, Action? onClick, double iconSize, out Image content)
    {
        content = new Image
        {
            Source = IconLoader.LoadThemedImage(icon, AppStyles.IconRasterSize),
            Width = iconSize,
            Height = iconSize,
        };

        var button = new Button
        {
            Content = content,
            Height = AppStyles.ToolbarButtonHeight,
            MinWidth = AppStyles.ToolbarButtonHeight,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1),
        };

        ToolTipService.SetToolTip(button, toolTip);
        if (onClick is not null)
        {
            button.Click += (_, _) => onClick();
        }

        ApplyIconButtonColors(button);

        // テーマが変わったらアイコンの色を描き直す（out パラメーターはラムダで使えないためローカルへ写す）
        var iconContent = content;
        AppStyles.ThemeChanged += (_, _) =>
        {
            iconContent.Source = IconLoader.LoadThemedImage(icon, AppStyles.IconRasterSize);
            ApplyIconButtonColors(button);
        };
        return button;
    }

    /// <summary>アイコン ボタンの背景色と角丸を 4 UI 版で共通の値に揃える。</summary>
    /// <param name="button">対象のボタン。</param>
    /// <param name="selected">選択中の見た目（アクセント色の面）にする場合 true。</param>
    /// <remarks>
    /// WinUI 3 の標準ボタンは通常時にも下地を塗るため、通常時は透明・ホバーで薄いグレー・押下で濃いグレーに<br/>
    /// 上書きする（値は <see cref="AppPalette.ToolbarButtonBackground"/>（App.Core）が単一所有する）。<br/>
    /// 選択中はアクセント色で塗り、マウスを重ねても押しても選択色を保つ（選択が外れたように見せない）。<br/>
    /// 上書きはコントロールの <c>Resources</c> へ入れる（テーマ リソースの解決より優先される）。
    /// </remarks>
    private static void ApplyIconButtonColors(Button button, bool selected = false)
    {
        var isDark = AppStyles.IsDarkTheme;
        var transparent = new SolidColorBrush(Colors.Transparent);

        button.Resources["ButtonBorderBrush"] = transparent;
        button.Resources["ButtonBorderBrushPointerOver"] = transparent;
        button.Resources["ButtonBorderBrushPressed"] = transparent;
        if (selected)
        {
            var face = new SolidColorBrush(AppStyles.ToColor(AppPalette.ButtonCheckedFace(isDark)));
            button.Resources["ButtonBackground"] = face;
            button.Resources["ButtonBackgroundPointerOver"] = face;
            button.Resources["ButtonBackgroundPressed"] = face;

            // 作成時ではなく実行中に切り替わるため、ローカル値でも塗る
            // （リソースの差し替えだけでは、既に適用済みの面が描き直されないことがある）
            button.Background = face;
        }
        else
        {
            button.Resources["ButtonBackground"] = transparent;
            button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(
                AppStyles.ToColor(AppPalette.ToolbarButtonBackground(isDark, isPressed: false)));
            button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(
                AppStyles.ToColor(AppPalette.ToolbarButtonBackground(isDark, isPressed: true)));
            button.Background = transparent;
        }

        button.CornerRadius = new CornerRadius(AppPalette.ToolbarButtonCornerRadius);
    }

    /// <summary>文字付きの小さなボタンを生成する。</summary>
    /// <param name="text">表示する文字列。</param>
    /// <param name="toolTip">ツールチップの文言。</param>
    /// <param name="onClick">クリック時の処理。 null の場合は何もしない。</param>
    /// <returns>生成したボタン。</returns>
    private static Button CreateTextButton(string text, string toolTip, Action? onClick)
    {
        var button = new Button
        {
            Content = CreateLabel(text, AppStyles.StatusFontSize),
            Height = AppStyles.StatusButtonHeight,
            MinWidth = AppStyles.StatusButtonMinWidth,
            Padding = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1),
        };

        ToolTipService.SetToolTip(button, toolTip);
        if (onClick is not null)
        {
            button.Click += (_, _) => onClick();
        }

        return button;
    }

    /// <summary>メニューの項目を生成する。</summary>
    /// <param name="text">表示する文字列。</param>
    /// <param name="shortcut">表示するショートカット（null の場合は表示しない）。</param>
    /// <param name="onClick">選択時の処理。</param>
    /// <param name="iconFile">アイコンを表示する場合の SVG ファイル名。</param>
    /// <returns>生成した項目。</returns>
    /// <remarks>ショートカットは表示だけにする（キーの登録は行わない）。</remarks>
    private static MenuFlyoutItem CreateMenuItem(string text, string? shortcut, Action onClick, string? iconFile = null)
    {
        var item = new MenuFlyoutItem { Text = text };
        if (iconFile is not null)
        {
            item.Icon = new ImageIcon { Source = IconLoader.LoadThemedImage(iconFile, AppStyles.IconRasterSize) };
            AppStyles.ThemeChanged += (_, _) =>
                item.Icon = new ImageIcon { Source = IconLoader.LoadThemedImage(iconFile, AppStyles.IconRasterSize) };
        }

        if (shortcut is not null)
        {
            item.KeyboardAcceleratorTextOverride = shortcut;
        }

        item.Click += (_, _) => onClick();
        return item;
    }

    /// <summary>保存ボタンのツールチップへ保存先フォルダを反映する。</summary>
    /// <param name="save">対象のボタン。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    private static void UpdateSaveToolTip(Button save, MainViewModel viewModel)
        => ToolTipService.SetToolTip(save, $"画像を保存（保存先: {viewModel.SaveFolderPathResolved}）");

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

    /// <summary>プレビューのスケーリング（DIP → 物理ピクセル）を取得する。</summary>
    /// <param name="cropView">対象のプレビュー。</param>
    /// <returns>スケーリング。 取得できない場合（表示前）は 1.0。</returns>
    private static double ReadRenderScaling(CaptureSelectorControl cropView)
    {
        var scale = cropView.XamlRoot?.RasterizationScale ?? 1.0;
        return scale > 0 ? scale : 1.0;
    }

    /// <summary>オーナー ウィンドウを取得する。</summary>
    /// <returns>アプリのメイン ウィンドウ。</returns>
    private static MainWindow AppContext() => AppHost.MainWindow;

    /// <summary>Ctrl キーが押されているかどうかを判定する。</summary>
    /// <returns>押されている場合は true。</returns>
    /// <remarks>フラグの判定はビット演算で行う（<c>HasFlag</c> はボックス化する）。</remarks>
    private static bool IsControlDown()
        => (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
}
