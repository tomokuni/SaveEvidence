using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using Aprillz.MewUI.Rendering;
using Aprillz.MewUI.Text;
using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Geometry;
using DrawingColor = System.Drawing.Color;
using MewColor = Aprillz.MewUI.Color;

namespace EsUtil.SaveEvidence.App.MewUI.Views;

/// <summary>文字認識（OCR）の結果を画像へ重ねる表示（マスク・行の下地・文字）。</summary>
/// <remarks>
/// <b>描画計画をそのまま写すだけ</b>: 位置・マスクの分解・文字の大きさは <see cref="TextRecognitionPresenter"/> が
/// 単一所有する。 本クラスは矩形を塗り・文字を描くだけで、入力を受け取らない（<c>IsHitTestVisible</c> は false）。<br/>
/// <b>文字は行の領域の内側へ描く</b>（認識した文字列の幅は元画像と一致しないため、はみ出す分は切る）。
/// </remarks>
internal sealed class TextRecognitionOverlay : Control
{
    /// <summary>レイアウトのキャッシュ（文字列・大きさ・DPI ごとに 1 つ）。</summary>
    /// <remarks>文字列が毎フレーム変わらない限り作り直さない（超えたら捨てる）。</remarks>
    private static readonly Dictionary<(string Text, double FontSize, uint Dpi), ITextLayout> s_layouts = [];

    /// <summary>キャッシュに保持するレイアウトの上限。</summary>
    private const int CacheLimit = 128;

    private TextRecognitionDrawPlan _plan = TextRecognitionDrawPlan.Empty;
    private TextRecognitionAppearance _appearance = TextRecognitionAppearance.Default;

    /// <summary>文字認識の重ね表示を初期化する。</summary>
    public TextRecognitionOverlay() => IsHitTestVisible = false;

    /// <summary>描画する計画を取得または設定する。</summary>
    public TextRecognitionDrawPlan Plan
    {
        get => _plan;
        set
        {
            _plan = value;
            InvalidateVisual();
        }
    }

    /// <summary>重ね表示の外観を取得または設定する。</summary>
    public TextRecognitionAppearance Appearance
    {
        get => _appearance;
        set
        {
            _appearance = value;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override Size MeasureContent(Size availableSize) => Size.Empty;

    /// <inheritdoc />
    protected override void OnRender(IGraphicsContext context)
    {
        if (_plan.MaskRects.IsDefaultOrEmpty && _plan.Lines.IsDefaultOrEmpty)
        {
            return;
        }

        context.Save();
        // 描画コンテキストはウィンドウ絶対座標であるため、自領域の左上へ原点を移す
        context.Translate(Bounds.X, Bounds.Y);
        try
        {
            var mask = ToColor(_appearance.MaskColor);
            foreach (var rect in _plan.MaskRects)
            {
                context.FillRectangle(ToRect(rect), mask);
            }

            var selection = ToColor(_appearance.SelectionColor);
            foreach (var rect in _plan.SelectionRects)
            {
                context.FillRectangle(ToRect(rect), selection);
            }
            var line = ToColor(_appearance.LineBackgroundColor);
            var text = ToColor(_appearance.TextColor);
            foreach (var item in _plan.Lines)
            {
                var bounds = ToRect(item.Bounds);
                context.FillRectangle(bounds, line);

                if (string.IsNullOrEmpty(item.Text))
                {
                    continue;
                }

                context.Save();
                context.IntersectClip(bounds);
                try
                {
                    var layout = ResolveLayout(context, item.Text, item.FontSize);
                    var options = new TextDrawOptions { Foreground = text };
                    context.Text.Draw(layout, new Point(bounds.X, bounds.Y), in options);
                }
                finally
                {
                    context.Restore();
                }
            }

            if (_plan.BorderThickness > 0)
            {
                var border = ToColor(_appearance.BorderColor);
                foreach (var item in _plan.Lines)
                {
                    context.DrawRectangle(ToRect(item.Bounds), border, _plan.BorderThickness);
                }
            }
        }
        finally
        {
            context.Restore();
        }
    }

    /// <summary>文字列と大きさに対応するレイアウトを取得する（初回だけ生成する）。</summary>
    /// <param name="context">描画先のコンテキスト（DPI の取得元）。</param>
    /// <param name="text">描画するテキスト。</param>
    /// <param name="fontSize">フォントサイズ（DIP）。</param>
    /// <returns>レイアウト。</returns>
    private static ITextLayout ResolveLayout(IGraphicsContext context, string text, double fontSize)
    {
        var dpi = (uint)Math.Round(context.DpiScale * 96);
        var key = (text, fontSize, dpi);
        if (s_layouts.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (s_layouts.Count >= CacheLimit)
        {
            s_layouts.Clear();
        }

        var request = new TextLayoutRequest
        {
            Text = text.AsMemory(),
            Dpi = dpi,
            DefaultStyle = new TextRunStyle
            {
                FontFamily = "Segoe UI",
                FontSize = fontSize,
                Weight = FontWeight.Normal,
            },
        };

        var layout = Application.DefaultGraphicsFactory.TextEngine.CreateLayout(request);
        s_layouts[key] = layout;
        return layout;
    }

    /// <summary>共通基盤の矩形を MewUI の矩形へ写す。</summary>
    /// <param name="rect">写す矩形。</param>
    /// <returns>MewUI の矩形。</returns>
    private static Rect ToRect(EsRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    /// <summary>描画色を MewUI の色へ写す。</summary>
    /// <param name="color">写す色。</param>
    /// <returns>MewUI の色。</returns>
    private static MewColor ToColor(DrawingColor color) => MewColor.FromArgb(color.A, color.R, color.G, color.B);
}
