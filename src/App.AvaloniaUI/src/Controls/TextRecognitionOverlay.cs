using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Geometry;
using AvColor = Avalonia.Media.Color;
using AvPen = Avalonia.Media.Pen;
using AvRect = Avalonia.Rect;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Controls;

/// <summary>文字認識（OCR）の結果を画像へ重ねる表示（マスク・行の下地・文字）。</summary>
/// <remarks>
/// <b>描画計画をそのまま写すだけ</b>: 位置・マスクの分解・文字の大きさは <see cref="TextRecognitionPresenter"/> が
/// 単一所有する。 本クラスは矩形を塗り・文字を描くだけで、入力を受け取らない（<c>IsHitTestVisible</c> は false）。<br/>
/// <b>文字は行の領域の内側へ描く</b>（認識した文字列の幅は元画像と一致しないため、はみ出す分は切る）。
/// </remarks>
internal sealed class TextRecognitionOverlay : Control
{
    private TextRecognitionDrawPlan _plan = TextRecognitionDrawPlan.Empty;
    private TextRecognitionAppearance _appearance = TextRecognitionAppearance.Default;
    private IBrush? _maskBrush;
    private IBrush? _lineBrush;
    private IBrush? _selectionBrush;
    private IBrush? _textBrush;
    private IBrush? _borderBrush;

    /// <summary>文字認識の重ね表示を初期化する。</summary>
    public TextRecognitionOverlay()
    {
        IsHitTestVisible = false;
        RebuildBrushes();
    }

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
            RebuildBrushes();
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_plan.MaskRects.IsDefaultOrEmpty && _plan.Lines.IsDefaultOrEmpty)
        {
            return;
        }

        if (_maskBrush is { } mask)
        {
            foreach (var rect in _plan.MaskRects)
            {
                context.FillRectangle(mask, ToRect(rect));
            }
        }

        if (_lineBrush is { } line)
        {
            foreach (var text in _plan.Lines)
            {
                context.FillRectangle(line, ToRect(text.Bounds));
            }
        }

        if (_selectionBrush is { } selection)
        {
            foreach (var rect in _plan.SelectionRects)
            {
                context.FillRectangle(selection, ToRect(rect));
            }
        }

        if (_borderBrush is { } border && _plan.BorderThickness > 0)
        {
            var pen = new AvPen(border, _plan.BorderThickness);
            foreach (var text in _plan.Lines)
            {
                context.DrawRectangle(null, pen, ToRect(text.Bounds));
            }
        }

        if (_textBrush is not { } foreground)
        {
            return;
        }

        var typeface = new Typeface(FontFamily.Default);
        foreach (var text in _plan.Lines)
        {
            if (string.IsNullOrEmpty(text.Text))
            {
                continue;
            }

            var formatted = new FormattedText(
                text.Text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                text.FontSize,
                foreground)
            {
                MaxTextWidth = text.Bounds.Width,
                MaxTextHeight = text.Bounds.Height,
                Trimming = TextTrimming.CharacterEllipsis,
            };

            // 行の高さに合わせて縦方向の中央へ寄せる
            var top = text.Bounds.Y + Math.Max(0, (text.Bounds.Height - formatted.Height) / 2);
            using (context.PushClip(ToRect(text.Bounds)))
            {
                context.DrawText(formatted, new Avalonia.Point(text.Bounds.X, top));
            }
        }
    }

    /// <summary>外観からブラシを作り直す。</summary>
    private void RebuildBrushes()
    {
        _maskBrush = new SolidColorBrush(ToColor(_appearance.MaskColor));
        _lineBrush = new SolidColorBrush(ToColor(_appearance.LineBackgroundColor));
        _selectionBrush = new SolidColorBrush(ToColor(_appearance.SelectionColor));
        _textBrush = new SolidColorBrush(ToColor(_appearance.TextColor));
        _borderBrush = new SolidColorBrush(ToColor(_appearance.BorderColor));
    }

    /// <summary>共通基盤の矩形を Avalonia の矩形へ写す。</summary>
    /// <param name="rect">写す矩形。</param>
    /// <returns>Avalonia の矩形。</returns>
    private static AvRect ToRect(EsRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    /// <summary>描画色を Avalonia の色へ写す。</summary>
    /// <param name="color">写す色。</param>
    /// <returns>Avalonia の色。</returns>
    private static AvColor ToColor(DrawingColor color) => AvColor.FromArgb(color.A, color.R, color.G, color.B);
}
