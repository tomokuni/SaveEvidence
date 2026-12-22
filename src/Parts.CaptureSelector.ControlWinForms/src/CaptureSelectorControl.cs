using System.ComponentModel;
using EsUtil.Feature.AreaSelector;
using EsUtil.Feature.Loupe;
using EsUtil.Feature.Marquee;
using EsUtil.Feature.ZoomView;
using EsUtil.Platform.Core.Coord;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Logging;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Overlay;
using EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;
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
    /// <summary>切り出しビュー（EsUtil の複合コントロール）を遅延生成する。</summary>
    private readonly Lazy<CropViewControl> _cropViewLazy;

    /// <summary>切り出しビュー（EsUtil の複合コントロール）。 切り出しモードで使う。</summary>
    private CropViewControl _cropView => _cropViewLazy.Value;

    /// <summary>キャプチャ選択の領域選択コントロールを遅延生成する。</summary>
    private readonly Lazy<AreaSelectorControl> _selectorLazy;

    /// <summary>キャプチャ選択の領域選択コントロール（EsUtil の複合コントロール）。 キャプチャ選択モードで使う。</summary>
    private AreaSelectorControl _selector => _selectorLazy.Value;

    /// <summary>外部提供矩形のオーバーレイを遅延生成する。</summary>
    private readonly Lazy<RectOverlayCanvas> _rectOverlayLazy;

    /// <summary>外部提供矩形のオーバーレイ（透明。 入力は下のズームビューへ通す）。</summary>
    private RectOverlayCanvas _rectOverlay => _rectOverlayLazy.Value;

    /// <summary>切り出しビューが子として登録済みかどうか。</summary>
    private bool _cropViewAdded;

    /// <summary>キャプチャ選択の領域選択コントロールが子として登録済みかどうか。</summary>
    private bool _selectorAdded;

    /// <summary>矩形オーバーレイが子として登録済みかどうか。</summary>
    private bool _rectOverlayAdded;

    /// <summary>切り出しの強調オーバーレイ（ホストが与える強調矩形を描く装飾専用の選択矩形コントロール）。</summary>
    private readonly MarqueeControl _highlight = new(new NeverHideCursorService());

    /// <summary>現在のモード（既定は切り出し）。</summary>
    private CaptureSelectorMode _mode = CaptureSelectorMode.Crop;

    /// <summary>外部提供矩形（対象座標）。</summary>
    private IReadOnlyList<OverlayRect> _rects = [];

    /// <summary>強調する矩形（対象座標）。</summary>
    private EsRect? _highlightSourceRect;

    /// <summary>キャプチャ選択モードへ適用する座標変換ポート。</summary>
    private ICoordTransform? _coordTransformPort;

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
        _cropViewLazy = new Lazy<CropViewControl>(CreateCropView);
        _selectorLazy = new Lazy<AreaSelectorControl>(CreateSelector);
        _rectOverlayLazy = new Lazy<RectOverlayCanvas>(CreateRectOverlay);
        _highlight.Appearance = HighlightDefaultAppearance;
        _highlight.Enabled = false;
        _highlight.Dock = DockStyle.Fill;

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
    public bool ShowOuterMask
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.ShowOuterMask
            : _selector.ShowOuterMask;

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
            ApplyActiveAreaSelectorLabelProviders();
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
            ApplyActiveAreaSelectorLabelProviders();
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
            ApplyActiveAreaSelectorLabelProviders();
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
            ApplyActiveAreaSelectorLabelProviders();
        }
    }

    /// <summary>DPI スケーリング係数（対象座標 / ローカル DIP の倍率）を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double ClientToSourceScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.ClientToSourceScaling
            : _selector.ClientToSourceScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode)) _cropView.ClientToSourceScaling = value;
            else _selector.ClientToSourceScaling = value;
        }
    }

    /// <summary>サイズラベル表示用の DPI スケーリング係数を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double DisplayScaleScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.DisplayScaleScaling
            : _selector.DisplayScaleScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode)) _cropView.DisplayScaleScaling = value;
            else _selector.DisplayScaleScaling = value;
        }
    }

    /// <summary>ルーペの DIP → 物理ピクセル倍率を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double LoupeClientToPixelScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.LoupeClientToPixelScaling
            : _selector.LoupeClientToPixelScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode)) _cropView.LoupeClientToPixelScaling = value;
            else _selector.LoupeClientToPixelScaling = value;
        }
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
            if (_selectorLazy.IsValueCreated)
            {
                _selector.Logger = _logger;
            }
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
            if (_selectorLazy.IsValueCreated)
            {
                _selector.LogPrefix = value;
            }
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

    /// <summary>現在 Fit 表示中かどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsFit => _cropView.IsFit;

    /// <summary>ズームイン可能かどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanZoomIn => _cropView.CanZoomIn;

    /// <summary>ズームアウト可能かどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanZoomOut => _cropView.CanZoomOut;

    /// <summary>画像の周囲へ描く処理を取得または設定する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Action<Graphics, RectangleF, double>? SurroundRenderer
    {
        get => _cropView.SurroundRenderer;
        set => _cropView.SurroundRenderer = value;
    }

    /// <summary>現在のクライアントDPIを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ResolveDeviceDpi() => _cropView.ResolveDeviceDpi();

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
    public EsRect ResolveImageRectViewport() => _cropView.ResolveImageRectViewport();

    /// <summary>ズームインする（段階遷移）。</summary>
    public void ZoomIn() => _cropView.ZoomIn();

    /// <summary>ズームアウトする（段階遷移）。</summary>
    public void ZoomOut() => _cropView.ZoomOut();

    /// <summary>Fit 表示へ戻す。</summary>
    public void ZoomFit() => _cropView.ZoomFit();

    /// <summary>ドラッグのパンを開始する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void BeginPan(EsPoint position) => _cropView.BeginPan(position);

    /// <summary>ドラッグ中のポインタ位置を反映する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void PanTo(EsPoint position) => _cropView.PanTo(position);

    /// <summary>ドラッグのパンを終了する。</summary>
    public void EndPan() => _cropView.EndPan();

    /// <summary>ホイールの操作を反映する。</summary>
    /// <param name="delta">ホイールの移動量。</param>
    /// <param name="shift">Shift キーが押されているかどうか。</param>
    /// <param name="zoomIn">拡大するかどうか（Ctrl 併用時）。</param>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void ForwardWheel(EsVector delta, bool shift, bool zoomIn, EsPoint position)
    {
        if (shift)
        {
            _cropView.PanByWheel(delta, true);
            return;
        }

        if (zoomIn)
        {
            _cropView.ZoomByWheel(delta.Y > 0 || delta.X > 0, position);
            return;
        }

        _cropView.PanByWheel(delta, false);
    }

    /// <summary>ホイールの回転量でビューポートをパンする。</summary>
    /// <param name="delta">ホイールの回転量。</param>
    /// <param name="shift">Shift 併用かどうか。</param>
    public void PanByWheel(EsVector delta, bool shift) => _cropView.PanByWheel(delta, shift);

    /// <summary>Ctrl+ホイールのズームを適用する。</summary>
    /// <param name="zoomIn">true = ズームイン / false = ズームアウト。</param>
    /// <param name="viewportPosition">ズーム中心とする位置。 null の場合はビューポート中心。</param>
    public void ZoomByWheel(bool zoomIn, EsPoint? viewportPosition = null)
        => _cropView.ZoomByWheel(zoomIn, viewportPosition);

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
            if (_rectOverlayLazy.IsValueCreated)
            {
                _rectOverlay.SetRects(value);
            }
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
    public bool HasSelection
        => CaptureSelectorModes.IsCrop(_mode) ? _cropView.HasSelection : _selector.HasSelection;

    /// <summary>現在のモードの領域選択コントロールを表示するかどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsAreaSelectorVisible
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.IsSelectionEnabled
            : true;

    /// <summary>現在のモードの領域選択コントロールが入力を受け取るかどうかを取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsAreaSelectorHitTestVisible
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.IsSelectionEnabled
            : true;

    /// <summary>選択矩形（対象座標）を取得する。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsRect SelectionSourceRect
        => CaptureSelectorModes.IsCrop(_mode) ? _cropView.SelectionSourceRect : _selector.SelectionSourceRect;

    /// <summary>ルーペ中心（対象座標）。 未設定時は null。</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EsPoint? LoupeCenterPoint
        => CaptureSelectorModes.IsCrop(_mode) ? _cropView.LoupeCenterPoint : _selector.LoupeCenterPoint;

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
    public void InvalidateRender()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.InvalidateRender();
        }
        else
        {
            _selector.InvalidateRender();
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
                _cropView.InvalidateRender();
            }
            else
            {
                _cropView.ClearSelection();
                if (_rectOverlayLazy.IsValueCreated)
                {
                    _rectOverlay.BringToFront();
                }
                _highlight.BringToFront();
            }

            _cropView.InvalidateRender();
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

        _selector.InvalidateRender();
    }

    /// <summary>領域選択の座標変換ポートを設定する（キャプチャ選択で使う）。</summary>
    /// <param name="port">座標変換ポート。 null の場合は倍率から解決する。</param>
    public void SetCoordTransform(ICoordTransform? port)
    {
        _coordTransformPort = port;
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            _selector.SetCoordTransform(port);
        }
    }

    /// <summary>ビューポートの変化を領域選択へ通知する。</summary>
    public void NotifyViewportChanged()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.InvalidateRender();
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

    /// <summary>強調オーバーレイ（テスト用アクセサ）。</summary>
    internal MarqueeControl HighlightMarquee => _highlight;

    /// <summary>切り出しビューが生成済みかどうか（テスト用）。</summary>
    internal bool IsCropViewCreated => _cropViewLazy.IsValueCreated;

    /// <summary>キャプチャ選択の領域選択コントロールが生成済みかどうか（テスト用）。</summary>
    internal bool IsSelectorCreated => _selectorLazy.IsValueCreated;

    /// <summary>矩形オーバーレイが生成済みかどうか（テスト用）。</summary>
    internal bool IsRectOverlayCreated => _rectOverlayLazy.IsValueCreated;

    /// <summary>切り出しビューを遅延生成する。</summary>
    private CropViewControl CreateCropView()
    {
        var cropView = new CropViewControl
        {
            Dock = DockStyle.Fill,
            IsSelectionEnabled = false,
            Logger = _logger,
        };
        cropView.ViewportChanged += OnCropViewportChanged;
        cropView.ConfirmRequested += OnCropConfirmRequested;
        cropView.CancelRequested += OnCropCancelRequested;
        cropView.LoupePositionMoved += OnCropLoupePositionMoved;
        cropView.LoupeRendered += OnCropLoupeRendered;
        return cropView;
    }

    /// <summary>キャプチャ選択の領域選択コントロールを遅延生成する。</summary>
    private AreaSelectorControl CreateSelector()
    {
        var selector = new AreaSelectorControl
        {
            Dock = DockStyle.Fill,
            Visible = false,
            Logger = _logger,
            LogPrefix = _logPrefix,
        };
        selector.SetCoordTransform(_coordTransformPort);
        selector.ConfirmRequested += OnSelectorConfirmRequested;
        selector.CancelRequested += OnSelectorCancelRequested;
        selector.LoupePositionMoved += OnSelectorLoupePositionMoved;
        selector.LoupeRendered += OnSelectorLoupeRendered;
        return selector;
    }

    /// <summary>矩形オーバーレイを遅延生成する。</summary>
    private RectOverlayCanvas CreateRectOverlay()
    {
        var overlay = new RectOverlayCanvas(_cropView) { Dock = DockStyle.Fill };
        _cropView.Controls.Add(overlay);
        _cropView.Controls.Add(_highlight);
        overlay.BringToFront();
        _highlight.BringToFront();
        return overlay;
    }

    /// <summary>現在のモードの領域選択コントロールへ付加ラベルのプロバイダを適用する。</summary>
    private void ApplyActiveAreaSelectorLabelProviders()
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SizeLabelOverrideProvider = _sizeLabelOverrideProvider;
            _cropView.SizeLabelDisplayScalingProvider = _sizeLabelDisplayScalingProvider;
            _cropView.OperationTextProvider = _operationTextProvider;
            _cropView.InfoTextProvider = _infoTextProvider;
        }
        else
        {
            _selector.SizeLabelOverrideProvider = _sizeLabelOverrideProvider;
            _selector.SizeLabelDisplayScalingProvider = _sizeLabelDisplayScalingProvider;
            _selector.OperationTextProvider = _operationTextProvider;
            _selector.InfoTextProvider = _infoTextProvider;
        }
    }

    /// <summary>モードに応じて内包コントロールの表示と動作モードを切り替える。</summary>
    private void ApplyMode()
    {
        var plan = CaptureSelectorModes.Resolve(_mode);
        var isCrop = plan.IsCrop;

        if (isCrop)
        {
            if (!_cropViewAdded)
            {
                Controls.Add(_cropView);
                _cropViewAdded = true;
            }
            if (!_rectOverlayAdded)
            {
                _ = _rectOverlay;
                _rectOverlayAdded = true;
            }
        }
        else
        {
            if (!_selectorAdded)
            {
                Controls.Add(_selector);
                _selector.BringToFront();
                _selectorAdded = true;
            }
        }

        if (_cropViewLazy.IsValueCreated)
        {
            _cropView.Visible = isCrop;
        }
        if (_rectOverlayLazy.IsValueCreated)
        {
            _rectOverlay.Visible = isCrop && _rects.Count > 0;
        }
        _highlight.Visible = isCrop;

        if (_selectorLazy.IsValueCreated)
        {
            _selector.Visible = !isCrop;
            _selector.Enabled = !isCrop;
            _selector.Mode = plan.AreaSelectorMode;
            if (!isCrop)
            {
                _selector.BringToFront();
            }
        }

        ApplyActiveAreaSelectorLabelProviders();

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
