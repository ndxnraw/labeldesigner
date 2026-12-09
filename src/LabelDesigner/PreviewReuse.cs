using System;using System.Diagnostics;using System.Drawing;using System.Drawing.Printing;using System.Globalization;
namespace EanEtikety {
public partial class PrintPanel {
 readonly PreviewSessionCache previewCache=new PreviewSessionCache();readonly bool ownsPreparedPlan;int driverRevision;
 Func<PageSettings,PrinterPageGeometry> geometryReader=PrinterPageGeometry.Capture;
 static double PreviewClock{get{return Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency;}}
 static string KeyNumber(double n){return n.ToString("R",CultureInfo.InvariantCulture);}
 void InvalidatePreviewCache(){driverRevision++;previewCache.Clear();}
 static PaperSize[] ReadPreviewPapers(PrinterSettings printer,PreviewTrace trace){var sizes=new System.Collections.Generic.List<PaperSize>();if(printer.IsValid){trace.CapabilityReads++;foreach(PaperSize size in printer.PaperSizes)sizes.Add(size);}return sizes.ToArray();}
 string GeometryKey(PrinterSettings printer,PageSettings page,int revision){var size=page.PaperSize;return revision.ToString(CultureInfo.InvariantCulture)+"|"+printer.PrinterName+"|"+size.PaperName+"|"+size.RawKind+"|"+size.Width+"|"+size.Height+"|"+page.Landscape;}
 PrinterPageGeometry PreviewGeometry(string key,PageSettings page,bool fresh,PreviewTrace trace){var geometry=fresh?null:previewCache.GetGeometry(key,PreviewClock);if(geometry==null){geometry=geometryReader(page);trace.DriverGeometryReads+=4;previewCache.StoreGeometry(key,geometry,PreviewClock);}return geometry;}
 void FillPreview(PrintResult result,LabelPrintDocument document,OutputPlan plan,int page,PrinterPageGeometry geometry,ZebraSettings zebra,PreviewTrace trace){
  if(zebra.Enabled){
   var dots=ZebraPrint.RasterSize(geometry,zebra);
   result.Paper=new SizeF((float)(dots.Width*25.4/zebra.Dpi),(float)(dots.Height*25.4/zebra.Dpi));
  }else result.Paper=new SizeF(
   Math.Max((float)(document.WidthMm*document.ScaleX+Math.Max(0,document.OffsetX)),geometry.Bounds.Width*.254f),
   Math.Max((float)(document.HeightMm*document.ScaleY+Math.Max(0,document.OffsetY)),geometry.Bounds.Height*.254f));
  int shownPage=Math.Clamp(page,0,document.PageCount-1);
  var calibration=new PrintCalibration{X=document.OffsetX,Y=document.OffsetY,ScaleX=document.ScaleX,ScaleY=document.ScaleY};
  result.LabelBounds=plan.PlacementsForPage(shownPage).ConvertAll(item=>calibration.Transform(item.Bounds)).ToArray();
  result.Image=PreviewImage(document,plan,shownPage,result.Paper,geometry,zebra,trace);
  result.Printable=Millimetres(geometry.PrintableArea);
 }
 Image PreviewImage(LabelPrintDocument document,OutputPlan plan,int index,SizeF paper,
     PrinterPageGeometry geometry,ZebraSettings zebra,PreviewTrace trace){
  // Externally supplied OutputPlans have public mutable labels/placements. Do not
  // cache their artwork; only our internally prepared, frozen job is reusable.
  string key=index.ToString(CultureInfo.InvariantCulture)+"|"+KeyNumber(paper.Width)+"|"+KeyNumber(paper.Height)+"|"+KeyNumber(document.OffsetX)+"|"+KeyNumber(document.OffsetY)+"|"+KeyNumber(document.ScaleX)+"|"+KeyNumber(document.ScaleY);
  if(zebra.Enabled)key+="|ZPL|"+KeyNumber(zebra.Dpi)+"|"+
   (document.IgnoreDriverMargins?"unclipped":geometry.PrintableArea.ToString());
  if(ownsPreparedPlan){previewCache.SetPlan(plan,Loc.Language);var image=previewCache.GetImage(key);if(image!=null){trace.ArtworkCacheHit=true;return image;}}
  trace.RenderedPages++;
  Image result=zebra.Enabled?ZebraPrint.CreatePreview(document,geometry,zebra,index):document.CreatePreview(index,paper);
  try{if(ownsPreparedPlan)previewCache.StoreImage(key,result);return result;}catch{result.Dispose();throw;}
 }
}
}
