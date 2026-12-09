using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace EanEtikety {
 public enum ShapeFill { Transparent, Black, White }

 public sealed class ShapeContent {
  public const double MinimumLineThickness = .05;
  public bool IsLine;
  public double Stroke = .3;
  public ShapeFill Fill;
  public string StrokeColorHex, FillColorHex;

  public ShapeContent Copy() { return (ShapeContent)MemberwiseClone(); }

  internal void Validate(SymbolItem symbol) {
   if (symbol.Image != null || symbol.Matrix != null || symbol.Code != null ||
       !Enum.IsDefined(typeof(ShapeFill), Fill) || double.IsNaN(Stroke) || Stroke < 0 || Stroke > 500 ||
       (IsLine ? Fill != ShapeFill.Transparent : Stroke == 0 && Fill == ShapeFill.Transparent) ||
       (Fill == ShapeFill.Transparent && FillColorHex != null))
    throw new InvalidDataException(Loc.T("Neplatný obrys alebo výplň tvaru."));
   LabelColors.ValidateOptional(StrokeColorHex);
   LabelColors.ValidateOptional(FillColorHex);
  }
 }

 internal static class GraphicShape {
  static RectangleF Bounds(SymbolItem symbol) {
   return new RectangleF((float)symbol.X, (float)symbol.Y, (float)symbol.Width, (float)symbol.Height);
  }

  static RectangleF Interior(RectangleF bounds, ShapeContent shape) {
   if (shape.IsLine || shape.Stroke * 2 >= Math.Min(bounds.Width, bounds.Height)) return RectangleF.Empty;
   bounds.Inflate(-(float)shape.Stroke, -(float)shape.Stroke);
   return bounds;
  }

  static Color StrokeColor(ShapeContent shape) => LabelColors.Resolve(shape.StrokeColorHex, Color.Black);
  static Color FillColor(ShapeContent shape) => LabelColors.Resolve(shape.FillColorHex,
    shape.Fill == ShapeFill.White ? Color.White : Color.Black);
  static bool IsInk(Color color, bool includeWhite) => includeWhite || color.ToArgb() != Color.White.ToArgb();

  static GraphicsPath Area(RectangleF bounds, RectangleF hole = default) {
   var path = new GraphicsPath(FillMode.Alternate);
   if (!bounds.IsEmpty) path.AddRectangle(bounds);
   if (!hole.IsEmpty) path.AddRectangle(hole);
   return path;
  }

  internal static GraphicsPath Ink(SymbolItem symbol, bool includeWhite = false) {
   var bounds = Bounds(symbol);
   var shape = symbol.Shape;
   var interior = Interior(bounds, shape);
   bool stroke = (shape.IsLine || shape.Stroke > 0) && IsInk(StrokeColor(shape), includeWhite);
   bool fill = !interior.IsEmpty && shape.Fill != ShapeFill.Transparent && IsInk(FillColor(shape), includeWhite);
   if (stroke) return Area(bounds, fill ? RectangleF.Empty : interior);
   return Area(fill ? interior : RectangleF.Empty);
  }

  internal static void Add(VectorScene scene, SymbolItem symbol, int index) {
   var bounds = Bounds(symbol);
   var shape = symbol.Shape;
   var interior = Interior(bounds, shape);
   var strokeColor = StrokeColor(shape);
   bool stroke = shape.IsLine || shape.Stroke > 0;
   bool fill = !interior.IsEmpty && shape.Fill != ShapeFill.Transparent;
   if (fill) {
    var fillColor = FillColor(shape);
    if (stroke && strokeColor.ToArgb() == fillColor.ToArgb()) {
     scene.Shapes.Add(new ArtShape { Path = Area(bounds), Clip = bounds, Fill = fillColor, Element = index });
     return;
    }
    // Underpaint custom outlines so independent vector fills meet without a raster seam.
    bool underpaint = stroke && (shape.StrokeColorHex != null || shape.FillColorHex != null);
    scene.Shapes.Add(new ArtShape { Path = Area(underpaint ? bounds : interior), Clip = bounds, Fill = fillColor, Element = index });
   }
   if (stroke)
    scene.Shapes.Add(new ArtShape { Path = Area(bounds, interior), Clip = bounds, Fill = strokeColor, Element = index });
  }
 }
}
