using EsUtil.Platform.Core.Geometry;
using DrawingColor = System.Drawing.Color;

namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Presentation;

/// <summary>ルーペへ描画する矩形の可視ピクセル矩形と色。</summary>
/// <param name="Bounds">ルーペ画像ピクセル座標の描画矩形。</param>
/// <param name="Color">描画色。</param>
public readonly record struct OverlayRectLoupeSegment(EsRect Bounds, DrawingColor Color);
