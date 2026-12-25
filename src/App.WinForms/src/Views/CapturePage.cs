using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Coord;
using EsUtil.Feature.Thumbnail;
using AnnotationCore = EsUtil.Feature.Annotation.AnnotationCore;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.Ui.WinForms.TextRecognition;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Feature.TextRecognition;
using EsUtil.SaveEvidence.App.WinForms.Icons;
using EsUtil.SaveEvidence.App.WinForms.Logging;
using EsUtil.SaveEvidence.App.WinForms.Services;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;
using EsUtil.Feature.ZoomView;
using EsUtil.SaveEvidence.Parts.CaptureSelector.WinForms;
using EsUtil.SaveEvidence.Parts.CaptureSelector.WinForms.Session;
using EsUtil.Ui.WinForms.ZoomView;
using EsUtil.Ui.WinForms.Annotation;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.WinForms.Views;

/// <summary>キャプチャページ（撮影 / 切り出し / ズーム / ルーペ / 履歴）。</summary>
/// <remarks>
/// <b>構成</b>: ツールバー（保存・撮影 3 種・切り出し）/ プレビュー（ズーム可能な切り出しビュー）/<br/>
/// ステータスバー（座標・画像サイズ・保存状態・通知・拡大率）。<br/>
/// <b>撮影</b>: 実行を撮影セッション（ファサード）へ委ね、確定した画像は <c>CaptureCompleted</c>（同期）で反映する。<br/>
/// 反映はオーナーの再表示より前に起きるため、画像を差し替えてからアプリが再表示される。<br/>
/// <b>切り出し</b>: ボタン・ショートカット・メニューの 3 経路とも同じ処理を通す<br/>
/// （どの操作を行うかの判断はコアが単一所有する）。<br/>
/// <b>ルーペ</b>: 切り出しビューの内部（選択オーバーレイ）がルーペを描く。 本ページは外観の設定だけを渡す。
/// </remarks>
internal static class CapturePage
{
    /// <summary>ファイル名テンプレートの最小幅（DIP）。 4 つの UI 版で共通。</summary>
    private const double TemplateMinWidth = 100;

    /// <summary>ファイル名テンプレートの文字の左右の余白（DIP）。</summary>
    private const double TemplateTextPadding = 16;

    /// <summary>ロガー（設定の反映失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(CapturePage));

    /// <summary>ページの内容を生成する。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト。</param>
    /// <param name="owner">このページを載せるウィンドウ（撮影と切り出しのオーナーになる）。</param>
    /// <returns>ページの内容。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> または <paramref name="owner"/> が null の場合。</exception>
    public static PageContent Build(AppServices services, Form owner)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = services.Main;
        var settingsService = services.Settings;

        // ログは撮影スタック自身のカテゴリと既定の接頭辞で記録する（他の UI 版と同じ。
        // 接頭辞をアプリのものへ差し替えると、出力元のアセンブリを読み分けられなくなる）
        var captureSession = new CaptureSessionControl(
            CaptureSettingsMapper.From(settingsService.Current, 1.0),
            AppLog.CreateLogger(nameof(CaptureSessionControl)));
        ApplyCaptureSource(captureSession, settingsService.Current);

        var crop = new CaptureSelectorControl
        {
            Dock = DockStyle.Fill,
            Logger = s_logger,
        };

        // 撮影の開始経路（ホットキー）も同じファサードを通す（撮影と切り出しの排他を 1 箇所で効かせる）
        viewModel.StartSelectionMode = type => CaptureFlow.Start(type, captureSession, owner);

        // UI 依存の操作はコールバックとして ViewModel へ渡す（UI 非依存のコアを保つ）
        viewModel.CopyToClipboardCallback = image => Task.FromResult(WinClipboardImage.TryWrite(image, IntPtr.Zero));
        viewModel.PasteFromClipboardCallback = () =>
        {
            _ = WinClipboardImage.TryRead(out var pasted);
            return Task.FromResult(pasted);
        };
        viewModel.ConfirmOverwriteAsync = fileName => Task.FromResult(ConfirmOverwrite(owner, viewModel, fileName));

        // 撮影結果の反映はイベント（同期）で行う（オーナーの再表示より前に画像を差し替える）
        captureSession.CaptureCompleted += (_, e) => ApplyCaptureResult(services, viewModel, e);

        var canvas = new Panel { Dock = DockStyle.Fill, BackColor = AppStyles.ImageAreaBackground };
        canvas.Controls.Add(crop);

        // 注釈の編集モード（トグルで表示する）。 画像の上へレイヤーを重ね、本文の編集と書式バーをまとめて持つ
        var annotation = new AnnotationEditorPanel { Dock = DockStyle.Fill };

        // 選択枠の色は新規作成の既定値とは違い、既存の注釈にも適用する（レイヤーが 1 つだけ持つ表示の設定）
        ApplyAnnotationSelectionColor(settingsService.Current, annotation.Layer);

        // 新規作成する注釈の既定値と色の表記を設定から反映する（設定ページの「注釈」が効かないと既定色で作られる）
        ApplyAnnotationDraftSettings(settingsService.Current, annotation.Layer);
        annotation.ColorTextFormat = settingsService.Current.ColorTextFormat;

        // 注釈はプレビューの上へ重ねる。 WinForms のコントロールは透明にできない（下のプレビューが隠れる）ため、
        // この UI だけはレイヤーが画像も描く（ズーム・パンへは PreviewImageRect で追従する）。
        annotation.Layer.ShowImage = true;
        annotation.BackColor = AppStyles.ImageAreaBackground;
        canvas.Controls.Add(annotation);

        // 注釈はプレビューの手前へ置く（WinForms は後から追加したコントロールが背面になるため）
        annotation.BringToFront();

        // 文字認識（OCR）の重ね表示（注釈の手前・画像の上）。 画像ごと自分で描き、その上へ絞ったマスク・文字を重ねる
        // エンジンを選ぶ仕組みは本アプリの MainViewModel と同じインスタンスを渡す（設定の変更を反映するため）
        var textOverlay = new TextRecognitionControl(viewModel.TextRecognizerFactory)
        {
            Dock = DockStyle.Fill,
            BackColor = AppStyles.ImageAreaBackground,
            Font = AppStyles.UiFont,
            Source = viewModel.PreviewImage,
        };
        canvas.Controls.Add(textOverlay);
        textOverlay.BringToFront();

        // 押した位置がどの文字かの判定にも、重ねて描く文字と同じ実測を使う
        viewModel.TextRecognitionMeasurer = textOverlay;
        viewModel.RecognizeViaControl = viewModel.TextRecognizerFactory is null
            ? null
            : ct => textOverlay.RecognizeAsync(ct);
        textOverlay.Changed += (_, _) =>
        {
            viewModel.TextRecognitionSelection = textOverlay.Selection;
            viewModel.TextRecognitionRectangleSelection = textOverlay.RectangleSelection;
        };

        // 文字の選択をドラッグで行っているかどうか
        var isSelectingText = false;

        void UpdateTextRecognition()
        {
            // 重ね表示のコントロールは画像ごと描く（WinForms のコントロールは透明にできないため、
            // 面全体を背景色で塗る）。 重ね表示が不要な間は隠す（隠さないとプレビューが背景色で覆われる）
            if (!viewModel.IsTextRecognitionVisible || viewModel.TextRecognitionDocument is not { } document)
            {
                textOverlay.Visible = false;
                textOverlay.Document = null;
                textOverlay.ImageDisplayRect = EsRect.Empty;
                return;
            }

            textOverlay.Visible = true;

            var rect = crop.ResolveImageRectViewport();
            // 結果は画像に属する。 毎回設定し直すと選択が消える（SetDocument は選択を捨てる）ため、
            // 結果が差し替わったときだけ設定する
            if (!ReferenceEquals(textOverlay.Document, document))
            {
                textOverlay.Document = document;
            }

            textOverlay.ImageDisplayRect = rect;
            textOverlay.SelectionMode = viewModel.TextRecognitionSelectionMode;
            textOverlay.Selection = viewModel.TextRecognitionSelection;
            textOverlay.RectangleSelection = viewModel.TextRecognitionRectangleSelection;
            textOverlay.ImageDisplayRect = rect;
        }

        // 文字の選択を開始する（文字の上を押したとき）
        bool TryBeginTextSelection(EsPoint position)
        {
            if (!textOverlay.TryBeginSelection(position))
            {
                return false;
            }

            isSelectingText = true;
            return true;
        }

        // 文字の選択を更新する（ドラッグ中）
        void ExtendTextSelection(EsPoint position)
        {
            textOverlay.ExtendSelection(position);
        }

        // 押した位置の語を選ぶ（ダブルクリック）
        bool TrySelectTextWord(EsPoint position)
        {
            return textOverlay.TrySelectWordAt(position);
        }

        crop.ZoomChanged += (_, _) => UpdateTextRecognition();
        crop.ViewportChanged += (_, _) => UpdateTextRecognition();
        crop.SizeChanged += (_, _) => UpdateTextRecognition();
        viewModel.TextRecognitionFailed += (_, e) => s_logger.LogTextRecognitionError(e.Exception, e.Operation);

        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.PreviewImage), StringComparison.Ordinal))
            {
                textOverlay.Source = viewModel.PreviewImage;
            }

            if (string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionDocument), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.IsTextRecognitionVisible), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionSelection), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionRectangleSelection), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(MainViewModel.TextRecognitionSelectionMode), StringComparison.Ordinal))
            {
                UpdateTextRecognition();
            }
        };

        void SyncAnnotation()
        {
            var layer = annotation.Layer;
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
        annotation.Layer.DocumentChanged += (_, _) => viewModel.HasPendingAnnotationSave = true;

        // 注釈の設定（選択枠の色・新規作成の既定値・色の表記）は設定画面で変えたら即時に反映する
        settingsService.Current.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.ColorTextFormat), StringComparison.Ordinal))
            {
                annotation.ColorTextFormat = settingsService.Current.ColorTextFormat;
            }
            else if (string.Equals(e.PropertyName, nameof(Settings.AnnotationSelectionBorderColor), StringComparison.Ordinal))
            {
                ApplyAnnotationSelectionColor(settingsService.Current, annotation.Layer);
            }
            else if (AnnotationDraftSettings.IsSource(e.PropertyName))
            {
                ApplyAnnotationDraftSettings(settingsService.Current, annotation.Layer);
            }
        };

        // **毎回取り直す**: レイアウトの途中で取得した値を保持すると、ツール バーや余白の寸法が
        // 変わった後で注釈だけが画像からずれる（実測 2026-11-21）。
        annotation.Layer.ImageRectProvider = () => crop.ResolveImageRectViewport();
        void SyncAnnotationOverlay() => annotation.Layer.InvalidateRender();
        SyncAnnotationOverlay();
        crop.ZoomChanged += (_, _) => SyncAnnotationOverlay();
        crop.ViewportChanged += (_, _) => SyncAnnotationOverlay();

        // 注釈の付随ファイル（*.annotations.json / *.annotated.*）の書き出しは UI が担う
        viewModel.SaveCompanionFilesAsync = path => SaveAnnotationFilesAsync(annotation, path);

        // 画像の 4 辺・4 隅の影（幅・濃さは EsUtil の ThumbnailShadowPlan が単一所有する）。
        // 画像と同じ描画面へ先に描く（重ねると画像の端の混色の下地が背景になり、白い線として見える）
        crop.SurroundRenderer = ShadowDrawer.Draw;

        var zoomSlider = new TrackBar
        {
            Minimum = 10,
            Maximum = 500,
            TickFrequency = 10,
            SmallChange = 5,
            LargeChange = 25,
            Width = 140,
            // 既定は AutoSize（推奨サイズ 56）で Height の指定を無視するため、明示的に無効にする
            // （行の高さ 30 に収まらず、トラックが中央から外れる）
            AutoSize = false,
            // 目盛りは表示しない（Avalonia / MewUI 版のスライダーと同じ見た目にする）
            TickStyle = TickStyle.None,
            TabStop = false,
        };
        UiFactory.CenterInStatusBar(zoomSlider, 24);
        var syncingZoomSlider = false;

        // 拡大率の選択肢（作り直さずに使い回す。 破棄は root の破棄に合わせる）
        var zoomMenu = CreateZoomMenu();

        // 拡大率は右端の枠の中で中央へ置き、押下で選択肢（App.Core の ZoomMenuLevels）を出す
        var zoomText = UiFactory.CreateStatusLabel(
            DpiScaler.ScaleToPixel(56, DpiScaler.ToScaling(crop.DeviceDpi)), "拡大率（クリックで選択）");
        zoomText.TextAlign = ContentAlignment.MiddleCenter;
        zoomText.Cursor = Cursors.Hand;
        zoomText.Click += (_, _) => ShowZoomMenu();
        var zoomOutButton = UiFactory.CenterInStatusBar(UiFactory.CreateToolButton(AppIcon.ZoomOut, "縮小", () => crop.ZoomOut()));
        var zoomInButton = UiFactory.CenterInStatusBar(UiFactory.CreateToolButton(AppIcon.ZoomIn, "拡大", () => crop.ZoomIn()));
        var zoomFitButton = UiFactory.CenterInStatusBar(UiFactory.CreateToolButton(AppIcon.ZoomFit, "ウィンドウに合わせる", () => crop.ZoomFit()));

        var pointerLabel = UiFactory.CreateStatusLabel(0, "カーソル位置（画像ピクセル）");
        pointerLabel.AutoSize = false;
        // 文字は左寄せ（幅は基準の文字列 + 「W」。 値が基準より短いときは余りが右側に出る）
        pointerLabel.TextAlign = ContentAlignment.MiddleLeft;
        var sizeLabel = UiFactory.CreateStatusLabel(0, "プレビュー画像のサイズ");
        sizeLabel.AutoSize = false;
        sizeLabel.TextAlign = ContentAlignment.MiddleLeft;
        // 幅は「pt: 8888, 8888」「size: 8888 x 8888」+「W」をステータス バーの文字で測って決める（DIP。 表示のたびに DPI で拡大する）
        var statusFieldWidths = UiFactory.ResolveStatusFieldWidths();
        var savedFileLabel = UiFactory.CreateStatusLabel(0, "直前に保存したファイル名");
        var messageLabel = UiFactory.CreateStatusLabel(0);
        messageLabel.ForeColor = AppStyles.Announce;

        var statusBar = UiFactory.CreateStatusBar();
        var statusFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        // ファイル名と通知の間は全角 1 文字分の空きにする（幅は App.Core が単一所有する。
        // 空白のラベルを置くとラベルの余白まで加わり、全角 1 文字より広くなる）
        var nameAndMessage = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        var nameMessageGap = new Panel
        {
            Width = DpiScaler.ScaleToPixel(
                StatusBarMetrics.NameMessageGapWidth, DpiScaler.ToScaling(crop.DeviceDpi)),
            Height = UiFactory.StatusBarContentHeight,
            Margin = new Padding(0),
            BackColor = Color.Transparent,
        };
        nameAndMessage.Controls.AddRange([savedFileLabel, nameMessageGap, messageLabel]);
        statusFlow.Controls.AddRange([pointerLabel, sizeLabel, nameAndMessage]);

        var zoomPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        zoomPanel.Controls.AddRange([zoomOutButton, zoomSlider, zoomInButton, zoomFitButton, zoomText]);

        // 塗り（Fill）を先に追加する（WinForms は後から追加したものから辺へ寄せるため）
        statusBar.Controls.Add(statusFlow);
        statusBar.Controls.Add(zoomPanel);

        var templateBox = new TextBox
        {
            Width = 260,
            Font = AppStyles.ToolbarFont,
            MinimumSize = new Size(DpiScaler.ScaleToPixel(TemplateMinWidth, DpiScaler.ToScaling(crop.DeviceDpi)), 0),
            Text = viewModel.FileNameTemplateText,
            // ツールバーの行（30）の中で文字が垂直方向中央に来るよう、高さと上下の余白を揃える
            Height = 24,
            Margin = new Padding(3, 3, 3, 3),
        };
        UiFactory.AttachToolTip(templateBox, FileNameTemplate.BuildHelpText());
        templateBox.TextChanged += (_, _) => viewModel.FileNameTemplateText = templateBox.Text;

        var menuButton = new ToolButton(AppIcon.Menu, "メニュー");
        UiFactory.AttachToolTip(menuButton, "メニュー");
        var toolbar = UiFactory.CreateToolbar();
        toolbar.Controls.Add(menuButton);
        toolbar.Controls.Add(UiFactory.CreateSeparator());
        toolbar.Controls.Add(templateBox);
        var saveButton = UiFactory.CreateToolButton(AppIcon.Save, "保存", SaveImage, isBorderless: true);
        toolbar.Controls.Add(saveButton);

        // 自動保存のトグル（保存ボタンの右。 有効な間は画像が変わるたびに保存する）。
        // 選択状態は面の色で表すため、枠なしにせず既定のツールバー ボタンとして描く
        var autoSaveButton = UiFactory.CreateToolButton(
            null, "画像が変わったら自動で保存する", () => { }, "自動保存");
        autoSaveButton.Click += (_, _) => ToggleAutoSave();
        autoSaveButton.IsSelected = viewModel.AutoSave;
        // 高さは 4 UI 版で揃える（ToolbarMetrics.AutoSaveHeight。 端数は物理ピクセルへ丸める）。
        // 文字が縦に潰れないようフォントは小さくし、GDI+ の描画（UseCompatibleTextRendering）を使う
        autoSaveButton.Height = DpiScaler.ScaleToPixel(ToolbarMetrics.AutoSaveHeight, DpiScaler.ToScaling(crop.DeviceDpi));
        autoSaveButton.Font = new Font(autoSaveButton.Font.FontFamily, 8F);
        autoSaveButton.Padding = Padding.Empty;
        autoSaveButton.TextAlign = ContentAlignment.MiddleCenter;
        autoSaveButton.UseCompatibleTextRendering = true;
        toolbar.Controls.Add(autoSaveButton);

        toolbar.Controls.Add(UiFactory.CreateSeparator());
        toolbar.Controls.Add(UiFactory.CreateToolButton(
            AppIcon.ScreenSelect, "スクリーン選択で撮影", () => StartCapture(CaptureType.ScreenSelect), isBorderless: true));
        toolbar.Controls.Add(UiFactory.CreateToolButton(
            AppIcon.WindowSelect, "ウィンドウ選択で撮影", () => StartCapture(CaptureType.WindowSelect), isBorderless: true));
        toolbar.Controls.Add(UiFactory.CreateToolButton(
            AppIcon.AreaSelect, "範囲選択で撮影", () => StartCapture(CaptureType.AreaSelect), isBorderless: true));
        toolbar.Controls.Add(UiFactory.CreateSeparator());
        toolbar.Controls.Add(UiFactory.CreateToolButton(
            AppIcon.Crop, "切り出し（開始 / 確定 / キャンセル）", ToggleCrop, isBorderless: true));
        // 文字認識（OCR）。 結果は画像へ重ねて描き、認識した文字をその場に表示する。
        // 重ね表示中は選択中と分かる見た目にし、押すたびに表示と非表示を切り替える
        var textRecognitionButton = UiFactory.CreateToolButton(
            AppIcon.TextRecognition,
            viewModel.IsTextRecognitionAvailable ? TextRecognitionTexts.ToolTip : TextRecognitionTexts.UnavailableToolTip,
            () => _ = viewModel.ToggleTextRecognitionAsync(),
            isBorderless: true);
        textRecognitionButton.Enabled = viewModel.CanToggleTextRecognition;
        textRecognitionButton.IsSelected = viewModel.IsTextRecognitionVisible;
        toolbar.Controls.Add(textRecognitionButton);

        // 認識した文字のコピー（結果があるときだけ押せる）
        var textRecognitionCopyButton = UiFactory.CreateToolButton(
            AppIcon.Copy,
            TextRecognitionTexts.CopyToolTip,
            () => _ = viewModel.CopyRecognizedTextAsync(),
            isBorderless: true);
        textRecognitionCopyButton.Enabled = viewModel.HasTextRecognition;
        toolbar.Controls.Add(textRecognitionCopyButton);

        viewModel.PropertyChanged += (_, _) =>
        {
            textRecognitionButton.Enabled = viewModel.CanToggleTextRecognition;
            textRecognitionButton.IsSelected = viewModel.IsTextRecognitionVisible;
            textRecognitionCopyButton.Enabled = viewModel.HasTextRecognition;
        };

        // キャプチャ時にタスク バーを隠す（設定ページの同じ項目と連動する）。
        // 設定は ViewModel が単一の入口で、変更通知で表示を追従させる
        var hideTaskbarBox = new CheckBox
        {
            Text = "タスクバーを隠す",
            AutoSize = true,
            Font = AppStyles.ToolbarFont,
            Checked = viewModel.HideTaskbarOnCapture,
            Margin = new Padding(6, 6, 0, 0),
        };
        UiFactory.AttachToolTip(hideTaskbarBox, "キャプチャ時にタスク バーを隠す（撮影画像に写さない）");
        hideTaskbarBox.CheckedChanged += (_, _) => viewModel.HideTaskbarOnCapture = hideTaskbarBox.Checked;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.HideTaskbarOnCapture), StringComparison.Ordinal)
                && hideTaskbarBox.Checked != viewModel.HideTaskbarOnCapture)
            {
                hideTaskbarBox.Checked = viewModel.HideTaskbarOnCapture;
            }
        };
        toolbar.Controls.Add(UiFactory.CreateSeparator());
        toolbar.Controls.Add(hideTaskbarBox);

        // 幅は入力された文字列の幅に合わせる（最小 100 DIP・上限はツールバーが折り返さない幅）。
        // 上限を取るのは、幅を広げすぎるとツールバーのアイコンが 2 段になるため（他の UI 版と同じ）。
        void UpdateTemplateWidth()
        {
            var scaling = DpiScaler.ToScaling(crop.DeviceDpi);
            var minimum = DpiScaler.ScaleToPixel(TemplateMinWidth, scaling);
            var textWidth = TextRenderer.MeasureText(templateBox.Text, templateBox.Font).Width;
            var desired = Math.Max(minimum, textWidth + DpiScaler.ScaleToPixel(TemplateTextPadding, scaling));

            var others = 0;
            foreach (Control child in toolbar.Controls)
            {
                if (!ReferenceEquals(child, templateBox) && child.Visible)
                {
                    others += child.Width + child.Margin.Horizontal;
                }
            }

            var available = toolbar.ClientSize.Width - others - templateBox.Margin.Horizontal;
            templateBox.Width = available > minimum ? Math.Min(desired, available) : minimum;
        }

        templateBox.TextChanged += (_, _) => UpdateTemplateWidth();
        toolbar.SizeChanged += (_, _) => UpdateTemplateWidth();
        UpdateTemplateWidth();

        var root = new Panel { Dock = DockStyle.Fill, BackColor = AppStyles.PageBackground };
        var content = new Panel { Dock = DockStyle.Fill };
        content.Controls.Add(canvas);
        root.Controls.Add(content);
        root.Controls.Add(toolbar);
        root.Controls.Add(statusBar);

        // メニューは 1 度だけ作り、以降は同じインスタンスを表示する。
        // 表示のたびに作って破棄すると、WinForms のメニュー フィルターが破棄済みのメニューを参照し、
        // ウィンドウの非アクティブ化の際に ObjectDisposedException で落ちる（実測）。
        // 破棄はページの破棄に合わせる
        ToolStripMenuItem? saveMenuItem = null;
        var menu = CreateMenu();
        root.Disposed += (_, _) =>
        {
            menu.Dispose();
            zoomMenu.Dispose();
        };
        menuButton.Click += (_, _) => menu.Show(menuButton, new Point(0, menuButton.Height));
        crop.ZoomChanged += OnZoomChanged;
        zoomSlider.ValueChanged += (_, _) =>
        {
            if (syncingZoomSlider)
            {
                return;
            }

            syncingZoomSlider = true;
            crop.ZoomPercent = zoomSlider.Value;
            syncingZoomSlider = false;
        };

        crop.ViewportChanged += (_, _) => captureSession.NotifyViewportChanged();

        // 注釈の無い場所の操作（パン・ズーム・ホバー・ダブルクリック・右クリック）は、注釈レイヤーが
        // 受け取ってここへ渡す（入力の所有者は注釈レイヤー。 座標はプレビューと同じ）。
        annotation.Layer.PreviewGestureRequested += (_, e) => ForwardAnnotationGesture(e);
        annotation.Layer.AddMenuRequested += (_, e) => ShowAnnotationAddMenu(new Point((int)e.X, (int)e.Y));

        void ForwardAnnotationGesture(AnnotationPreviewGestureEventArgs e)
        {
            var position = new Point((int)e.X, (int)e.Y);
            var esPoint = new EsPoint(e.X, e.Y);
            // 文字認識の結果を表示している間は、文字の上のドラッグを選択に使う（文字の無い場所は従来どおりパン）
            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.DragStart when TryBeginTextSelection(esPoint):
                    return;
                case AnnotationPreviewGesture.DragMove when isSelectingText:
                    ExtendTextSelection(esPoint);
                    return;
                case AnnotationPreviewGesture.DragEnd when isSelectingText:
                    isSelectingText = false;
                    return;
                case AnnotationPreviewGesture.DoubleClick when TrySelectTextWord(esPoint):
                    return;
                case AnnotationPreviewGesture.DoubleClick when !captureSession.IsCropping
                    && viewModel.HasPreviewImage
                    && crop.ResolveImageRectViewport().Contains(esPoint):
                    ToggleCrop();
                    return;
            }

            switch (e.Gesture)
            {
                case AnnotationPreviewGesture.Press:
                    // 外観フライアウトは枠なしウィンドウへ出しているため、ウィンドウ内の押下はここへ届かない。
                    // 画像側の押下は常に「外側」なので閉じる（実測 2026-11-23）。
                    if (annotation.IsStylePanelOpen)
                        annotation.CloseStylePanel();

                    break;
                case AnnotationPreviewGesture.DragStart:
                    crop.BeginPan(esPoint);
                    break;
                case AnnotationPreviewGesture.DragMove:
                    crop.PanTo(esPoint);
                    break;
                case AnnotationPreviewGesture.DragEnd:
                    crop.EndPan();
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
                        new EsVector(0, e.WheelDelta), panAxis, zoomDirection, esPoint);
                    break;
                case AnnotationPreviewGesture.Hover:
                    OnPointerMoved(position);
                    break;
                case AnnotationPreviewGesture.Leave:
                    viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
                    break;
            }
        }

        void ShowAnnotationAddMenu(Point location)
        {
            if (viewModel.PreviewImage is null)
            {
                return;
            }

            var addMenu = new ContextMenuStrip();

            // 文字認識の結果を表示している間は画像のメニュー（切り出し・注釈の追加）を出さない。
            // 文字の上で右クリックしたときだけ、選択方式の切り替えを出す（文字の無い場所では何も出さない）
            if (viewModel.IsTextRecognitionVisible)
            {
                if (!viewModel.TryHitTestRecognizedText(
                        new EsPoint(location.X, location.Y), crop.ResolveImageRectViewport(), out _))
                {
                    return;
                }

                addMenu.ShowCheckMargin = true;
                addMenu.ShowImageMargin = false;
                addMenu.Items.Add(CreateTextRecognitionSelectionMenuItem(
                    TextRecognitionSelectionModeDisplay.LineMenuText,
                    TextRecognitionSelectionMode.Line));
                addMenu.Items.Add(CreateTextRecognitionSelectionMenuItem(
                    TextRecognitionSelectionModeDisplay.RectangleMenuText,
                    TextRecognitionSelectionMode.Rectangle));
                addMenu.Show(annotation, location);
                return;
            }

            var cropItem = new ToolStripMenuItem("切り出し");
            cropItem.Click += (_, _) =>
            {
                if (!captureSession.IsCropping)
                {
                    ToggleCrop();
                }
            };
            var frame = new ToolStripMenuItem("枠線を追加");
            frame.Click += (_, _) => annotation.Layer.AddFrameAt(new EsPoint(location.X, location.Y));
            var bubble = new ToolStripMenuItem("吹き出しを追加");
            bubble.Click += (_, _) => annotation.Layer.AddBubbleAt(new EsPoint(location.X, location.Y));
            addMenu.Items.Add(cropItem);
            addMenu.Items.Add(frame);
            addMenu.Items.Add(bubble);
            addMenu.Show(annotation, location);
        }

        ToolStripMenuItem CreateTextRecognitionSelectionMenuItem(string text, TextRecognitionSelectionMode mode)
        {
            var item = new ToolStripMenuItem(text) { Checked = viewModel.TextRecognitionSelectionMode == mode };
            item.Click += (_, _) => viewModel.TextRecognitionSelectionMode = mode;
            return item;
        }
        // 入力はズームビューが受け取る（切り出しビュー自身は子へ入力を渡すだけのため）
        crop.MouseMove += (_, e) => OnPointerMoved(e.Location);
        // 注釈レイヤーが入力を受ける間も、ポインタ位置の表示・ホイールのズーム・ドラッグのパンを
        // プレビューへ渡す（レイヤーは透過するが、編集コントロールが受け取るためここで転送する）。
        annotation.MouseMove += (_, e) => OnPointerMoved(e.Location);
        annotation.MouseWheel += (_, e) => crop.ZoomByWheel(
            e.Delta > 0 ? ZoomDirection.In : ZoomDirection.Out,
            new EsPoint(e.X, e.Y));
        annotation.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && !annotation.Layer.HitTest(new EsPoint(e.Location.X, e.Location.Y)))
            {
                crop.BeginPan(new EsPoint(e.X, e.Y));
            }
        };
        annotation.MouseMove += (_, e) => crop.PanTo(new EsPoint(e.X, e.Y));
        annotation.MouseUp += (_, _) => crop.EndPan();

        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.PreviewImage))
            {
                crop.Source = viewModel.PreviewImage;
                crop.ClearLoupe();
                crop.NotifyViewportChanged();
                SyncAnnotation();
            }

            // 保存後のインクリメント等、ViewModel 側で変わったテンプレートを入力欄へ戻す
            // （戻さないと、次に入力した文字列で古い値が上書きされ、番号が戻る）
            if (e.PropertyName is nameof(MainViewModel.FileNameTemplateText)
                && !string.Equals(templateBox.Text, viewModel.FileNameTemplateText, StringComparison.Ordinal))
            {
                templateBox.Text = viewModel.FileNameTemplateText;
            }

            UpdateStatus();
        };

        ApplyAppearance();
        crop.Source = viewModel.PreviewImage;
        UpdateStatus();

        return new PageContent(root, OnActivated: ApplyAppearance, OnShortcut: HandleShortcut);

        // ────────────────────────────────────────────────────────────────
        // ローカル関数（操作はすべてここへ集約する。 ページの状態を閉じ込める）
        // ────────────────────────────────────────────────────────────────

        // テーマと外観の設定をコントロールへ反映する。
        void ApplyAppearance()
        {
            var pageBackground = AppStyles.PageBackground;
            toolbar.BackColor = AppStyles.BarBackground;
            statusBar.BackColor = pageBackground;
            statusFlow.BackColor = pageBackground;
            zoomPanel.BackColor = pageBackground;
            root.BackColor = pageBackground;
            // ファイル名と通知の間の空きは DPI で物理ピクセルが変わるため、表示のたびに合わせ直す
            var statusScaling = DpiScaler.ToScaling(statusBar.DeviceDpi);
            nameMessageGap.Width = DpiScaler.ScaleToPixel(StatusBarMetrics.NameMessageGapWidth, statusScaling);
            // 幅 = 基準の文字列の推奨幅 + 「W」（規則は StatusBarMetrics が単一所有する。
            // 実測は TextRenderer が物理ピクセルで返す）。
            // 余白（Margin・Padding）は 0 にする（足すと「W」より広くなる）
            pointerLabel.Width = Math.Max(1, (int)Math.Ceiling(statusFieldWidths.Position));
            pointerLabel.Margin = new Padding(0);
            pointerLabel.Padding = new Padding(0);
            sizeLabel.Width = Math.Max(1, (int)Math.Ceiling(statusFieldWidths.ImageSize));
            sizeLabel.Margin = new Padding(0);
            sizeLabel.Padding = new Padding(0);
            // 空きは幅に含めてあるため、次の項目の左余白も 0 にする
            // （加わると空きが「W」より広くなる）。
            // 上下の余白は中央揃えのため残す（0 にすると文字が上へずれる）
            UiFactory.SetStatusLabelSideMargins(savedFileLabel, 0, 6);
            // 画像領域（プレビューの下地）だけは他の UI 版と同じ色にする（色は AppPalette が単一所有する）
            canvas.BackColor = AppStyles.ImageAreaBackground;
            annotation.BackColor = AppStyles.ImageAreaBackground;
            templateBox.ForeColor = AppStyles.Foreground;
            templateBox.BackColor = pageBackground;
            hideTaskbarBox.ForeColor = AppStyles.Foreground;
            hideTaskbarBox.BackColor = AppStyles.BarBackground;
            zoomSlider.BackColor = pageBackground;

            // Fit は影も含めて収める（画像の周囲に影を描くため、その分だけ内側へ収めた大きさで計算する）
            crop.Appearance = ZoomViewAppearance.Default with
            {
                BackgroundColor = AppStyles.ImageAreaBackground,
                ShowScrollBars = true,
                FitInset = ThumbnailShadowPlan.Default.BlurRadius,
            };
            crop.CenterAlign = viewModel.CenterAlign;

            // 選択中のラベルの文言はコアが単一所有する（アプリ固有の文言をここで組み立てない）
            crop.OperationTextProvider = () => CaptureLabelTexts.GetOperationText(crop.Mode);
            crop.SizeLabelOverrideProvider = () =>
                CropLabelTexts.ResolveSizeLabel(crop.HasSelection, crop.SelectionSourceRect, crop.ZoomPercent);

            foreach (var label in new[] { pointerLabel, sizeLabel, savedFileLabel, messageLabel, zoomText })
            {
                label.ForeColor = AppStyles.Foreground;
            }

            // 通知メッセージだけは強調色にする（上の一括設定より後に置く）
            messageLabel.ForeColor = AppStyles.Announce;

            ApplySessionSettings();
        }

        // 設定（外観・動作）を撮影セッションへ反映する。
        void ApplySessionSettings()
        {
            try
            {
                captureSession.AppearanceSettings =
                    CaptureSettingsMapper.From(settingsService.Current, DpiScaler.ToScaling(owner.DeviceDpi));
                ApplyCaptureSource(captureSession, settingsService.Current);
            }
            catch (Exception ex) when (EsErrors.IsRecoverable(ex))
            {
                // 設定の検証（範囲外の値）で例外になっても UI を壊さない
                s_logger.LogSettingsApplyError(ex, nameof(CaptureSessionControl.AppearanceSettings));
            }
        }

        // ズーム率の変化をスライダと表示へ反映する。
        void OnZoomChanged(object? sender, ZoomChangedEventArgs e)
        {
            zoomText.Text = UiFactory.FormatNumber(Math.Round(e.ZoomPercent), "0") + "%";
            viewModel.ZoomDisplayText = zoomText.Text;
            zoomInButton.Enabled = e.CanZoomIn;
            zoomOutButton.Enabled = e.CanZoomOut;

            // スライダ → ズームの同期中は値を戻さない（往復で無限ループになるのを防ぐ）
            if (syncingZoomSlider)
            {
                return;
            }

            syncingZoomSlider = true;
            zoomSlider.Value = Math.Clamp((int)Math.Round(e.ZoomPercent), zoomSlider.Minimum, zoomSlider.Maximum);
            syncingZoomSlider = false;
        }

        // ステータスバーの表示を ViewModel の状態へ合わせる。
        void UpdateStatus()
        {
            pointerLabel.Text = viewModel.PointerDisplayText;
            sizeLabel.Text = viewModel.ImageSizeDisplayText;
            savedFileLabel.Text = viewModel.SavedFileName;
            messageLabel.Text = viewModel.StatusMessage;

            // 保存できない間（未変更・初期画像・テンプレート無効）はボタンとメニューを無効にする（灰色表示）
            var canSave = viewModel.CanSave;
            saveButton.Enabled = canSave;
            if (saveMenuItem is not null)
            {
                saveMenuItem.Enabled = canSave;
            }
        }

        // 自動保存の有効・無効を切り替える。
        void ToggleAutoSave()
        {
            viewModel.AutoSave = !viewModel.AutoSave;
            autoSaveButton.IsSelected = viewModel.AutoSave;
        }

        // 撮影を開始する。
        void StartCapture(CaptureType type) => CaptureFlow.Start(type, captureSession, owner);

        // プレビュー画像を保存する。
        void SaveImage()
        {
            if (!viewModel.CanSave)
            {
                // 実行できない理由の文言はコアが単一所有する
                viewModel.StatusMessage = StatusMessages.SaveUnavailable(
                    viewModel.HasInvalidTemplate, viewModel.ValidationMessage);
                return;
            }

            _ = SaveImageCoreAsync();
        }

        // 保存を実行する（失敗の通知はコア（SaveImageAsync）が行う）。
        async Task SaveImageCoreAsync()
            => await viewModel.SaveImageAsync().ConfigureAwait(true);

        // クリップボードの画像を貼り付ける（成否の通知はコアが行う）。
        async Task PasteCoreAsync()
            => await viewModel.PasteFromClipboardAsync().ConfigureAwait(true);

        // 切り出しの開始・確定・キャンセルを 1 つの操作で切り替える。
        void ToggleCrop()
        {
            switch (captureSession.ResolveCropAction())
            {
                case CropSessionAction.Start:
                    _ = StartCropCoreAsync();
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

        // 切り出しセッションを開始し、確定した範囲で画像を切り出す。
        // 切り出しの対象画像は切り出しビューが保持する（画像を別引数で渡さない）。
        // 確定で切り出し範囲、キャンセルで 0x0 の空矩形、開始できなかった場合は null が返る。
        // 切り出しの直前の画像は MainViewModel.ApplyPixelEdit が履歴へ積む（ここでは積まない）。
        async Task StartCropCoreAsync()
        {
            // 切り出し中は注釈を隠す（注釈が切り出し範囲の選択を妨げないようにする）
            annotation.Visible = false;
            EsRectInt? bounds;
            try
            {
                bounds = await captureSession.StartCropAsync(crop, owner).ConfigureAwait(true);
            }
            finally
            {
                annotation.Visible = true;
            }
            if (bounds is not { } rect || rect.IsEmpty)
            {
                return;
            }

            viewModel.CropPreviewCommand.Execute(rect);
        }

        // カーソル移動を座標表示へ反映する。
        void OnPointerMoved(Point location)
        {
            // クライアント座標（物理ピクセル）→ ビューポート座標（DIP）→ 対象座標（元画像ピクセル）の順に変換する
            // （座標変換の規則は CaptureSelectorControl が単一所有する）
            var scaling = DpiScaler.ToScaling(crop.ResolveDeviceDpi());
            var viewport = new EsPoint(
                DpiScaler.ToDip(location.X, scaling), DpiScaler.ToDip(location.Y, scaling));
            var source = crop.ClientToSource(viewport);

            // 画像の外（余白）では座標を表示しない（他の UI 版と同じ "-" 表示）。
            // 判定は変換結果の範囲で行う（表示矩形の大きさに依存せず、倍率・中央寄せの影響を受けない）
            if (viewModel.PreviewImage is not { } image ||
                source.X < 0 || source.Y < 0 ||
                source.X >= image.Size.Width || source.Y >= image.Size.Height)
            {
                viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
                UpdateStatus();
                return;
            }

            viewModel.PointerDisplayText = StatusBarTexts.FormatPointer(
                (int)Math.Round(source.X), (int)Math.Round(source.Y));
            UpdateStatus();
        }

        // メニュー（画像の操作・撮影・切り出し）を組み立てる。
        // 表示は menuButton の購読が行い、破棄は root の破棄に合わせる（同じインスタンスを使い回す）。
        ContextMenuStrip CreateMenu()
        {
            var menuStrip = new ContextMenuStrip();
            saveMenuItem = AddMenuItem(menuStrip, "画像を保存", "Ctrl+S", SaveImage, AppIcon.Save);
            AddMenuItem(menuStrip, "注釈を開く", "", () => _ = OpenAnnotationsAsync(annotation, viewModel, owner, viewModel.SaveFolderPathResolved));
            var deleteAnnotationMenuItem = AddMenuItem(menuStrip, "注釈を削除", "Delete", () =>
            {
                if (annotation.Layer.TryDeleteSelected())
                {
                    viewModel.StatusMessage = StatusMessages.AnnotationDeleted();
                }
            });
            deleteAnnotationMenuItem.Enabled = annotation.Layer.Selected is not null;
            annotation.Layer.SelectionChanged += (_, _) =>
                deleteAnnotationMenuItem.Enabled = annotation.Layer.Selected is not null;
            AddMenuItem(menuStrip, "コピー", "Ctrl+C", () => _ = viewModel.CopyToClipboardAsync());
            AddMenuItem(menuStrip, "貼り付け", "Ctrl+V", () => _ = PasteCoreAsync());
            menuStrip.Items.Add(new ToolStripSeparator());
            AddMenuItem(menuStrip, "元に戻す", "Ctrl+Z", () => UndoEdit(annotation, services, ApplyAppearance));
            AddMenuItem(menuStrip, "元に戻すを取り消す", "Ctrl+Y", () => RedoEdit(annotation, services, ApplyAppearance));
            menuStrip.Items.Add(new ToolStripSeparator());
            // 撮影のショートカットはグローバル ホットキーの設定を表示する（キー処理はホットキーが担う）
            var hotKeys = settingsService.Current;
            AddMenuItem(menuStrip, "撮影 - スクリーン選択", hotKeys.SelectScreenHotKey.ToString(),
                () => StartCapture(CaptureType.ScreenSelect), AppIcon.ScreenSelect);
            AddMenuItem(menuStrip, "撮影 - ウィンドウ選択", hotKeys.WindowSelectHotKey.ToString(),
                () => StartCapture(CaptureType.WindowSelect), AppIcon.WindowSelect);
            AddMenuItem(menuStrip, "撮影 - 範囲選択", hotKeys.AreaSelectHotKey.ToString(),
                () => StartCapture(CaptureType.AreaSelect), AppIcon.AreaSelect);
            menuStrip.Items.Add(new ToolStripSeparator());
            AddMenuItem(menuStrip, "切り出し", "Ctrl+R", ToggleCrop, AppIcon.Crop);
            AddMenuItem(menuStrip, "Text - 文字認識", "", () => _ = viewModel.RecognizeTextAsync(), AppIcon.TextRecognition);
            AddMenuItem(menuStrip, "Text - 認識した文字をコピー", "", () => _ = viewModel.CopyRecognizedTextAsync(), AppIcon.Copy);
            AddMenuItem(menuStrip, "Text - 表としてコピー", "", () => _ = viewModel.CopyRecognizedTextTableAsync());
            AddMenuItem(menuStrip, "Text - 1 行にまとめてコピー", "", () => _ = viewModel.CopyRecognizedTextSingleLineAsync());
            AddMenuItem(menuStrip, "Text - 重ね表示を終了", "", () => viewModel.CloseTextRecognitionCommand.Execute(null));
            menuStrip.Items.Add(new ToolStripSeparator());
            AddMenuItem(menuStrip, "ファイル名テンプレートを編集", "", () => templateBox.Focus());
            return menuStrip;
        }

        // 拡大率の選択肢を組み立てる（値と並びは App.Core の ZoomMenuLevels が単一所有する）。
        // 先頭の「自動」は Fit（画像をウィンドウへ合わせる）へ戻す。
        // メニューは 1 度だけ作り、以降は同じインスタンスを表示する（破棄の理由は CreateMenu と同じ）
        ContextMenuStrip CreateZoomMenu()
        {
            var zoomMenuStrip = new ContextMenuStrip();
            AddMenuItem(zoomMenuStrip, "自動", "", crop.ZoomFit);
            foreach (var level in ZoomMenuLevels.All)
            {
                var zoom = level;
                AddMenuItem(zoomMenuStrip, UiFactory.FormatNumber(zoom, "0") + "%", "", () => crop.ZoomPercent = zoom);
            }

            return zoomMenuStrip;
        }

        // 拡大率の選択肢をステータス バーの拡大率の上へ出す。
        void ShowZoomMenu()
            => zoomMenu.Show(zoomText, new Point(0, -zoomMenu.Height - zoomText.Height));

        // ページ固有のショートカット キーを処理する。
        bool HandleShortcut(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;

            // 保存（Ctrl+S）は文字編集のショートカットではないため、テキスト入力中でも行う
            // （テンプレート欄へ入力した直後に保存できず、フォーカスを移す操作を強いるのを避ける）
            if ((keyData & Keys.Control) == Keys.Control && key == Keys.S)
            {
                SaveImage();
                return true;
            }

            // テキスト入力中のショートカットは文字編集を優先する
            // （Ctrl+V を画像の貼り付けとして横取りすると、テンプレート欄へ文字列を貼れない）
            if (IsTextInputFocused())
            {
                return false;
            }

            if ((keyData & Keys.Control) != Keys.Control)
            {
                return false;
            }

            switch (key)
            {
                case Keys.C:
                    // 文字認識の結果があるときは、選択した文字（未選択なら全体）をコピーする
                    _ = viewModel.HasTextRecognition
                        ? viewModel.CopyRecognizedTextAsync()
                        : viewModel.CopyToClipboardAsync();
                    return true;
                case Keys.V:
                    _ = PasteCoreAsync();
                    return true;
                case Keys.Z:
                    UndoEdit(annotation, services, ApplyAppearance);
                    return true;
                case Keys.Y:
                    RedoEdit(annotation, services, ApplyAppearance);
                    return true;
                case Keys.R:
                    ToggleCrop();
                    return true;
                default:
                    return false;
            }
        }

        // テキスト入力中のコントロールにフォーカスがあるかどうか。
        // 入力中はページのショートカット（Ctrl+C/V/Z/Y）を横取りしない（文字編集を優先する）。
        // 注釈の本文の編集中も同じ（入力欄は専用のコントロールであり、本文の取り消しを優先する）。
        bool IsTextInputFocused()
        {
            var focused = owner.ActiveControl;
            return focused is TextBoxBase or ComboBox or NumericUpDown || annotation.IsEditing;
        }
    }

    /// <summary>元に戻す（注釈の履歴を先に戻し、尽きたら画像の履歴を戻す）。</summary>
    /// <param name="annotation">注釈の編集コントロール（履歴の保持者）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（画像の履歴の所有者）。</param>
    /// <param name="restore">画像を復元した後の後処理（外観の再適用。 省略可）。</param>
    /// <remarks>
    /// <b>1 つの Ctrl+Z で連続して戻せる</b>ように、注釈の履歴を先に扱う（注釈は画像に属する）。
    /// 注釈の履歴は注釈コントロール（EsUtil）が保持し、画像の複製を持たない（履歴を軽く保つ）。
    /// </remarks>
    private static void UndoEdit(AnnotationEditorPanel annotation, AppServices services, Action? restore = null)
    {
        if (annotation.Layer.CanUndo && annotation.Layer.TryUndo())
        {
            return;
        }

        EditHistory.Undo(services.Main, services.UndoHistory, restore);
    }

    /// <summary>やり直す（注釈の履歴を先に戻し、尽きたら画像の履歴を戻す）。</summary>
    /// <param name="annotation">注釈の編集コントロール（履歴の保持者）。</param>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（画像の履歴の所有者）。</param>
    /// <param name="restore">画像を復元した後の後処理（外観の再適用。 省略可）。</param>
    private static void RedoEdit(AnnotationEditorPanel annotation, AppServices services, Action? restore = null)
    {
        if (annotation.Layer.CanRedo && annotation.Layer.TryRedo())
        {
            return;
        }

        EditHistory.Redo(services.Main, services.UndoHistory, restore);
    }

    /// <summary>保存済みの注釈ファイルを開く（元画像と注釈を読み直す）。</summary>
    /// <param name="annotation">注釈の編集コントロール。</param>
    /// <param name="viewModel">アプリのメイン ViewModel。</param>
    /// <param name="owner">ダイアログのオーナー。</param>
    /// <param name="saveFolder">既定のフォルダ（保存フォルダ）。</param>
    /// <returns>開く処理の非同期タスク。</returns>
    /// <remarks>
    /// <b>元画像も読み直す</b>: 注釈は元画像に属するため、注釈だけを差し替えると別の画像の注釈になる。<br/>
    /// <b>元画像が見つからない場合は開かない</b>: 注釈だけを開いても表示できないため、理由を利用者へ伝える。
    /// </remarks>
    private static Task OpenAnnotationsAsync(AnnotationEditorPanel annotation, MainViewModel viewModel, Form owner, string saveFolder)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "注釈を開く",
            Filter = "注釈ファイル (*.annotations.json)|*.annotations.json|すべてのファイル (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(saveFolder) ? saveFolder : string.Empty,
        };

        if (dialog.ShowDialog(owner) != DialogResult.OK)
        {
            return Task.CompletedTask;
        }

        try
        {
            var document = annotation.Layer.LoadDocument(dialog.FileName);
            var imagePath = AnnotationCore.ResolveImagePath(dialog.FileName, document);
            if (imagePath is null)
            {
                MessageBox.Show(
                    owner,
                    "注釈ファイルに対応する元画像が見つかりません。 元画像を同じフォルダへ置いてから開いてください。",
                    "注釈を開く",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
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
            s_logger.LogAnnotationOpenError(ex, dialog.FileName);
            MessageBox.Show(
                owner,
                "注釈ファイルを開けませんでした。 ファイルが壊れている可能性があります。",
                "注釈を開く",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        return Task.CompletedTask;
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

    /// <summary>撮影結果をプレビューへ反映する。</summary>
    /// <param name="services">アプリ全体で共有するコアオブジェクト（履歴の所有者）。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（画像の所有者）。</param>
    /// <param name="e">撮影結果。 キャンセル時は結果が空。</param>
    /// <remarks>
    /// 1. 撮影前に表示していた画像を履歴へ積む（撮影前の状態へ戻せるようにする）。<br/>
    /// 2. 撮影結果をプレビューへ設定する（画素は読み取りの面と共有され、実体は読み取りの面が保持する）。<br/>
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

    /// <summary>上書きの確認ダイアログを表示する。</summary>
    /// <param name="owner">ダイアログのオーナー。</param>
    /// <param name="viewModel">アプリのメイン ViewModel（付随ファイルの有無を判定する）。</param>
    /// <param name="fileName">既に存在するファイル名。</param>
    /// <returns>上書きする場合は true。</returns>
    private static bool ConfirmOverwrite(Form owner, MainViewModel viewModel, string fileName)
        => MessageBox.Show(
            owner,
            viewModel.HasPendingAnnotationSave
                ? $"ファイル「{fileName}」は既に存在します。上書きしますか？\n注釈のファイル（*.annotations.json / *.annotated.*）も上書きします。"
                : $"ファイル「{fileName}」は既に存在します。上書きしますか？",
            "上書き確認",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    /// <summary>メニューへ 1 項目を追加する。</summary>
    /// <param name="menu">対象のメニュー。</param>
    /// <param name="text">表示する文言。</param>
    /// <param name="shortcut">右端へ表示するショートカット（表示のみ）。</param>
    /// <param name="action">選択時の処理。</param>
    /// <param name="icon">メニュー項目に表示するアイコン。</param>
    private static ToolStripMenuItem AddMenuItem(ContextMenuStrip menu, string text, string shortcut, Action action, AppIcon? icon = null)
    {
        var item = new ToolStripMenuItem(text);
        if (icon is { } appIcon)
        {
            var size = Math.Max(1, (int)Math.Round(ToolbarMetrics.IconSize * DpiScaler.ToScaling(menu.DeviceDpi)));
            var image = IconLoader.Create(appIcon, size, AppStyles.Foreground);
            item.Image = image;
            menu.Disposed += (_, _) => image.Dispose();
        }

        if (shortcut.Length > 0)
        {
            item.ShortcutKeyDisplayString = shortcut;
        }

        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }
}
