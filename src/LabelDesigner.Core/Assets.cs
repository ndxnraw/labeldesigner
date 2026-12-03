using System;using System.IO;using System.Xml;using System.Text;using System.Text.RegularExpressions;using System.Globalization;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.Collections.Generic;using ZXing;using ZXing.Common;
namespace EanEtikety {
public static class Assets {
 public const int MaxBytes=8000000,MaxPixels=16000000;
 public static ImageContent Import(string file){
  if(!string.Equals(Path.GetExtension(file),".svg",StringComparison.OrdinalIgnoreCase)){
   using var stream=File.OpenRead(file);
   return ImportRaster(stream);
  }
  if(new FileInfo(file).Length>MaxBytes)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));
  byte[] data=File.ReadAllBytes(file);
  using var scene=SafeSvg.Read(Encoding.UTF8.GetString(data));
  var image=new ImageContent{
   Mime="image/svg+xml",Data=Convert.ToBase64String(data),
   PixelWidth=(int)Math.Ceiling(scene.Width),PixelHeight=(int)Math.Ceiling(scene.Height)
  };
  Validate(image);
  return image;
 }
 public static ImageContent ImportRaster(Stream encoded){
  if(encoded.Length>MaxBytes)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));
  using var source=Image.FromStream(encoded,true,true);
  return ImportRaster(source);
 }
 public static ImageContent ImportRaster(Image source){
  if((long)source.Width*source.Height>MaxPixels)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));
  using var png=new MemoryStream();
  source.Save(png,ImageFormat.Png);
  if(png.Length>MaxBytes)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));
  var image=new ImageContent{
   Mime="image/png",Data=Convert.ToBase64String(png.ToArray()),PixelWidth=source.Width,PixelHeight=source.Height
  };
  Validate(image);
  return image;
 }
 public static void Validate(ImageContent image){if(image.Data==null||image.Data.Length>MaxBytes*4/3+8)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));if(image.CropWidth<=0||image.CropHeight<=0||image.CropX<0||image.CropY<0||image.CropX+image.CropWidth>1.00001||image.CropY+image.CropHeight>1.00001||double.IsNaN(image.CropX+image.CropY+image.CropWidth+image.CropHeight))throw new InvalidDataException(Loc.T("Neplatný výrez"));byte[] bytes=Convert.FromBase64String(image.Data);if(image.Mime=="image/svg+xml"){using(var s=SafeSvg.Read(Encoding.UTF8.GetString(bytes))){}return;}if(image.Mime!="image/png"&&image.Mime!="image/jpeg")throw new InvalidDataException(Loc.T("Nepodporovaný obrázok"));using(var stream=new MemoryStream(bytes))using(var b=Image.FromStream(stream,true,true))if((long)b.Width*b.Height>MaxPixels)throw new InvalidDataException(Loc.T("Obrázok je príliš veľký"));}
 public static BitMatrix Matrix(MatrixContent code){if(code==null||code.Data==null||code.Data.Length==0||code.Data.Length>2000)throw new InvalidDataException(Loc.T("Neplatné údaje kódu"));if(!BarcodeCatalog.MatrixSupported(code.Type))throw new InvalidDataException(Loc.T("Nepodporovaný typ kódu"));bool gs1=code.Type.StartsWith("GS1 ",StringComparison.Ordinal);string type=gs1?code.Type.Substring(4):code.Type,data=gs1?Gs1.Payload(Gs1.Parse(code.Data),2000):code.Data;if(gs1&&type=="QR"&&ZXing.QrCode.Internal.Encoder.chooseMode(data)==ZXing.QrCode.Internal.Mode.ALPHANUMERIC)data=data.Replace("%","%%");var hints=new Dictionary<EncodeHintType,object>{{EncodeHintType.CHARACTER_SET,gs1?"ISO-8859-1":"UTF-8"},{EncodeHintType.MARGIN,type=="QR"?4:type=="Aztec"||type=="PDF417"?2:1}};if(gs1){hints[EncodeHintType.GS1_FORMAT]=true;hints[EncodeHintType.DISABLE_ECI]=true;}if(type=="Data Matrix"){hints[EncodeHintType.DATA_MATRIX_SHAPE]=ZXing.Datamatrix.Encoder.SymbolShapeHint.FORCE_SQUARE;hints[EncodeHintType.DATA_MATRIX_COMPACT]=true;}BarcodeFormat format=type=="QR"?BarcodeFormat.QR_CODE:type=="Data Matrix"?BarcodeFormat.DATA_MATRIX:type=="Aztec"?BarcodeFormat.AZTEC:BarcodeFormat.PDF_417;return new MultiFormatWriter().encode(data,format,0,0,hints);}
 public static void Add(VectorScene scene,SymbolItem symbol,int index,double dpi){Add(scene,symbol,index,dpi,false);}
 internal static void Add(VectorScene scene,SymbolItem symbol,int index,double dpi,bool inspectCodes){RectangleF box=new RectangleF((float)symbol.X,(float)symbol.Y,(float)symbol.Width,(float)symbol.Height);
  if(symbol.Matrix!=null){var matrix=Matrix(symbol.Matrix);double step=Math.Floor(Math.Min(symbol.Width/matrix.Width,symbol.Height/matrix.Height)*dpi/25.4)*25.4/dpi;if(step<=0)throw new InvalidDataException(Loc.T("Kód je pre zvolené rozlíšenie príliš úzky."));var path=new GraphicsPath();float left=(float)(symbol.X+(symbol.Width-step*matrix.Width)/2),top=(float)(symbol.Y+(symbol.Height-step*matrix.Height)/2);for(int y=0;y<matrix.Height;y++)for(int x=0;x<matrix.Width;x++)if(matrix[x,y])path.AddRectangle(new RectangleF(left+(float)(x*step),top+(float)(y*step),(float)step,(float)step));var mark=new ArtShape{Path=path,Clip=box,Element=index,Bars=true};
   scene.Shapes.Add(mark);
   if(inspectCodes&&BarcodeMark.MatrixSupported(symbol.Matrix.Type)){
    string type=symbol.Matrix.Type;
    bool gs1=type.StartsWith("GS1 ",StringComparison.Ordinal);
    var ink=matrix.getEnclosingRectangle();
    mark.Barcode=new BarcodeMark{
     Matrix=true,Gs1=gs1,Name=type,Format=type.EndsWith("QR",StringComparison.Ordinal)?BarcodeFormat.QR_CODE:BarcodeFormat.DATA_MATRIX,
     Expected=gs1?Gs1.Payload(Gs1.Parse(symbol.Matrix.Data),2000):symbol.Matrix.Data,
     StepX=step,StepY=step,Data=new RectangleF(left+(float)(ink[0]*step),top+(float)(ink[1]*step),(float)(ink[2]*step),(float)(ink[3]*step)),
     Footprint=new RectangleF(left,top,(float)(matrix.Width*step),(float)(matrix.Height*step))
    };
   }
   return;}
  var image=symbol.Image;
  if(image.Mime=="image/svg+xml"){
   using(var imported=SafeSvg.Read(Encoding.UTF8.GetString(Convert.FromBase64String(image.Data)))){
    var placement=ImagePlacement(symbol,box,image,imported.Width,imported.Height);
    using(var transform=new Matrix((float)(placement.Full.Width/imported.Width),0,0,(float)(placement.Full.Height/imported.Height),placement.Full.X,placement.Full.Y)){
     foreach(var sh in imported.Shapes){
      var copy=sh.Copy();copy.Path.Transform(transform);copy.Clip=placement.Clip;copy.Element=index;scene.Shapes.Add(copy);
     }
    }
   }
  }else{
   using(var stream=new MemoryStream(Convert.FromBase64String(image.Data)))
   using(var original=Image.FromStream(stream)){
    var placement=ImagePlacement(symbol,box,image,original.Width,original.Height);
    var path=new GraphicsPath();
    try{
     path.AddRectangle(placement.Full);
     scene.Shapes.Add(new ArtShape{Path=path,Clip=placement.Clip,Element=index,Bitmap=new Bitmap(original),ImageBounds=placement.Full});
    }catch{path.Dispose();throw;}
   }
  }
 }
 public static (RectangleF Clip,RectangleF Full) ImagePlacement(SymbolItem symbol,RectangleF frame,ImageContent image,double pixelsWide,double pixelsHigh){
  double width=symbol.Width,height=symbol.Height,x=symbol.X,y=symbol.Y;
  if(image.FitFrame){
   double cropWidth=pixelsWide*image.CropWidth,cropHeight=pixelsHigh*image.CropHeight;
   double scale=Math.Min(width/cropWidth,height/cropHeight);
   width=cropWidth*scale;height=cropHeight*scale;
   x+=(symbol.Width-width)/2;y+=(symbol.Height-height)/2;
  }
  var clip=image.FitFrame?new RectangleF((float)x,(float)y,(float)width,(float)height):frame;
  width/=image.CropWidth;height/=image.CropHeight;
  var full=new RectangleF((float)(x-image.CropX*width),(float)(y-image.CropY*height),(float)width,(float)height);
  return (clip,full);
 }
 internal static double ImageDpi(SymbolItem symbol){
  var image=symbol.Image;
  double horizontal=image.PixelWidth*image.CropWidth/symbol.Width,vertical=image.PixelHeight*image.CropHeight/symbol.Height;
  return 25.4*(image.FitFrame?Math.Max(horizontal,vertical):Math.Min(horizontal,vertical));
 }
}
// Strict, offline SVG subset. Unknown constructs are rejected instead of producing an incomplete logo.
public static class SafeSvg {
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 static double Num(string s,double fallback){if(string.IsNullOrWhiteSpace(s))return fallback;double v;if(!double.TryParse(s,NumberStyles.Float,Inv,out v)||double.IsNaN(v)||double.IsInfinity(v)||Math.Abs(v)>100000)throw new InvalidDataException(Loc.T("Neplatná hodnota SVG"));return v;}
 static double A(XmlElement e,string key,double fallback){return Num(e.GetAttribute(key),fallback);}
 static float F(XmlElement e,string key,float fallback){return (float)A(e,key,fallback);}
 static float[] Numbers(string data){var values=new List<float>();foreach(Match m in Regex.Matches(data,@"[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?"))values.Add((float)Num(m.Value,0));return values.ToArray();}
 public static VectorScene Read(string source){if(source.Length>2000000)throw new InvalidDataException(Loc.T("SVG je príliš veľké"));var xml=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(new StringReader(source),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2000000}))xml.Load(reader);var root=xml.DocumentElement;if(root==null||root.LocalName!="svg")throw new InvalidDataException(Loc.T("Neplatné SVG"));float[] view=Numbers(root.GetAttribute("viewBox"));double w=view.Length==4?view[2]:A(root,"width",100),h=view.Length==4?view[3]:A(root,"height",100);if(w<=0||h<=0||w>100000||h>100000)throw new InvalidDataException(Loc.T("Neplatné rozmery SVG"));var scene=new VectorScene{Width=w,Height=h};try{using(var transform=new Matrix()){if(view.Length==4)transform.Translate(-view[0],-view[1]);Visit(root,scene,transform,Color.Black,Color.Transparent,1,1,0);}return scene;}catch{scene.Dispose();throw;}}
 static Color Paint(string value,Color fallback){if(value=="")return fallback;if(value=="none")return Color.Transparent;if(value.StartsWith("rgb(")){var n=Numbers(value);if(n.Length==3)return Color.FromArgb((int)n[0],(int)n[1],(int)n[2]);}try{return ColorTranslator.FromHtml(value);}catch{throw new InvalidDataException(Loc.T("Nepodporovaná farba SVG"));}}
 static Matrix Transform(string value){var m=new Matrix();if(value=="")return m;int end=0;foreach(Match match in Regex.Matches(value,@"(matrix|translate|scale|rotate|skewX|skewY)\s*\(([^)]*)\)")){if(value.Substring(end,match.Index-end).Trim(' ', ',', '\t', '\n','\r').Length>0)throw new InvalidDataException(Loc.T("Neplatná transformácia SVG"));end=match.Index+match.Length;float[] n=Numbers(match.Groups[2].Value);using(var t=new Matrix()){switch(match.Groups[1].Value){case "matrix":if(n.Length!=6)throw new InvalidDataException();using(var raw=new Matrix(n[0],n[1],n[2],n[3],n[4],n[5]))t.Multiply(raw);break;case "translate":if(n.Length<1||n.Length>2)throw new InvalidDataException();t.Translate(n[0],n.Length==1?0:n[1]);break;case "scale":if(n.Length<1||n.Length>2)throw new InvalidDataException();t.Scale(n[0],n.Length==1?n[0]:n[1]);break;case "rotate":if(n.Length!=1&&n.Length!=3)throw new InvalidDataException();t.RotateAt(n[0],n.Length==3?new PointF(n[1],n[2]):PointF.Empty);break;default:if(n.Length!=1)throw new InvalidDataException();float skew=(float)Math.Tan(n[0]*Math.PI/180);t.Shear(match.Groups[1].Value=="skewX"?skew:0,match.Groups[1].Value=="skewY"?skew:0);break;}m.Multiply(t,MatrixOrder.Prepend);}}if(value.Substring(end).Trim().Length!=0)throw new InvalidDataException(Loc.T("Neplatná transformácia SVG"));return m;}
 static void Visit(XmlElement e,VectorScene scene,Matrix parent,Color fill,Color stroke,float strokeWidth,double opacity,int depth){if(depth>32||scene.Shapes.Count>4000)throw new InvalidDataException(Loc.T("SVG je príliš zložité"));string name=e.LocalName;foreach(XmlAttribute a in e.Attributes){string key=a.LocalName;if(key.StartsWith("on",StringComparison.OrdinalIgnoreCase)||key=="href"||a.Value.IndexOf("url(",StringComparison.OrdinalIgnoreCase)>=0||a.Value.IndexOf("@import",StringComparison.OrdinalIgnoreCase)>=0)throw new InvalidDataException(Loc.T("SVG nesmie načítavať externé zdroje"));}
  if(name=="title"||name=="desc"||name=="metadata")return;
  if(e.HasAttribute("style")){foreach(string pair in e.GetAttribute("style").Split(';')){if(string.IsNullOrWhiteSpace(pair))continue;string[] parts=pair.Split(':');if(parts.Length!=2)throw new InvalidDataException();string key=parts[0].Trim();if(key!="fill"&&key!="stroke"&&key!="stroke-width"&&key!="opacity"&&key!="fill-opacity"&&key!="stroke-opacity"&&key!="fill-rule"&&key!="font-size"&&key!="font-family")throw new InvalidDataException(Loc.T("Nepodporovaná vlastnosť SVG")+": "+key);e.SetAttribute(key,parts[1].Trim());}}
  foreach(string key in new[]{"filter","mask","clip-path","stroke-dasharray","preserveAspectRatio","display","visibility","class","text-anchor","font-weight","font-style","stroke-linecap","stroke-linejoin","vector-effect"})if(e.HasAttribute(key)&&!(name=="svg"&&key=="preserveAspectRatio"&&e.GetAttribute(key)=="xMidYMid meet"))throw new InvalidDataException(Loc.T("Nepodporovaná vlastnosť SVG")+": "+key);
  fill=Paint(e.GetAttribute("fill"),fill);stroke=Paint(e.GetAttribute("stroke"),stroke);strokeWidth=F(e,"stroke-width",strokeWidth);opacity*=A(e,"opacity",1);using(var local=Transform(e.GetAttribute("transform"))){local.Multiply(parent,MatrixOrder.Append);if(name=="svg"||name=="g"){foreach(XmlNode child in e.ChildNodes)if(child is XmlElement)Visit((XmlElement)child,scene,local,fill,stroke,strokeWidth,opacity,depth+1);return;}
  using(var path=new GraphicsPath()){switch(name){case "path":
    var geometry=System.Windows.Media.Geometry.Parse(e.GetAttribute("d")).GetFlattenedPathGeometry(.01,System.Windows.Media.ToleranceType.Absolute);foreach(var figure in geometry.Figures){var points=new List<PointF>{new PointF((float)figure.StartPoint.X,(float)figure.StartPoint.Y)};foreach(var segment in figure.Segments){var poly=segment as System.Windows.Media.PolyLineSegment;if(poly!=null)foreach(var p in poly.Points)points.Add(new PointF((float)p.X,(float)p.Y));var line=segment as System.Windows.Media.LineSegment;if(line!=null)points.Add(new PointF((float)line.Point.X,(float)line.Point.Y));}if(points.Count>1){path.StartFigure();path.AddLines(points.ToArray());if(figure.IsClosed)path.CloseFigure();}}break;
   case "rect":if(e.HasAttribute("rx")||e.HasAttribute("ry"))throw new InvalidDataException(Loc.T("Nepodporovaná vlastnosť SVG")+": rounded rect");path.AddRectangle(new RectangleF(F(e,"x",0),F(e,"y",0),F(e,"width",0),F(e,"height",0)));break;
   case "circle":case "ellipse":float rx=F(e,name=="circle"?"r":"rx",0),ry=F(e,name=="circle"?"r":"ry",0);path.AddEllipse(F(e,"cx",0)-rx,F(e,"cy",0)-ry,2*rx,2*ry);break;
   case "line":path.AddLine(F(e,"x1",0),F(e,"y1",0),F(e,"x2",0),F(e,"y2",0));break;
   case "polygon":case "polyline":var nums=Numbers(e.GetAttribute("points"));if(nums.Length<4||nums.Length%2!=0)throw new InvalidDataException();var pts=new PointF[nums.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(nums[i*2],nums[i*2+1]);path.AddLines(pts);if(name=="polygon")path.CloseFigure();break;
   case "text":foreach(XmlNode child in e.ChildNodes)if(child is XmlElement)throw new InvalidDataException(Loc.T("Nepodporovaný prvok SVG")+": "+child.LocalName);using(var font=VectorArt.Family(e.GetAttribute("font-family")))path.AddString(e.InnerText,font,0,F(e,"font-size",16),new PointF(F(e,"x",0),F(e,"y",0)-F(e,"font-size",16)),StringFormat.GenericTypographic);break;
   default:throw new InvalidDataException(Loc.T("Nepodporovaný prvok SVG")+": "+name);
  }if(path.PointCount>200000)throw new InvalidDataException(Loc.T("SVG je príliš zložité"));path.FillMode=e.GetAttribute("fill-rule")=="evenodd"?FillMode.Alternate:FillMode.Winding;
   if(fill.A>0&&path.PointCount>0){var copy=(GraphicsPath)path.Clone();copy.Transform(local);scene.Shapes.Add(new ArtShape{Path=copy,Fill=Color.FromArgb((int)Math.Round(Math.Max(0,Math.Min(1,opacity*A(e,"fill-opacity",1)))*fill.A),fill),Clip=new RectangleF(0,0,(float)scene.Width,(float)scene.Height)});}
   if(stroke.A>0&&strokeWidth>0&&path.PointCount>0){var copy=(GraphicsPath)path.Clone();using(var pen=new Pen(stroke,strokeWidth))copy.Widen(pen);copy.Transform(local);scene.Shapes.Add(new ArtShape{Path=copy,Fill=Color.FromArgb((int)Math.Round(Math.Max(0,Math.Min(1,opacity*A(e,"stroke-opacity",1)))*stroke.A),stroke),Clip=new RectangleF(0,0,(float)scene.Width,(float)scene.Height)});}
  }
 }}
}
}
