using System;
using System.Drawing;
using System.IO;

namespace EanEtikety {
 public sealed class ZplConversion : IDisposable {
  public LabelSettings Project { get; }
  public Bitmap Original { get; }
  public string Note { get; }

  internal ZplConversion(LabelSettings project,Bitmap original,string note) {
   Project=project;
   Original=original;
   Note=note;
  }

  public void Dispose()=>Original.Dispose();
 }

 public static partial class ZplImport {
  public static ZplConversion ConvertToProject(string source,double dpi,double widthMm,double heightMm) {
   if(!double.IsFinite(dpi)||dpi<150||dpi>610)
    throw new InvalidDataException(Loc.T("Rozlíšenie"));
   var builder=new ZplProjectBuilder(dpi);
   var original=RenderLabel(source,dpi,widthMm,heightMm,builder,out var note);
   return new ZplConversion(builder.Project,original,note);
  }

  sealed class ZplProjectBuilder(double dpi) {
   readonly double mmPerDot=25.4/dpi;
   public LabelSettings Project { get; }=new(){HideBarcode=true,Dpi=dpi};
   public bool AdjustedTextWidth { get; private set; }

   public void SetPage(int width,int height) {
    Project.Width=width*mmPerDot;
    Project.Height=height*mmPerDot;
    Engine.Validate(Project);
   }

   public void AddText(string value,int x,int y,int fontHeight,int fontWidth,Graphics measure) {
    if(string.IsNullOrWhiteSpace(value))return;
    if(Project.Texts.Count==50||value.Length>4000)
     throw new InvalidDataException(Loc.T("ZPL prekračuje limit textových polí projektu."));
    double sourceSize=fontHeight*.75*72/dpi;
    double size=Math.Clamp(sourceSize,4,144);
    using var format=new StringFormat(StringFormat.GenericTypographic);
    format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
    SizeF Measure(double fontSize) {
     using var font=new Font("Arial",(float)(fontSize*dpi/72),FontStyle.Regular,GraphicsUnit.Pixel);
     return measure.MeasureString(value,font,40000,format);
    }
    var bounds=Measure(size);
    double available=Project.Width-x*mmPerDot;
    double sourceInk=bounds.Width*mmPerDot*(sourceSize/size)*(fontWidth/(double)fontHeight);
    double width=bounds.Width*mmPerDot+.25;
    AdjustedTextWidth|=fontWidth!=fontHeight||size!=sourceSize;
    if(width>available&&sourceInk<=available) {
     size=Math.Max(4,size*available/width);
     bounds=Measure(size);
     width=Math.Min(available,bounds.Width*mmPerDot+.25);
     if(bounds.Width*mmPerDot>available||width<1)
      throw new InvalidDataException(Loc.T("Text ZPL sa pri náhradnom písme nezmestí na etiketu."));
     AdjustedTextWidth=true;
    }
    Project.Texts.Add(new TextItem{
     Text=value,FontName="Arial",Size=size,X=x*mmPerDot,Y=y*mmPerDot,
     Width=Math.Clamp(width,1,500),
     Height=Math.Clamp(bounds.Height*mmPerDot+.25,1,500)
    });
    AddLayer(Project.Texts.Count-1);
   }

   public void AddBarcode(LabelSettings original) {
    CheckSymbolCapacity();
    AddSymbol(new SymbolItem{
     Code=BarcodeContent.From(original),
     X=original.BarX,Y=original.BarY,
     Width=original.BarWidth,Height=Engine.BarcodeHeight(original)
    });
   }

   public void AddImage(Bitmap bitmap,int x,int y) {
    CheckSymbolCapacity();
    AddSymbol(new SymbolItem{
     Image=Assets.ImportRaster(bitmap),
     X=x*mmPerDot,Y=y*mmPerDot,Width=bitmap.Width*mmPerDot,Height=bitmap.Height*mmPerDot
    });
   }

   public void AddBox(int x,int y,int width,int height,int thickness) {
    if(width==0||height==0||thickness==0)
     throw new InvalidDataException(Loc.T("Rámček ZPL má nulový rozmer alebo hrúbku."));
    CheckSymbolCapacity();
    double w=width*mmPerDot,h=height*mmPerDot,stroke=thickness*mmPerDot;
    bool solid=2*thickness>=Math.Min(width,height);
    var symbol=new SymbolItem{X=x*mmPerDot,Y=y*mmPerDot,Width=w,Height=h};
    var shape=new ShapeContent{Stroke=stroke,Fill=solid?ShapeFill.Black:ShapeFill.Transparent};
    if(solid&&Math.Min(w,h)<1&&Math.Max(w,h)>=1) {
     shape.IsLine=true;
     shape.Stroke=Math.Min(w,h);
     shape.Fill=ShapeFill.Transparent;
     if(w<h) {
      // Lines use their horizontal length and rotate around their centre.
      symbol.X+=(w-h)/2;
      symbol.Y+=(h-w)/2;
      symbol.Width=h;
      symbol.Height=w;
      symbol.Rotation=90;
     }
    }
    symbol.Shape=shape;
    AddSymbol(symbol);
   }

   public void Finish(int copies) {
    if(Project.Metadata.Count==0)
     throw new InvalidDataException(Loc.T("ZPL neobsahuje zobraziteľné polia."));
    Project.Copies=copies;
    Engine.Validate(Project);
   }

   void CheckSymbolCapacity() {
    if(Project.Symbols.Count==20)throw new InvalidDataException(Loc.T("Najviac 20 symbolov."));
   }

   void AddSymbol(SymbolItem symbol) {
    Project.Symbols.Add(symbol);
    AddLayer(-2-Project.Symbols.Count);
   }

   void AddLayer(int index)=>Project.Metadata.Add(new ElementMeta{Index=index,Layer=Project.Metadata.Count});
  }
 }
}
