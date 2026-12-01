using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Geometry;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.App.WinUI3.Views;

/// <summary>文字認識（OCR）の結果を画像へ重ねる表示（マスク・行の下地・文字）。</summary>
/// <remarks>
/// <b>XAML の図形と文字だけを使う</b>: 位置・マスクの分解・文字の大きさは <see cref="TextRecognitionPresenter"/> が
/// 単一所有する。 本クラスは矩形と文字を並べるだけで、入力を受け取らない（<c>IsHitTestVisible</c> は false）。<br/>
/// <b>文字は行の領域の内側へ描く</b>（認識した文字列の幅は元画像と一致しないため、はみ出す分は切る）。
/// </remarks>
internal sealed partial class TextRecognitionOverlay : Canvas
{
    private TextRecognitionDrawPlan _plan = TextRecognitionDrawPlan.Empty;
    private TextRecognitionAppearance _appearance = TextRecognitionAppearance.Default;
    private SolidColorBrush _maskBrush = new(Colors.Transparent);
    private SolidColorBrush _lineBrush = new(Colors.Transparent);
    private SolidColorBrush _selectionBrush = new(Colors.Transparent);
    private SolidColorBrush _textBrush = new(Colors.Transparent);
    private SolidColorBrush _borderBrush = new(Colors.Transparent);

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
            Rebuild();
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
            Rebuild();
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

    /// <summary>計画の矩形と文字を要素として並べ直す。</summary>
    private void Rebuild()
    {
        Children.Clear();

        foreach (var rect in _plan.MaskRects)
        {
            Children.Add(CreateRect(rect, fill: _maskBrush, stroke: null, thickness: 0));
        }

        foreach (var line in _plan.Lines)
        {
            Children.Add(CreateRect(line.Bounds, fill: _lineBrush, stroke: null, thickness: 0));
        }

        // 選択は行の下地の上・文字の下へ描く（文字を読みやすく保つ）
        foreach (var selection in _plan.SelectionRects)
        {
            Children.Add(CreateRect(selection, fill: _selectionBrush, stroke: null, thickness: 0));
        }

        if (_plan.BorderThickness > 0)
        {
            foreach (var line in _plan.Lines)
            {
                Children.Add(CreateRect(line.Bounds, fill: null, stroke: _borderBrush, thickness: _plan.BorderThickness));
            }
        }

        foreach (var line in _plan.Lines)
        {
            if (string.IsNullOrEmpty(line.Text))
            {
                continue;
            }

            var text = new TextBlock
            {
                Text = line.Text,
                FontSize = line.FontSize,
                Foreground = _textBrush,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Width = Math.Max(0, line.Bounds.Width),
            };

            // 行の高さに合わせて縦方向の中央へ寄せる
            SetLeft(text, line.Bounds.X);
            SetTop(text, line.Bounds.Y + Math.Max(0, (line.Bounds.Height - (line.FontSize * 1.32)) / 2));
            Children.Add(text);
        }
    }

    /// <summary>1 つの矩形の図形を作る。</summary>
    /// <param name="rect">配置する矩形（表示座標）。</param>
    /// <param name="fill">塗るブラシ（塗らない場合は null）。</param>
    /// <param name="stroke">枠線のブラシ（描かない場合は null）。</param>
    /// <param name="thickness">枠線の太さ（DIP）。</param>
    /// <returns>配置済みの矩形。</returns>
    private static Rectangle CreateRect(EsRect rect, Brush? fill, Brush? stroke, double thickness)
    {
        var shape = new Rectangle
        {
            Width = Math.Max(0, rect.Width),
            Height = Math.Max(0, rect.Height),
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = thickness,
        };

        SetLeft(shape, rect.X);
        SetTop(shape, rect.Y);
        return shape;
    }

    /// <summary>描画色を WinUI の色へ写す。</summary>
    /// <param name="color">写す色。</param>
    /// <returns>WinUI の色。</returns>
    private static Color ToColor(DrawingColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
