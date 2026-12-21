using System.ComponentModel;
using EsUtil.Feature.AreaSelector;
using EsUtil.Feature.Loupe;
using EsUtil.Feature.Marquee;
using EsUtil.Feature.ZoomView;
using EsUtil.Platform.Core.Coord;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Logging;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Overlay;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;
using EsUtil.SaveEvidence.Parts.CaptureSelector.Core;
using EsUtil.SaveEvidence.Parts.CaptureSelector.WinForms.Crop;
using EsUtil.Ui.WinForms.AreaSelector;
using EsUtil.Ui.WinForms.CropView;
using EsUtil.Ui.WinForms.Interop;
using EsUtil.Ui.WinForms.Loupe;
using EsUtil.Ui.WinForms.Marquee;
using EsUtil.Ui.WinForms.ZoomView;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using AreaSelectorConfirmedEventArgs = EsUtil.Ui.WinForms.AreaSelector.SelectionConfirmedEventArgs;
using CropViewConfirmedEventArgs = EsUtil.Ui.WinForms.CropView.SelectionConfirmedEventArgs;
using LoupePositionEventArgs = EsUtil.Ui.WinForms.AreaSelector.LoupePositionEventArgs;
using CropViewLoupePositionEventArgs = EsUtil.Ui.WinForms.CropView.LoupePositionEventArgs;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.WinForms;

/// <summary>切り出しと 3 種のキャプチャ選択を 1 つのモードで切り替える複合コントロール（WinForms 実装）。</summary>
/// <remarks>
/// 4 値モード（<see cref="CaptureSelectorMode"/>）に応じて、EsUtil の切り出しビュー（<see cref="CropViewControl"/>）と<br/>
/// 領域選択コントロール（<see cref="AreaSelectorControl"/>）を使い分け、SaveEvidence 固有の外部提供矩形と強調を重ねる。<br/>
/// WinForms の子コントロールは親の描画を透かして描くため、重ね表示は重ねる相手（切り出しビューのズームビュー）の子にする。
/// </remarks>
public sealed class CaptureSelectorControl : UserControl
{
    /// <summary>切り出しビュー（EsUtil の複合コントロール）。 切り出しモードで使う。</summary>
    private readonly CropViewControl _cropView = new() { Dock = DockStyle.Fill };

    /// <summary>キャプチャ選択の領域選択コントロール（EsUtil の複合コントロール）。 キャプチャ選択モードで使う。</summary>
    private readonly AreaSelectorControl _selector = new() { Dock = DockStyle.Fill };

    /// <summary>外部提供矩形のオーバーレイ（透明。 入力は下のズームビューへ通す）。</summary>
    private readonly RectOverlayCanvas _rectOverlay;

    /// <summary>切り出しの強調オーバーレイ（ホストが与える強調矩形を描く装飾専用の選択矩形コントロール）。</summary>
    private readonly MarqueeControl _highlight = new(new NeverHideCursorService());

    /// <summary>現在のモード（既定は切り出し）。</summary>
    private CaptureSelectorMode _mode = CaptureSelectorMode.Crop;

    /// <summary>外部提供矩形（対象座標）。</summary>
    private IReadOnlyList<OverlayRect> _rects = [];

    /// <summary>強調する矩形（対象座標）。</summary>
    private EsRect? _highlightSourceRect;

    /// <summary>内部ロガー。</summary>
    private ILogger _logger = NullLogger.Instance;

    /// <summary>ログの接頭辞（未設定は null。 既定値は定義クラスが持つ）。</summary>
    private string? _logPrefix;

    /// <summary>サイズラベルの文言プロバイダ。</summary>
    private Func<string?>? _sizeLabelOverrideProvider;

    /// <summary>サイズラベルの表示スケーリングプロバイダ。</summary>
    private Func<EsRect, double>? _sizeLabelDisplayScalingProvider;

    /// <summary>操作ラベルの文言プロバイダ。</summary>
    private Func<string?>? _operationTextProvider;

    /// <summary>情報ラベルの文言プロバイダ。</summary>
    private Func<string?>? _infoTextProvider;

    /// <summary>CaptureSelectorControl を初期化する。</summary>
    public CaptureSelectorControl()
    {
        _rectOverlay = new RectOverlayCanvas(_cropView.ZoomView) { Dock = DockStyle.Fill };
        _highlight.Appearance = HighlightDefaultAppearance;
        _highlight.Enabled = false;
        _highlight.Dock = DockStyle.Fill;
        _cropView.IsSelectionEnabled = false;

        _cropView.Logger = _logger;
        _selector.Logger = _logger;

        // 重ねる相手（切り出しビューのズームビュー）の子にする（親の描画を透かして画像の上へ描ける）
        _cropView.ZoomView.Controls.Add(_rectOverlay);
        _cropView.ZoomView.Controls.Add(_highlight);
        _rectOverlay.BringToFront();
        _highlight.BringToFront();

        _selector.Visible = false;
        Controls.Add(_cropView);
        Controls.Add(_selector);
        _selector.BringToFront();

        _cropView.ViewportChanged += OnCropViewportChanged;
        _cropView.ConfirmRequested += OnCropConfirmRequested;
        _cropView.CancelRequested += OnCropCancelRequested;
        _cropView.LoupePositionMoved += OnCropLoupePositionMoved;
        _cropView.LoupeRendered += OnCropLoupeRendered;

        _selector.ConfirmRequested += OnSelectorConfirmRequested;
        _selector.CancelRequested += OnSelectorCancelRequested;
        _selector.LoupePositionMoved += OnSelectorLoupePositionMoved;
        _selector.LoupeRendered += OnSelectorLoupeRendered;

        ApplyMode();
    }

    /// <summary>動作モードを取得または設定する。</summary>
    /// <value>4 値モード。 既定は <see cref="CaptureSelectorMode.Crop"/>（切り出し）。</value>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CaptureSelectorMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value)
            {
                return;
            }

            _mode = value;
            ApplyMode();
        }
    }

    /// <summary>内包する切り出しビュー（EsUtil の <see cref="CropViewControl"/>）を取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CropViewControl CropView => _cropView;

    /// <summary>現在のモードで使う領域選択コントロールを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AreaSelectorControl AreaSelector => ActiveAreaSelector;

    /// <summary>現在のモードで使う領域選択コントロールを取得する。</summary>
    private AreaSelectorControl ActiveAreaSelector
        => CaptureSelectorModes.IsCrop(_mode) ? _cropView.AreaSelector : _selector;

    /// <summary>領域選択の設定を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AreaSelectorOptions Options
    {
        get => CaptureSelectorModes.IsCrop(_mode) ? _cropView.Options.AreaSelector : _selector.Options;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.Options = _cropView.Options with { AreaSelector = value };
            }
            else
            {
                _selector.Options = value;
            }
        }
    }

    /// <summary>暗転マスクを描くかどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowOuterMask => ActiveAreaSelector.ShowOuterMask;

    /// <summary>選択矩形コントロールの外観を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MarqueeAppearance MarqueeAppearance
    {
        get => CaptureSelectorModes.IsCrop(_mode) ? _cropView.MarqueeAppearance : _selector.MarqueeAppearance;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.MarqueeAppearance = value;
            }
            else
            {
                _selector.MarqueeAppearance = value;
            }
        }
    }

    /// <summary>ルーペの外観を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LoupeAppearance LoupeAppearance
    {
        get => CaptureSelectorModes.IsCrop(_mode) ? _cropView.LoupeAppearance : _selector.LoupeAppearance;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.LoupeAppearance = value;
            }
            else
            {
                _selector.LoupeAppearance = value;
            }
        }
    }

    /// <summary>サイズラベルの文言プロバイダを取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? SizeLabelOverrideProvider
    {
        get => _sizeLabelOverrideProvider;
        set
        {
            _sizeLabelOverrideProvider = value;
            ActiveAreaSelector.SizeLabelOverrideProvider = value;
        }
    }

    /// <summary>サイズラベルの表示スケーリングプロバイダを取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<EsRect, double>? SizeLabelDisplayScalingProvider
    {
        get => _sizeLabelDisplayScalingProvider;
        set
        {
            _sizeLabelDisplayScalingProvider = value;
            ActiveAreaSelector.SizeLabelDisplayScalingProvider = value;
        }
    }

    /// <summary>操作ラベルの文言プロバイダを取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? OperationTextProvider
    {
        get => _operationTextProvider;
        set
        {
            _operationTextProvider = value;
            ActiveAreaSelector.OperationTextProvider = value;
        }
    }

    /// <summary>情報ラベルの文言プロバイダを取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? InfoTextProvider
    {
        get => _infoTextProvider;
        set
        {
            _infoTextProvider = value;
            ActiveAreaSelector.InfoTextProvider = value;
        }
    }

    /// <summary>DPI スケーリング係数（対象座標 / ローカル DIP の倍率）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double ClientToSourceScaling
    {
        get => ActiveAreaSelector.ClientToSourceScaling;
        set => ActiveAreaSelector.ClientToSourceScaling = value;
    }

    /// <summary>サイズラベル表示用の DPI スケーリング係数を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double DisplayScaleScaling
    {
        get => ActiveAreaSelector.DisplayScaleScaling;
        set => ActiveAreaSelector.DisplayScaleScaling = value;
    }

    /// <summary>ルーペの DIP → 物理ピクセル倍率を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double LoupeClientToPixelScaling
    {
        get => ActiveAreaSelector.LoupeClientToPixelScaling;
        set => ActiveAreaSelector.LoupeClientToPixelScaling = value;
    }

    /// <summary>ログの出力先を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ILogger Logger
    {
        get => _logger;
        set
        {
            _logger = value ?? NullLogger.Instance;
            _cropView.Logger = _logger;
            _selector.Logger = _logger;
        }
    }

    /// <summary>ログの接頭辞を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? LogPrefix
    {
        get => _logPrefix;
        set
        {
            _logPrefix = value;
            CapturePreviewLogMessage.SetPrefix(value);
            _cropView.LogPrefix = value;
            _selector.LogPrefix = value;
        }
    }

    /// <summary>表示する画像を取得または設定する（切り出しビューへ委譲する）。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsReadOnlyBitmap? Source
    {
        get => _cropView.Source;
        set
        {
            _cropView.Source = value;
            UpdateHighlight();
        }
    }

    /// <summary>表示中の画像（切り出しの元画像）を取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsReadOnlyBitmap? CurrentImage => _cropView.Source;

    /// <summary>ズームビューの外観を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ZoomViewAppearance Appearance
    {
        get => _cropView.ZoomAppearance;
        set => _cropView.ZoomAppearance = value;
    }

    /// <summary>画像の中央寄せ / 左上寄せを取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CenterAlign
    {
        get => _cropView.IsCenterAlign;
        set => _cropView.IsCenterAlign = value;
    }

    /// <summary>現在のズーム率（%）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double ZoomPercent
    {
        get => _cropView.ZoomPercent;
        set => _cropView.ZoomPercent = value;
    }

    /// <summary>ズームイン可能かどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanZoomIn => _cropView.CanZoomIn;

    /// <summary>ズームアウト可能かどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanZoomOut => _cropView.CanZoomOut;

    /// <summary>内包するズームビューコントロールを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ZoomViewControl ZoomView => _cropView.ZoomView;

    /// <summary>ズーム率が変更されたときに発火する。</summary>
    public event EventHandler<ZoomChangedEventArgs>? ZoomChanged
    {
        add => _cropView.ZoomChanged += value;
        remove => _cropView.ZoomChanged -= value;
    }

    /// <summary>ビューポート（パン・ズーム・表示サイズ）が変化したときに発火する。</summary>
    public event EventHandler? ViewportChanged;

    /// <summary>画像の表示矩形（ビューポート座標・DIP）を取得する。</summary>
    /// <returns>画像の表示矩形。 画像未設定時は空の矩形。</returns>
    public EsRect ImageRectViewport() => _cropView.ZoomView.ImageRectViewport();

    /// <summary>ズームインする（段階遷移）。</summary>
    public void ZoomIn() => _cropView.ZoomIn();

    /// <summary>ズームアウトする（段階遷移）。</summary>
    public void ZoomOut() => _cropView.ZoomOut();

    /// <summary>Fit 表示へ戻す。</summary>
    public void ZoomFit() => _cropView.ZoomFit();

    /// <summary>ドラッグのパンを開始する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void BeginDragPan(EsPoint position) => _cropView.BeginDragPan(position);

    /// <summary>ドラッグ中のポインタ位置を反映する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void DragPan(EsPoint position) => _cropView.DragPan(position);

    /// <summary>ドラッグのパンを終了する。</summary>
    public void EndDragPan() => _cropView.EndDragPan();

    /// <summary>ホイールの操作を反映する。</summary>
    /// <param name="delta">ホイールの移動量。</param>
    /// <param name="shift">Shift キーが押されているかどうか。</param>
    /// <param name="zoomIn">拡大するかどうか（Ctrl 併用時）。</param>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void ForwardWheel(EsVector delta, bool shift, bool zoomIn, EsPoint position)
        => _cropView.ZoomView.ForwardWheel(delta, shift, zoomIn, position);

    /// <summary>ホイールの回転量でビューポートをパンする。</summary>
    /// <param name="delta">ホイールの回転量。</param>
    /// <param name="shift">Shift 併用かどうか。</param>
    public void PanByWheel(EsVector delta, bool shift) => _cropView.ZoomView.PanByWheel(delta, shift);

    /// <summary>Ctrl+ホイールのズームを適用する。</summary>
    /// <param name="zoomIn">true = ズームイン / false = ズームアウト。</param>
    /// <param name="viewportPosition">ズーム中心とする位置。 null の場合はビューポート中心。</param>
    public void ZoomByWheel(bool zoomIn, EsPoint? viewportPosition = null)
        => _cropView.ZoomView.ZoomByWheel(zoomIn, viewportPosition);

    /// <summary>指定のコントロールのローカル座標をこのコントロール自身のローカル座標へ変換する。</summary>
    /// <param name="source">変換元のコントロール。 null 不可。</param>
    /// <param name="position">変換元のローカル座標。 null 不可。</param>
    /// <returns>このコントロールのローカル座標。</returns>
    public EsPoint TranslatePositionFrom(Control source, EsPoint position)
    {
        ArgumentNullException.ThrowIfNull(source);

        return PointToClient(source.PointToScreen(position.ToPoint())).ToEsPoint();
    }

    /// <summary>ビューポート座標を対象座標（元画像ピクセル）へ変換する。</summary>
    /// <param name="viewportPos">ビューポート座標（DIP）。</param>
    /// <returns>対象座標（元画像ピクセル）。</returns>
    public EsPoint ClientToSource(EsPoint viewportPos) => _cropView.ClientToSource(viewportPos);

    /// <summary>対象座標（元画像ピクセル）をビューポート座標へ変換する。</summary>
    /// <param name="contentPos">対象座標（元画像ピクセル）。</param>
    /// <returns>ビューポート座標（DIP）。</returns>
    public EsPoint SourceToClient(EsPoint contentPos) => _cropView.SourceToClient(contentPos);

    /// <summary>オーバーレイとして表示する矩形の一覧（対象座標）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<OverlayRect> Rects
    {
        get => _rects;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _rects = value;
            _rectOverlay.SetRects(value);
        }
    }

    /// <summary>強調の既定の外観（内側の塗りと枠線だけを描く）。</summary>
    public static MarqueeAppearance HighlightDefaultAppearance => HighlightAppearanceDefaults.Default;

    /// <summary>強調する矩形（対象座標）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsRect? HighlightSourceRect
    {
        get => CaptureSelectorModes.IsCrop(_mode) ? _highlightSourceRect : _selector.HighlightSourceRect;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _highlightSourceRect = value;
                UpdateHighlight();
            }
            else
            {
                _selector.HighlightSourceRect = value;
            }
        }
    }

    /// <summary>強調の外観（色・枠線の太さ・表示可否）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MarqueeAppearance HighlightAppearance
    {
        get => _highlight.Appearance;
        set => _highlight.Appearance = value;
    }

    /// <summary>選択矩形があるかどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HasSelection => ActiveAreaSelector.HasSelection;

    /// <summary>選択矩形（対象座標）を取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsRect SelectionSourceRect => ActiveAreaSelector.SelectionSourceRect;

    /// <summary>ルーペ中心（対象座標）。 未設定時は null。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsPoint? LoupeCenterPoint => ActiveAreaSelector.LoupeCenterPoint;

    /// <summary>選択確定要求イベント。</summary>
    public event EventHandler<AreaSelectorConfirmedEventArgs>? ConfirmRequested;

    /// <summary>選択キャンセル要求イベント。</summary>
    public event EventHandler? CancelRequested;

    /// <summary>ルーペ中心の更新イベント（対象座標）。</summary>
    public event EventHandler<LoupePositionEventArgs>? LoupePositionMoved;

    /// <summary>ルーペ描画完了イベント。</summary>
    public event EventHandler<LoupeRenderedEventArgs>? LoupeRendered;

    /// <summary>選択の確定を要求する。</summary>
    public void RequestConfirm()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.RequestConfirm();
        }
        else
        {
            _selector.RequestConfirm();
        }
    }

    /// <summary>選択のキャンセルを要求する。</summary>
    public void RequestCancel()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.RequestCancel();
        }
        else
        {
            _selector.RequestCancel();
        }
    }

    /// <summary>選択矩形を設定する（対象座標）。</summary>
    /// <param name="rect">設定する矩形（対象座標）。</param>
    public void SetSelection(EsRect rect)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetSelection(rect);
        }
        else
        {
            _selector.SetSelection(rect);
        }
    }

    /// <summary>選択矩形を消す。</summary>
    public void ClearSelection()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.ClearSelection();
        }
        else
        {
            _selector.ClearSelection();
        }
    }

    /// <summary>選択矩形コントロールへフォーカスを設定する。</summary>
    public void FocusMarquee()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.FocusMarquee();
        }
        else
        {
            _selector.FocusMarquee();
        }
    }

    /// <summary>選択オーバーレイの再描画を要求する。</summary>
    public void RequestRedraw()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.RequestRedraw();
        }
        else
        {
            _selector.RequestRedraw();
        }
    }

    /// <summary>切り出しの領域選択オーバーレイの表示を切り替える。</summary>
    /// <param name="visible">true で可視化し入力を受け付ける。 false で非表示かつ選択を破棄する。</param>
    /// <remarks>
    /// 上に重なる兄弟があると選択枠がクリップされるため、切り出し中は領域選択を最前面へ出し、<br/>
    /// 終了時は元の重なり順（画像 → 領域選択 → 外部提供矩形 → 強調）へ戻す。
    /// </remarks>
    public void SetSelectionEnabled(bool visible)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.IsSelectionEnabled = visible;
            if (visible)
            {
                _cropView.AreaSelector.BringToFront();
            }
            else
            {
                _cropView.ClearSelection();
                _rectOverlay.BringToFront();
                _highlight.BringToFront();
            }

            _cropView.AreaSelector.RequestRedraw();
            _cropView.AreaSelector.PerformLayout();
            return;
        }

        _selector.Visible = visible;
        _selector.Enabled = visible;
        if (visible)
        {
            _selector.BringToFront();
        }
        else
        {
            _selector.ClearSelection();
        }

        _selector.RequestRedraw();
        _selector.PerformLayout();
    }

    /// <summary>領域選択の座標変換ポートを設定する（キャプチャ選択で使う）。</summary>
    /// <param name="port">座標変換ポート。 null の場合は倍率から解決する。</param>
    public void SetCoordTransform(ICoordTransform? port) => _selector.SetCoordTransform(port);

    /// <summary>ビューポートの変化を領域選択へ通知する。</summary>
    public void NotifyViewportChanged()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.AreaSelector.NotifyViewportChanged();
        }
        else
        {
            _selector.NotifyViewportChanged();
        }
    }

    /// <summary>ルーペの拡大元画像を設定する。</summary>
    /// <param name="source">拡大元画像。</param>
    public void SetLoupeSource(EsReadOnlyBitmap? source)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetLoupeSource(source);
        }
        else
        {
            _selector.SetLoupeSource(source);
        }
    }

    /// <summary>ルーペ中心（対象座標）を設定して表示を開始する。</summary>
    /// <param name="sourcePos">ルーペ中心（対象座標）。</param>
    public void SetLoupePosition(EsPoint sourcePos)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetLoupePosition(sourcePos);
        }
        else
        {
            _selector.SetLoupePosition(sourcePos);
        }
    }

    /// <summary>ルーペを非表示にして後片付けする。</summary>
    public void ClearLoupe()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.ClearLoupe();
        }
        else
        {
            _selector.ClearLoupe();
        }
    }

    /// <summary>内包する切り出しビューの領域選択（テスト用アクセサ）。</summary>
    internal AreaSelectorControl CropAreaSelector => _cropView.AreaSelector;

    /// <summary>強調オーバーレイ（テスト用アクセサ）。</summary>
    internal MarqueeControl HighlightMarquee => _highlight;

    /// <summary>モードに応じて内包コントロールの表示と動作モードを切り替える。</summary>
    private void ApplyMode()
    {
        var isCrop = CaptureSelectorModes.IsCrop(_mode);

        _cropView.Visible = isCrop;
        _rectOverlay.Visible = isCrop && _rects.Count > 0;
        _highlight.Visible = isCrop;

        _selector.Visible = !isCrop;
        _selector.Enabled = !isCrop;
        _selector.Mode = CaptureSelectorModes.ToAreaSelectorMode(_mode);
        if (!isCrop)
        {
            _selector.BringToFront();
        }

        var active = ActiveAreaSelector;
        active.SizeLabelOverrideProvider = _sizeLabelOverrideProvider;
        active.SizeLabelDisplayScalingProvider = _sizeLabelDisplayScalingProvider;
        active.OperationTextProvider = _operationTextProvider;
        active.InfoTextProvider = _infoTextProvider;

        if (!isCrop)
        {
            _selector.HighlightSourceRect = _highlightSourceRect;
        }

        UpdateHighlight();
    }

    /// <summary>強調矩形を内包する強調オーバーレイへ反映する。</summary>
    private void UpdateHighlight()
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            _selector.HighlightSourceRect = _highlightSourceRect;
            return;
        }

        if (_highlightSourceRect is not { } rect || Source is null)
        {
            _highlight.HighlightSourceRect = null;
            return;
        }

        var topLeft = SourceToClient(new EsPoint(rect.X, rect.Y));
        var bottomRight = SourceToClient(new EsPoint(rect.Right, rect.Bottom));
        _highlight.HighlightSourceRect = OverlayRectLayout.ViewportRectFromCorners(topLeft, bottomRight);
    }

    /// <summary>切り出しビューのビューポート変化へ追従する。</summary>
    private void OnCropViewportChanged(object? sender, EventArgs e)
    {
        _rectOverlay.Invalidate();
        _selector.NotifyViewportChanged();
        UpdateHighlight();
        RaiseViewportChanged();
    }

    /// <summary>切り出しビューの確定要求を本コントロールのイベントへ中継する。</summary>
    private void OnCropConfirmRequested(object? sender, CropViewConfirmedEventArgs e)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseConfirmRequested(new AreaSelectorConfirmedEventArgs(e.SelectionSourceRect));
        }
    }

    /// <summary>切り出しビューのキャンセル要求を本コントロールのイベントへ中継する。</summary>
    private void OnCropCancelRequested(object? sender, EventArgs e)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseCancelRequested();
        }
    }

    /// <summary>切り出しビューのルーペ中心更新を本コントロールのイベントへ中継する。</summary>
    private void OnCropLoupePositionMoved(object? sender, CropViewLoupePositionEventArgs e)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseLoupePositionMoved(new LoupePositionEventArgs(e.Position));
        }
    }

    /// <summary>切り出しビューのルーペ描画完了を本コントロールのイベントへ中継する。</summary>
    private void OnCropLoupeRendered(object? sender, LoupeRenderedEventArgs e)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            DrawLoupeRects(e);
            RaiseLoupeRendered(e);
        }
    }

    /// <summary>ルーペへ外部提供矩形を追加描画する。</summary>
    /// <param name="e">ルーペの描画先と描画計画。</param>
    internal IReadOnlyList<OverlayRectLoupeSegment> DrawLoupeRects(LoupeRenderedEventArgs e)
    {
        var drawn = new List<OverlayRectLoupeSegment>();
        if (e.Content.CaptureTopLeft is not { } topLeft)
        {
            return drawn;
        }

        foreach (var rect in Rects)
        {
            foreach (var segment in OverlayRectLoupeLayout.EnumerateVisibleSegments(
                         rect, topLeft, e.Content.ZoomLevel, e.Content.ClientPixelSize))
            {
                e.AddRect(
                    segment.Bounds.X,
                    segment.Bounds.Y,
                    segment.Bounds.Width,
                    segment.Bounds.Height,
                    segment.Color.ToPackedArgb());
                drawn.Add(segment);
            }
        }

        return drawn;
    }

    /// <summary>領域選択の確定要求を本コントロールのイベントへ中継する。</summary>
    private void OnSelectorConfirmRequested(object? sender, AreaSelectorConfirmedEventArgs e)
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseConfirmRequested(e);
        }
    }

    /// <summary>領域選択のキャンセル要求を本コントロールのイベントへ中継する。</summary>
    private void OnSelectorCancelRequested(object? sender, EventArgs e)
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseCancelRequested();
        }
    }

    /// <summary>領域選択のルーペ中心更新を本コントロールのイベントへ中継する。</summary>
    private void OnSelectorLoupePositionMoved(object? sender, LoupePositionEventArgs e)
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseLoupePositionMoved(e);
        }
    }

    /// <summary>領域選択のルーペ描画完了を本コントロールのイベントへ中継する。</summary>
    private void OnSelectorLoupeRendered(object? sender, LoupeRenderedEventArgs e)
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            DrawLoupeRects(e);
            RaiseLoupeRendered(e);
        }
    }

    /// <summary>確定要求イベントを発火する。</summary>
    private void RaiseConfirmRequested(AreaSelectorConfirmedEventArgs e)
    {
        if (ConfirmRequested is { } handler)
        {
            handler(this, e);
        }
    }

    /// <summary>キャンセル要求イベントを発火する。</summary>
    private void RaiseCancelRequested()
    {
        if (CancelRequested is { } handler)
        {
            handler(this, EventArgs.Empty);
        }
    }

    /// <summary>ルーペ中心更新イベントを発火する。</summary>
    private void RaiseLoupePositionMoved(LoupePositionEventArgs e)
    {
        if (LoupePositionMoved is { } handler)
        {
            handler(this, e);
        }
    }

    /// <summary>ルーペ描画完了イベントを発火する。</summary>
    private void RaiseLoupeRendered(LoupeRenderedEventArgs e)
    {
        if (LoupeRendered is { } handler)
        {
            handler(this, e);
        }
    }

    /// <summary>ビューポート変化イベントを発火する。</summary>
    private void RaiseViewportChanged()
    {
        if (ViewportChanged is { } handler)
        {
            handler(this, EventArgs.Empty);
        }
    }
}
