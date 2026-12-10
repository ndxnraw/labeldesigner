using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Wpf=System.Windows;

namespace EanEtikety {
 internal static class FontLineLayout {
  internal static IReadOnlyList<int> LineStarts(TextItem text){
   bool rich=text.Styles.Count>0;
   string value=rich?text.Text:text.Text.Replace("\r\n","\n").Replace('\r','\n');
   int[] offsets=StringInfo.ParseCombiningCharacters(value).Where(offset=>!char.IsWhiteSpace(value,offset)&&
    CharUnicodeInfo.GetUnicodeCategory(value,offset) is not (UnicodeCategory.Control or UnicodeCategory.Format)).ToArray();
   if(offsets.Length<2)return Array.Empty<int>();
   double size=text.MinimumFitSize>0?FixedTextLayout.Resolve(text,out _):text.Size;
   var breaks=new List<int>();
   if(rich){
    var layout=RichFieldLayout.Format(text,size,text.Width);
    int start=0,last=offsets.Length-1;
    double Top(int index){
     WorkContext.Check();
     int offset=offsets[index];
     int length=StringInfo.GetNextTextElementLength(value,offset);
     return layout.BuildHighlightGeometry(new Wpf.Point(),offset,length)?.Bounds.Top??0;
    }
    double bottom=Top(last);
    while(start<last){
     double top=Top(start);
     if(Math.Abs(top-bottom)<.01)break;
     int low=start+1,high=last;
     while(low<high){
      int middle=low+(high-low)/2;
      if(Math.Abs(Top(middle)-top)<.01)low=middle+1;
      else high=middle;
     }
     start=low;
     breaks.Add(offsets[start]);
    }
    return breaks;
   }
   using var bitmap=new Bitmap(1,1);
   using var graphics=Graphics.FromImage(bitmap);
   graphics.PageUnit=GraphicsUnit.Millimeter;
   using var family=VectorArt.Family(text.FontName);
   using var font=new Font(family,(float)size,VectorArt.Style(family,text.Bold));
   using var format=new StringFormat(StringFormat.GenericTypographic){Trimming=StringTrimming.None};
   format.FormatFlags|=StringFormatFlags.NoClip;
   var bounds=new RectangleF(0,0,(float)text.Width,100000);
   graphics.MeasureString(value,font,bounds.Size,format,out _,out int lines);
   if(lines<=1)return breaks;
   float? lastTop=null;
   // GDI+ accepts up to 32 measured character ranges at a time.
   foreach(var chunk in offsets.Chunk(32)){
    WorkContext.Check();
    format.SetMeasurableCharacterRanges(Array.ConvertAll(chunk,offset=>new CharacterRange(
     offset,StringInfo.GetNextTextElementLength(value,offset))));
    var ranges=graphics.MeasureCharacterRanges(value,font,bounds,format);
    try{
     for(int i=0;i<ranges.Length;i++){
      if(ranges[i].IsEmpty(graphics))continue;
      float top=ranges[i].GetBounds(graphics).Top;
      if(lastTop.HasValue&&Math.Abs(top-lastTop.Value)>.01f)breaks.Add(chunk[i]);
      lastTop=top;
     }
    }finally{foreach(var range in ranges)range.Dispose();}
   }
   return breaks;
  }
 }
}
