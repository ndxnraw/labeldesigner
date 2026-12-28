using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety;

public partial class PreviewPanel {
 int hoverIndex=-2;
 void ClearHover()=>SetHover(-2);
 void SetHover(int index){
  if(Selection.Contains(index))index=-2;
  if(hoverIndex==index)return;
  hoverIndex=index;
  Invalidate();
 }

 internal Rectangle SelectionArea(){
  var canvas=LabelRectangle();
  RectangleF bounds=RectangleF.Empty;
  foreach(int i in Selection){
   var item=Element(i);
   if(item==null||HiddenElements.Contains(i))continue;
   var b=ElementTransform.Bounds(item);
   bounds=bounds.IsEmpty?b:RectangleF.Union(bounds,b);
  }
  if(bounds.IsEmpty)return Rectangle.Empty;
  var start=ScreenPoint(bounds.Location,canvas);
  var end=ScreenPoint(new PointF(bounds.Right,bounds.Bottom),canvas);
  return Rectangle.Ceiling(RectangleF.FromLTRB(start.X,start.Y,end.X,end.Y));
 }

 // Prefer the nearest open spot. If every spot is occupied, keep grips
 // accessible before considering overlap with other artwork.
 internal Point ToolsPosition(Rectangle area,Rectangle frame,PointF knob,int left,
     int width,int height,int above,int below,int gap){
  var canvas=LabelRectangle();
  var obstacles=new System.Collections.Generic.List<Rectangle>();
  foreach(int i in Elements.Indices(Settings)){
   if(Selection.Contains(i)||HiddenElements.Contains(i))continue;
   var b=ElementTransform.Bounds(Element(i));
   var a=ScreenPoint(b.Location,canvas);
   var z=ScreenPoint(new PointF(b.Right,b.Bottom),canvas);
   obstacles.Add(Rectangle.Ceiling(RectangleF.FromLTRB(a.X,a.Y,z.X,z.Y)));
  }
  var keepClear=Rectangle.Inflate(frame,gap-2,gap-2);
  int midY=Math.Clamp(frame.Top+(frame.Height-height)/2,area.Top,area.Bottom-height);
  var best=Point.Empty;
  long score=long.MaxValue;
  void Try(int x,int y){
   var rect=new Rectangle(x,y,width,height);
   if(score==0||!area.Contains(rect))return;
   long cost=0;
   if(keepClear.IntersectsWith(rect))cost+=1L<<40;
   if(!knob.IsEmpty&&Rectangle.Inflate(rect,gap,gap).Contains(Point.Round(knob)))cost+=1L<<41;
   foreach(var obstacle in obstacles){
    var overlap=Rectangle.Intersect(rect,obstacle);
    cost+=(long)overlap.Width*overlap.Height;
   }
   if(cost<score){score=cost;best=rect.Location;}
  }
  Try(left,above);Try(left,below);
  Try(frame.Right+gap,midY);Try(frame.Left-width-gap,midY);
  Try(left,area.Top);Try(left,area.Bottom-height);
  Try(area.Left,area.Top);Try(area.Right-width,area.Top);
  Try(area.Left,area.Bottom-height);Try(area.Right-width,area.Bottom-height);
  return best;
 }

 void DrawSelection(Graphics g,Rectangle canvas){
  if(Settings==null||IsCroppingImage)return;
  var saved=g.Save();
  try{
   float dpi=DeviceDpi/96f;
   var accent=StudioTheme.HighContrast?SystemColors.Highlight:Color.FromArgb(32,101,220);
   using var primary=new Pen(accent,1.7f*dpi);
   using var faint=new Pen(accent,dpi){DashStyle=DashStyle.Dash};
   using var danger=new Pen(Color.Firebrick,1.7f*dpi){DashStyle=DashStyle.Dash};
   using var fill=new SolidBrush(Color.FromArgb(24,accent));
   using var grip=new SolidBrush(StudioTheme.HighContrast?SystemColors.Window:Color.White);
   using var solid=new SolidBrush(accent);
   if(copyScene!=null){
    var destination=new RectangleF(canvas.X+(float)copyX*scaleX,canvas.Y+(float)copyY*scaleY,canvas.Width,canvas.Height);
    var clip=g.Save();
    g.SetClip(canvas,CombineMode.Intersect);
    copyScene.Draw(g,destination,false);
    g.Restore(clip);
   }
   for(int slot=-1;slot<Settings.Texts.Count+Settings.Symbols.Count;slot++){
    int i=slot<Settings.Texts.Count?slot:-3-(slot-Settings.Texts.Count);
    var el=Element(i);
    if(el==null)continue;
    bool selected=i==SelectedIndex||Selection.Contains(i);
    if(copying&&selected){el.X+=copyX;el.Y+=copyY;}
    bool issue=ProblemElements.Contains(i)||ElementTransform.Outside(Settings,el);
    bool hover=i==hoverIndex&&!HiddenElements.Contains(i)&&!HasPendingCanvasOperation;
    if(!selected&&!hover&&!issue)continue;
    var corners=ElementTransform.Corners(el);
    for(int c=0;c<corners.Length;c++)corners[c]=ScreenPoint(corners[c],canvas);
    if(hover)g.FillPolygon(fill,corners);
    g.DrawPolygon(issue?danger:selected&&Selection.Count==1?primary:faint,corners);
   }
   if(Selection.Count>1||copying){
    var rect=SelectionArea();
    if(copying)rect.Offset((int)Math.Round(copyX*scaleX),(int)Math.Round(copyY*scaleY));
    if(!rect.IsEmpty)g.DrawRectangle(primary,rect);
    return;
   }
   var handles=Handles();
   if(handles.Length==0)return;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   var knob=RotationHandle(out var anchor,handles);
   if(!knob.IsEmpty){
    g.DrawLine(primary,anchor,knob);
    float r=KnobRadius;
    g.FillEllipse(solid,knob.X-r,knob.Y-r,r*2,r*2);
    using var mark=new Pen(grip.Color,1.5f*dpi);
    g.DrawArc(mark,knob.X-5*dpi,knob.Y-5*dpi,10*dpi,10*dpi,-55,275);
    g.DrawLines(mark,new PointF[]{new(knob.X+dpi,knob.Y-3*dpi),new(knob.X+4*dpi,knob.Y-3*dpi),new(knob.X+4*dpi,knob.Y-6*dpi)});
   }
   for(int i=0;i<handles.Length;i++){
    var p=handles[i];
    float r=(i%2==0?4.7f:3.5f)*dpi;
    g.FillEllipse(grip,p.X-r,p.Y-r,2*r,2*r);
    g.DrawEllipse(primary,p.X-r,p.Y-r,2*r,2*r);
   }
  }finally{g.Restore(saved);}
 }

 readonly System.Collections.Generic.List<Rectangle> measurements=new(5);
 void DrawMeasurements(Graphics g,Rectangle canvas){
  if(!dragging||!dragMoved)return;
  measurements.Clear();
  if(handle<0){
   if(snap==null)return;
   DrawGaps(g,canvas,horizontalGaps,true);
   DrawGaps(g,canvas,verticalGaps,false);
   DrawEdgeDistances(g);
  }else if(Element(SelectedIndex) is {} element){
   string label=handle==8?Loc.T("Rotácia")+" "+element.Rotation.ToString("0.#")+"°":
    $"{element.Width:0.##} × {element.Height:0.##} mm";
   MeasurementTag(g,label,latestMouse.X+16,latestMouse.Y+18,StudioTheme.Panel(Dark),StudioTheme.Text(Dark));
  }
 }

 void DrawGaps(Graphics g,Rectangle canvas,GapMeasure pair,bool horizontal){
  if(pair.First.Length<=.001&&pair.Second.Length<=.001)return;
  var ink=StudioTheme.HighContrast?SystemColors.Highlight:pair.Equal?Color.FromArgb(0,125,98):Color.FromArgb(149,50,157);
  using var pen=new Pen(ink,pair.Equal?2:1);
  void Mark(GapSpan gap){
   if(gap.Length<=.001)return;
   float x=canvas.Left+(float)(horizontal?gap.From:gap.Cross)*scaleX;
   float y=canvas.Top+(float)(horizontal?gap.Cross:gap.From)*scaleY;
   float w=horizontal?(float)gap.Length*scaleX:0;
   float h=horizontal?0:(float)gap.Length*scaleY;
   g.DrawLine(pen,x,y,x+w,y+h);
   float tx=horizontal?0:4,ty=horizontal?4:0;
   g.DrawLine(pen,x-tx,y-ty,x+tx,y+ty);
   g.DrawLine(pen,x+w-tx,y+h-ty,x+w+tx,y+h+ty);
   var text=(pair.Equal?"= ":"")+gap.Length.ToString("0.##")+" mm";
   var size=TextRenderer.MeasureText(text,Font);
   float left=horizontal?x+(w-size.Width)/2-3:x+6;
   float top=horizontal?y-size.Height-8:y+(h-size.Height)/2-2;
   // Short gaps cannot hold a caption between the grips. Keep the ticks
   // anchored to the edges and move the caption outside the row or column.
   if(horizontal&&w<size.Width+8)top=canvas.Top+dragBounds.Top*scaleY-size.Height-15;
   if(!horizontal&&h<size.Height+8)left=canvas.Left+dragBounds.Right*scaleX+10;
   MeasurementTag(g,text,left,top,ink,StudioTheme.HighContrast?SystemColors.HighlightText:Color.White);
  }
  Mark(pair.First);
  Mark(pair.Second);
 }
 void MeasurementTag(Graphics g,string text,float x,float y,Color background,Color foreground){
  var size=TextRenderer.MeasureText(text,Font);
  int w=size.Width+6,h=size.Height+4;
  var rect=FreeCaption(x,y,w,h);
  using var brush=new SolidBrush(background);
  g.FillRectangle(brush,rect);
  TextRenderer.DrawText(g,text,Font,rect,foreground,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
 }

 Rectangle FreeCaption(float x,float y,int width,int height){
  var area=WorkArea;
  int left=Math.Clamp((int)x,area.Left,Math.Max(area.Left,area.Right-width));
  int top=Math.Clamp((int)y,area.Top,Math.Max(area.Top,area.Bottom-height));
  var rect=new Rectangle(left,top,width,height);
  for(int step=1;step<=10&&measurements.Exists(other=>other.IntersectsWith(rect));step++){
   int offset=(step+1)/2*(height+3)*(step%2==1?-1:1);
   rect.Y=Math.Clamp(top+offset,area.Top,Math.Max(area.Top,area.Bottom-height));
  }
  measurements.Add(rect);
  return rect;
 }
}
