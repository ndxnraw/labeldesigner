using System;
using System.Collections.Generic;
using System.Drawing;

namespace EanEtikety;

// Coordinates refer to the outside of the visible, rotated frames in mm.
// Neighbours have to share a row or column with the moving frame.
public readonly record struct GapSpan(double From,double To,double Cross) {
 public double Length=>To-From;
}
public readonly record struct GapMeasure(GapSpan First,GapSpan Second,bool Equal,double Correction);

public static class SpacingGuides {
 const double Epsilon=.0001;
 public static GapMeasure Measure(RectangleF frame,IReadOnlyList<RectangleF> targets,bool horizontal,
      double tolerance=0){
  double Near(RectangleF r)=>horizontal?r.Left:r.Top;
  double Far(RectangleF r)=>horizontal?r.Right:r.Bottom;
  double Low(RectangleF r)=>horizontal?r.Top:r.Left;
  double High(RectangleF r)=>horizontal?r.Bottom:r.Right;
  double Cross(RectangleF a,RectangleF b)=>(Math.Max(Low(a),Low(b))+Math.Min(High(a),High(b)))/2;
  int Neighbour(RectangleF origin,bool before){
   int best=-1;
   double distance=double.MaxValue;
   for(int i=0;i<targets.Count;i++){
    var t=targets[i];
    if(Math.Min(High(t),High(origin))-Math.Max(Low(t),Low(origin))<=Epsilon)continue;
    double gap=before?Near(origin)-Far(t):Near(t)-Far(origin);
    if(gap < -Epsilon||gap>=distance)continue;
    distance=gap;
    best=i;
   }
   return best;
  }
  GapSpan Between(RectangleF a,RectangleF b)=>new(Far(a),Near(b),Cross(a,b));
  int left=Neighbour(frame,true),right=Neighbour(frame,false);
  var first=left>=0?Between(targets[left],frame):default;
  var second=right>=0?Between(frame,targets[right]):default;
  var result=new GapMeasure(first,second,false,0);
  double closest=tolerance+Epsilon;
  void Consider(GapSpan a,GapSpan b,double shift){
   if(Math.Abs(shift)>=closest||Math.Max(a.Length,b.Length)<=Epsilon)return;
   if(left>=0&&first.Length+shift < -Epsilon||right>=0&&second.Length-shift < -Epsilon)return;
   closest=Math.Abs(shift);
   result=new(a,b,true,shift);
  }
  // Between two neighbours, or extending an existing sequence on either side.
  if(left>=0&&right>=0)Consider(first,second,(second.Length-first.Length)/2);
  if(left>=0){
   int previous=Neighbour(targets[left],true);
   if(previous>=0){
    var other=Between(targets[previous],targets[left]);
    if(other.Length>Epsilon)Consider(other,first,other.Length-first.Length);
   }
  }
  if(right>=0){
   int next=Neighbour(targets[right],false);
   if(next>=0){
    var other=Between(targets[right],targets[next]);
    if(other.Length>Epsilon)Consider(second,other,second.Length-other.Length);
   }
  }
  return result;
 }
}
