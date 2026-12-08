using System.ComponentModel;
using System.Globalization;
using DrawingColor = System.Drawing.Color;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Input;
using EsUtil.Platform.Core;
using EsUtil.SaveEvidence.App.AvaloniaUI.Controls;
using EsUtil.SaveEvidence.App.AvaloniaUI.Icons;
using EsUtil.SaveEvidence.App.AvaloniaUI.Logging;
using EsUtil.SaveEvidence.App.Core.Icons;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Feature.TextRecognition;
using EsUtil.SaveEvidence.Parts.CapturePreview.AvaloniaUI.Crop;
using EsUtil.SaveEvidence.Parts.CapturePreview.AvaloniaUI.Session;
using EsUtil.SaveEvidence.Parts.CapturePreview.AvaloniaUI.ZoomView;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Crop;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Overlay;
using EsUtil.Ui.AvaloniaUI.Interop;
using EsUtil.Ui.AvaloniaUI.Interop.Imaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using EsUtil.Feature.Annotation.Core.Contract;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Views.Pages;

/// <summary>画像プレビュー・切出し・ズーム・ルーペ機能を提供するキャプチャページ。</summary>
/// <remarks>
/// MainWindow から分離された画像キャプチャ関連の全機能を提供する。<br/>
/// CaptureSessionControl による領域選択・切出し、CropViewControl（ズーム + 領域選択 + ルーペを内包）
/// によるズーム制御、ルーペ表示を統一的に管理する。<br/>
/// MainWindow とは <see cref="CapturePage.Initialize"/>（初期化）と
/// <see cref="Views.MainWindow.StartSelectionModeAsync"/>（キャプチャ開始）で連携する。<br/>
/// Ctrl ショートカット（保存 / コピー / 貼り付け / Undo / Redo / 切り出し / ズーム）は
/// <see cref="OnGlobalKeyDown"/> で一括処理する。<br/>
/// Undo / Redo スタックは DI シングルトン（<see cref="UndoHistory"/>）から取得し、UndoPage と共有する。
/// </remarks>
public sealed partial class CapturePage : UserControl
{
    // ====================================================================
    // 依存
    // ====================================================================
    private MainViewModel _viewModel = null!;

    private ISettingsService _settingsService = null!;

    /// <summary>Parts.CapturePreview.ControlAvaloniaUI の公開 Facade（Crop セッションの窓口）。</summary>
    private CaptureSessionControl _captureSessionControl = null!;

    /// <summary>進行中の Crop セッションの Task。</summary>
    private Task<EsRectInt?>? _cropTask;

    /// <summary>プレビューの表示用画像（ViewModel の画像を借りて包む非所有アダプタ）。 差し替え時に本ページが破棄する。</summary>
    /// <remarks><see cref="IImage"/> は非所有の契約のため、設定しただけでは破棄されない（射影が残る）。</remarks>
    private EsBitmapAdapter? _cropViewSource;

    /// <summary>注釈の文書（現在のプレビュー画像に属する）。 画像を差し替えると作り直す。</summary>
    private AnnotationDocument? _annotationDocument;

    /// <summary>注釈の編集モードかどうか。</summary>

    /// <summary>注釈の文書を作り直している最中かどうか（利用者の変更として扱わない）。</summary>
    private bool _isResettingAnnotationDocument;

    // Undo スタック（DI から取得するシングルトン。 UndoPage と共有）
    private readonly UndoHistory _undoHistory = null!;

    // 親Window参照（Loaded まで待たずに Initialize で確保）
    private Window? _parentWindow;

    // キャプチャ中フラグ
    private bool _isCaptureInProgress;

    /// <summary>Ctrl ショートカットを登録したウィンドウ（未添付の間は null）。</summary>
    /// <remarks>
    /// ページ内にフォーカスが無い場合（ナビゲーションやウィンドウ自身にフォーカスがある場合）も<br/>
    /// ショートカットを効かせるため、ページではなくウィンドウ（<see cref="TopLevel"/>）へ登録する。
    /// </remarks>
    private TopLevel? _shortcutTopLevel;

    /// <summary>文字の選択をドラッグで行っているかどうか。</summary>
    private bool _isSelectingText;

    // アプリケーションロガー
    private static readonly ILogger s_logger = AppLog.CreateLogger("CapturePage");

    // ====================================================================
    // 構築
    // ====================================================================

    /// <summary>CapturePage を初期化する。</summary>
    public CapturePage()
    {
        InitializeComponent();

        if (Design.IsDesignMode) return;

        ApplyStatusFieldWidths();

        // Undo / Redo スタックは DI から取得する（UndoPage と同一インスタンスを共有するため）
        _undoHistory = Program.ServiceProvider.GetRequiredService<UndoHistory>();
    }

    /// <summary>マウスポインタ位置・画像サイズの表示幅と右側の余白を、ステータス バーの文字で測って決める。</summary>
    /// <remarks>
    /// <b>基準の文字列と規則はコアが単一所有する</b>（<see cref="StatusBarMetrics.ResolveFieldWidths(Func{string, double})"/>）。
    /// 文字の送り幅はフォントと文字整形の実装で決まるため、測るのは UI の仕事である。<br/>
    /// 値を固定すると、座標が変わるたびに右側の項目が動いて読みにくい（実測）。
    /// </remarks>
    private void ApplyStatusFieldWidths()
    {
        var typeface = new Typeface(PointerText.FontFamily, PointerText.FontStyle, PointerText.FontWeight, PointerText.FontStretch);

        // TextBlock は文字の左右に内部余白を足さない（推奨幅 = 送り幅）ため、幅はそのまま使える
        var widths = StatusBarMetrics.ResolveFieldWidths(text => MeasureText(typeface, text));

        // 幅 = 基準の文字列（「pt: 8888, 8888」「size: 8888 x 8888」）+ 「W」
        // （規則は StatusBarMetrics が単一所有する）。 文字は左寄せにし、余白は 0 にする
        // （足すと「W」より広くなる）
        PointerText.Width = widths.Position;
        PointerText.Margin = default;
        ImageSizeText.Width = widths.ImageSize;
        ImageSizeText.Margin = default;
    }

    /// <summary>ステータス バーの文字で文字列の描画幅（DIP）を測る。</summary>
    /// <param name="typeface">測る文字の書体。</param>
    /// <param name="text">測る文字列。</param>
    /// <returns>描画幅（DIP）。</returns>
    private static double MeasureText(Typeface typeface, string text)
        => new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
            StatusBarMetrics.FontSize, Brushes.Black).Width;

    /// <summary>ビジュアル ツリーへ添付されたときに Ctrl ショートカットをウィンドウへ登録する。</summary>
    /// <param name="e">添付の情報。</param>
    /// <remarks>
    /// ページ内にフォーカスが無い場合もショートカットを効かせるため、ページではなく<br/>
    /// <see cref="TopLevel"/>（ウィンドウ）へトンネル段階で登録する。<br/>
    /// 表示されていない間は <see cref="OnGlobalKeyDown"/> が何もしない（他ページの操作を横取りしない）。
    /// </remarks>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DetachShortcutHandler();
        _shortcutTopLevel = TopLevel.GetTopLevel(this);
        _shortcutTopLevel?.AddHandler(KeyDownEvent, OnGlobalKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>ビジュアル ツリーから外れたときに Ctrl ショートカットの登録を解除する。</summary>
    /// <param name="e">解除の情報。</param>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachShortcutHandler();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Ctrl ショートカットの登録を解除する。</summary>
    private void DetachShortcutHandler()
    {
        _shortcutTopLevel?.RemoveHandler(KeyDownEvent, OnGlobalKeyDown);
        _shortcutTopLevel = null;
    }

    /// <summary>MainWindow から初期化される。</summary>
    public void Initialize(MainViewModel viewModel, ISettingsService settingsService, Window parentWindow, CaptureSessionControl captureSessionControl)
    {
        _viewModel = viewModel;
        _settingsService = settingsService;
        _parentWindow = parentWindow;
        _captureSessionControl = captureSessionControl;

        SetupViewModelCallbacks();

        // 注釈の保存（合成画像の描画は UI の仕事）と、色の表記・新規作成時の既定値を設定から反映する
        _viewModel.SaveCompanionFilesAsync = SaveAnnotationFilesAsync;
        AnnotationEditor.Layer.DocumentChanged += OnAnnotationDocumentChanged;
        AnnotationEditor.Layer.SelectionChanged += (_, _) => UpdateAnnotationDeleteAvailability();
        ApplyAnnotationSettings();

        // CropViewControl（自己完結型複合コントロール）にロガーを注入する
        CropView.Logger = s_logger;

        // Fit は影も含めて収める（画像の周囲に影を描くため、その分だけ内側へ収めた大きさで計算する）
        CropView.Appearance = CropView.Appearance with { FitInset = ShadowPlan.BlurRadius };

        // 画像の 4 辺・4 隅の影（幅・濃さは App.Core の ShadowPlan が単一所有する）。
        // 画像と同じ描画面へ先に描く（重ねると画像の端の混色の下地が背景になり、白い線として見える）
        CropView.SurroundRenderer = ShadowRenderer.Render;

        // 注釈はプレビューの上へ重ねる（画像・影はプレビューが描く）。 ズーム・パンへ追従させる
        AnnotationEditor.Layer.ShowImage = false;
        CropView.ZoomChanged += (_, _) => ApplyAnnotationOverlayTransform();
        CropView.ViewportChanged += (_, _) => ApplyAnnotationOverlayTransform();

        // **寸法が変わったときも取り直す**: 画像の差し替えやウィンドウの大きさの変更では
        // ZoomChanged / ViewportChanged が出ない。 取り直さないと前の画像の表示矩形のまま
        // 注釈がずれる（実測 2026-11-20: MewUI 版で枠が画像の左・上へはみ出した）
        CropView.SizeChanged += (_, _) => ApplyAnnotationOverlayTransform();

        // 注釈の無い場所の操作（パン・ズーム・ホバー・ダブルクリック）は、注釈レイヤーが受け取ってここへ渡す。
        // 入力を「注釈の有無」で切り替えると、切り替えた側が次の押下を受け取れなくなる（実測 2026-11-20）。
        AnnotationEditor.Layer.PreviewGestureRequested += (_, e) => ForwardAnnotationGesture(e);

        // 注釈の無い場所の右クリックは、その位置を左上とする注釈の追加メニューを出す
        // （切り出し中・自動切り出し中は、それぞれの操作を優先する）。
        AnnotationEditor.Layer.AddMenuRequested += (_, e) => OnPreviewRightPressed(new Point(e.X, e.Y));

        // 自動切り出しのホバー強調の外観（内側の塗りと枠線）を CropViewControl へ与える。
        // 色・枠線の太さ・表示可否は描画にだけ必要な設定であり、強調の描画手順は CropViewControl（Parts）が単一所有する。
        // 枠線は外枠（注目矩形の辺）で描く（提示層の外観は内側だけの枠線を持たない）。
        CropView.HighlightAppearance = CropViewControl.HighlightDefaultAppearance with
        {
            InnerMaskColor = s_autoCropHoverFillColor,
            BorderColor = s_autoCropHoverBorderColor,
            BorderThickness = AutoCropStrokeThickness,
            ShowBorder = true,
        };

        // ズーム率の変化をスライダ・⊕⊖ ボタン・ViewModel へ反映する
        // （CropViewControl は特定コントロールに依存しないため、ホスト側で同期する）
        CropView.ZoomChanged += (_, e) =>
        {
            SyncZoomSlider(e.ZoomPercent);
            UpdateZoomButtonState(e.CanZoomIn, e.CanZoomOut);
            _viewModel.ZoomPercent = e.ZoomPercent;
            // 表示文字列はホスト側の書式（整数%表記）で生成する（e.ZoomPercent は実効ズーム率のため Fit 中も 0 にならない）
            _viewModel.ZoomDisplayText = $"{e.ZoomPercent:0}%";
        };

        // ViewModel のプロパティ変更時にズーム設定を適用する
        _viewModel.PropertyChanged += (_, e) =>
        {
            EsBitmapAdapter? previousSource = null;
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.PreviewImage):
                    // PreviewImage（コアの読み取りの面）を表示境界で Avalonia 画像（IImage）へ変換して CropView へ設定する。
                    // 画像の所有は ViewModel（PreviewImage）が保持し、本ページは非所有アダプタで包むだけ。
                    // IImage は非所有のため、差し替え時に本ページが旧アダプタを破棄する（射影の解放）。
                    // 新しいアダプタを先に Source へ設定し、旧アダプタは後から破棄する
                    // （描画が旧アダプタを参照している間に破棄すると、破棄済みバッファへ触れて例外になる）。
                    previousSource = _cropViewSource;
                    _cropViewSource = _viewModel.PreviewImage is { } read ? new EsBitmapAdapter(read) : null;
                    CropView.Source = _cropViewSource;
                    // 認識する画像は画像ごとに差し替える（結果は画像に属するため、差し替えると破棄される）
                    TextRecognitionOverlay.Source = _viewModel.PreviewImage;
                    previousSource?.Dispose();
                    OnPreviewImageChanged();
                    break;
                case nameof(MainViewModel.SaveFolderPath):
                    // 保存先フォルダの変更を保存ボタンの ToolTip に反映する
                    UpdateSaveButtonToolTip();
                    break;
                case nameof(MainViewModel.IsAutoCropActive):
                case nameof(MainViewModel.DetectedRects):
                case nameof(MainViewModel.HoveredRect):
                    // 自動切り出しの矩形オーバーレイを更新する
                    UpdateAutoCropOverlay();
                    break;
                case nameof(MainViewModel.TextRecognitionDocument):
                case nameof(MainViewModel.TextRecognitionSelection):
                    UpdateTextRecognitionOverlay();
                    break;
                case nameof(MainViewModel.IsTextRecognitionVisible):
                    // ツールバーのボタンの選択表示（重ね表示中と分かる見た目）も切り替える
                    UpdateTextRecognitionButton();
                    UpdateTextRecognitionOverlay();
                    break;
            }
        };

        // 設定変更時（中央寄せ/原点寄せ）に画像配置を即時反映する
        SubscribeCenterAlignChange();

        // 初期のズーム率をスライダに反映し、⊕⊖ ボタン・表示テキストの状態を CropViewControl で初期化する
        SyncZoomSlider(_viewModel.ZoomPercent);
        UpdateZoomButtonState(CropView.CanZoomIn, CropView.CanZoomOut);

        // マウスポインタの移動・退出・ダブルクリックは、注釈レイヤーが受け取って
        // PreviewGestureRequested で通知する（注釈レイヤーがプレビュー領域の入力の所有者である）。

        // ビューポート（パン・ズーム・表示サイズ）の変化を Crop オーバーレイへ通知する
        // （暗転マスク・選択枠・ルーペの追従。 ScrollViewer 連携の ScrollChanged に相当する中継）。
        // Crop 未実行時は CaptureSessionControl 側で無視されるため、常時購読で問題ない。
        CropView.ViewportChanged += (_, _) =>
        {
            _captureSessionControl.NotifyViewportChanged();
        };

        // 切出しボタンの初期ツールチップ・ラベルを設定する（AXAML の既定値ではなく UpdateCropButtonText の値を反映）
        UpdateCropButtonText();

        // ツールバーのアイコン（SVG）を設定する
        SetupToolbarIcons();

        // ファイル名テンプレートの初期幅をテキスト内容に合わせて設定する
        UpdateFileNameTemplateWidth(FileNameTemplateBox);

        // ツールバーの幅が変わったら幅の上限を計算し直す（折り返さない範囲に収める）
        Toolbar.SizeChanged += (_, _) => UpdateFileNameTemplateWidth(FileNameTemplateBox);
        FileNameTemplateBox.AttachedToVisualTree += (_, _) => UpdateFileNameTemplateWidth(FileNameTemplateBox);

        // ファイル名テンプレートの ToolTip を設定する（{date}/{time} はマークアップ拡張と衝突するためコード側で構築）
        ToolTip.SetTip(FileNameTemplateBox, BuildFileNameTemplateToolTip());

        // 保存ボタンの ToolTip（保存先フォルダ付き）を設定する
        UpdateSaveButtonToolTip();

        // メニューを開かずに効く Ctrl ショートカット（Ctrl+S 等）は、ウィンドウ（TopLevel）で受ける
        // （ページ内にフォーカスが無い場合も効かせる。 登録は添付時 = OnAttachedToVisualTree が行う）

        // Capture メニューにホットキー設定（SelectScreenHotKey 等）を表示する
        // ホットキーはグローバル登録（WM_HOTKEY）のため、Ctrl ショートカット（Ctrl+Q 等）とは独立して動作する
        UpdateCaptureHotKeyGestures();

        // 文字認識（OCR）の重ね表示と結果パネルを初期化する
        InitializeTextRecognition();

        _settingsService.Current.PropertyChanged -= OnSettingsPropertyChanged;
        _settingsService.Current.PropertyChanged += OnSettingsPropertyChanged;
    }

    /// <summary>設定プロパティ変更時のハンドラ。 ホットキー設定の変更をメニュー表示へ反映する。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">プロパティ変更イベント。</param>
    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(Settings.SelectScreenHotKey):
            case nameof(Settings.WindowSelectHotKey):
            case nameof(Settings.AreaSelectHotKey):
                UpdateCaptureHotKeyGestures();
                break;
            case nameof(Settings.ColorTextFormat):
            case nameof(Settings.AnnotationSelectionBorderColor):
                ApplyAnnotationSettings();
                break;
        }

        // 新規作成する注釈の既定値は、元になっている設定のどれが変わっても作り直す（項目の一覧はコアが単一所有する）
        if (AnnotationDraftSettings.IsSource(e.PropertyName))
        {
            ApplyAnnotationDraftSettings();
        }
    }

    /// <summary>注釈の色の表記・新規作成時の既定値・選択枠の色を、現在の設定から反映する。</summary>
    /// <remarks>
    /// 設定の項目から既定値への対応付けは <see cref="AnnotationDraftSettings"/>（App.Core）が単一所有する。<br/>
    /// 選択枠の色は新規作成の既定値とは違い、<b>既存の注釈にも適用する</b>（レイヤーが 1 つだけ持つ表示の設定。
    /// ハンドルの色は変えない）。
    /// </remarks>
    private void ApplyAnnotationSettings()
    {
        var settings = _settingsService.Current;
        AnnotationEditor.ColorTextFormat = settings.ColorTextFormat;
        ApplyAnnotationDraftSettings();
        AnnotationEditor.Layer.SelectionAppearance = AnnotationEditor.Layer.SelectionAppearance with
        {
            BorderColor = AnnotationSelectionColor.Resolve(settings.AnnotationSelectionBorderColor),
        };
    }

    /// <summary>新規作成する注釈の既定値を、現在の設定から反映する（既存の注釈は変わらない）。</summary>
    private void ApplyAnnotationDraftSettings()
        => AnnotationEditor.Layer.DraftDefaults = AnnotationDraftSettings.Resolve(_settingsService.Current);

    /// <summary>Capture メニュー項目の InputGesture にホットキー設定を反映する。</summary>
    /// <remarks>
    /// ホットキーが未設定（Key.None）の場合は InputGesture を表示しない。<br/>
    /// メニュー項目の InputGesture は表示のみで、キー処理はグローバルホットキー（WM_HOTKEY）が担当する。
    /// </remarks>
    private void UpdateCaptureHotKeyGestures()
    {
        CaptureScreenMenuItem.InputGesture = ToKeyGesture(_settingsService.Current.SelectScreenHotKey);
        CaptureWindowMenuItem.InputGesture = ToKeyGesture(_settingsService.Current.WindowSelectHotKey);
        CaptureAreaMenuItem.InputGesture = ToKeyGesture(_settingsService.Current.AreaSelectHotKey);
    }

    /// <summary>ホットキー設定を KeyGesture に変換する。 未設定（Key.None）の場合は null を返す。</summary>
    /// <param name="setting">ホットキー設定。</param>
    /// <returns>KeyGesture。 未設定の場合は null。</returns>
    private static KeyGesture? ToKeyGesture(HotKeySetting setting)
    {
        if (setting.Key == EsKey.None) return null;
        return new KeyGesture(setting.Key.ToAvaloniaKey(), ToKeyModifiers(setting.Modifiers));
    }

    /// <summary>HotKeyModifiers を KeyModifiers に変換する。</summary>
    /// <param name="modifiers">ホットキー修飾キー。</param>
    /// <returns>Avalonia の KeyModifiers。</returns>
    private static KeyModifiers ToKeyModifiers(HotKeyModifiers modifiers)
    {
        var result = KeyModifiers.None;
        if ((modifiers & HotKeyModifiers.Control) != 0) result |= KeyModifiers.Control;
        if ((modifiers & HotKeyModifiers.Alt) != 0) result |= KeyModifiers.Alt;
        if ((modifiers & HotKeyModifiers.Shift) != 0) result |= KeyModifiers.Shift;
        if ((modifiers & HotKeyModifiers.Windows) != 0) result |= KeyModifiers.Meta;
        return result;
    }

    /// <summary>メニューを開かずに効く Ctrl ショートカットと Escape（自動切り出しのキャンセル）を処理する。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">キーイベント。</param>
    /// <remarks>
    /// Ctrl + メニューのアクセラレータ文字（S/C/V/Z/Y/R）の組み合わせで動作する。<br/>
    /// Capture 系（スクリーン / ウィンドウ / 範囲選択）はグローバルホットキー（WM_HOTKEY）で動作するため対象外。<br/>
    /// Escape は自動切り出し中のキャンセルとして扱う（切り出しモードの Escape と同じ操作）。<br/>
    /// テキスト入力中（<see cref="FileNameTemplateBox"/> 等）はテキスト編集ショートカット（Ctrl+C/V/Z/Y）を優先するため無視する。<br/>
    /// Alt はメニュー展開用のため使用しない（Alt アクセラレータは Header の (_X) 削除で無効化済み）。<br/>
    /// 修飾キー判定は <see cref="IsCtrlShortcut"/> に委譲する（単体テスト対象）。
    /// </remarks>
    private void OnGlobalKeyDown(object? sender, KeyEventArgs e)
    {
        // 表示されていないページのショートカットは発火させない（ウィンドウで受けているため）
        if (!IsEffectivelyVisible || _viewModel is null) return;

        // 自動切り出し中は Escape でキャンセルする（切り出しモードと同じ操作）。
        // 自動切り出しはオーバーレイコントロールを持たない（ViewModel の状態で表示する）ため、
        // テキスト入力中でも優先して処理する。
        if (e.Key == Key.Escape && _viewModel.IsAutoCropActive)
        {
            e.Handled = true;
            _viewModel.CancelAutoCropCommand.Execute(null);
            return;
        }

        // テキスト入力中はテキスト編集ショートカットを優先する（Ctrl+C/V/Z/Y 等を横取りしない）。
        // 保存（Ctrl+S）は文字編集のショートカットではないため、入力中でも行う
        // （テンプレート欄へ入力した直後に保存できず、フォーカスを移す操作を強いるのを避ける）。
        if (e.Source is TextBox && e.Key != Key.S) return;

        // 注釈の本文を編集中は、本文の編集を優先する（コピー・切り取り・貼り付け・元に戻す・やり直す）。
        // 本文の編集中は、編集のショートカットをここで本文へ渡す（アプリの操作と取り違えない）。
        if (AnnotationEditor.IsEditing && e.Key is Key.C or Key.X or Key.V)
        {
            e.Handled = true;
            switch (e.Key)
            {
                case Key.C:
                    AnnotationEditor.CopyTextSelection();
                    break;
                case Key.X:
                    AnnotationEditor.CutTextSelection();
                    break;
                case Key.V:
                    AnnotationEditor.PasteText();
                    break;
                default:
                    break;
            }

            return;
        }

        // Ctrl 押下時のみ処理（Alt / Shift との併用は対象外）
        if (!IsCtrlShortcut(e.KeyModifiers)) return;

        switch (e.Key)
        {
            case Key.S: // File - 画像を保存
                e.Handled = true;
                _ = _viewModel.SaveImageAsync();
                break;
            case Key.C when _viewModel.HasTextRecognition:
                // 文字認識の結果があるときは、選択した文字（未選択なら全体）をコピーする
                e.Handled = true;
                _ = _viewModel.CopyRecognizedTextAsync();
                break;
            case Key.C: // Clipboard - コピー
                e.Handled = true;
                _ = _viewModel.CopyToClipboardAsync();
                break;
            case Key.A when _viewModel.IsTextRecognitionVisible:
                // 重ね表示中の文字をすべて選ぶ
                e.Handled = true;
                _viewModel.SelectAllRecognizedText();
                break;
            case Key.V: // Clipboard - 貼り付け
                e.Handled = true;
                _ = PasteFromClipboardAsync();
                break;
            case Key.Z: // Image - 元に戻す
                e.Handled = true;
                RestoreUndo();
                break;
            case Key.Y: // Image - 元に戻すを取り消す
                e.Handled = true;
                RestoreRedo();
                break;
            case Key.R: // Crop - 切り出し（本文の編集中は使わない）
                if (AnnotationEditor.IsEditing)
                {
                    return;
                }
                e.Handled = true;
                OnCropButtonClick(sender, e);
                break;
            case Key.OemPlus: // Ctrl + = ズームイン（⊖⊕ボタンと同じ段階遷移）
            case Key.Add:
                e.Handled = true;
                ZoomInByButton();
                break;
            case Key.OemMinus: // Ctrl + - = ズームアウト
            case Key.Subtract:
                e.Handled = true;
                ZoomOutByButton();
                break;
        }
    }

    /// <summary>Ctrl ショートカットの対象となる修飾キーかどうかを判定する。</summary>
    /// <param name="modifiers">キーイベントの修飾キー。</param>
    /// <returns>Ctrl のみ押下中（Alt / Shift との併用なし）の場合に true。</returns>
    /// <remarks>
    /// Ctrl 押下時のみ処理し、Alt / Shift との併用は対象外とする。<br/>
    /// Alt はメニュー展開用（Alt アクセラレータは Header の (_X) 削除で無効化済み）、
    /// Shift はテキスト選択等の別操作と競合するため除外する。<br/>
    /// 単体テストから検証するため internal で公開する。
    /// </remarks>
    internal static bool IsCtrlShortcut(KeyModifiers modifiers)
    {
        if ((modifiers & KeyModifiers.Control) == 0) return false;
        if ((modifiers & (KeyModifiers.Alt | KeyModifiers.Shift)) != 0) return false;
        return true;
    }

    /// <summary>保存ボタンの ToolTip（保存先フォルダ付き）を更新する。</summary>
    /// <remarks>
    /// 「画像を保存」と現在の保存先フォルダ（<see cref="MainViewModel.SaveFolderPathResolved"/>）を表示する。<br/>
    /// 保存先フォルダは <see cref="INotifyPropertyChanged.PropertyChanged"/> の <c>SaveFolderPath</c> 通知時に再構築される。
    /// </remarks>
    private void UpdateSaveButtonToolTip()
    {
        var folder = _viewModel.SaveFolderPathResolved;
        var tip = string.IsNullOrEmpty(folder)
            ? "画像を保存"
            : $"画像を保存\n保存先: {folder}";
        ToolTip.SetTip(SaveButton, tip);
    }

    /// <summary>ツールバー（保存 / キャプチャ / 切り出し）とステータスバー（ズーム）のアイコンを SVG から設定する。</summary>
    /// <remarks>各アイコンのジオメトリは <see cref="Icons.IconLoader.LoadGeometry"/> で読み込む。</remarks>
    private void SetupToolbarIcons()
    {
        SaveIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.Save);
        ScreenSelectIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.ScreenSelect);
        WindowSelectIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.WindowSelect);
        AreaSelectIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.AreaSelect);
        CropIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.Crop);
        TextRecognitionIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.TextRecognition);
        TextRecognitionCopyIcon.Data = IconLoader.LoadGeometry(CaptureIconFiles.Copy);

        SaveMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.Save);
        CaptureScreenMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.ScreenSelect);
        CaptureWindowMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.WindowSelect);
        CaptureAreaMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.AreaSelect);
        CropMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.Crop);
        TextRecognitionMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.TextRecognition);
        TextRecognitionCopyMenuItem.Icon = CreateMenuIcon(CaptureIconFiles.Copy);

        // ステータスバーのズーム（⊕⊖）アイコン
        ZoomOutIcon.Data = IconLoader.LoadGeometry("ic_fluent_subtract_circle_24_regular.svg");
        ZoomInIcon.Data = IconLoader.LoadGeometry("ic_fluent_add_circle_24_regular.svg");
    }

    /// <summary>共通アイコンからメニュー表示用のジオメトリを生成する。</summary>
    private static PathIcon CreateMenuIcon(string fileName)
        => new()
        {
            Data = IconLoader.LoadGeometry(fileName),
            Width = ToolbarMetrics.IconSize,
            Height = ToolbarMetrics.IconSize,
        };

    // ====================================================================
    // 文字認識 (OCR)
    // ====================================================================

    /// <summary>文字認識の重ね表示と操作の配線を初期化する。</summary>
    /// <remarks>
    /// 文言・文字の大きさは <see cref="TextRecognitionTexts"/>（App.Core）と <see cref="TextRecognitionPresenter"/> が
    /// 単一所有する。 結果は右側のパネルではなく画像へ重ねて描く。
    /// </remarks>
    private void InitializeTextRecognition()
    {
        ToolTip.SetTip(
            TextRecognitionButton,
            _viewModel.IsTextRecognitionAvailable ? TextRecognitionTexts.ToolTip : TextRecognitionTexts.UnavailableToolTip);
        ToolTip.SetTip(TextRecognitionCopyButton, TextRecognitionTexts.CopyToolTip);

        // 認識する画像とエンジンを選ぶ仕組みを渡す（渡さないと RecognizeAsync が例外になる）。
        // エンジンの選択は本アプリの MainViewModel と同じインスタンスを使う（設定の変更を反映するため）
        TextRecognitionOverlay.Factory = _viewModel.TextRecognizerFactory;
        TextRecognitionOverlay.Source = _viewModel.PreviewImage;

        // 押した位置がどの文字かの判定にも、重ねて描く文字と同じ実測を使う
        _viewModel.TextRecognitionMeasurer = TextRecognitionOverlay;
        _viewModel.RecognizeViaControl = _viewModel.TextRecognizerFactory is null
            ? null
            : ct => TextRecognitionOverlay.RecognizeAsync(ct);
        TextRecognitionOverlay.Changed += (_, _) =>
            _viewModel.TextRecognitionSelection = TextRecognitionOverlay.Selection;

        _viewModel.TextRecognitionFailed += (_, e) => s_logger.LogTextRecognitionError(e.Exception, e.Operation);

        // ズーム・パン・ウィンドウの大きさが変わると画像の表示矩形も変わる
        CropView.ViewportChanged += (_, _) => UpdateTextRecognitionOverlay();
        CropView.ZoomChanged += (_, _) => UpdateTextRecognitionOverlay();
        CropView.SizeChanged += (_, _) => UpdateTextRecognitionOverlay();
        UpdateTextRecognitionButton();
        UpdateTextRecognitionOverlay();
    }

    /// <summary>ツールバーの文字認識ボタンの選択表示を重ね表示の状態へ合わせる。</summary>
    private void UpdateTextRecognitionButton()
    {
        if (_viewModel.IsTextRecognitionVisible)
        {
            TextRecognitionButton.Classes.Add("selected");
        }
        else
        {
            TextRecognitionButton.Classes.Remove("selected");
        }
    }

    /// <summary>文字認識の重ね表示を現在の画像の表示矩形へ合わせる。</summary>
    private void UpdateTextRecognitionOverlay()
    {
        if (!_viewModel.IsTextRecognitionVisible || _viewModel.TextRecognitionDocument is not { } document)
        {
            TextRecognitionOverlay.Presentation.Clear();
            return;
        }

        var rect = CropView.ImageRectViewport();
        var imageDisplayRect = new EsRect(rect.X, rect.Y, rect.Width, rect.Height);
        // 結果は画像に属する。 毎回設定し直すと選択が消える（SetDocument は選択を捨てる）ため、
        // 結果が差し替わったときだけ設定する
        if (!ReferenceEquals(TextRecognitionOverlay.Document, document))
        {
            TextRecognitionOverlay.Presentation.SetDocument(document);
        }

        TextRecognitionOverlay.Presentation.ImageDisplayRect = imageDisplayRect;
        TextRecognitionOverlay.Presentation.Selection = _viewModel.TextRecognitionSelection;
    }

    /// <summary>文字の選択を開始する（文字の上を押したとき）。</summary>
    /// <param name="position">表示座標の位置。</param>
    /// <returns>文字の上だった場合は <see langword="true"/>（パンを行わない）。</returns>
    private bool TryBeginTextSelection(Point position)
    {
        if (!TextRecognitionOverlay.BeginSelection(new EsPoint(position.X, position.Y)))
        {
            return false;
        }

        _isSelectingText = true;
        return true;
    }

    /// <summary>文字の選択を更新する（ドラッグ中）。</summary>
    /// <param name="position">表示座標の位置。</param>
    private void ExtendTextSelection(Point position)
    {
        TextRecognitionOverlay.ExtendSelection(new EsPoint(position.X, position.Y));
    }

    /// <summary>押した位置の語を選ぶ（ダブルクリック）。</summary>
    /// <param name="position">表示座標の位置。</param>
    /// <returns>文字の上だった場合は <see langword="true"/>。</returns>
    private bool TrySelectTextWord(Point position)
    {
        return TextRecognitionOverlay.SelectWordAt(new EsPoint(position.X, position.Y));
    }

    /// <summary>ツールバーの文字認識ボタンのクリック時に認識の開始と重ね表示の切り替えを行う。</summary>
    /// <remarks>重ね表示中に押すと隠し、隠れている間に押すと（結果があれば認識し直さずに）表示する。</remarks>
    private void OnTextRecognitionButtonClick(object? sender, RoutedEventArgs e)
        => _ = _viewModel.ToggleTextRecognitionAsync();

    /// <summary>メニューの文字認識のクリック時に認識を開始する。</summary>
    private void OnTextRecognitionMenuClick(object? sender, RoutedEventArgs e)
        => _ = _viewModel.RecognizeTextAsync();

    /// <summary>認識した文字をクリップボードへコピーする。</summary>
    private async void OnTextRecognitionCopyClick(object? sender, RoutedEventArgs e)
        => await _viewModel.CopyRecognizedTextAsync();

    /// <summary>認識した文字を表としてコピーする（タブ区切り）。</summary>
    private async void OnTextRecognitionTableCopyClick(object? sender, RoutedEventArgs e)
        => await _viewModel.CopyRecognizedTextTableAsync();

    /// <summary>認識した文字を 1 行にまとめてコピーする。</summary>
    private async void OnTextRecognitionSingleLineCopyClick(object? sender, RoutedEventArgs e)
        => await _viewModel.CopyRecognizedTextSingleLineAsync();

    /// <summary>重ね表示を終了する（結果は保持する）。</summary>
    private void OnTextRecognitionHideMenuClick(object? sender, RoutedEventArgs e)
        => _viewModel.CloseTextRecognitionCommand.Execute(null);

    /// <summary>ファイル名テンプレートの ToolTip（プレースホルダ・オートインクリメントの説明）を構築する。</summary>
    /// <returns>ToolTip として表示する文言。</returns>
    /// <remarks>
    /// 文言は <see cref="FileNameTemplate.BuildHelpText"/>（コア）が単一所有する<br/>
    /// （4 つの UI 版で同じ説明を出す。 例の日時も実際の保存名と同じ書式になる）。
    /// </remarks>
    private static string BuildFileNameTemplateToolTip() => FileNameTemplate.BuildHelpText();
    /// <summary>ViewModel にコールバックを設定する。</summary>
    private void SetupViewModelCallbacks()
    {
        _viewModel.StartSelectionMode = captureType =>
        {
            if (_parentWindow is MainWindow mw)
                _ = mw.StartSelectionModeAsync(captureType);
        };
    }

    // ====================================================================
    // PropertyChanged
    // ====================================================================

    /// <summary>ViewModel の PreviewImage 変更時に元画像参照を同期する。</summary>
    private void OnPreviewImageChanged()
    {
        if (_isCaptureInProgress) return;
        CancelCropSession();

        // 注釈は画像に属する（前の画像の注釈を見せない・保存しない）
        EndAnnotationTextEditing();
        ResetAnnotationDocument();

        UpdateCropButtonText();
    }

    /// <summary>注釈の文書が変わったときに、保存の要否を更新する。</summary>
    /// <param name="sender">イベントの送信元。</param>
    /// <param name="e">イベントの引数。</param>
    /// <remarks>
    /// <b>注釈をすべて削除した場合も保存が必要</b>である（既に書き出した付随ファイルを消すため）。
    /// そのため「注釈があるか」ではなく「文書が変わったか」で保存の要否を立てる。
    /// </remarks>
    private void OnAnnotationDocumentChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;

        if (_isResettingAnnotationDocument)
        {
            return;
        }

        _annotationDocument = AnnotationEditor.Layer.Document;
        _viewModel.HasPendingAnnotationSave = true;
        UpdateAnnotationDeleteAvailability();
    }
    /// <summary>注釈の文書を現在のプレビュー画像に合わせて作り直す。</summary>
    /// <remarks>
    /// <b>画像を差し替えたら注釈は空になる</b>（注釈の座標は元画像ピクセルであり、別の画像へは写せない）。
    /// 注釈レイヤーの描画先も同じ画像へ向け直す（注釈モードを開いていなくても保存時に合成できる）。
    /// </remarks>
    private void ResetAnnotationDocument()
    {
        var layer = AnnotationEditor.Layer;

        // 作り直しは利用者の変更ではない（保存の要否を立てない）
        _isResettingAnnotationDocument = true;
        try
        {
            if (_viewModel.PreviewImage is { } image)
            {
                _annotationDocument = layer.Core.CreateDocument(image.Size.Width, image.Size.Height);
                // 注釈レイヤーはコアの画像を受け取る（4 つの UI 版で同じ契約）。 表示境界の画像は CropView 用に別途包む
                layer.Source = image;
                layer.SourcePixelWidth = image.Size.Width;
                layer.SourcePixelHeight = image.Size.Height;
                layer.Document = _annotationDocument;
            }
            else
            {
                _annotationDocument = null;
                layer.Source = null;
                layer.Document = new AnnotationDocument(1, 1);
            }
        }
        finally
        {
            _isResettingAnnotationDocument = false;
        }

        _viewModel.HasPendingAnnotationSave = false;
    }

    /// <summary>注釈レイヤーをプレビューの表示位置（ズーム・パン）へ合わせる。</summary>
    private void ApplyAnnotationOverlayTransform()
    {
        // **毎回取り直す**: レイアウトの途中で取得した値を保持すると、ツール バーや余白の寸法が
        // 変わった後で注釈だけが画像からずれる（実測 2026-11-21）。
        AnnotationEditor.Layer.ImageRectProvider = () =>
        {
            var rect = CropView.ImageRectViewport();
            return new EsRect(rect.X, rect.Y, rect.Width, rect.Height);
        };
        AnnotationEditor.Layer.InvalidateVisual();
    }

    /// <summary>注釈レイヤーをプレビューへ重ねる準備をする（画像・影・ズームはプレビューが描く）。</summary>
    private void PrepareAnnotationOverlay()
    {
        if (_viewModel.PreviewImage is not { } image)
        {
            return;
        }

        if (_annotationDocument is null
            || _annotationDocument.ImageWidth != image.Size.Width
            || _annotationDocument.ImageHeight != image.Size.Height)
        {
            ResetAnnotationDocument();
        }

        ApplyAnnotationSettings();
        ApplyAnnotationOverlayTransform();
    }

    /// <summary>注釈の本文の編集を終える（注釈は保持し、保存に使う）。</summary>
    private void EndAnnotationTextEditing() => AnnotationEditor.Layer.EndEdit();

    /// <summary>プレビューの右クリック位置を左上として注釈を追加するメニューを出す。</summary>
    /// <param name="viewportPosition">右クリックした位置（ズーム ビューの座標）。</param>
    private void ShowAnnotationAddMenu(Point viewportPosition)
    {
        if (_viewModel.PreviewImage is null)
        {
            return;
        }

        EnsureAnnotationDocument();
        ApplyAnnotationOverlayTransform();

        var menu = new ContextMenu();
        var frame = new MenuItem { Header = "枠線を追加" };
        frame.Click += (_, _) => AnnotationEditor.Layer.AddFrameAt(new EsPoint(viewportPosition.X, viewportPosition.Y));
        var bubble = new MenuItem { Header = "吹き出しを追加" };
        bubble.Click += (_, _) => AnnotationEditor.Layer.AddBubbleAt(new EsPoint(viewportPosition.X, viewportPosition.Y));
        menu.Items.Add(frame);
        menu.Items.Add(bubble);
        menu.Open(CropView);
    }

    /// <summary>注釈の文書を現在のプレビュー画像に合わせて用意する。</summary>
    private void EnsureAnnotationDocument()
    {
        if (_annotationDocument is not null)
        {
            return;
        }

        ResetAnnotationDocument();
    }

    /// <summary>注釈の付随ファイル（<c>*.annotations.json</c> / <c>*.annotated.*</c>）を書き出す。</summary>
    /// <param name="imagePath">保存した画像のパス。</param>
    /// <returns>待機タスク。</returns>
    /// <remarks>
    /// <b>注釈が無いときは書かず、既に書き出した付随ファイルを消す</b>（注釈をすべて削除した後に
    /// 古い注釈ファイルが残ると、画像と食い違う）。 判断はコアが単一所有する
    /// （<see cref="AnnotationCore.SaveOrRemoveCompanionFiles"/>）。<br/>
    /// <b>合成画像は元画像ピクセルの 1:1</b>で描く（表示倍率に依存しない）。 形式は元画像の拡張子に合わせる
    /// （<see cref="AnnotationJson.GetComposedPath"/> が拡張子を保つ）。
    /// </remarks>
    private Task SaveAnnotationFilesAsync(string imagePath)
    {
        if (_annotationDocument is not { } document)
        {
            AnnotationEditor.Layer.Core.RemoveCompanionFiles(imagePath);
            return Task.CompletedTask;
        }

        AnnotationEditor.Layer.Core.SaveOrRemoveCompanionFiles(imagePath, document, () =>
        {
            using var composed = AnnotationEditor.Layer.RenderComposedImage();
            composed.Save(AnnotationJson.GetComposedPath(imagePath));
        });
        return Task.CompletedTask;
    }

    /// <summary>設定変更（中央寄せ/原点寄せ）を監視して画像配置へ即時反映する。</summary>
    /// <remarks>
    /// Settings.CenterAlign は設定画面の CheckBox から変更される。<br/>
    /// 設定変更時はズームが変化しないため、ここで明示的に <see cref="CropViewControl.CenterAlign"/> へ反映する<br/>
    /// （スクロール不要時のみの配置切替）。
    /// </remarks>
    private void SubscribeCenterAlignChange()
    {
        _viewModel.Settings.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.CenterAlign), StringComparison.Ordinal))
                CropView.CenterAlign = _viewModel.CenterAlign;
        };
    }

    /// <summary>現在の画像をUndoスタックに保存する。</summary>
    public void PushUndo()
    {
        if (_viewModel.PreviewImage is { } image)
            _undoHistory.Push(image);
    }

    /// <summary>Undo スタックから画像を復元する（現在の画像は Redo スタックへ退避される）。</summary>
    public void RestoreUndo()
    {
        // 現在のプレビュー画像を Undo へ渡す（履歴は独立した画素の複製を保持する）
        var prev = _undoHistory.Undo(_viewModel.PreviewImage);
        if (prev is not null) RestoreImage(prev);
    }

    /// <summary>Redo スタックから画像を復元する。</summary>
    public void RestoreRedo()
    {
        var redo = _undoHistory.Redo();
        if (redo is not null) RestoreImage(redo);
    }

    /// <summary>復元した画像へプレビューを差し替える。</summary>
    /// <param name="image">復元する画像（読み取りの面）。 所有権は ViewModel へ移る。</param>
    /// <remarks>
    /// 差し替え前の画像は <c>SetPreviewImage</c> が（<c>OnPreviewImageChanged</c> 経由で）破棄するため、
    /// ここでは破棄しない（<c>Image.Source</c> が旧画像を参照している間に破棄すると、破棄済みのバッファを
    /// 描画してチラつく。 破棄の時点は ViewModel が単一所有する）。
    /// </remarks>
    private void RestoreImage(EsReadOnlyBitmap image)
    {
        _viewModel.SetPreviewImage(image);
    }

    /// <summary>キャプチャ中フラグを設定する（MainWindowから呼ばれる）。</summary>
    public void SetIsCaptureInProgress(bool value)
    {
        _isCaptureInProgress = value;

        // キャプチャ中は画像の変更通知で注釈を作り直さない（撮影結果の確定後に 1 回だけ作り直す）
        if (!value)
        {
            EndAnnotationTextEditing();
            ResetAnnotationDocument();
        }
    }

    // ====================================================================
    // 画像系ボタン
    // ====================================================================

    private void OnSaveButtonClick(object? sender, RoutedEventArgs e) => _ = _viewModel.SaveImageAsync();
    private void OnCopyButtonClick(object? sender, RoutedEventArgs e) => _ = _viewModel.CopyToClipboardAsync();
    private async void OnPasteButtonClick(object? sender, RoutedEventArgs e) => await PasteFromClipboardAsync();
    private void OnUndoButtonClick(object? sender, RoutedEventArgs e) => RestoreUndo();

    /// <summary>Redo ボタンのクリック時に画像を Redo スタックから復元する。</summary>
    private void OnRedoButtonClick(object? sender, RoutedEventArgs e) => RestoreRedo();

    /// <summary>ファイル名テンプレートのテキスト変更時に幅を自動調整する（TextChanged イベント）。</summary>
    /// <param name="sender">イベント送信元（TextBox）。</param>
    /// <param name="e">テキスト変更イベント。</param>
    /// <remarks>テキスト幅の計算は <see cref="UpdateFileNameTemplateWidth"/> に委譲する。</remarks>
    private void OnFileNameTemplateTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box) UpdateFileNameTemplateWidth(box);
    }

    /// <summary>ファイル名テンプレートの幅の上限から残す余裕（DIP。 合計が利用幅と同じでも折り返すため）。</summary>
    private const double FileNameTemplateWrapReserve = 12;

    /// <summary>ファイル名テンプレートの幅をテキスト内容に応じて自動調整する。</summary>
    /// <param name="box">対象の TextBox。</param>
    /// <remarks>
    /// <see cref="FormattedText"/> でテキスト幅を計測し、左右パディングを加算して
    /// 上限（<see cref="ResolveFileNameTemplateMaxWidth"/>）までの範囲にクランプした値を <c>Width</c> に設定する。<br/>
    /// テキストが短い場合は <c>MinWidth</c>（XAML の <c>100</c>）、長い場合はツールバーが折り返さない幅に固定され、<br/>
    /// 中間の長さではテキスト全体が収まる幅になる（超過時は TextBox 内部でスクロール）。<br/>
    /// 上限が <c>MinWidth</c> より狭いときは <b><c>MinWidth</c> を諦める</b>（守ると必ず折り返すため）。
    /// </remarks>
    private void UpdateFileNameTemplateWidth(TextBox box)
    {
        // TextBox の実際のフォント情報を使用してテキスト幅を計測する
        var typeface = new Typeface(box.FontFamily, box.FontStyle, box.FontWeight);
        var formatted = new FormattedText(
            box.Text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, box.FontSize, Brushes.Black);

        // 左右パディング（TextBox テンプレート内の余白・ボーダー）+ 余裕
        const double horizontalPadding = 24;
        var width = Math.Ceiling(formatted.Width) + horizontalPadding;

        // 上限は「ツールバーが折り返さない幅」（超えるとアイコン類が 2 段になる）
        var maxWidth = ResolveFileNameTemplateMaxWidth(box);
        if (double.IsPositiveInfinity(maxWidth))
        {
            box.Width = Math.Max(box.MinWidth, width);
            return;
        }

        // **最小幅を守れないときは最小幅を諦める**: 余地が最小幅より狭いのに最小幅を守ると、
        // 合計が必ず余地を超えて折り返す（実測 2026-11-22: MewUI 版で 2 段になった原因の 1 つ。
        // 4 つの UI 版で同じ規則にする）。 丸めの分だけ余裕も残す
        var room = Math.Max(0, maxWidth - FileNameTemplateWrapReserve);
        if (room < box.MinWidth)
        {
            box.Width = Math.Max(0, room);
            return;
        }

        box.Width = Math.Clamp(width, box.MinWidth, room);
    }

    /// <summary>ファイル名テンプレートの幅の上限（ツールバーが折り返さない幅）を求める。</summary>
    /// <param name="box">幅を決めるテキスト ボックス。</param>
    /// <returns>上限の幅（DIP）。 レイアウト前（幅が未確定）は <see cref="double.PositiveInfinity"/>。</returns>
    /// <remarks>
    /// ツールバー（<see cref="WrapPanel"/>）の幅から自分以外の要素（マージン込み）を除いた幅を上限にする。<br/>
    /// 他の要素の幅は実測値（<c>Bounds</c>）ではなく希望サイズ（<c>DesiredSize</c>）を使う
    /// （自分の幅で折り返し位置が変わっても、他の要素の幅は変わらないため）。
    /// </remarks>
    private double ResolveFileNameTemplateMaxWidth(TextBox box)
    {
        var available = Toolbar.Bounds.Width;
        if (double.IsNaN(available) || available <= 1)
        {
            // レイアウト前は上限を決められない（初期幅は最小幅になる）
            return double.PositiveInfinity;
        }

        var others = 0.0;
        foreach (var child in Toolbar.Children)
        {
            if (ReferenceEquals(child, box))
            {
                continue;
            }

            others += child.DesiredSize.Width + child.Margin.Left + child.Margin.Right;
        }

        return available - others - box.Margin.Left - box.Margin.Right;
    }

    /// <summary>クリップボードから貼り付けを行う。</summary>
    public async Task PasteFromClipboardAsync()
        => await _viewModel.PasteFromClipboardAsync();

    // ====================================================================
    // 切出し (Crop)
    // ====================================================================

    private async void OnCropButtonClick(object? sender, RoutedEventArgs e)
    {
        // 注釈モード中は先に切り出しビューへ戻す（注釈レイヤーの上で切り出しの選択はできない）
        EndAnnotationTextEditing();

        // どの操作を行うか（開始 / 確定 / キャンセル）の判断はコア（CropSessionActions）が単一所有する。
        // ホストは返された操作を効果へ写すだけにする（同じ 3 分岐を UI に書かない）
        switch (_captureSessionControl.ResolveCropAction())
        {
            case CropSessionAction.Start:
                await StartCropSessionAsync();
                break;
            case CropSessionAction.Confirm:
                // 開始済み・矩形あり → 現在の選択矩形で確定（既に待機しているタスクが完了する）
                _captureSessionControl.Confirm();
                break;
            default:
                // 開始済み・矩形なし → キャンセル（矩形選択前にボタンを押した場合の抜け道）
                CancelCropSession();
                break;
        }
    }

    /// <summary>切出しセッションを開始し、確定・キャンセルを待機する。</summary>
    /// <remarks>
    /// StartCropAsync はイベント購読 → モード開始 → 確定待機 → 後片付けを完結して行う。<br/>
    /// 確定（Enter / ダブルクリック / Confirm）で切り出し範囲（コア型）、キャンセルで 0x0 の空矩形を返す。<br/>
    /// 開始できなかった場合（他のセッションが実行中）は結果 null が即時返る（無駄な待機をしない）。
    /// </remarks>
    private async Task StartCropSessionAsync()
    {
        // 設定は MainWindow の Settings.PropertyChanged 購読で常に最新のため、ここでは同期しない
        // プレビュー状態（ScrollOffset / ZoomPercent）は Parts.CapturePreview.ControlAvaloniaUI が Marquee イベント / 表示状態から導出する
        // 切出し中のホイール操作（Ctrl+ホイールのズーム・通常ホイールのパン）は CropViewControl が内部で完結する
        // 切り出しの対象画像は表示中の画像（CropView.Source）から解決されるため、画像を別引数で渡さない
        _cropTask = _captureSessionControl.StartCropAsync(CropView, _parentWindow!);
        UpdateCropButtonText();

        // 切り出し中は注釈レイヤーの入力と描画を止める（注釈が切り出し範囲の選択を妨げないようにする）
        AnnotationEditor.IsHitTestVisible = false;
        AnnotationEditor.Opacity = 0.35;

        var result = await _cropTask;
        _cropTask = null;
        AnnotationEditor.IsHitTestVisible = true;
        AnnotationEditor.Opacity = 1;
        UpdateCropButtonText();

        // 確定時のみ切り出しを実行する（開始できなかった場合は結果 null、キャンセルは空の矩形。
        // 空の判定はコアの契約（EsRectInt.IsEmpty）が単一所有する）
        if (result is { } bounds && !bounds.IsEmpty)
        {
            ExecuteCropFromBounds(bounds);
        }
    }

    /// <summary>確定した切り出し範囲（コア型の画面物理矩形）で画像を切り出す。</summary>
    /// <param name="bounds">切り出す矩形（コア型。 UI 型へ変換せずそのまま適用先へ渡す）。</param>
    /// <remarks>
    /// 適用先（<c>CropPreviewCommand</c>）はコア型（<see cref="EsRectInt"/>）を要求するため、<br/>
    /// 境界（UI 層）で変換せずコア型のまま渡す（UI 型を渡すと型が一致せず例外になる）。
    /// </remarks>
    private void ExecuteCropFromBounds(EsRectInt bounds)
    {
        var srcBmp = _viewModel.PreviewImage;
        if (srcBmp is null) return;

        _undoHistory.Push(srcBmp);
        _viewModel.CropPreviewCommand.Execute(bounds);
        UpdateCropButtonText();
    }

    private void UpdateCropButtonText()
    {
        // 「切り出し中か」の真のソースは排他スロット（Facade がコアの規則を適用する）
        var active = _captureSessionControl.IsCropping;
        if (CropButton is not null)
        {
            ToolTip.SetTip(CropButton, active
                ? "切り出し（確定して切り抜く）"
                : "切り出し（切出しモード開始）");
        }
    }

    /// <summary>進行中の Crop セッションをキャンセルする。</summary>
    private void CancelCropSession()
    {
        if (_captureSessionControl.IsCropping)
        {
            _captureSessionControl.Cancel();
            _cropTask = null;
            UpdateCropButtonText();
        }
    }

    // ====================================================================
    // メニューハンドラ
    // ====================================================================

    private async void OnPasteMenuClick(object? sender, RoutedEventArgs e)
    {
        try { await PasteFromClipboardAsync(); }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 貼り付け失敗（クリップボードに画像がない等）は何もしない
        }
    }

    private void OnUndoMenuClick(object? sender, RoutedEventArgs e) => RestoreUndo();

    /// <summary>メニューから保存済みの注釈ファイルを開く。</summary>
    /// <param name="sender">イベントの送信元。</param>
    /// <param name="e">イベントの引数。</param>
    private async void OnOpenAnnotationsMenuClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            await OpenAnnotationsAsync();
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // ファイルの読み取りに失敗した場合は利用者へ知らせる（アプリは止めない）
            s_logger.LogAnnotationOpenError(ex, string.Empty);
            await ConfirmDialog.ShowAsync(
                (Window)TopLevel.GetTopLevel(this)!,
                "注釈を開く",
                "注釈ファイルを開けませんでした。 ファイルが壊れている可能性があります。");
        }
    }

    /// <summary>選択中の注釈を削除する（メニューの「Annotation - 選択中の削除」）。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">イベント情報。</param>
    /// <remarks>
    /// <b>削除はコアが単一所有する</b>（<c>AnnotationEditSession.DeleteSelected</c>。 履歴へ積まれるため
    /// <c>Ctrl+Z</c> で戻せる）。 キーボードの <c>Delete</c> も注釈レイヤーが同じ処理を呼ぶ。
    /// </remarks>
    private void OnDeleteAnnotationMenuClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;

        if (AnnotationEditor.Layer.DeleteSelected())
        {
            _viewModel.StatusMessage = StatusMessages.AnnotationDeleted();
        }
    }

    /// <summary>選択中の注釈があるかどうかに合わせて、削除のメニュー項目の可否を更新する。</summary>
    private void UpdateAnnotationDeleteAvailability()
        => DeleteAnnotationMenuItem.IsEnabled = AnnotationEditor.Layer.Selected is not null;

    /// <summary>保存済みの注釈ファイルを開く（元画像と注釈を読み直す）。</summary>
    /// <returns>開く処理の非同期タスク。</returns>
    /// <remarks>
    /// <b>元画像も読み直す</b>: 注釈は元画像に属するため、注釈だけを差し替えると別の画像の注釈になる。<br/>
    /// <b>元画像が見つからない場合は開かない</b>: 注釈だけを開いても表示できないため、理由を利用者へ伝える。
    /// </remarks>
    private async Task OpenAnnotationsAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        // 既定のフォルダは保存フォルダ（プレースホルダを展開した実際のパスを使う）
        var saveFolder = _viewModel.SaveFolderPathResolved;
        var startFolder = string.IsNullOrWhiteSpace(saveFolder)
            ? null
            : await storage.TryGetFolderFromPathAsync(saveFolder);

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "注釈を開く",
            AllowMultiple = false,
            SuggestedStartLocation = startFolder,
            FileTypeFilter =
            [
                new FilePickerFileType("注釈ファイル") { Patterns = ["*.annotations.json"] },
                new FilePickerFileType("すべてのファイル") { Patterns = ["*.*"] },
            ],
        });

        if (files.Count == 0 || files[0].TryGetLocalPath() is not { Length: > 0 } documentPath)
        {
            return;
        }

        var document = AnnotationEditor.Layer.Core.Load(documentPath);
        var imagePath = AnnotationJson.ResolveImagePath(documentPath, document);
        if (imagePath is null)
        {
            await ConfirmDialog.ShowAsync(
                (Window)TopLevel.GetTopLevel(this)!,
                "注釈を開く",
                "注釈ファイルに対応する元画像が見つかりません。 元画像を同じフォルダへ置いてから開いてください。");
            return;
        }

        using (var bitmap = EsBitmap.Load(imagePath))
        {
            _viewModel.SetPreviewImage(bitmap);
        }

        // 画像の差し替え通知が注釈を作り直すため、その後に読み込んだ注釈を設定する
        _annotationDocument = document;
        var layer = AnnotationEditor.Layer;
        layer.Source = _viewModel.PreviewImage;
        layer.SourcePixelWidth = document.ImageWidth;
        layer.SourcePixelHeight = document.ImageHeight;
        layer.Document = document;

        _viewModel.MarkImageSaved(imagePath);
        PrepareAnnotationOverlay();
        _viewModel.StatusMessage = "注釈を開きました。";
    }
    /// <summary>メニュー「Image - 元に戻すの取り消し」のクリック時に画像を Redo スタックから復元する。</summary>
    private void OnRedoMenuClick(object? sender, RoutedEventArgs e) => RestoreRedo();

    private void OnCaptureScreenClick(object? sender, RoutedEventArgs e)
        => StartCapture(CaptureType.ScreenSelect, s_logger.LogCaptureMenuScreen);

    private void OnCaptureWindowClick(object? sender, RoutedEventArgs e)
        => StartCapture(CaptureType.WindowSelect, s_logger.LogCaptureMenuWindow);

    private void OnCaptureAreaClick(object? sender, RoutedEventArgs e)
        => StartCapture(CaptureType.AreaSelect, s_logger.LogCaptureMenuArea);

    /// <summary>メニューからのキャプチャ開始を共通処理する（ログ記録 + MainWindow への委譲）。</summary>
    /// <param name="captureType">開始するキャプチャ種別。</param>
    /// <param name="log">メニュークリックのログメソッド。</param>
    private void StartCapture(CaptureType captureType, Action log)
    {
        log();
        if (_parentWindow is MainWindow mw)
            _ = mw.StartSelectionModeAsync(captureType);
    }

    private void OnCropMenuClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel.CanCopy)
            OnCropButtonClick(sender, e);
    }

    // ====================================================================
    // ズーム
    // ====================================================================

    private void OnZoomInButtonClick(object? sender, RoutedEventArgs e) => CropView.ZoomIn();
    private void OnZoomOutButtonClick(object? sender, RoutedEventArgs e) => CropView.ZoomOut();

    /// <summary>Fit 表示ボタンのクリック時に画像をウィンドウに合わせて表示する。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">ルーティングイベント。</param>
    /// <remarks>ズーム率を 0（自動 Fit）に設定する。 ズーム率は CropViewControl が適用し、ZoomChanged でスライダ・ViewModel へ同期される。</remarks>
    private void OnZoomFitButtonClick(object? sender, RoutedEventArgs e) => CropView.ZoomFit();

    /// <summary>ズームインする（Ctrl+キー等の外部からの要求用。 ⊖⊕ボタンと同じ遷移）。</summary>
    public void ZoomInByButton() => CropView.ZoomIn();

    /// <summary>ズームアウトする（Ctrl+キー等の外部からの要求用。 ⊖⊕ボタンと同じ遷移）。</summary>
    public void ZoomOutByButton() => CropView.ZoomOut();

    /// <summary>拡大率スライダの値変更時にズームを適用する。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">値変更イベント。</param>
    /// <remarks>プログラム側の同期（<see cref="SyncZoomSlider"/>）による変更は無視する。</remarks>
    private void OnZoomSliderValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_isSyncingZoomSlider) return;
        // ズーム率は double で設定する（ApplyZoomFromSlider は廃止・ZoomPercent に統合）
        CropView.ZoomPercent = ZoomSlider.Value;
    }

    /// <summary>スライダ同期中の再入防止フラグ。</summary>
    private bool _isSyncingZoomSlider;

    /// <summary>スライダ同期時の値比較許容差。</summary>
    private const double ZoomSliderEpsilon = 0.01;

    /// <summary>現在のズーム率をスライダに反映する（再入防止付きラッパー）。</summary>
    /// <param name="zoom">現在の実効ズーム率（%）。 Fit 中は実効倍率。</param>
    /// <remarks>
    /// 実効ズーム率の変化（<see cref="ZoomViewControl.ZoomChanged"/>）を受けて、スライダ値を現在のズーム率へ同期する。<br/>
    /// Fit 中も実際に表示されている実効倍率をスライダに反映する（スライダ範囲 <c>ZoomSlider.Minimum</c> 〜 <c>ZoomSlider.Maximum</c> にクランプ）。<br/>
    /// スライダへの値設定で発火する <see cref="OnZoomSliderValueChanged"/> を無視するためにフラグで保護する。
    /// </remarks>
    private void SyncZoomSlider(double zoom)
    {
        _isSyncingZoomSlider = true;
        try
        {
            var sliderValue = Math.Clamp(zoom, ZoomSlider.Minimum, ZoomSlider.Maximum);
            if (Math.Abs(ZoomSlider.Value - sliderValue) > ZoomSliderEpsilon)
            {
                ZoomSlider.Value = sliderValue;
            }
        }
        finally
        {
            _isSyncingZoomSlider = false;
        }
    }

    /// <summary>ズームイン・アウトボタンの Enable/Disable をズーム可否に応じて更新する。</summary>
    /// <param name="canZoomIn">ズームイン可能かどうか。</param>
    /// <param name="canZoomOut">ズームアウト可能かどうか。</param>
    /// <remarks>
    /// <see cref="ZoomViewControl.ZoomChanged"/> で通知される可否、または <see cref="ZoomViewControl.CanZoomIn"/> /
    /// <see cref="ZoomViewControl.CanZoomOut"/>（初期表示時の参照）に基づいて、⊖⊕ ボタンの <c>IsEnabled</c> を更新する。<br/>
    /// 可否はコア（<c>EsUtil.SaveEvidence.Parts.CapturePreview.Core</c> のズーム遷移仕様）で判定済みであり、本クラスは判定を持たない。
    /// </remarks>
    private void UpdateZoomButtonState(bool canZoomIn, bool canZoomOut)
    {
        ZoomInButton.IsEnabled = canZoomIn;
        ZoomOutButton.IsEnabled = canZoomOut;
    }

    /// <summary>拡大率フライアウトメニューの選択時にズーム率を設定する。</summary>
    /// <param name="sender">選択された MenuItem。</param>
    /// <param name="e">ルーティングイベント。</param>
    /// <remarks>Tag は拡大率の数値（0 = 自動）。 自動選択後はスライダを最小値に合わせる。</remarks>
    private void OnZoomFlyoutItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: { } tag }) return;
        if (!int.TryParse(tag.ToString(), CultureInfo.InvariantCulture, out var zoom)) return;
        // ズーム率は CropViewControl が適用し、ZoomChanged でスライダ・ViewModel へ同期される
        CropView.ZoomPercent = zoom;
    }

    /// <summary>ポインタ位置の対象座標（画像ピクセル）をステータスバーへ表示し、自動切り出しのホバーを更新する。</summary>
    /// <param name="position">ポインタ位置（プレビューの座標）。</param>
    /// <remarks>
    /// ビューポート座標 → コンテンツ座標（元画像ピクセル）の変換は CropView が行う。<br/>
    /// 画像外（ビューポートの空き領域）では "-" を表示する。<br/>
    /// 自動切り出し中は、同じ位置の検出矩形をホバーとして設定する（判定は <see cref="MainViewModel.HitDetectedRect"/> が単一所有する）。
    /// </remarks>
    private void UpdatePointerFromPosition(Point position)
    {
        if (_viewModel.PreviewImage is not { } image)
        {
            _viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            UpdateAutoCropHover(null);
            return;
        }

        // 画像内かどうかを判定する（画像原点を起点とした表示サイズ内か。 矩形は 1 回の計算で取得）
        var imageRect = CropView.ImageRectViewport();
        var displayPoint = position - imageRect.Position;
        if (displayPoint.X < 0 || displayPoint.Y < 0 ||
            displayPoint.X >= imageRect.Width || displayPoint.Y >= imageRect.Height)
        {
            _viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
            UpdateAutoCropHover(null);
            return;
        }

        // 表示座標 → 対象座標（元画像ピクセル）へ変換し、画像範囲内にクランプする
        var contentPos = ClientToSource(position);
        var x = (int)Math.Clamp(contentPos.X, 0, image.Size.Width - 1);
        var y = (int)Math.Clamp(contentPos.Y, 0, image.Size.Height - 1);
        _viewModel.PointerDisplayText = StatusBarTexts.FormatPointer(x, y);
        UpdateAutoCropHover(new Point(x, y));
    }
    // ====================================================================
    // ポインターイベント
    // ====================================================================

    /// <summary>注釈レイヤーが受け取った、プレビューへ渡す操作を反映する。</summary>
    /// <param name="e">操作の内容（注釈レイヤーの座標）。</param>
    /// <remarks>
    /// <b>座標系は同じ</b>: 注釈レイヤーはプレビュー（<see cref="CropView"/>）と同じ領域を覆うため、
    /// 位置はそのまま渡せる。 パン・ズームの判断はプレビューのコアが単一所有する。
    /// </remarks>
    private void ForwardAnnotationGesture(AnnotationPreviewGestureEventArgs e)
    {
        var position = new Point(e.X, e.Y);

        // 文字認識の結果を表示している間は、文字の上のドラッグを選択に使う（文字の無い場所は従来どおりパン）
        switch (e.Gesture)
        {
            case AnnotationPreviewGesture.DragStart when TryBeginTextSelection(position):
                return;
            case AnnotationPreviewGesture.DragMove when _isSelectingText:
                ExtendTextSelection(position);
                return;
            case AnnotationPreviewGesture.DragEnd when _isSelectingText:
                _isSelectingText = false;
                return;
            case AnnotationPreviewGesture.DoubleClick when TrySelectTextWord(position):
                return;
        }

        switch (e.Gesture)
        {
            case AnnotationPreviewGesture.DragStart:
                CropView.BeginPan(position);
                break;
            case AnnotationPreviewGesture.DragMove:
                CropView.PanTo(position);
                break;
            case AnnotationPreviewGesture.DragEnd:
                CropView.EndPan();
                break;
            case AnnotationPreviewGesture.Wheel:
                CropView.ForwardWheel(new Vector(0, e.WheelDelta), e.IsShiftDown, e.IsControlDown, position);
                break;
            case AnnotationPreviewGesture.Hover:
                UpdatePointerFromPosition(position);
                break;
            case AnnotationPreviewGesture.Leave:
                _viewModel.PointerDisplayText = StatusBarTexts.PointerUnavailableText;
                UpdateAutoCropHover(null);
                break;
            case AnnotationPreviewGesture.DoubleClick:
                // 自動切り出し中は、ダブルクリックでホバー中の矩形を確定する
                if (_viewModel.IsAutoCropActive)
                {
                    ConfirmAutoCropAt(position);
                }

                break;
        }
    }

    /// <summary>注釈の無い場所が右クリックされたときの処理（切り出し・自動切り出し・注釈の追加）。</summary>
    /// <param name="position">右クリックした位置（プレビューの座標）。</param>
    private void OnPreviewRightPressed(Point position)
    {
        s_logger.LogPreviewPointerPressed(isRight: true, hasCropTask: _cropTask is not null);

        if (_cropTask is not null)
        {
            ShowCropContextMenu();
            return;
        }

        if (_viewModel.IsAutoCropActive)
        {
            // 自動切り出しモード中は右クリックでキャンセルする
            _viewModel.CancelAutoCropCommand.Execute(null);
            return;
        }

        ShowAnnotationAddMenu(position);
    }

    /// <summary>自動切り出しモード中のダブルクリックで、領域内の最小矩形を確定する（領域外はキャンセル）。</summary>
    /// <param name="position">ダブルクリックした位置（プレビューの座標）。</param>
    /// <remarks>
    /// クリック位置（対象座標）を含む矩形のうち<b>面積が最小</b>のものを確定し、
    /// <see cref="MainViewModel.ConfirmAutoCropCommand"/> で切り出す。<br/>
    /// 矩形を含まない領域のダブルクリックは<b>キャンセル</b>とする
    /// （切り出しモードの「矩形外クリック: キャンセル」と同じ操作）。
    /// </remarks>
    private void ConfirmAutoCropAt(Point position)
    {
        var contentPos = ClientToSource(position);
        if (_viewModel.HitDetectedRect(contentPos.X, contentPos.Y) is { } hit)
        {
            _viewModel.ConfirmAutoCropCommand.Execute(hit);
            return;
        }

        _viewModel.CancelAutoCropCommand.Execute(null);
    }
    // ====================================================================
    // 自動切り出し（LineDetection 矩形選択）
    // ====================================================================

    /// <summary>自動切り出しで検出された矩形の枠線色（通常・水色）。</summary>
    private static readonly DrawingColor s_autoCropBorderColor = DrawingColor.FromArgb(255, 0, 191, 255);

    /// <summary>自動切り出しでホバー中の矩形の枠線色（赤色）。</summary>
    private static readonly DrawingColor s_autoCropHoverBorderColor = DrawingColor.FromArgb(255, 255, 59, 48);

    /// <summary>自動切り出しでホバー中の矩形の塗り色（赤色の 16%）。</summary>
    private static readonly DrawingColor s_autoCropHoverFillColor = DrawingColor.FromArgb(40, 255, 59, 48);

    /// <summary>自動切り出しの矩形枠線の太さ（DIP）。</summary>
    private const double AutoCropStrokeThickness = 2.0;

    /// <summary>自動切り出しの矩形オーバーレイ（検出矩形の枠線とホバー強調）を更新する。</summary>
    /// <remarks>
    /// 1. 検出矩形の枠線は <see cref="CropViewControl.Rects"/> へ<b>対象座標</b>で渡す（座標変換は CropView が単一所有する）。<br/>
    /// 2. ホバー中の 1 件は <see cref="CropViewControl.Rects"/> から外し、<see cref="CropViewControl.HighlightSourceRect"/> へ<br/>
    ///    対象座標で渡す（強調の描画と座標変換は CropView が単一所有する。 外観は <see cref="CropViewControl.HighlightAppearance"/>）。<br/>
    /// 3. 自動切り出しが無効な場合は強調を消し、矩形の一覧も空にする。
    /// </remarks>
    private void UpdateAutoCropOverlay()
    {
        var hovered = _viewModel.IsAutoCropActive ? _viewModel.HoveredRect : null;

        // 検出矩形の枠線（ホバー中の 1 件を除く。 ホバー分は CropView の強調が描く）
        CropView.Rects = _viewModel.IsAutoCropActive
            ? [.. _viewModel.DetectedRects
                .Where(rect => rect != hovered)
                .Select(rect => new OverlayRect(
                    new EsRect(rect.X, rect.Y, rect.Width, rect.Height), OverlayLineStyle.Solid,
                    s_autoCropBorderColor, DrawingColor.Transparent, AutoCropStrokeThickness))]
            : [];

        // ホバー中の 1 件を強調する（DIP 座標への変換は CropView が単一所有する）
        CropView.HighlightSourceRect = hovered?.ToEsRect();
    }

    /// <summary>自動切り出し中に、ポインタ位置（対象座標）の検出矩形をホバーとして設定する。</summary>
    /// <param name="contentPos">ポインタ位置の対象座標（画像外の場合は null）。</param>
    /// <remarks>
    /// 矩形の判定（面積が最小のものを選ぶ）は <see cref="MainViewModel.HitDetectedRect"/>（コア）が単一所有する。<br/>
    /// 値が変化した場合のみ設定する（変更通知経由の再描画を最小限にする）。
    /// </remarks>
    private void UpdateAutoCropHover(Point? contentPos)
    {
        if (!_viewModel.IsAutoCropActive || contentPos is not { } target)
        {
            if (_viewModel.HoveredRect is not null)
            {
                _viewModel.HoveredRect = null;
            }

            return;
        }

        var hovered = _viewModel.HitDetectedRect(target.X, target.Y);
        if (_viewModel.HoveredRect != hovered)
        {
            _viewModel.HoveredRect = hovered;
        }
    }
    /// <summary>ビューポート座標を対象座標（元画像ピクセル）へ変換する。</summary>
    /// <param name="viewportPos">ビューポート座標。</param>
    /// <returns>対象座標。</returns>
    /// <remarks>
    /// 画像表示矩形の原点を基準に変換する（Fit 中央寄せの原点補正を含む）。<br/>
    /// 変換は <see cref="CropViewControl.ClientToSource"/> に委譲する（座標変換の単一所有）。
    /// </remarks>
    private Point ClientToSource(Point viewportPos)
        => CropView.ClientToSource(viewportPos);

    // ====================================================================
    // コンテキストメニュー
    // ====================================================================

    private ContextMenu? _cropContextMenu;

    private void ShowCropContextMenu()
    {
        _cropContextMenu?.Close();
        _cropContextMenu = null;

        var menu = new ContextMenu();
        // 確定可否の事前判定は行わず、Confirm 側で MinSelectionSize 未満なら無効な選択として無視される（仕様 3.5）
        var confirmItem = new MenuItem { Header = "切出し確定" };
        confirmItem.Click += (_, _) => _captureSessionControl.Confirm();
        var cancelItem = new MenuItem { Header = "キャンセル" };
        cancelItem.Click += (_, _) => CancelCropSession();
        menu.Items.Add(confirmItem);
        menu.Items.Add(cancelItem);
        menu.Closed += (_, _) => _cropContextMenu = null;
        menu.Open(CropView);
        _cropContextMenu = menu;
    }

    // ====================================================================
    // 公開ラッパーメソッド（MainWindow からのアクセス用）
    // ====================================================================

    /// <summary>切出しモードを終了する。</summary>
    public void ExitCropMode() => CancelCropSession();

    /// <summary>キャプチャリソースを解放する（Closing 時に MainWindow から呼ばれる）。</summary>
    public void CleanupCaptureResources()
    {
        CancelCropSession();
        _undoHistory.Clear();
        // 元画像 Bitmap は ViewModel（PreviewImage）が管理するため、ここでは破棄しない
    }
}
