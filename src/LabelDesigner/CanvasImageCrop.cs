using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class PreviewPanel {
  ImageCropSession imageCrop;
  internal bool IsCroppingImage=>imageCrop!=null;
  internal event Action<int> ImageCropRequested;
  internal event Action<int,ImageContent> ImageCropApplied;
  internal event Action<bool> ImageCropModeChanged;

  internal bool StartImageCrop(int index,ImageContent image){
   var frame=Element(index);
   if(frame==null||HiddenElements.Contains(index)||LabelRectangle().IsEmpty)return false;
   StopDrag();
   CancelSafetyZone(false);
   FinishImageCrop(false);
   imageCrop=new ImageCropSession(frame,image,Settings.Dpi);
   AccessibleDescription=Loc.T(MainForm.ImageCropInstructions);
   ImageCropModeChanged?.Invoke(true);
   Focus();
   Invalidate();
   return true;
  }

  internal void ResetImageCrop(){
   if(imageCrop==null)return;
   imageCrop.Drag=null;
   Capture=false;
   imageCrop.SetCrop(new ImageCropArea(0,0,1,1));
   Focus();
   Invalidate();
  }

  internal bool FinishImageCrop(bool apply){
   if(imageCrop==null)return false;
   var session=imageCrop;
   imageCrop=null;
   Capture=false;
   Cursor=Cursors.Default;
   AccessibleDescription=string.Empty;
   session.Dispose();
   ImageCropModeChanged?.Invoke(false);
   Invalidate();
   if(apply&&session.HasChanges)ImageCropApplied?.Invoke(session.Frame.Index,session.Image);
   return true;
  }

  internal bool ImageCropKey(Keys key)=>IsCroppingImage&&
   (key==Keys.Enter||key==Keys.Escape)&&FinishImageCrop(key==Keys.Enter);

  void EndImageCropOnSelection(){
   if(imageCrop!=null&&imageCrop.Frame.Index!=SelectedIndex)FinishImageCrop(false);
  }

  bool IsStaticImage(int index)=>Settings!=null&&index<=-3&&-3-index<Settings.Symbols.Count&&
   IsStaticImage(Settings.Symbols[-3-index]);

  internal static bool IsStaticImage(SymbolItem symbol)=>
   symbol is {Image:not null,ImageMapping:null,Code:null,Matrix:null,Shape:null};

  void PaintArtwork(Graphics graphics,Rectangle canvas){
   if(Scene==null){graphics.DrawImage(Image,canvas);return;}
   if(imageCrop==null)Scene.Draw(graphics,canvas,false);
   else Scene.DrawReplacingElement(graphics,canvas,imageCrop.Frame.Index,imageCrop.Draw);
  }

  PointF[] CropHandles(){
   var corners=ElementTransform.Corners(imageCrop.Frame);
   var points=new PointF[8];
   for(int i=0;i<corners.Length;i++){
    var next=corners[(i+1)%corners.Length];
    points[i*2]=ScreenPoint(corners[i]);
    points[i*2+1]=ScreenPoint(new PointF((corners[i].X+next.X)/2,(corners[i].Y+next.Y)/2));
   }
   return points;
  }

  void DrawImageCropHandles(Graphics graphics){
   if(imageCrop==null)return;
   var handles=CropHandles();
   using var pen=new Pen(SystemInformation.HighContrast?SystemColors.Highlight:Color.RoyalBlue,2);
   graphics.DrawPolygon(pen,new[]{handles[0],handles[2],handles[4],handles[6]});
   float half=4*DeviceDpi/96f;
   foreach(var point in handles){
    graphics.FillRectangle(SystemBrushes.Window,point.X-half,point.Y-half,2*half,2*half);
    graphics.DrawRectangle(pen,point.X-half,point.Y-half,2*half,2*half);
   }
  }

  int CropHandleAt(Point point){
   var handles=CropHandles();
   float tolerance=6*DeviceDpi/96f;
   for(int i=0;i<handles.Length;i++)
    if(Math.Abs(point.X-handles[i].X)<=tolerance&&Math.Abs(point.Y-handles[i].Y)<=tolerance)return i;
   return -1;
  }

  bool ImageCropMouseDown(MouseEventArgs e){
   if(imageCrop==null)return false;
   if(e.Button!=MouseButtons.Left||OverRuler(e.Location))return true;
   int handle=CropHandleAt(e.Location);
   var point=CanvasPoint(e.Location);
   if(handle<0&&!ElementTransform.Contains(imageCrop.Frame,point))return true;
   var clip=imageCrop.Placement.Clip;
   var area=ImageCropArea.Read(imageCrop.Image);
   imageCrop.Drag=new ImageCropDrag(handle,point,area,area.Width/clip.Width,area.Height/clip.Height);
   Focus();
   Capture=true;
   return true;
  }

  bool ImageCropMouseMove(MouseEventArgs e){
   if(imageCrop==null)return false;
   if(imageCrop.Drag is { } drag){
    var point=CanvasPoint(e.Location);
    var delta=ElementTransform.Vector(point.X-drag.Start.X,point.Y-drag.Start.Y,-imageCrop.Frame.Rotation);
    var next=delta.IsEmpty?drag.Area:drag.Area.Move(drag.Handle,delta.X*drag.SourcePerMmX,delta.Y*drag.SourcePerMmY);
    if(next!=ImageCropArea.Read(imageCrop.Image)){
     imageCrop.SetCrop(next);
     Invalidate();
    }
   }else if(OverRuler(e.Location))Cursor=Cursors.Default;
   else{
    int handle=CropHandleAt(e.Location);
    Cursor=handle>=0?ResizeCursor(handle):ElementTransform.Contains(imageCrop.Frame,CanvasPoint(e.Location))?Cursors.SizeAll:Cursors.Default;
   }
   return true;
  }

  bool ImageCropMouseUp(MouseEventArgs e){
   if(imageCrop==null)return false;
   if(e.Button==MouseButtons.Left&&imageCrop.Drag!=null){
    ImageCropMouseMove(e);
    imageCrop.Drag=null;
    Capture=false;
   }
   return true;
  }

  readonly record struct ImageCropArea(double X,double Y,double Width,double Height){
   internal static ImageCropArea Read(ImageContent image)=>new(image.CropX,image.CropY,image.CropWidth,image.CropHeight);
   internal ImageCropArea Move(int handle,double dx,double dy){
    if(handle<0)return this with{X=Math.Clamp(X-dx,0,Math.Max(0,1-Width)),Y=Math.Clamp(Y-dy,0,Math.Max(0,1-Height))};
    double left=X,top=Y,right=Math.Min(1,X+Width),bottom=Math.Min(1,Y+Height);
    double minWidth=Math.Min(.01,right-left),minHeight=Math.Min(.01,bottom-top);
    if(handle is 0 or 6 or 7)left=Math.Clamp(left+dx,0,right-minWidth);
    if(handle is 2 or 3 or 4)right=Math.Clamp(right+dx,left+minWidth,1);
    if(handle is 0 or 1 or 2)top=Math.Clamp(top+dy,0,bottom-minHeight);
    if(handle is 4 or 5 or 6)bottom=Math.Clamp(bottom+dy,top+minHeight,1);
    return new ImageCropArea(left,top,right-left,bottom-top);
   }
  }

  sealed record ImageCropDrag(int Handle,PointF Start,ImageCropArea Area,double SourcePerMmX,double SourcePerMmY);

  sealed class ImageCropSession:IDisposable {
   readonly VectorScene source;
   readonly double pixelsWide,pixelsHigh;
   readonly ImageCropArea original;
   readonly bool originalFit;
   readonly SymbolItem symbol;
   internal readonly ElementEdit Frame;
   internal readonly ImageContent Image;
   internal ImageCropDrag Drag;

   internal ImageCropSession(ElementEdit frame,ImageContent image,double dpi){
    Frame=frame;
    Image=image.Copy();
    original=ImageCropArea.Read(image);
    originalFit=image.FitFrame;
    symbol=new SymbolItem{X=frame.X,Y=frame.Y,Width=frame.Width,Height=frame.Height};
    if(image.Mime=="image/svg+xml"){
     source=SafeSvg.Read(Encoding.UTF8.GetString(Convert.FromBase64String(image.Data)));
     pixelsWide=source.Width;pixelsHigh=source.Height;
    }else{
     var full=image.Copy();
     full.CropX=full.CropY=0;full.CropWidth=full.CropHeight=1;full.FitFrame=false;
     source=new VectorScene{Width=1,Height=1};
     try{
      Assets.Add(source,new SymbolItem{X=0,Y=0,Width=1,Height=1,Image=full},frame.Index,dpi);
      var bitmap=source.Shapes[0].Bitmap;
      pixelsWide=bitmap.Width;pixelsHigh=bitmap.Height;
     }catch{source.Dispose();throw;}
    }
   }

   internal bool HasChanges=>original!=ImageCropArea.Read(Image)||originalFit!=Image.FitFrame;
   internal (RectangleF Clip,RectangleF Full) Placement=>
    Assets.ImagePlacement(symbol,ElementTransform.LocalBounds(Frame),Image,pixelsWide,pixelsHigh);

   internal void SetCrop(ImageCropArea area){
    Image.CropX=area.X;Image.CropY=area.Y;Image.CropWidth=area.Width;Image.CropHeight=area.Height;
    Image.FitFrame=originalFit||Image.KeepAspect&&area!=original;
   }

   internal void Draw(Graphics graphics){
    var placement=Placement;
    var saved=graphics.Save();
    try{
     using var rotation=ElementTransform.Matrix(Frame.Rotation,ElementTransform.Center(Frame));
     graphics.MultiplyTransform(rotation);
     graphics.SetClip(placement.Clip,CombineMode.Intersect);
     source.Draw(graphics,placement.Full,false);
    }finally{graphics.Restore(saved);}
   }

   public void Dispose()=>source.Dispose();
  }
 }
}
