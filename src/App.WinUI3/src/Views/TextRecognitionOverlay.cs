using EsUtil.Feature.TextRecognition;
using EsUtil.Ui.WinUI3.Interop;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace EsUtil.SaveEvidence.App.WinUI3.Views;

/// <summary>文字認識（OCR）の結果を画像へ重ねる表示（行の下地・選択・枠線・文字）。</summary>
/// <remarks>
/// <b>XAML の図形と文字だけを使う</b>: 位置・文字の大きさ・描く順序は <see cref="TextRecognitionPresenter"/> が
/// 単一所有する。 本クラスは矩形と文字を並べるだけで、入力を受け取らない（<c>IsHitTestVisible</c> は false）。<br/>
/// <b>文字は行の領域の内側へ描き、行の高さの中央へ寄せる</b>（4 つの UI で同じ見た目にする。 他の UI 版と同一の手順）。
/// </remarks>
internal sealed partial class TextRecognitionOverlay : Canvas
{
    private TextRecognitionDrawPlan _plan = TextRecognitionDrawPlan.Empty;
    private TextRecognitionAppearance _appearance = TextRecognitionAppearance.Default;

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
        _lineBrush = new SolidColorBrush(_appearance.LineBackgroundColor.ToWinUIColor());
        _selectionBrush = new SolidColorBrush(_appearance.SelectionColor.ToWinUIColor());
        _textBrush = new SolidColorBrush(_appearance.TextColor.ToWinUIColor());
        _borderBrush = new SolidColorBrush(_appearance.BorderColor.ToWinUIColor());
    }

    /// <summary>計画の矩形と文字を要素として並べ直す。</summary>
    /// <remarks>行の下地 → 選択 → 枠線 → 文字（順序は TextRecognitionDrawPlan が定める外部仕様）。</remarks>
    private void Rebuild()
    {
        Children.Clear();

        foreach (var line in _plan.Lines)
        {
            Children.Add(CreateRect(line.Bounds, fill: _lineBrush, stroke: null, thickness: 0));
        }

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

            // 行の高さに合わせて縦方向の中央へ寄せる（実測した文字の高さを使う）
            text.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            SetLeft(text, line.Bounds.X);
            SetTop(text, line.Bounds.Y + Math.Max(0, (line.Bounds.Height - text.DesiredSize.Height) / 2));
            Children.Add(text);
        }
    }

    /// <summary>1 つの矩形の図形を作る。</summary>
    /// <param name="rect">配置する矩形（表示座標）。</param>
    /// <param name="fill">塗るブラシ（塗らない場合は null）。</param>
    /// <param name="stroke">枠線のブラシ（描かない場合は null）。</param>
    /// <param name="thickness">枠線の太さ（DIP）。</param>
    /// <returns>配置済みの矩形。</returns>
    private static Rectangle CreateRect(EsUtil.Platform.Core.Geometry.EsRect rect, Brush? fill, Brush? stroke, double thickness)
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
}
