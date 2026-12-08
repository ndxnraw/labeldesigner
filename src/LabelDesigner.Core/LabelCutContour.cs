using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace EanEtikety {
 public enum LabelCutShape { Circle, Oval, RoundedRectangle }

 public sealed class LabelCutContour {
  const double ChordTolerance=.002;
  const double ClearanceTolerance=.003;

  public LabelCutShape Shape;
  public double CornerRadius=3, SafeInset;

  public LabelCutContour Copy()=>(LabelCutContour)MemberwiseClone();

  public void Validate(){
   if(!Enum.IsDefined(Shape)||!(CornerRadius>=0&&CornerRadius<=250)||!(SafeInset>=0&&SafeInset<=250))
    throw new InvalidDataException(Loc.T("Neplatné nastavenie tvaru výseku."));
  }

  public PointF[] Outline(LabelSettings label,bool safe=false){
   var bounds=CutBounds(label);
   double inset=safe?SafeInset:0;
   if(!HasInterior(bounds,inset))return Array.Empty<PointF>();
   if(Shape==LabelCutShape.Oval)
    return inset==0?Ellipse(bounds):InsetOval(bounds,inset);

   var inner=Inset(bounds,inset);
   return Shape==LabelCutShape.Circle?Ellipse(inner):RoundedRectangle(inner,Math.Max(0,Radius(bounds)-inset));
  }

  internal void Inspect(LabelSettings label,List<LabelIssue> result){
   var bounds=CutBounds(label);
   if(bounds.IsEmpty)return;
   bool hasSafety=SafeInset>0;
   bool hasSafeArea=HasInterior(bounds,SafeInset);
   if(hasSafety&&!hasSafeArea)result.Add(new LabelIssue{Message=Loc.T("Bezpečný odstup zaberá celý výsek.")});

   var edges=Shape==LabelCutShape.Oval?EllipseEdges(bounds):null;
   double radius=Radius(bounds);
   foreach(int index in Elements.Indices(label)){
    WorkContext.Check();
    if(index>=0&&string.IsNullOrWhiteSpace(label.Texts[index].Text))continue;
    var element=ElementTransform.Get(label,index);
    if(element==null)continue;
    // A convex contour contains the entire rotated frame when it contains all four corners.
    double clearance=double.PositiveInfinity;
    foreach(var point in ElementTransform.Corners(element)){
     double atPoint=edges==null?RoundedClearance(bounds,radius,point):EllipseClearance(edges,point);
     clearance=Math.Min(clearance,atPoint);
    }
    string message=clearance< -ClearanceTolerance?"{0} presahuje obrys výseku.":
     hasSafety&&hasSafeArea&&clearance<SafeInset-ClearanceTolerance?"{0} zasahuje do bezpečného odstupu od výseku.":null;
    if(message==null)continue;
    int source=Elements.SourceIndex(label,index);
    string name=index>=-1?QuickPrint.Name(label,source):label.Symbols[-3-index].Name+" "+(-2-source);
    result.Add(new LabelIssue{Element=index,Message=string.Format(Loc.T(message),name)});
   }
  }

  RectangleF CutBounds(LabelSettings label){
   if(!(label.Width>0&&label.Width<=500&&label.Height>0&&label.Height<=500))return RectangleF.Empty;
   if(Shape!=LabelCutShape.Circle)return new RectangleF(0,0,(float)label.Width,(float)label.Height);
   double diameter=Math.Min(label.Width,label.Height);
   return new RectangleF((float)((label.Width-diameter)/2),(float)((label.Height-diameter)/2),(float)diameter,(float)diameter);
  }

  static bool HasInterior(RectangleF bounds,double inset)=>inset*2<Math.Min(bounds.Width,bounds.Height);

  double Radius(RectangleF bounds)=>Math.Min(Math.Min(bounds.Width,bounds.Height)/2d,
   Shape==LabelCutShape.Circle?bounds.Width/2d:CornerRadius);

  static RectangleF Inset(RectangleF bounds,double inset){
   bounds.Inflate(-(float)inset,-(float)inset);
   return bounds;
  }

  static PointF[] Rectangle(RectangleF bounds)=>new[]{new PointF(bounds.Left,bounds.Top),new PointF(bounds.Right,bounds.Top),
   new PointF(bounds.Right,bounds.Bottom),new PointF(bounds.Left,bounds.Bottom)};

  // The maximum second derivative of an ellipse parameterization is its larger radius.
  static int QuarterSteps(double radius)=>Math.Max(2,(int)Math.Ceiling((Math.PI/2)/Math.Sqrt(8*ChordTolerance/radius)));

  static PointF[] Ellipse(RectangleF bounds){
   double a=bounds.Width/2d,b=bounds.Height/2d;
   var points=new PointF[QuarterSteps(Math.Max(a,b))*4];
   for(int index=0;index<points.Length;index++){
    double angle=index*(Math.PI*2/points.Length);
    points[index]=new PointF((float)(bounds.Left+a+a*Math.Cos(angle)),(float)(bounds.Top+b+b*Math.Sin(angle)));
   }
   return points;
  }

  static PointF[] RoundedRectangle(RectangleF bounds,double radius){
   if(radius<=0)return Rectangle(bounds);
   int steps=QuarterSteps(radius);
   var points=new PointF[(steps+1)*4];
   for(int corner=0;corner<4;corner++){
    double x=corner is 0 or 3?bounds.Right-radius:bounds.Left+radius;
    double y=corner<2?bounds.Bottom-radius:bounds.Top+radius;
    for(int step=0;step<=steps;step++){
     double angle=(corner+(double)step/steps)*(Math.PI/2);
     points[corner*(steps+1)+step]=new PointF((float)(x+radius*Math.Cos(angle)),(float)(y+radius*Math.Sin(angle)));
    }
   }
   return points;
  }

  static double RoundedClearance(RectangleF bounds,double radius,PointF point){
   double a=bounds.Width/2d,b=bounds.Height/2d;
   double x=Math.Abs(point.X-(bounds.Left+a))-(a-radius);
   double y=Math.Abs(point.Y-(bounds.Top+b))-(b-radius);
   return radius-double.Hypot(Math.Max(0,x),Math.Max(0,y))-Math.Min(Math.Max(x,y),0);
  }

  readonly record struct HalfPlane(double NormalX,double NormalY,double Limit){
   internal double Clearance(PointF point)=>NormalX*point.X+NormalY*point.Y-Limit;
  }

  // Successive records normally have the same dimensions. Keep one immutable set per worker.
  sealed record OvalEdges(RectangleF Bounds,HalfPlane[] Edges);
  [ThreadStatic] static OvalEdges lastOval;

  static HalfPlane[] EllipseEdges(RectangleF bounds){
   if(lastOval?.Bounds==bounds)return lastOval.Edges;
   var points=Ellipse(bounds);
   var edges=new HalfPlane[points.Length];
   double a=bounds.Width/2d,b=bounds.Height/2d;
   for(int index=0;index<points.Length;index++){
    var point=points[index];
    var next=points[(index+1)%points.Length];
    double x=(double)point.Y-next.Y,y=(double)next.X-point.X;
    double length=double.Hypot(x,y);
    x/=length;y/=length;
    double tangent=x*(bounds.Left+a)+y*(bounds.Top+b)-double.Hypot(x*a,y*b);
    edges[index]=new HalfPlane(x,y,tangent);
   }
   lastOval=new OvalEdges(bounds,edges);
   return edges;
  }

  static double EllipseClearance(HalfPlane[] edges,PointF point){
   double minimum=double.PositiveInfinity;
   foreach(var edge in edges)minimum=Math.Min(minimum,edge.Clearance(point));
   return minimum;
  }

  static PointF[] InsetOval(RectangleF bounds,double inset){
   // Move the sampled tangent half-planes inward by the requested distance.
   // Merely shrinking the semiaxes would not follow the oval's normals.
   var polygon=new List<PointF>(Rectangle(Inset(bounds,inset)));
   var clipped=new List<PointF>();
   foreach(var edge in EllipseEdges(bounds)){
    if(polygon.Count==0)return Array.Empty<PointF>();
    clipped.Clear();
    PointF previous=polygon[^1];
    double before=edge.Clearance(previous)-inset;
    foreach(var point in polygon){
     double after=edge.Clearance(point)-inset;
     if((before<0)!=(after<0)){
      double fraction=before/(before-after);
      clipped.Add(new PointF((float)(previous.X+(point.X-previous.X)*fraction),
       (float)(previous.Y+(point.Y-previous.Y)*fraction)));
     }
     if(after>=0)clipped.Add(point);
     previous=point;
     before=after;
    }
    (polygon,clipped)=(clipped,polygon);
   }
   return polygon.Count>=3?polygon.ToArray():Array.Empty<PointF>();
  }
 }
}
