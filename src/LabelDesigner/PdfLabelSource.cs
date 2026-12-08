using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace EanEtikety {
 public sealed class PdfLabelSource {
  const double MmPerDip=25.4/96;
  const double CropToleranceMm=.01;
  const int PreviewSidePixels=1500;
  [DllImport("user32.dll")]
  static extern uint GetDpiForSystem();
  readonly PdfDocument document;

  PdfLabelSource(PdfDocument document){
   this.document=document;
   PageCount=checked((int)document.PageCount);
   if(PageCount==0)throw new InvalidDataException(Loc.T("PDF neobsahuje žiadnu stranu."));
  }

  public int PageCount{get;}

  public static PdfLabelSource Open(string path){
   path=Path.GetFullPath(path);
   return Native(async cancellation=>{
    PdfDocument opened;
    try{
     var source=await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation).ConfigureAwait(false);
     opened=await PdfDocument.LoadFromFileAsync(source).AsTask(cancellation).ConfigureAwait(false);
    }catch(Exception error) when(error is COMException or ArgumentException or IOException or UnauthorizedAccessException){
     throw new InvalidDataException(Loc.T("PDF sa nepodarilo otvoriť. Skontrolujte súbor a jeho ochranu."),error);
    }
    return new PdfLabelSource(opened);
   });
  }

  public SizeF PageSizeMm(int zeroBasedPage){
   return Native(_=>{
    using var page=OpenPage(zeroBasedPage);
    return Task.FromResult(SizeMm(page));
   });
  }

  public Bitmap RenderPreview(int zeroBasedPage){
   var png=Native(async cancellation=>{
    using var page=OpenPage(zeroBasedPage);
    var size=SizeMm(page);
    var bounds=new RectangleF(PointF.Empty,size);
    var pixelsPerMm=PreviewSidePixels/(double)Math.Max(size.Width,size.Height);
    return await Render(page,bounds,pixelsPerMm,cancellation).ConfigureAwait(false);
   });
   using var stream=new MemoryStream(png.Bytes,false);
   using var decoded=new Bitmap(stream);
   return new Bitmap(decoded);
  }

  public LabelSettings CreateLabel(int zeroBasedPage,RectangleF cropMm,double projectDpi){
   if(!double.IsFinite(projectDpi)||projectDpi<150||projectDpi>610)throw new ArgumentOutOfRangeException(nameof(projectDpi));
   var result=Native(async cancellation=>{
    using var page=OpenPage(zeroBasedPage);
    var crop=ValidateCrop(cropMm,SizeMm(page));
    double dpi=Engine.FitsLabelResolution(crop.Width,crop.Height,projectDpi)?projectDpi:300;
    var png=await Render(page,crop,Math.Max(dpi,300)/25.4,cancellation).ConfigureAwait(false);
    return (Crop:crop,Png:png,Dpi:dpi);
   });
   var label=new LabelSettings{
    Width=result.Crop.Width,Height=result.Crop.Height,PageWidth=result.Crop.Width,PageHeight=result.Crop.Height,
    Dpi=result.Dpi,HideBarcode=true
   };
   var image=new ImageContent{
    Data=Convert.ToBase64String(result.Png.Bytes),Mime="image/png",KeepAspect=false,
    PixelWidth=result.Png.Width,PixelHeight=result.Png.Height
   };
   label.Symbols.Add(new SymbolItem{X=0,Y=0,Width=label.Width,Height=label.Height,Image=image});
   label.Metadata.Add(new ElementMeta{Index=-3,Layer=-1,Locked=true});
   Engine.ValidateDraft(label);
   return label;
  }

  PdfPage OpenPage(int page){
   if((uint)page>=(uint)PageCount)throw new ArgumentOutOfRangeException(nameof(page));
   return document.GetPage((uint)page);
  }

  static SizeF SizeMm(PdfPage page){
   var size=page.Size;
   if(!double.IsFinite(size.Width)||!double.IsFinite(size.Height)||size.Width<=0||size.Height<=0)
    throw new InvalidDataException(Loc.T("Strana PDF má neplatné rozmery."));
   return new SizeF((float)(size.Width*MmPerDip),(float)(size.Height*MmPerDip));
  }

  static RectangleF ValidateCrop(RectangleF crop,SizeF page){
   var content=new RectangleF(PointF.Empty,page);
   var clipped=RectangleF.Intersect(crop,content);
   if(!float.IsFinite(crop.X)||!float.IsFinite(crop.Y)||!float.IsFinite(crop.Width)||!float.IsFinite(crop.Height)||
    crop.X<0||crop.Y<0||crop.Right>page.Width+CropToleranceMm||crop.Bottom>page.Height+CropToleranceMm||
    clipped.Width<10||clipped.Height<10||clipped.Width>500||clipped.Height>500)
    throw new ArgumentException(Loc.T("Výrez musí byť vnútri strany a jeho rozmery musia byť od 10 do 500 mm."),nameof(crop));
   return clipped;
  }

  static async Task<(byte[] Bytes,int Width,int Height)> Render(PdfPage page,RectangleF crop,double pixelsPerMm,CancellationToken cancellation){
   var sourceSize=page.Size;
   double x=crop.X/MmPerDip,y=crop.Y/MmPerDip;
   // WinRT takes source coordinates in displayed page DIPs, with rotation and page boxes applied.
   var source=new Windows.Foundation.Rect(x,y,Math.Min(crop.Width/MmPerDip,sourceSize.Width-x),Math.Min(crop.Height/MmPerDip,sourceSize.Height-y));
   double scale=Math.Min(pixelsPerMm,Math.Sqrt(Assets.MaxPixels/((double)crop.Width*crop.Height)));
   int targetWidth=Math.Max(1,(int)Math.Floor(crop.Width*scale));
   int targetHeight=Math.Max(1,(int)Math.Floor(crop.Height*scale));
   // Start with a conservative estimate. The WinRT host may render DIPs at a different DPI.
   double dipPerPixel=96d/Math.Max(96,GetDpiForSystem());
   int width=Math.Max(1,(int)Math.Round(targetWidth*dipPerPixel));
   int height=Math.Max(1,(int)Math.Round(targetHeight*dipPerPixel));
   bool refineResolution=true;
   while(true){
    cancellation.ThrowIfCancellationRequested();
    var options=new PdfPageRenderOptions{
     SourceRect=source,DestinationWidth=(uint)width,DestinationHeight=(uint)height,
     BitmapEncoderId=BitmapEncoder.PngEncoderId,BackgroundColor=new Windows.UI.Color{A=255,R=255,G=255,B=255}
    };
    using var output=new InMemoryRandomAccessStream();
    await page.RenderToStreamAsync(output,options).AsTask(cancellation).ConfigureAwait(false);
    if(output.Size<=Assets.MaxBytes){
     uint length=checked((uint)output.Size);
     if(length==0)throw new EndOfStreamException();
     output.Seek(0);
     var decoded=await BitmapDecoder.CreateAsync(output).AsTask(cancellation).ConfigureAwait(false);
     int actualWidth=checked((int)decoded.PixelWidth),actualHeight=checked((int)decoded.PixelHeight);
     if(actualWidth<1||actualHeight<1)throw new InvalidDataException(Loc.T("Strana PDF má neplatné rozmery."));
     if(refineResolution&&(Math.Abs(actualWidth-targetWidth)>1||Math.Abs(actualHeight-targetHeight)>1)){
      width=Math.Max(1,(int)Math.Round(width*(double)targetWidth/actualWidth));
      height=Math.Max(1,(int)Math.Round(height*(double)targetHeight/actualHeight));
      refineResolution=false;
      continue;
     }
     if((long)actualWidth*actualHeight<=Assets.MaxPixels){
      using var reader=new DataReader(output.GetInputStreamAt(0));
      if(await reader.LoadAsync(length).AsTask(cancellation).ConfigureAwait(false)!=length)
       throw new EndOfStreamException();
      var bytes=new byte[length];
      reader.ReadBytes(bytes);
      return (bytes,actualWidth,actualHeight);
     }
    }
    if(width==1&&height==1)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));
    refineResolution=false;
    width=Math.Max(1,(int)Math.Floor(width*.8));
    height=Math.Max(1,(int)Math.Floor(height*.8));
   }
  }

  static T Native<T>(Func<CancellationToken,Task<T>> action){
   // Keep WinRT activation and completion off the editor's STA while the worker remains cancellable.
   WorkContext.Check();
   using var cancellation=new CancellationTokenSource();
   var task=Task.Run(()=>action(cancellation.Token));
   try{
    while(!task.IsCompleted){WorkContext.Check();Thread.Sleep(20);}
    return task.GetAwaiter().GetResult();
   }catch(OperationCanceledException){
    cancellation.Cancel();
    try{task.GetAwaiter().GetResult();}catch{} // Observe the abandoned render before returning to the editor.
    throw;
   }
  }
 }
}
