using System.Drawing.Drawing2D;
using EsUtil.Feature.TextRecognition;
using EsUtil.Platform.Core.Coord;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Ui.WinForms.Interop;
using EsUtil.Ui.WinForms.Interop.Imaging;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingBrush = System.Drawing.SolidBrush;
using DrawingFont = System.Drawing.Font;
using DrawingStringAlignment = System.Drawing.StringAlignment;
using DrawingStringFormat = System.Drawing.StringFormat;
using DrawingStringTrimming = System.Drawing.StringTrimming;

namespace EsUtil.SaveEvidence.App.WinForms.Views;

/// <summary>文字認識（OCR）の結果を画像へ重ねる表示（行の下地・選択・枠線・文字）。</summary>
/// <remarks>
/// <b>画像も自分で描く</b>: WinForms のコントロールは下の兄弟コントロールと合成できないため、
/// 半透明のマスクを重ねるには自分の面へ画像を描いてから塗る（注釈レイヤーと同じ手段）。<br/>
/// <b>描画計画をそのまま写すだけ</b>: 位置・文字の大きさ・描く順序は <see cref="TextRecognitionPresenter"/> が
/// 単一所有する。 入力は受け取らない（<c>WS_EX_TRANSPARENT</c> で下のコントロールへ通す）。<br/>
/// <b>文字は行の領域の内側へ描き、行の高さの中央へ寄せる</b>（4 つの UI で同じ見た目にする。 他の UI 版と同一の手順）。
/// </remarks>
internal sealed class TextRecognitionOverlay : Control
{
    /// <summary>マウス入力を下のコントロールへ通す拡張スタイル（<c>WS_EX_TRANSPARENT</c>）。</summary>
    /// <remarks>
    /// <see cref="Control.Enabled"/> = false だけでは入力が親へ渡り、下のコントロール（ズーム・パン）が操作できない。
    /// </remarks>
    private const int WsExTransparent = 0x20;

    /// <summary>文字の描画に使うフォントのキャッシュ（大きさごとに 1 つ）。</summary>
    private readonly Dictionary<double, DrawingFont> _fonts = [];

    private TextRecognitionDrawPlan _plan = TextRecognitionDrawPlan.Empty;
    private TextRecognitionAppearance _appearance = TextRecognitionAppearance.Default;
    private DrawingBitmap? _image;
    private EsRect? _imageRect;

    /// <summary>文字認識の重ね表示を初期化する。</summary>
    public TextRecognitionOverlay()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
            true);
        Dock = DockStyle.Fill;
        Enabled = false;
        Visible = false;
    }

    /// <inheritdoc />
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExTransparent;
            return parameters;
        }
    }

    /// <summary>重ねる画像を設定する。</summary>
    /// <param name="source">重ねる画像（null の場合は画像を描かない）。</param>
    /// <remarks><b>複製は画像が差し替わったときだけ</b>行う（描画のたびに全面を複製しない）。</remarks>
    public void SetSource(EsReadOnlyBitmap? source)
    {
        _image?.Dispose();
        _image = source is null ? null : EsBitmapDrawingInterop.ToDrawingBitmap(source);
        Invalidate();
    }

    /// <summary>描画する計画と画像の表示矩形を設定する。</summary>
    /// <param name="plan">描画する計画。</param>
    /// <param name="imageRect">画像の表示矩形（DIP）。 null の場合は画像を描かない。</param>
    public void SetPlan(TextRecognitionDrawPlan plan, EsRect? imageRect)
    {
        _plan = plan;
        _imageRect = imageRect;
        Visible = !plan.Lines.IsDefaultOrEmpty;
        Invalidate();
    }

    /// <summary>重ね表示の外観を設定する。</summary>
    /// <param name="appearance">外観。</param>
    public void SetAppearance(TextRecognitionAppearance appearance)
    {
        _appearance = appearance;
        Invalidate();
    }

    /// <inheritdoc />
    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        base.OnPaint(e);

        PaintTo(e.Graphics, ClientSize, (float)DpiScaler.ToScaling(DeviceDpi));
    }

    /// <summary>面へ計画を描く。</summary>
    /// <param name="graphics">描画先。</param>
    /// <param name="clientSize">面の大きさ（物理ピクセル）。</param>
    /// <param name="scaling">DIP から物理ピクセルへの倍率。</param>
    /// <remarks>
    /// <b>描画だけを切り出す</b>: ウィンドウ（ハンドル）を作らずに画素を検証できるようにするため、
    /// <see cref="OnPaint"/> からもテストからも本メソッドを呼ぶ。
    /// </remarks>
    internal void PaintTo(Graphics graphics, Size clientSize, float scaling)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var state = graphics.Save();
        try
        {
            graphics.ScaleTransform(scaling, scaling);

            // 面の下（プレビューの外側）は画像エリアの背景で埋める（コントロールは透明にできない）
            using (var background = new DrawingBrush(AppStyles.ImageAreaBackground))
            {
                graphics.FillRectangle(
                    background,
                    0,
                    0,
                    clientSize.Width / scaling,
                    clientSize.Height / scaling);
            }

            if (_image is { } image && _imageRect is { } area)
            {
                graphics.DrawImage(image, area.ToRectangleF());
            }

            DrawPlan(graphics);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    /// <summary>行の下地・選択・枠線・文字を描く。</summary>
    /// <param name="graphics">描画先（DIP）。</param>
    private void DrawPlan(Graphics graphics)
    {
        if (_plan.Lines.IsDefaultOrEmpty)
        {
            return;
        }

        // 行の下地 → 選択 → 枠線 → 文字（順序は TextRecognitionDrawPlan が定める外部仕様）
        using (var line = new DrawingBrush(_appearance.LineBackgroundColor))
        {
            foreach (var item in _plan.Lines)
            {
                graphics.FillRectangle(line, item.Bounds.ToRectangleF());
            }
        }

        using (var selection = new DrawingBrush(_appearance.SelectionColor))
        {
            foreach (var rect in _plan.SelectionRects)
            {
                graphics.FillRectangle(selection, rect.ToRectangleF());
            }
        }

        if (_plan.BorderThickness > 0)
        {
            using var border = new Pen(_appearance.BorderColor, (float)_plan.BorderThickness);
            foreach (var item in _plan.Lines)
            {
                graphics.DrawRectangle(border, item.Bounds.ToRectangleF());
            }
        }

        using var text = new DrawingBrush(_appearance.TextColor);
        using var format = new DrawingStringFormat
        {
            Trimming = DrawingStringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip,
            Alignment = DrawingStringAlignment.Near,
            LineAlignment = DrawingStringAlignment.Center,
        };

        foreach (var item in _plan.Lines)
        {
            if (string.IsNullOrEmpty(item.Text))
            {
                continue;
            }

            var bounds = item.Bounds.ToRectangleF();
            var clip = graphics.Clip;
            try
            {
                // 行の領域の外へはみ出さない（認識した文字列の幅は元画像と一致しない）
                graphics.SetClip(bounds);
                graphics.DrawString(item.Text, GetFont(item.FontSize), text, bounds, format);
            }
            finally
            {
                graphics.Clip = clip;
            }
        }
    }

    /// <summary>大きさに対応するフォントを取得する（初回だけ生成する）。</summary>
    /// <param name="fontSize">文字の大きさ（DIP）。</param>
    /// <returns>フォント。</returns>
    private DrawingFont GetFont(double fontSize)
    {
        if (_fonts.TryGetValue(fontSize, out var cached))
        {
            return cached;
        }

        var font = new DrawingFont(
            AppStyles.UiFont.FontFamily,
            Math.Max(1, (float)fontSize),
            AppStyles.UiFont.Style,
            GraphicsUnit.Pixel);
        _fonts[fontSize] = font;
        return font;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var font in _fonts.Values)
            {
                font.Dispose();
            }

            _fonts.Clear();
            _image?.Dispose();
            _image = null;
        }

        base.Dispose(disposing);
    }
}
