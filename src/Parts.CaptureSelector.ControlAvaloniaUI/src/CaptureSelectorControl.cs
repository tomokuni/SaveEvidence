using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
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
using EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI.Crop;
using EsUtil.SaveEvidence.Parts.CaptureSelector.Core;
using EsUtil.Ui.AvaloniaUI.AreaSelector;
using EsUtil.Ui.AvaloniaUI.CropView;
using EsUtil.Ui.AvaloniaUI.Interop;
using EsUtil.Ui.AvaloniaUI.Interop.Imaging;
using EsUtil.Ui.AvaloniaUI.Loupe;
using EsUtil.Ui.AvaloniaUI.Marquee;
using EsUtil.Ui.AvaloniaUI.ZoomView;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using AreaSelectorConfirmedEventArgs = EsUtil.Ui.AvaloniaUI.AreaSelector.SelectionConfirmedEventArgs;
using CropViewConfirmedEventArgs = EsUtil.Ui.AvaloniaUI.CropView.SelectionConfirmedEventArgs;
using LoupePositionEventArgs = EsUtil.Ui.AvaloniaUI.AreaSelector.LoupePositionEventArgs;

namespace EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI;

/// <summary>切り出しと 3 種のキャプチャ選択を 1 つのモードで切り替える複合コントロール（AvaloniaUI 実装）。</summary>
/// <remarks>
/// <b>適用パターン</b>: Facade / Composite。<br/>
/// 4 値モード（<see cref="CaptureSelectorMode"/>）に応じて、EsUtil の切り出しビュー（<see cref="CropViewControl"/>）と<br/>
/// 領域選択コントロール（<see cref="AreaSelectorControl"/>）を使い分け、SaveEvidence 固有の付加物<br/>
/// （外部提供矩形 <see cref="Rects"/>・切り出しの強調 <see cref="HighlightSourceRect"/>・画像の周囲の影）を重ねる。<br/>
/// <br/>
/// <b>モード</b>:<br/>
/// - <see cref="CaptureSelectorMode.Crop"/>: 画像表示（ズーム・パン）+ 切り出しの領域選択 + 外部提供矩形 + 強調 + 周囲描画。<br/>
/// - <see cref="CaptureSelectorMode.AreaSelect"/>: ドラッグ選択 + ルーペ（EsUtil の領域選択の <c>Select</c>）。<br/>
/// - <see cref="CaptureSelectorMode.ScreenSelect"/> / <see cref="CaptureSelectorMode.WindowSelect"/>: ハイライト表示のみ（<c>Highlight</c>）。<br/>
/// <br/>
/// パススルーのメンバーは現在のモードの内包コントロール（切り出しでは EsUtil の切り出しビュー、それ以外では領域選択）へ委譲する。<br/>
/// 切り出しの座標変換は EsUtil の切り出しビューが自動で組み立てるため、ホストは設定しない（<see cref="SetCoordTransform"/> はキャプチャ選択だけで使う）。
/// </remarks>
public sealed class CaptureSelectorControl : Panel
{
    /// <summary>切り出しビュー（EsUtil の複合コントロール）を遅延生成する。</summary>
    private readonly Lazy<CropViewControl> _cropViewLazy;

    /// <summary>切り出しビュー（EsUtil の複合コントロール）。 切り出しモードで使う。</summary>
    private CropViewControl _cropView => _cropViewLazy.Value;

    /// <summary>キャプチャ選択の領域選択コントロールを遅延生成する。</summary>
    private readonly Lazy<AreaSelectorControl> _selectorLazy;

    /// <summary>キャプチャ選択の領域選択コントロール（EsUtil の複合コントロール）。 キャプチャ選択モードで使う。</summary>
    private AreaSelectorControl _selector => _selectorLazy.Value;

    /// <summary>切り出しビューが子として登録済みかどうか。</summary>
    private bool _cropViewAdded;

    /// <summary>キャプチャ選択の領域選択コントロールが子として登録済みかどうか。</summary>
    private bool _selectorAdded;

    /// <summary>外部提供矩形オーバーレイ（ビューポート座標で描画）。</summary>
    private readonly Canvas _rectOverlay = new() { ZIndex = 20, IsHitTestVisible = false };

    /// <summary>切り出しの強調オーバーレイ（ホストが与える強調矩形を描く装飾専用の選択矩形コントロール）。</summary>
    private readonly MarqueeControl _highlight = new(new NeverHideCursorService()) { ZIndex = 30, IsHitTestVisible = false };

    /// <summary>画像の周囲（影など）を画像より奥へ描く子（入力は受けない）。</summary>
    private readonly SurroundPainter _surround = new() { ZIndex = 0 };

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
    /// <remarks>
    /// EsUtil の切り出しビューと領域選択コントロールを重ね、SaveEvidence 固有の矩形・強調・周囲描画の層を追加する。<br/>
    /// 切り出しの領域選択はプレビュー表示時に非表示とする（切り出しセッションが <see cref="SetSelectionEnabled"/> で制御する）。
    /// </remarks>
    public CaptureSelectorControl()
    {
        _cropViewLazy = new Lazy<CropViewControl>(CreateCropView);
        _selectorLazy = new Lazy<AreaSelectorControl>(CreateSelector);

        _highlight.Appearance = HighlightDefaultAppearance;

        // 影などの周辺描画がプレビュー領域の外（ツールバー・ステータスバー）へ出ないよう切り取る
        ClipToBounds = true;
        _surround.ImageRect = ResolveImageRectViewport;
        Children.Add(_surround);
        Children.Add(_rectOverlay);
        Children.Add(_highlight);

        ApplyMode();
    }

    // ====================================================================
    // 公開 API: モード・内包コントロール
    // ====================================================================

    /// <summary>動作モードを取得または設定する。</summary>
    /// <value>4 値モード。 既定は <see cref="CaptureSelectorMode.Crop"/>（切り出し）。</value>
    /// <remarks>
    /// 切り出しは EsUtil の切り出しビュー、範囲選択は領域選択の <c>Select</c>、スクリーン選択・ウィンドウ選択は<br/>
    /// 領域選択の <c>Highlight</c> へ対応する（対応は <see cref="CaptureSelectorModes"/> が単一所有する）。
    /// </remarks>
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

    // ====================================================================
    // 公開 API: 設定・外観
    // ====================================================================

    /// <summary>領域選択の設定を取得または設定する。</summary>
    /// <value>領域選択の複合設定。 既定は <see cref="AreaSelectorOptions.Default"/>。</value>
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
    /// <value>暗転色が見える場合は true。</value>
    public bool ShowOuterMask
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.ShowOuterMask
            : _selector.ShowOuterMask;

    /// <summary>選択矩形コントロールの外観を取得または設定する。</summary>
    /// <value>外観の単一値。 既定は <see cref="MarqueeAppearance.Default"/>。</value>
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
    /// <value>外観の単一値。 既定は <see cref="LoupeAppearance.Default"/>。</value>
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
    /// <value>サイズラベルの文言を返す関数。 null の場合は自動生成を使う。</value>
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
    /// <value>矩形ごとに表示スケーリングを返す関数。</value>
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
    /// <value>操作ラベルの文言を返す関数。</value>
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
    /// <value>情報ラベルの文言を返す関数。</value>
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
    /// <value>スケーリング係数。 対象座標がローカル DIP と一致する場合は 1.0。</value>
    public double ClientToSourceScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.ClientToSourceScaling
            : _selector.ClientToSourceScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.ClientToSourceScaling = value;
            }
            else
            {
                _selector.ClientToSourceScaling = value;
            }
        }
    }

    /// <summary>サイズラベル表示用の DPI スケーリング係数を取得または設定する。</summary>
    /// <value>サイズラベルの DisplayScale に使う倍率。</value>
    public double DisplayScaleScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.DisplayScaleScaling
            : _selector.DisplayScaleScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.DisplayScaleScaling = value;
            }
            else
            {
                _selector.DisplayScaleScaling = value;
            }
        }
    }

    /// <summary>ルーペの DIP → 物理ピクセル倍率を取得または設定する。</summary>
    /// <value>スケーリング係数（0.1〜8.0）。</value>
    public double LoupeClientToPixelScaling
    {
        get => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.LoupeClientToPixelScaling
            : _selector.LoupeClientToPixelScaling;
        set
        {
            if (CaptureSelectorModes.IsCrop(_mode))
            {
                _cropView.LoupeClientToPixelScaling = value;
            }
            else
            {
                _selector.LoupeClientToPixelScaling = value;
            }
        }
    }

    // ====================================================================
    // 公開 API: ログ
    // ====================================================================

    /// <summary>ログの出力先を取得または設定する。</summary>
    /// <value>ロガー。 null を設定した場合は出力なしになる。</value>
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
    /// <value>接頭辞（例: <c>[CapturePreview]</c>）。 null または空白を設定すると既定値へ戻す。</value>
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

    // ====================================================================
    // 公開 API: 切り出し（画像・ズーム・パン）
    // ====================================================================

    /// <summary>表示する画像を取得または設定する（切り出しビューへ委譲する）。</summary>
    /// <value>表示する画像。 null の場合は何も表示しない。</value>
    public IImage? Source
    {
        get => _cropViewLazy.IsValueCreated ? _cropView.DisplaySource : null;
        set
        {
            if (value is EsBitmapAdapter adapter)
            {
                _cropView.Source = adapter.GetEsBitmap();
                _cropView.DisplaySource = adapter;
            }
            else
            {
                _cropView.Source = null;
                _cropView.DisplaySource = value;
            }
            UpdateRectOverlay();
            UpdateHighlight();
            _surround.InvalidateVisual();
        }
    }

    /// <summary>表示中の画像（切り出しの元画像）を取得する。</summary>
    /// <value>表示中の画像（借用）。 未設定・アダプタ以外の場合は null。</value>
    public EsReadOnlyBitmap? CurrentImage
        => _cropView.Source;

    /// <summary>ズームビューの外観を取得または設定する。</summary>
    /// <value>外観の単一値。 既定は <see cref="ZoomViewAppearance.Default"/>。</value>
    public ZoomViewAppearance Appearance
    {
        get => _cropView.ZoomAppearance;
        set => _cropView.ZoomAppearance = value;
    }

    /// <summary>画像の中央寄せ / 左上寄せを取得または設定する。</summary>
    /// <value>true の場合は中央寄せ、false の場合は左上寄せ。</value>
    public bool CenterAlign
    {
        get => _cropView.IsCenterAlign;
        set => _cropView.IsCenterAlign = value;
    }

    /// <summary>現在の実効ズーム率（%）を取得または設定する。</summary>
    /// <value>Fit 中は実効倍率、固定倍率中はズーム率。</value>
    public double ZoomPercent
    {
        get => _cropView.ZoomPercent;
        set => _cropView.ZoomPercent = value;
    }

    /// <summary>現在 Fit 表示中かどうかを取得する。</summary>
    public bool IsFit => _cropView.IsFit;

    /// <summary>ズームイン可能かどうかを取得する。</summary>
    /// <value>ズームイン可能なら true。</value>
    public bool CanZoomIn => _cropView.CanZoomIn;

    /// <summary>ズームアウト可能かどうかを取得する。</summary>
    /// <value>ズームアウト可能なら true。</value>
    public bool CanZoomOut => _cropView.CanZoomOut;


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
    public Rect ResolveImageRectViewport()
        => _cropViewLazy.IsValueCreated
            ? _cropView.ResolveImageRectViewport().ToAvaloniaRect()
            : default;

    /// <summary>ズームインする（段階遷移）。</summary>
    public void ZoomIn() => _cropView.ZoomIn();

    /// <summary>ズームアウトする（段階遷移）。</summary>
    public void ZoomOut() => _cropView.ZoomOut();

    /// <summary>Fit 表示（ビューポートに収まる自動倍率）へ戻す。</summary>
    public void ZoomFit() => _cropView.ZoomFit();

    /// <summary>重ねた要素から転送されたドラッグのパンを開始する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void BeginPan(Point position) => _cropView.BeginPan(position.ToEsPoint());

    /// <summary>重ねた要素から転送されたドラッグ中のポインタ位置を反映する。</summary>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void PanTo(Point position) => _cropView.PanTo(position.ToEsPoint());

    /// <summary>重ねた要素から転送されたドラッグのパンを終了する。</summary>
    public void EndPan() => _cropView.EndPan();

    /// <summary>重ねた要素から転送されたホイールの操作を反映する。</summary>
    /// <param name="delta">ホイールの移動量。</param>
    /// <param name="shift">Shift キーが押されているかどうか。</param>
    /// <param name="zoomIn">拡大するかどうか（Ctrl 併用時）。</param>
    /// <param name="position">ポインタ位置（このコントロールの座標）。</param>
    public void ForwardWheel(Vector delta, bool shift, bool zoomIn, Point position)
    {
        if (shift)
        {
            _cropView.PanByWheel(delta.ToEsVector(), true);
            return;
        }

        if (zoomIn)
        {
            _cropView.ZoomByWheel(delta.Y > 0 || delta.X > 0, position.ToEsPoint());
            return;
        }

        _cropView.PanByWheel(delta.ToEsVector(), false);
    }

    /// <summary>ホイールの回転量でビューポートをパンする。</summary>
    /// <param name="delta">ホイールの回転量。</param>
    /// <param name="shift">Shift 併用かどうか。</param>
    public void PanByWheel(Vector delta, bool shift) => _cropView.PanByWheel(delta.ToEsVector(), shift);

    /// <summary>Ctrl+ホイールのズームを適用する。</summary>
    /// <param name="zoomIn">true = ズームイン / false = ズームアウト。</param>
    /// <param name="pointerPosition">ズーム中心とする位置。 null の場合はビューポート中心。</param>
    public void ZoomByWheel(bool zoomIn, Point? pointerPosition = null)
        => _cropView.ZoomByWheel(zoomIn, pointerPosition?.ToEsPoint());

    /// <summary>ビューポート座標を対象座標（元画像ピクセル）へ変換する。</summary>
    /// <param name="viewportPos">ビューポート座標（DIP）。</param>
    /// <returns>対象座標（元画像ピクセル）。</returns>
    public Point ClientToSource(Point viewportPos)
        => _cropView.ClientToSource(viewportPos.ToEsPoint()).ToAvaloniaPoint();

    /// <summary>対象座標（元画像ピクセル）をビューポート座標へ変換する。</summary>
    /// <param name="sourcePos">対象座標（元画像ピクセル）。</param>
    /// <returns>ビューポート座標（DIP）。</returns>
    public Point SourceToClient(Point sourcePos)
        => _cropView.SourceToClient(sourcePos.ToEsPoint()).ToAvaloniaPoint();

    /// <summary>画像の周囲（影など）を画像より先に描く描画フックを取得または設定する。</summary>
    /// <value>描画先・画像の表示矩形（DIP）・倍率（DIP → 物理ピクセル）を受け取る処理。 null の場合は何も描かない。</value>
    public Action<DrawingContext, Rect, double>? SurroundRenderer
    {
        get => _surround.Renderer;
        set
        {
            _surround.Renderer = value;
            _surround.InvalidateVisual();
        }
    }

    // ====================================================================
    // 公開 API: 外部提供矩形
    // ====================================================================

    /// <summary>オーバーレイとして表示する矩形の一覧（対象座標）を取得または設定する。</summary>
    /// <value>ビューポートとルーペへ描画する矩形。 空の場合は何も描画しない。</value>
    public IReadOnlyList<OverlayRect> Rects
    {
        get => _rects;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _rects = value;
            UpdateRectOverlay();
        }
    }

    // ====================================================================
    // 公開 API: 強調（ハイライト）
    // ====================================================================

    /// <summary>強調の既定の外観（内側の塗りと枠線だけを描く）。</summary>
    /// <value>ラベル・ハンドル・始点マーカー・暗転・外枠を描かない外観（色はホストが与える）。</value>
    public static MarqueeAppearance HighlightDefaultAppearance => HighlightAppearanceDefaults.Default;

    /// <summary>強調する矩形（対象座標）を取得または設定する。</summary>
    /// <value>強調する矩形。 未設定（null）の場合は強調しない。</value>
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
    /// <value>外観の単一値。 既定は <see cref="HighlightDefaultAppearance"/>。</value>
    public MarqueeAppearance HighlightAppearance
    {
        get => _highlight.Appearance;
        set => _highlight.Appearance = value;
    }

    // ====================================================================
    // 公開 API: 選択状態・ルーペ・操作
    // ====================================================================

    /// <summary>選択矩形があるかどうかを取得する。</summary>
    /// <value>選択矩形がある場合は true。</value>
    public bool HasSelection
        => CaptureSelectorModes.IsCrop(_mode) ? _cropView.HasSelection : _selector.HasSelection;

    /// <summary>現在のモードの領域選択コントロールを表示するかどうかを取得する。</summary>
    public bool IsAreaSelectorVisible
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.IsSelectionEnabled
            : !CaptureSelectorModes.IsCrop(_mode);

    /// <summary>現在のモードの領域選択コントロールが入力を受け取るかどうかを取得する。</summary>
    public bool IsAreaSelectorHitTestVisible
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.IsSelectionEnabled
            : !CaptureSelectorModes.IsCrop(_mode);

    /// <summary>選択矩形（対象座標）を取得する。</summary>
    /// <value>選択矩形。 未選択の場合は空の矩形。</value>
    public Rect SelectionSourceRect
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.SelectionSourceRect.ToAvaloniaRect()
            : _selector.SelectionSourceRect.ToAvaloniaRect();

    /// <summary>ルーペ中心（対象座標）。 未設定時は null。</summary>
    public Point? LoupeCenterPoint
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.LoupeCenterPoint?.ToAvaloniaPoint()
            : _selector.LoupeCenterPoint?.ToAvaloniaPoint();

    /// <summary>ルーペの拡大元画像を取得する。</summary>
    public EsReadOnlyBitmap? LoupeSource
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.LoupeSource
            : _selector.LoupeSource;

    /// <summary>ルーペの表示用射影を取得する。</summary>
    public IImage? LoupeDisplaySource
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.LoupeDisplaySource
            : _selector.LoupeDisplaySource;

    /// <summary>ルーペを表示中かどうかを取得する。</summary>
    public bool IsLoupeVisible
        => CaptureSelectorModes.IsCrop(_mode)
            ? _cropView.IsLoupeVisible
            : _selector.IsLoupeVisible;

    /// <summary>選択確定要求イベント。</summary>
    public event EventHandler<AreaSelectorConfirmedEventArgs>? ConfirmRequested;

    /// <summary>選択キャンセル要求イベント。</summary>
    public event EventHandler? CancelRequested;

    /// <summary>ルーペ中心の更新イベント（対象座標）。</summary>
    public event EventHandler<LoupePositionEventArgs>? LoupePositionMoved;

    /// <summary>ルーペ描画完了イベント（ホストが付加情報を描画できる）。</summary>
    public event EventHandler<LoupeRenderedEventArgs>? LoupeRendered;

    /// <summary>選択の確定を要求する（Enter キー相当）。</summary>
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

    /// <summary>選択のキャンセルを要求する（Escape キー相当）。</summary>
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
    public void SetSelection(Rect rect)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetSelection(rect.ToEsRect());
        }
        else
        {
            _selector.SetSelection(rect.ToEsRect());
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

    /// <summary>切り出しの領域選択オーバーレイの表示と入力の可否を切り替える。</summary>
    /// <param name="visible">true で可視化し入力を受け付ける。 false で非表示かつ選択を破棄する。</param>
    /// <remarks>
    /// 切り出しモードでは EsUtil の切り出しビューの選択有効可否（<see cref="CropViewControl.IsSelectionEnabled"/>）へ委譲する。<br/>
    /// プレビュー表示時（非切り出し中）は非表示にしておき、切り出しセッション中だけ表示する。
    /// </remarks>
    public void SetSelectionEnabled(bool visible)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.IsSelectionEnabled = visible;
            if (!visible)
            {
                _cropView.ClearSelection();
            }

            _cropView.InvalidateRender();
            return;
        }

        _selector.IsVisible = visible;
        _selector.IsHitTestVisible = visible;
        if (!visible)
        {
            _selector.ClearSelection();
        }

        _selector.InvalidateRender();
    }

    /// <summary>領域選択の座標変換ポートを設定する（キャプチャ選択で使う）。</summary>
    /// <param name="port">座標変換ポート。 null の場合は倍率から解決する。</param>
    /// <remarks>切り出しは EsUtil の切り出しビューが座標変換を自動で組み立てるため、本設定を使わない。</remarks>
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

    /// <summary>ルーペの拡大元画像と表示用の射影を設定する。</summary>
    /// <param name="source">拡大元のコア画像。 null で解除する。</param>
    /// <param name="display">表示用の射影（省略可）。</param>
    public void SetLoupeSource(EsReadOnlyBitmap? source, IImage? display = null)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetLoupeSource(source, display);
        }
        else
        {
            _selector.SetLoupeSource(source, display);
        }
    }

    /// <summary>ルーペ中心（対象座標）を設定して表示を開始する。</summary>
    /// <param name="sourcePos">ルーペ中心（対象座標）。</param>
    public void SetLoupePosition(Point sourcePos)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            _cropView.SetLoupePosition(sourcePos.ToEsPoint());
        }
        else
        {
            _selector.SetLoupePosition(sourcePos.ToEsPoint());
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

    // ====================================================================
    // 内部実装
    // ====================================================================


    /// <summary>矩形オーバーレイの子要素（テスト用アクセサ）。</summary>
    internal IReadOnlyList<Control> RectOverlayChildren => [.. _rectOverlay.Children];

    /// <summary>テスト用に切り出しビュー内の領域選択コントロールを取得する。</summary>
    internal AreaSelectorControl CropAreaSelector
        => _cropView.Children.OfType<AreaSelectorControl>().Single();

    /// <summary>切り出しビューが生成済みかどうか（テスト用）。</summary>
    internal bool IsCropViewCreated => _cropViewLazy.IsValueCreated;

    /// <summary>キャプチャ選択の領域選択コントロールが生成済みかどうか（テスト用）。</summary>
    internal bool IsSelectorCreated => _selectorLazy.IsValueCreated;

    /// <summary>切り出しビューを遅延生成する。</summary>
    private CropViewControl CreateCropView()
    {
        var cropView = new CropViewControl
        {
            ZIndex = 10,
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
            ZIndex = 11,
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

    /// <summary>強調オーバーレイ（テスト用アクセサ）。</summary>
    internal MarqueeControl HighlightMarquee => _highlight;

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
                Children.Add(_cropView);
                _cropViewAdded = true;
            }
        }
        else
        {
            if (!_selectorAdded)
            {
                Children.Add(_selector);
                _selectorAdded = true;
            }
        }

        if (_cropViewLazy.IsValueCreated)
        {
            _cropView.IsVisible = isCrop;
            _cropView.IsHitTestVisible = isCrop;
        }
        _surround.IsVisible = isCrop;
        _rectOverlay.IsVisible = isCrop;
        _highlight.IsVisible = isCrop;

        if (_selectorLazy.IsValueCreated)
        {
            _selector.IsVisible = !isCrop;
            _selector.IsHitTestVisible = !isCrop;
            _selector.Mode = plan.AreaSelectorMode;
        }

        ApplyActiveAreaSelectorLabelProviders();

        if (!isCrop)
        {
            _selector.HighlightSourceRect = _highlightSourceRect;
        }

        UpdateRectOverlay();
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

        var topLeft = SourceToClient(new Point(rect.X, rect.Y));
        var bottomRight = SourceToClient(new Point(rect.Right, rect.Bottom));
        _highlight.HighlightSourceRect = OverlayRectLayout.ViewportRectFromCorners(
            topLeft.ToEsPoint(), bottomRight.ToEsPoint());
    }

    /// <summary>矩形オーバーレイを再描画する。</summary>
    private void UpdateRectOverlay()
    {
        if (Source is null || Rects.Count == 0)
        {
            _rectOverlay.Children.Clear();
            return;
        }

        while (_rectOverlay.Children.Count > Rects.Count)
        {
            _rectOverlay.Children.RemoveAt(_rectOverlay.Children.Count - 1);
        }

        for (var i = 0; i < Rects.Count; i++)
        {
            var rect = Rects[i];
            var topLeft = SourceToClient(new Point(rect.Bounds.X, rect.Bounds.Y));
            var bottomRight = SourceToClient(new Point(rect.Bounds.Right, rect.Bounds.Bottom));

            var frame = OverlayRectLayout.Resolve(rect, topLeft.ToEsPoint(), bottomRight.ToEsPoint());
            if (i < _rectOverlay.Children.Count && _rectOverlay.Children[i] is Panel existing)
            {
                ApplyRectElement(existing, frame);
            }
            else
            {
                _rectOverlay.Children.Add(CreateRectElement(frame));
            }
        }
    }

    /// <summary>コアが確定した描画入力からオーバーレイ矩形の表示要素を作成する。</summary>
    /// <param name="frame">描画入力（コアが確定した配置・太さ・破線の判定と長さ・色）。</param>
    /// <returns>作成した Panel（破線の場合は背景色の下層 + 前景色の上層を重ねた要素）。</returns>
    private static Panel CreateRectElement(OverlayRectFrame frame)
    {
        var bounds = frame.Bounds;

        var backgroundElement = new Rectangle
        {
            Width = bounds.Width,
            Height = bounds.Height,
        };

        var foregroundElement = new Rectangle
        {
            Width = bounds.Width,
            Height = bounds.Height,
        };

        var group = new Panel
        {
            Width = bounds.Width,
            Height = bounds.Height,
        };
        group.Children.Add(backgroundElement);
        group.Children.Add(foregroundElement);
        ApplyRectElement(group, frame);
        return group;
    }

    /// <summary>再利用する矩形要素へ描画値を差分適用する。</summary>
    private static void ApplyRectElement(Panel group, OverlayRectFrame frame)
    {
        var hasPrevious = group.Tag is OverlayRectFrame;
        var previous = group.Tag is OverlayRectFrame value ? value : default;
        if (hasPrevious && previous == frame)
        {
            return;
        }

        var bounds = frame.Bounds;
        group.Width = bounds.Width;
        group.Height = bounds.Height;
        Canvas.SetLeft(group, bounds.X);
        Canvas.SetTop(group, bounds.Y);

        var background = (Rectangle)group.Children[0];
        var foreground = (Rectangle)group.Children[1];
        if (!hasPrevious || previous.DrawsBackground != frame.DrawsBackground
            || previous.Background != frame.Background)
        {
            background.Fill = frame.DrawsBackground
                ? SolidColorBrushCache.GetOrCreate(frame.Background)
                : null;
        }

        if (!hasPrevious || previous.Foreground != frame.Foreground)
        {
            foreground.Stroke = SolidColorBrushCache.GetOrCreate(frame.Foreground);
        }
        if (!hasPrevious || previous.Thickness != frame.Thickness)
        {
            foreground.StrokeThickness = frame.Thickness;
        }
        if (!hasPrevious || previous.IsDashed != frame.IsDashed
            || previous.DashLength != frame.DashLength
            || previous.GapLength != frame.GapLength)
        {
            foreground.StrokeDashArray = frame.IsDashed
                ? new AvaloniaList<double>([frame.DashLength, frame.GapLength])
                : null;
        }
        group.Tag = frame;
    }

    /// <summary>切り出しビューのビューポート変化へ追従する。</summary>
    private void OnCropViewportChanged(object? sender, EventArgs e)
    {
        UpdateRectOverlay();
        UpdateHighlight();
        _surround.InvalidateVisual();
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
    private void OnCropLoupePositionMoved(object? sender, EsUtil.Ui.AvaloniaUI.CropView.LoupePositionEventArgs e)
    {
        if (CaptureSelectorModes.IsCrop(_mode))
        {
            RaiseLoupePositionMoved(new LoupePositionEventArgs(e.Position));
        }
    }

    /// <summary>切り出しビューのルーペ描画完了で外部提供矩形を描き、イベントを中継する。</summary>
    private void OnCropLoupeRendered(object? sender, LoupeRenderedEventArgs e)
    {
        if (!CaptureSelectorModes.IsCrop(_mode))
        {
            return;
        }

        DrawLoupeRects(e);
        RaiseLoupeRendered(e);
    }

    /// <summary>ルーペへ外部提供矩形を追加描画する。</summary>
    /// <param name="e">ルーペの描画先と描画計画。</param>
    internal void DrawLoupeRects(LoupeRenderedEventArgs e)
    {
        if (e.Content.CaptureTopLeft is { } topLeft)
        {
            foreach (var rect in Rects)
            {
                OverlayRectContextRenderer.Draw(e.Context, rect, topLeft, e.Content.ZoomLevel, e.Content.ClientPixelSize);
            }
        }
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

    /// <summary>子コントロールをパネル全面へ配置する。</summary>
    /// <param name="finalSize">パネルの最終サイズ。</param>
    /// <returns>パネルの最終サイズ。</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var fullRect = new Rect(finalSize);
        foreach (var child in Children)
        {
            child.Arrange(fullRect);
        }

        return finalSize;
    }
}
