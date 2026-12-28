using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace EanEtikety {
public partial class PreviewPanel:Panel {
 bool geometryReadOnly; public bool Compact;double viewZoom;internal event EventHandler ZoomChanged;
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]public double ViewZoom {get{return viewZoom;}set{if(viewZoom==value)return;StopDrag();viewZoom=value;AutoScrollPosition=Point.Empty;Invalidate();ZoomChanged?.Invoke(this,EventArgs.Empty);}}
 public VectorScene Scene;public bool Dark=true;public event Action<int> TextEditRequested;public Bitmap Image;public string Caption="";public LabelSettings Settings;
 public event Action<ElementEdit> ElementEdited;public event Action EditFinished;
 public event Action<int> ElementSelected;public event Action<int> SymbolEditRequested;
 public int SelectedIndex=-1;
 public readonly HashSet<int> HiddenElements=new HashSet<int>();public readonly List<int> Selection=new List<int>();public readonly List<int> ProblemElements=new List<int>();public bool Restoring;
 readonly List<ElementEdit> groupOriginal=new List<ElementEdit>(),authoredDragOriginal=new List<ElementEdit>();bool marquee;Point marqueeStart,marqueeEnd;List<int> beforeMarquee=new List<int>();
 internal bool HasPendingCanvasOperation=>pendingPick!=-2||IsDragging||IsCroppingImage||marquee||newSafetyZone!=null;
 public void SelectMany(IEnumerable<int> indices,bool notify){ClearHover();Selection.Clear();foreach(int index in indices)if(Element(index)!=null&&!Selection.Contains(index))Selection.Add(index);SelectedIndex=Selection.Count==0?-2:Selection[0];EndImageCropOnSelection();if(notify&&ElementSelected!=null)ElementSelected(SelectedIndex);Invalidate();}
 List<int> GroupIndices(int index){var result=new List<int>();if(index==-2)return result;result.Add(index);if(InVerticalStack(index))return result;var meta=Settings.Metadata.Find(m=>m.Index==index);if(meta!=null&&!string.IsNullOrEmpty(meta.Group))foreach(var m in Settings.Metadata)if(m.Group==meta.Group&&!result.Contains(m.Index)&&Element(m.Index)!=null)result.Add(m.Index);return result;}
 void FinishMarquee(){if(!marquee)return;marquee=false;Capture=false;var rect=Rectangle.FromLTRB(Math.Min(marqueeStart.X,marqueeEnd.X),Math.Min(marqueeStart.Y,marqueeEnd.Y),Math.Max(marqueeStart.X,marqueeEnd.X),Math.Max(marqueeStart.Y,marqueeEnd.Y));var selected=new List<int>(beforeMarquee);foreach(int index in Elements.Indices(Settings)){if(HiddenElements.Contains(index))continue;var corners=ElementTransform.Corners(Element(index));for(int i=0;i<4;i++)corners[i]=ScreenPoint(corners[i]);using(var path=new GraphicsPath()){path.AddPolygon(corners);using(var region=new Region(path))if(region.IsVisible(rect))foreach(int member in GroupIndices(index))if(!selected.Contains(member))selected.Add(member);}}SelectMany(selected,true);}

 readonly List<ElementEdit> snapTargets=new List<ElementEdit>();SnapResult snap;RectangleF groupBounds,dragBounds;bool bypassedSnap;
 IReadOnlyList<RectangleF> safetySnapBounds;
 public bool IsDragging {get{return dragging;}} public event Action DragStarted;readonly Timer dragFrame=new Timer{Interval=16};bool movePending,dragMoved,endingDrag;Point latestMouse;
 bool dragging;int handle=-1;Point mouseStart;ElementEdit original;float scaleX,scaleY;
 public PreviewPanel(){dragFrame.Tick+=delegate{FlushDragMove();};DoubleBuffered=true;BackColor=Color.FromArgb(232,237,244);TabStop=true;SetStyle(ControlStyles.Selectable,true);}
 public Rectangle LabelRectangle(){if(Compact&&Image!=null&&Settings!=null){double dpi=DeviceDpi;int mx=ShowRulers?Math.Max(28,RulerWidth+4):28,my=ShowRulers?Math.Max(28,RulerHeight+4):28;double compactScale=ViewZoom==0?Math.Min((ClientSize.Width-2*mx)/Settings.Width,(ClientSize.Height-2*my)/Settings.Height):ViewZoom*dpi/25.4;int cw=Math.Max(1,(int)(Settings.Width*compactScale)),ch=Math.Max(1,(int)(Settings.Height*compactScale));if(!AutoScroll)AutoScroll=true;var extent=ViewZoom==0?Size.Empty:new Size(cw+2*mx,ch+2*my);if(AutoScrollMinSize!=extent){
   var before=ClientSize;
   AutoScrollMinSize=extent;
   // Switching from zoom to Fit can remove scrollbars synchronously.
   // Return one consistent mapping for all eight handles.
   if(ViewZoom==0&&before!=ClientSize){
    compactScale=Math.Min((ClientSize.Width-2*mx)/Settings.Width,(ClientSize.Height-2*my)/Settings.Height);
    cw=Math.Max(1,(int)(Settings.Width*compactScale));ch=Math.Max(1,(int)(Settings.Height*compactScale));
   }
  }
  return new Rectangle(Math.Max(mx,(ClientSize.Width-cw)/2)+AutoScrollPosition.X,Math.Max(my,(ClientSize.Height-ch)/2)+AutoScrollPosition.Y,cw,ch);}if(Image==null||Settings==null)return Rectangle.Empty;double scale=Math.Min((ClientSize.Width-100)/Settings.Width,(ClientSize.Height-164)/Settings.Height);if(scale<=0)return Rectangle.Empty;int w=(int)(Settings.Width*scale),h=(int)(Settings.Height*scale);return new Rectangle((Width-w)/2,92+(Height-164-h)/2,w,h);}
 internal readonly Dictionary<int,ElementEdit> ProjectedElements=new();
 public ElementEdit Element(int index)=>ProjectedElements.TryGetValue(index,out var item)?item.Copy():ElementTransform.Get(Settings,index);
 public RectangleF ElementRectangle(int index){var r=LabelRectangle();var el=Element(index);if(r.IsEmpty||el==null)return RectangleF.Empty;return new RectangleF(r.X+(float)(el.X/Settings.Width*r.Width),r.Y+(float)(el.Y/Settings.Height*r.Height),(float)(el.Width/Settings.Width*r.Width),(float)(el.Height/Settings.Height*r.Height));}
 public RectangleF BarcodeRectangle(){return ElementRectangle(-1);}
 public PointF CanvasPoint(PointF screen)=>CanvasPoint(screen,LabelRectangle());
 PointF CanvasPoint(PointF screen,Rectangle r)=> new PointF((float)((screen.X-r.X)*Settings.Width/r.Width),(float)((screen.Y-r.Y)*Settings.Height/r.Height));
 public PointF ScreenPoint(PointF canvas)=>ScreenPoint(canvas,LabelRectangle());
 PointF ScreenPoint(PointF canvas,Rectangle r)=> new PointF(r.X+(float)(canvas.X*r.Width/Settings.Width),r.Y+(float)(canvas.Y*r.Height/Settings.Height));
 internal void SetGeometryReadOnly(bool readOnly){if(geometryReadOnly==readOnly)return;geometryReadOnly=readOnly;if(readOnly)CancelSafetyZone(false);Cursor=Cursors.Default;}
 public PointF[] Handles(){if(IsCroppingImage||geometryReadOnly||Selection.Count>1||InVerticalStack(SelectedIndex)||Settings!=null&&Elements.Locked(Settings,SelectedIndex))return new PointF[0];var e=Element(SelectedIndex);if(e==null)return new PointF[0];var c=ElementTransform.Corners(e);var r=LabelRectangle();var result=new PointF[8];for(int i=0;i<4;i++){result[i*2]=ScreenPoint(c[i],r);var next=c[(i+1)%4];result[i*2+1]=ScreenPoint(new PointF((c[i].X+next.X)/2,(c[i].Y+next.Y)/2),r);}return result;}
 public PointF RotationHandle(){PointF anchor;return RotationHandle(out anchor);}
 PointF RotationHandle(out PointF anchor,PointF[] handles=null){
  anchor=PointF.Empty;
  var element=Element(SelectedIndex);
  handles??=Handles();
  if(element==null||handles.Length==0)return PointF.Empty;
  var canvas=LabelRectangle();
  if(canvas.Width<=0||canvas.Height<=0)return PointF.Empty;
  var center=ScreenPoint(ElementTransform.Center(element),canvas);
  float insetX=(float)(KnobRadius*Settings.Width/canvas.Width);
  float insetY=(float)(KnobRadius*Settings.Height/canvas.Height);
  var indices=Elements.Indices(Settings);
  PointF fallback=PointF.Empty;
  foreach(int side in new[]{1,3,7,5}){
   var edge=handles[side];
   float dx=edge.X-center.X,dy=edge.Y-center.Y;
   double length=Math.Sqrt(dx*dx+dy*dy);
   if(length<.001)continue;
   for(int attempt=0;attempt<12;attempt++){
    float distance=(28+16*attempt)*DeviceDpi/96f;
    var candidate=new PointF(edge.X+(float)(distance*dx/length),edge.Y+(float)(distance*dy/length));
    if(Compact&&ShowRulers&&!VisibleRotationHandle(candidate))continue;
    anchor=edge;
    fallback=candidate;
    bool overlap=false;
    var mm=CanvasPoint(candidate,canvas);
    foreach(int index in indices){
     if(index==SelectedIndex||HiddenElements.Contains(index))continue;
     var other=Element(index);
     if(other==null)continue;
     var bounds=ElementTransform.LocalBounds(other);
     bounds.Inflate(insetX,insetY);
     var point=other.Rotation==0?mm:ElementTransform.Rotate(mm,ElementTransform.Center(other),-other.Rotation);
     if(bounds.Contains(point)){overlap=true;break;}
    }
    if(!overlap)return candidate;
   }
   if(!Compact||!ShowRulers)break;
  }
  return fallback;
 }
 public bool ContainsElement(int index,Point p){
  if(Settings==null)return false;
  var canvas=LabelRectangle();
  return canvas.Width>0&&canvas.Height>0&&HitElement(index,CanvasPoint(p,canvas),canvas);
 }
 bool HitElement(int index,PointF point,Rectangle canvas){
  var element=Element(index);
  if(element==null)return false;
  var shape=index<=-3?Settings.Symbols[-3-index].Shape:null;
  if(shape==null)return element.Rotation==0?ElementTransform.LocalBounds(element).Contains(point):ElementTransform.Contains(element,point);
  float tolerance=(float)(3*DeviceDpi/96d*Math.Max(Settings.Width/canvas.Width,Settings.Height/canvas.Height));
  return ElementTransform.ContainsShape(element,shape,point,tolerance);
 }
 float KnobRadius=>9*DeviceDpi/96f;
 int HandleAt(Point p){
  var a=Handles();
  if(a.Length==0)return -1;
  var rot=RotationHandle(out _,a);
  if(!rot.IsEmpty&&Math.Abs(rot.X-p.X)<=KnobRadius&&Math.Abs(rot.Y-p.Y)<=KnobRadius)return 8;
  // Prefer the nearest grip on a small object. Keep its centre draggable.
  int best=-1;
  double distance=KnobRadius*KnobRadius;
  for(int i=0;i<a.Length;i++){
   double x=p.X-a[i].X,y=p.Y-a[i].Y,d=x*x+y*y;
   if(d<distance){best=i;distance=d;}
  }
  if(best>=0){
   var center=ScreenPoint(ElementTransform.Center(Element(SelectedIndex)));
   double dx=p.X-center.X,dy=p.Y-center.Y;
   if(dx*dx+dy*dy<distance)return -1;
  }
  return best;
 }
 Cursor ResizeCursor(int h){double angle=(h==0||h==4?45:h==2||h==6?135:h==1||h==5?90:0)+(Element(SelectedIndex)==null?0:Element(SelectedIndex).Rotation);int sector=(int)Math.Round(ElementTransform.Normalize(angle)/45)%4;return sector==0?Cursors.SizeWE:sector==1?Cursors.SizeNWSE:sector==2?Cursors.SizeNS:Cursors.SizeNESW;}
 int Hit(Point p){
  if(Settings==null)return -2;
  var canvas=LabelRectangle();
  if(canvas.Width<=0||canvas.Height<=0)return -2;
  var point=CanvasPoint(p,canvas);
  int hit=-2,top=int.MinValue;
  foreach(int i in Elements.Indices(Settings)){
   if(HiddenElements.Contains(i)||!HitElement(i,point,canvas))continue;
   int layer=Elements.Layer(Settings,i);
   if(hit==-2||layer>=top){hit=i;top=layer;}
  }
  return hit;
 }
 public void SelectElement(int index){SelectElement(index,true);}
 // Grid-originated selection must never notify the grid while it is changing CurrentCell.
 public void SelectElement(int index,bool notify){if(dragging)StopDrag();ClearHover();SelectedIndex=index;EndImageCropOnSelection();Selection.Clear();if(Settings!=null)Selection.AddRange(GroupIndices(index));if(notify&&ElementSelected!=null)ElementSelected(index);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;using(var captionBrush=new SolidBrush(Dark?Color.FromArgb(180,201,223):Color.FromArgb(65,84,108))){g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  if(!Compact){using(var f=UiFonts.Create(11,FontStyle.Bold))g.DrawString(Loc.T("NÁHĽAD ETIKETY"),f,captionBrush,20,12);
  g.DrawString(Loc.T("Kliknite na text alebo kód a presuňte ho myšou."),Font,captionBrush,20,38);
  g.DrawString(Loc.T("Rohy: veľkosť aj písmo. Hrany: šírka/výška. Esc: zrušiť."),Font,captionBrush,20,59);}
  if(Image==null){g.DrawString(Loc.T("Upravte údaje podľa hlásenia nižšie."),Font,captionBrush,20,97);return;}
  var r=LabelRectangle();if(r.IsEmpty)return;
  using(var shadow=new SolidBrush(Color.FromArgb(205,214,226)))g.FillRectangle(shadow,r.X+6,r.Y+6,r.Width,r.Height);
  g.FillRectangle(Brushes.White,r);DrawEditorReference(g,r);PaintArtwork(g,r);DrawSafetyZones(g,r);DrawCutContour(g,r);DrawVerticalStack(g,r);g.DrawRectangle(Pens.SlateGray,r.X-1,r.Y-1,r.Width+1,r.Height+1);
  var saved=g.Save();g.SetClip(Compact?ClientRectangle:new Rectangle(0,84,Width,Math.Max(0,Height-125)));
  DrawSelection(g,r);
  DrawGuides(g,r);
  if(marquee){
   var box=Rectangle.FromLTRB(Math.Min(marqueeStart.X,marqueeEnd.X),Math.Min(marqueeStart.Y,marqueeEnd.Y),
    Math.Max(marqueeStart.X,marqueeEnd.X),Math.Max(marqueeStart.Y,marqueeEnd.Y));
   using var fill=new SolidBrush(Color.FromArgb(36,StudioTheme.Accent));
   g.FillRectangle(fill,box);g.DrawRectangle(Pens.RoyalBlue,box);
  }
  DrawMeasurements(g,r);
  DrawImageCropHandles(g);g.Restore(saved);DrawRulers(g,r);
  if(!Compact)using(var f=UiFonts.Create(10,FontStyle.Regular))using(var fmt=new StringFormat{Alignment=StringAlignment.Center})g.DrawString(Caption,f,captionBrush,new RectangleF(10,Height-37,Width-20,32),fmt);}
 }
 void DrawGuides(Graphics g,Rectangle canvas){if(!dragging||handle>=0||snap==null||Settings==null)return;using(var pen=new Pen(Dark?Color.FromArgb(244,94,205):Color.FromArgb(177,22,135),1)){pen.DashStyle=DashStyle.Dash;DrawGuide(g,pen,canvas,snap.X);DrawGuide(g,pen,canvas,snap.Y);}}
 void DrawGuide(Graphics g,Pen pen,Rectangle canvas,AlignmentGuide guide){if(guide==null)return;float sx=(float)(canvas.Width/Settings.Width),sy=(float)(canvas.Height/Settings.Height);if(guide.Vertical){float x=canvas.X+(float)guide.Position*sx;g.DrawLine(pen,x,canvas.Y+(float)guide.Start*sy-8,x,canvas.Y+(float)guide.End*sy+8);}else{float y=canvas.Y+(float)guide.Position*sy;g.DrawLine(pen,canvas.X+(float)guide.Start*sx-8,y,canvas.X+(float)guide.End*sx+8,y);}}
 protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);if(IsCroppingImage)return;StopDrag();if(e.Button==MouseButtons.Left&&!OverRuler(e.Location)){int index=Hit(e.Location);if(Settings!=null&&Elements.Locked(Settings,index))return;if(index>=0&&TextEditRequested!=null)TextEditRequested(index);else if(IsStaticImage(index)&&ImageCropRequested!=null)ImageCropRequested(index);else if(!geometryReadOnly&&(index==-1||index<=-3)&&SymbolEditRequested!=null)SymbolEditRequested(index);}}
 protected virtual Keys CanvasModifiers=>ModifierKeys;
 int pendingPick=-2;
 Keys pickKeys;
 internal event Action<double,double> CopyDropped;
 internal event Action InteractionChanged;
 bool copying,axisHeld;
 VectorScene copyScene;
 double copyX,copyY;
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);
  ClearHover();
  if(ImageCropMouseDown(e)||SafetyMouseDown(e)||OverRuler(e.Location))return;
  if(e.Button==MouseButtons.Right&&Settings!=null){
   int target=Hit(e.Location);
   if(!Selection.Contains(target))SelectElement(target);
   Focus();return;
  }
  if(e.Button!=MouseButtons.Left||Settings==null||e.Y<(Compact?0:84)||e.Y>Height-(Compact?0:41))return;
  int h=HandleAt(e.Location);
  if(h<0){
   int hit=Hit(e.Location);
   pickKeys=CanvasModifiers&(Keys.Control|Keys.Shift);
   if(hit==-2){
    marquee=true;marqueeStart=marqueeEnd=e.Location;
    beforeMarquee=pickKeys!=Keys.None?new List<int>(Selection):new List<int>();
    if(pickKeys==Keys.None)SelectMany(Array.Empty<int>(),true);
    Capture=true;Focus();InteractionChanged?.Invoke();return;
   }
   if(pickKeys!=Keys.None){
    // A click toggles membership. Do not disturb the current group until
    // we know whether the pointer is starting a constrained drag or copy.
    mouseStart=e.Location;pendingPick=hit;Focus();Capture=true;
    return;
   }
   if(!Selection.Contains(hit))SelectElement(hit);
  }
  StartDrag(h,e.Location,false);
 }
 void StartDrag(int h,Point origin,bool duplicate){
  Focus();
  if(geometryReadOnly)return;
  foreach(int member in Selection)if(InVerticalStack(member)||Elements.Locked(Settings,member))return;
  var r=LabelRectangle();
  if(r.Width<=0||r.Height<=0)return;
  original=Element(SelectedIndex);
  if(original==null)return;
  CaptureDragOriginals();
  copying=duplicate;
  copyX=copyY=0;
  if(copying&&Scene!=null){
   copyScene=new VectorScene{Width=Scene.Width,Height=Scene.Height};
   foreach(var shape in Scene.Shapes)if(Selection.Contains(shape.Element))copyScene.Shapes.Add(shape.Copy());
  }
  dragging=true;handle=h;mouseStart=origin;
  scaleX=r.Width/(float)Settings.Width;scaleY=r.Height/(float)Settings.Height;
  snap=null;snapTargets.Clear();
  if(handle<0)BeginMove();
  movePending=dragMoved=false;
  DragStarted?.Invoke();
  Capture=true;
  InteractionChanged?.Invoke();
  Invalidate();
 }
 void ResolvePick(Point at,bool release){
  int hit=pendingPick;
  var threshold=SystemInformation.DragSize;
  if(Math.Abs(at.X-mouseStart.X)<threshold.Width/2&&Math.Abs(at.Y-mouseStart.Y)<threshold.Height/2){
   if(!release)return;
   pendingPick=-2;Capture=false;
   var next=new List<int>(Selection);
   foreach(int member in GroupIndices(hit))if(!next.Remove(member))next.Add(member);
   SelectMany(next,true);return;
  }
  pendingPick=-2;
  if(!Selection.Contains(hit))SelectElement(hit);
  StartDrag(-1,mouseStart,(pickKeys&Keys.Control)!=0);
  if(!dragging)Capture=false;
 }
 void CaptureDragOriginals(){
  groupOriginal.Clear();
  authoredDragOriginal.Clear();
  foreach(int member in Selection){
   var visible=Element(member);
   if(visible!=null)groupOriginal.Add(visible.Copy());
   var authored=ElementTransform.Get(Settings,member);
   if(authored!=null)authoredDragOriginal.Add(authored);
  }
 }
 static double Clamp(double value,double min,double max){return Math.Max(min,Math.Min(max,value));}
 ElementEdit Transform(double dx,double dy){var a=original.Copy();if(handle==8){var center=ElementTransform.Center(original);var first=CanvasPoint(mouseStart);var now=CanvasPoint(latestMouse);double startAngle=Math.Atan2(first.Y-center.Y,first.X-center.X),endAngle=Math.Atan2(now.Y-center.Y,now.X-center.X);a.Rotation=ElementTransform.SnapAngle(original.Rotation+(endAngle-startAngle)*180/Math.PI,(CanvasModifiers&Keys.Shift)!=0);return a;}if(handle>=0){var local=ElementTransform.Vector(dx,dy,-original.Rotation);dx=local.X;dy=local.Y;}bool west=handle==0||handle==6||handle==7,north=handle==0||handle==1||handle==2;
  if(handle<0){a.X=Clamp(a.X+dx,-500,500);a.Y=Clamp(a.Y+dy,-500,500);return a;}
  else {
   bool aspect=a.Index<=-3&&(Settings.Symbols[-3-a.Index].Matrix!=null||Settings.Symbols[-3-a.Index].Image!=null&&Settings.Symbols[-3-a.Index].Image.KeepAspect&&!Settings.Symbols[-3-a.Index].Image.FitFrame);bool corner=handle%2==0;double minW=original.Index==-1?Math.Max(1,Math.Ceiling(Engine.Modules(Settings)*25.4/Settings.Dpi*100)/100):1;
   double minH=a.Index<=-3&&Settings.Symbols[-3-a.Index].Shape!=null&&Settings.Symbols[-3-a.Index].Shape.IsLine?ShapeContent.MinimumLineThickness:1;
   if(corner){
    bool scaleFont=a.Index==-1||a.Index>=0&&NamedTextStyle.ForField(Settings,a.Index)==null&&
     !TextStyleRule.HasRules(Settings,a.Index);
    double factor=1+((west?-dx:dx)*a.Width+(north?-dy:dy)*a.Height)/(a.Width*a.Width+a.Height*a.Height);
    double min=Math.Max(minW/a.Width,minH/a.Height),max=Math.Min(500/a.Width,500/a.Height);
    if(scaleFont){min=Math.Max(min,4/a.Font);max=Math.Min(max,(a.Index==-1?72:144)/a.Font);}
    factor=Clamp(factor,min,max);a.Width*=factor;a.Height*=factor;
    if(scaleFont)a.Font*=factor;
   }
   else if(handle==3||handle==7)a.Width=Clamp(a.Width+(west?-dx:dx),minW,500);
   else a.Height=Clamp(a.Height+(north?-dy:dy),minH,500);
   if(aspect&&!corner){if(handle==3||handle==7)a.Height=a.Width*original.Height/original.Width;else a.Width=a.Height*original.Width/original.Height;}if(a.Index==-1){double extra=Engine.ExtraHeight(Settings,a.Width,a.Font);a.Height=Clamp(a.Height,extra+1,extra+500);}
   if(west)a.X=original.X+original.Width-a.Width;if(north)a.Y=original.Y+original.Height-a.Height;
  }
  if(handle>=0&&original.Rotation!=0){double cx=a.X+a.Width/2-(original.X+original.Width/2),cy=a.Y+a.Height/2-(original.Y+original.Height/2);var shift=ElementTransform.Vector(cx,cy,original.Rotation);a.X=original.X+original.Width/2+shift.X-a.Width/2;a.Y=original.Y+original.Height/2+shift.Y-a.Height/2;}
  a.X=Math.Round(Clamp(a.X,-500,500),2);a.Y=Math.Round(Clamp(a.Y,-500,500),2);a.Width=Math.Round(a.Width,2);a.Height=Math.Round(a.Height,2);a.Font=Math.Round(a.Font,2);return a;
 }
 // Mouse messages only replace a pending position. At most one edit is applied per UI frame.
 readonly List<RectangleF> gapTargets=new();
 GapMeasure horizontalGaps,verticalGaps;
 bool lockX,lockY;
 void BeginMove(){
  bypassedSnap=BypassSnapping;
  axisHeld=(CanvasModifiers&Keys.Shift)!=0;
  gapTargets.Clear();
  safetySnapBounds=Settings.Safety?.SnapBounds(Settings);
  groupBounds=ElementTransform.Bounds(original);
  foreach(var member in groupOriginal)groupBounds=RectangleF.Union(groupBounds,ElementTransform.Bounds(member));
  foreach(int index in Elements.Indices(Settings)){
   if(HiddenElements.Contains(index)||(!copying&&Selection.Contains(index)))continue;
   var target=Element(index);
   if(target==null)continue;
   // A dragged copy can align with its own source.
   if(copying&&target.Index==original.Index)target.Index=int.MinValue;
   snapTargets.Add(target);
   gapTargets.Add(ElementTransform.Bounds(target));
  }
 }
 protected virtual bool BypassSnapping {get{return (CanvasModifiers&Keys.Alt)!=0;}}
 void FlushDragMove(){
  if(!dragging||Settings==null){dragFrame.Stop();return;}
  bool moving=handle<0;
  bool bypass=BypassSnapping;
  bool shift=(CanvasModifiers&Keys.Shift)!=0;
  if(!moving)dragFrame.Stop();
  if(!movePending&&(!moving||shift==axisHeld&&(!SnapToGuides||bypass==bypassedSnap)))return;
  axisHeld=shift;
  if(!dragMoved&&!movePending)return;
  movePending=false;
  bypassedSnap=bypass;
  double dx=(latestMouse.X-mouseStart.X)/scaleX,dy=(latestMouse.Y-mouseStart.Y)/scaleY;
  lockX=lockY=false;
  if(moving&&shift){
   if(Math.Abs(dx)>=Math.Abs(dy)){dy=0;lockY=true;}
   else{dx=0;lockX=true;}
  }
  var edit=Transform(dx,dy);
  if(moving)edit=AlignMove(edit,SnapToGuides&&!bypass);
  if(copying){copyX=edit.X-original.X;copyY=edit.Y-original.Y;}
  else if(ElementEdited!=null){
   ElementEdited(edit);
   if(moving&&groupOriginal.Count>1)foreach(var member in groupOriginal){
    if(member.Index==edit.Index)continue;
    var moved=member.Copy();
    moved.X+=edit.X-original.X;
    moved.Y+=edit.Y-original.Y;
    ElementEdited(moved);
   }
  }
  Invalidate();
 }
 ElementEdit AlignMove(ElementEdit edit,bool apply){
  double minX=-500-original.X,maxX=500-original.X,minY=-500-original.Y,maxY=500-original.Y;
  foreach(var member in groupOriginal){
   minX=Math.Max(minX,-500-member.X);maxX=Math.Min(maxX,500-member.X);
   minY=Math.Max(minY,-500-member.Y);maxY=Math.Min(maxY,500-member.Y);
  }
  edit.X=original.X+Clamp(edit.X-original.X,minX,maxX);
  edit.Y=original.Y+Clamp(edit.Y-original.Y,minY,maxY);
  var moving=edit;
  if(groupOriginal.Count>1)moving=new ElementEdit{Index=edit.Index,
   X=groupBounds.X+(edit.X-original.X),Y=groupBounds.Y+(edit.Y-original.Y),Width=groupBounds.Width,Height=groupBounds.Height};
  double rawX=edit.X-original.X,rawY=edit.Y-original.Y;
  bool Allowed(bool axisX,double correction)=>axisX?
   !lockX&&rawX+correction>=minX&&rawX+correction<=maxX:
   !lockY&&rawY+correction>=minY&&rawY+correction<=maxY;
  snap=SmartGuides.CalculateSnap(moving,snapTargets,Settings.Width,Settings.Height,scaleX,scaleY,apply,SmartGuides.TolerancePixels*DeviceDpi/96d,
   Allowed,safetySnapBounds);
  if(apply){
   var frame=ElementTransform.Bounds(moving);
   void TryGap(bool horizontal){
    double limit=SmartGuides.TolerancePixels*DeviceDpi/96d/(horizontal?scaleX:scaleY);
    var gap=SpacingGuides.Measure(frame,gapTargets,horizontal,limit);
    if(!gap.Equal||!Allowed(horizontal,gap.Correction))return;
    var alignment=horizontal?snap.X:snap.Y;
    double shift=horizontal?snap.Element.X-moving.X:snap.Element.Y-moving.Y;
    if(alignment!=null&&Math.Abs(shift)<=Math.Abs(gap.Correction)+.0001)return;
    if(horizontal){snap.Element.X=moving.X+gap.Correction;snap.X=null;}
    else{snap.Element.Y=moving.Y+gap.Correction;snap.Y=null;}
   }
   TryGap(true);TryGap(false);
  }
  double nextX=edit.X+(snap.Element.X-moving.X)-original.X,nextY=edit.Y+(snap.Element.Y-moving.Y)-original.Y;
  double boundedX=Clamp(nextX,minX,maxX),boundedY=Clamp(nextY,minY,maxY);
  if(Math.Abs(nextX-boundedX)>1e-8)snap.X=null;
  if(Math.Abs(nextY-boundedY)>1e-8)snap.Y=null;
  if(groupOriginal.Count==1&&nextX==boundedX&&nextY==boundedY)edit=snap.Element;
  else{edit.X=original.X+boundedX;edit.Y=original.Y+boundedY;}
  snap.Element=edit;
  dragBounds=groupBounds;
  dragBounds.Offset((float)(edit.X-original.X),(float)(edit.Y-original.Y));
  horizontalGaps=SpacingGuides.Measure(dragBounds,gapTargets,true);
  verticalGaps=SpacingGuides.Measure(dragBounds,gapTargets,false);
  return edit;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  if(ImageCropMouseMove(e)||SafetyMouseMove(e))return;
  if(marquee){marqueeEnd=e.Location;Invalidate();return;}
  if(pendingPick!=-2){ResolvePick(e.Location,false);if(!dragging)return;}
  if(dragging&&Settings!=null){
   dragMoved|=e.Location!=mouseStart;
   if(!dragMoved)return;
   latestMouse=e.Location;movePending=true;
   if(!dragFrame.Enabled)dragFrame.Start();
   return;
  }
  if(OverRuler(e.Location)||Settings==null){ClearHover();Cursor=Cursors.Default;return;}
  int h=HandleAt(e.Location);
  int hit=h<0?Hit(e.Location):-2;
  SetHover(hit);
  Cursor=h==8?Cursors.Hand:h>=0?ResizeCursor(h):hit!=-2&&!geometryReadOnly&&
   !Elements.Locked(Settings,hit)&&!InVerticalStack(hit)?Cursors.SizeAll:Cursors.Default;
 }
 protected override void OnMouseLeave(EventArgs e){ClearHover();base.OnMouseLeave(e);}
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);
  if(ImageCropMouseUp(e)||SafetyMouseUp(e)||e.Button!=MouseButtons.Left)return;
  if(marquee){marqueeEnd=e.Location;FinishMarquee();return;}
  if(pendingPick!=-2)ResolvePick(e.Location,true);
  if(!dragging)return;
  if(dragMoved||movePending||e.Location!=mouseStart){latestMouse=e.Location;movePending=true;}
  bool drop=copying;
  StopDrag();
  if(drop&&(Math.Abs(copyX)>.0001||Math.Abs(copyY)>.0001))CopyDropped?.Invoke(copyX,copyY);
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(Capture)return;
  pendingPick=-2;
  if(imageCrop!=null)imageCrop.Drag=null;
  if(zoneStart.HasValue)CancelSafetyZone();
  if(marquee)FinishMarquee();
  if(dragging)StopDrag();
 }
 protected override void OnResize(EventArgs e){StopDrag();base.OnResize(e);Invalidate();}
 void StopDrag(){StopDrag(true,true);}
 void StopDrag(bool flush,bool notify){
  if(endingDrag)return;
  endingDrag=true;
  try{
   bool edited=dragging&&!copying;
   if(flush)FlushDragMove();
   dragFrame.Stop();movePending=false;dragging=false;copying=false;
   copyScene?.Dispose();copyScene=null;
   pendingPick=-2;
   snap=null;snapTargets.Clear();gapTargets.Clear();Capture=false;Cursor=Cursors.Default;Invalidate();
   if(edited&&notify)EditFinished?.Invoke();
  }finally{endingDrag=false;}
  InteractionChanged?.Invoke();
 }
 internal bool CancelCanvasAction(){
  if(ImageCropKey(Keys.Escape)||CancelSafetyZone())return true;
  if(pendingPick!=-2){pendingPick=-2;Capture=false;return true;}
  if(marquee){marquee=false;Capture=false;SelectMany(beforeMarquee,true);return true;}
  if(!dragging)return false;
  if(copying){StopDrag(false,false);return true;}
  Restoring=true;
  try{
   StopDrag(false,false);
   foreach(var saved in authoredDragOriginal)ElementEdited?.Invoke(saved);
  }finally{Restoring=false;}
  EditFinished?.Invoke();return true;
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
  if(keyData==Keys.Escape&&CancelCanvasAction())return true;
  if(ImageCropKey(keyData))return true;
  if(dragging&&handle<0&&(keyData&Keys.KeyCode)==Keys.Menu)return true;
  return base.ProcessCmdKey(ref msg,keyData);
 }
 protected override void Dispose(bool disposing){if(disposing){copyScene?.Dispose();imageCrop?.Dispose();imageCrop=null;dragFrame.Dispose();if(Image!=null)Image.Dispose();if(Scene!=null)Scene.Dispose();editorReferenceBitmap?.Dispose();}base.Dispose(disposing);}
}
}
