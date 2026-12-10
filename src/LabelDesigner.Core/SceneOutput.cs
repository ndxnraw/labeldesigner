using System;using System.IO;using System.IO.Compression;using System.Collections.Generic;using System.Drawing;using System.Drawing.Imaging;using System.Drawing.Drawing2D;using System.Text;using System.Globalization;
namespace EanEtikety {
public static class SceneOutput {
 public static string F(double v){return v.ToString("0.#####",CultureInfo.InvariantCulture);}
 static string Rect(RectangleF r){return "x=\""+F(r.X)+"\" y=\""+F(r.Y)+"\" width=\""+F(r.Width)+"\" height=\""+F(r.Height)+"\"";}
 public static string Svg(VectorScene scene,RectangleF view){var b=new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\""+F(view.Width)+"mm\" height=\""+F(view.Height)+"mm\" viewBox=\""+F(view.X)+" "+F(view.Y)+" "+F(view.Width)+" "+F(view.Height)+"\"><defs><clipPath id=\"label\"><rect "+Rect(view)+"/></clipPath>");for(int i=0;i<scene.Shapes.Count;i++){WorkContext.Check();b.Append("<clipPath id=\"c"+i+"\"><rect "+Rect(scene.Shapes[i].Clip)+"/></clipPath>");if(scene.Shapes[i].CanvasClip.HasValue)b.Append("<clipPath id=\"o"+i+"\"><rect "+Rect(scene.Shapes[i].CanvasClip.Value)+"/></clipPath>");}b.Append("</defs><g clip-path=\"url(#label)\">");for(int i=0;i<scene.Shapes.Count;i++){WorkContext.Check();var sh=scene.Shapes[i];b.Append(sh.CanvasClip.HasValue?"<g clip-path=\"url(#o"+i+")\">":"<g>");b.Append("<g transform=\""+ElementTransform.Svg(sh)+"\" clip-path=\"url(#c"+i+")\">");if(sh.Bitmap!=null){using(var ms=new MemoryStream()){sh.Bitmap.Save(ms,ImageFormat.Png);b.Append("<image "+Rect(sh.ImageBounds)+" preserveAspectRatio=\"none\" xlink:href=\"data:image/png;base64,"+Convert.ToBase64String(ms.ToArray())+"\"/>");}}else if(sh.Path.PointCount>0)b.Append("<path fill=\"#"+sh.Fill.R.ToString("X2")+sh.Fill.G.ToString("X2")+sh.Fill.B.ToString("X2")+"\" fill-opacity=\""+F(sh.Fill.A/255d)+"\" fill-rule=\""+(sh.Path.FillMode==FillMode.Alternate?"evenodd":"nonzero")+"\" d=\""+VectorArt.PathData(sh.Path,true)+"\"/>");b.Append("</g></g>");}return b.Append("</g></svg>").ToString();}
 static byte[] Bytes(string s){return Encoding.ASCII.GetBytes(s);}
 static byte[] Stream(string dictionary,byte[] data){using(var m=new MemoryStream()){var head=Bytes("<< "+dictionary+" /Length "+data.Length+" >>\nstream\n");m.Write(head,0,head.Length);m.Write(data,0,data.Length);head=Bytes("\nendstream");m.Write(head,0,head.Length);return m.ToArray();}}
 static byte[] Deflate(byte[] data){using(var result=new MemoryStream()){result.WriteByte(0x78);result.WriteByte(0x9c);using(var z=new DeflateStream(result,CompressionLevel.Optimal,true))z.Write(data,0,data.Length);uint a=1,b=0;foreach(byte v in data){a=(a+v)%65521;b=(b+a)%65521;}uint checksum=(b<<16)|a;for(int n=24;n>=0;n-=8)result.WriteByte((byte)(checksum>>n));return result.ToArray();}}
 public static void Pdf(string path,OutputPlan plan){var objects=new List<byte[]>{null,null};var kids=new List<int>();for(int page=0;page<plan.PageCount;page++)using(var scene=plan.Scene(page)){WorkContext.Report("Exportujem strany…",page,plan.PageCount);
  int pageId=objects.Count+1;objects.Add(null);int contentId=objects.Count+1;objects.Add(null);kids.Add(pageId);var images=new StringBuilder();var alpha=new StringBuilder();var content=new StringBuilder("q "+F(72/25.4)+" 0 0 -"+F(72/25.4)+" 0 "+F(plan.Height*72/25.4)+" cm 0 0 "+F(plan.Width)+" "+F(plan.Height)+" re W n\n");int n=0;
  foreach(var shape in scene.Shapes){WorkContext.Check();n++;content.Append("q\n");if(shape.CanvasClip.HasValue){var o=shape.CanvasClip.Value;content.Append(F(o.X)+" "+F(o.Y)+" "+F(o.Width)+" "+F(o.Height)+" re W n\n");}var c=shape.Clip;content.Append(ElementTransform.Pdf(shape)+F(c.X)+" "+F(c.Y)+" "+F(c.Width)+" "+F(c.Height)+" re W n\n");
   if(shape.Bitmap!=null){var bitmap=shape.Bitmap;var rgb=new byte[bitmap.Width*bitmap.Height*3];var mask=new byte[bitmap.Width*bitmap.Height];var locked=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);try{var row=new byte[bitmap.Width*4];for(int y=0;y<bitmap.Height;y++){System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(locked.Scan0,y*locked.Stride),row,0,row.Length);for(int x=0;x<bitmap.Width;x++){int k=y*bitmap.Width+x;rgb[k*3]=row[x*4+2];rgb[k*3+1]=row[x*4+1];rgb[k*3+2]=row[x*4];mask[k]=row[x*4+3];}}}finally{bitmap.UnlockBits(locked);}int maskId=objects.Count+1;objects.Add(Stream("/Type /XObject /Subtype /Image /Width "+bitmap.Width+" /Height "+bitmap.Height+" /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode",Deflate(mask)));int imageId=objects.Count+1;objects.Add(Stream("/Type /XObject /Subtype /Image /Width "+bitmap.Width+" /Height "+bitmap.Height+" /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /SMask "+maskId+" 0 R",Deflate(rgb)));images.Append("/I"+n+" "+imageId+" 0 R ");var r=shape.ImageBounds;content.Append(F(r.Width)+" 0 0 -"+F(r.Height)+" "+F(r.X)+" "+F(r.Bottom)+" cm /I"+n+" Do\n");}
   else if(shape.Path.PointCount>0){int alphaId=objects.Count+1;objects.Add(Bytes("<< /Type /ExtGState /ca "+F(shape.Fill.A/255d)+" >>"));alpha.Append("/A"+n+" "+alphaId+" 0 R ");content.Append("/A"+n+" gs "+F(shape.Fill.R/255d)+" "+F(shape.Fill.G/255d)+" "+F(shape.Fill.B/255d)+" rg\n"+VectorArt.PathData(shape.Path,false)+(shape.Path.FillMode==FillMode.Alternate?"f*":"f")+"\n");}content.Append("Q\n");
  }content.Append("Q\n");objects[pageId-1]=Bytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+F(plan.Width*72/25.4)+" "+F(plan.Height*72/25.4)+"] /Resources << /XObject << "+images+" >> /ExtGState << "+alpha+" >> >> /Contents "+contentId+" 0 R >>");objects[contentId-1]=Stream("",Bytes(content.ToString()));
 }objects[0]=Bytes("<< /Type /Catalog /Pages 2 0 R >>");var children=new StringBuilder();foreach(int id in kids)children.Append(id+" 0 R ");objects[1]=Bytes("<< /Type /Pages /Count "+kids.Count+" /Kids ["+children+"] >>");using(var fs=File.Create(path)){Action<byte[]> write=bytes=>{WorkContext.Check();fs.Write(bytes,0,bytes.Length);};write(Bytes("%PDF-1.4\n"));var offsets=new List<long>();for(int i=0;i<objects.Count;i++){offsets.Add(fs.Position);write(Bytes((i+1)+" 0 obj\n"));write(objects[i]);write(Bytes("\nendobj\n"));}long xref=fs.Position;write(Bytes("xref\n0 "+(objects.Count+1)+"\n0000000000 65535 f \n"));foreach(long offset in offsets)write(Bytes(offset.ToString("D10")+" 00000 n \n"));write(Bytes("trailer\n<< /Size "+(objects.Count+1)+" /Root 1 0 R >>\nstartxref\n"+xref+"\n%%EOF\n"));}}
}
public class OutputPlacement {public int Page,Record,Slot;public LabelSettings Label;public RectangleF Bounds;}
public sealed record ProjectSheetSource(string Name,LabelSettings Label,int Quantity);
public class OutputPlan {
 public const int MaxLabels=10000;
 SortedSet<int> sheetFreeSlots;
 public int RecordCount;public DateTime? PreparedAt;public string VariableValues;public double Width,Height;public readonly List<OutputPlacement> Placements=new List<OutputPlacement>();public int PageCount{get{return Placements.Count==0?0:Placements[Placements.Count-1].Page+1;}}
 public static OutputPlan Create(LabelSettings label){return Create(new List<BatchRecord>{new BatchRecord{Label=label,Count=label.Layout.Enabled?label.Layout.Count:label.Copies}},label);}
 public static OutputPlan Create(List<BatchRecord> records,LabelSettings format,DateTime? preparedAt=null){var instant=preparedAt??(records.Count>0?records[0].PreparedAt:null)??DateTime.Now;int requested=0;foreach(var item in records){WorkContext.Check();requested=(int)Math.Min((long)MaxLabels,requested+Math.Max(0,item.Count));}var (width,height,cols,rows,slot,left,top,gapX,gapY)=ReadLayout(format);
  var plan=new OutputPlan{RecordCount=records.Count,PreparedAt=instant,Width=width,Height=height};
  foreach(var record in records){WorkContext.Report("Pripravujem tlačovú úlohu…",plan.Placements.Count,requested);if(record.Error!=null)throw new InvalidDataException(Loc.T("Dávka obsahuje chyby")+": "+record.Row+" — "+record.Error);if(record.Count<1||record.Count>MaxLabels)throw new InvalidDataException(Loc.T("Neplatný počet etikiet"));if(record.PreparedAt.HasValue&&record.PreparedAt.Value!=instant)throw new InvalidDataException(Loc.T("Záznamy majú odlišný čas prípravy. Pripravte dávku znova."));var frozen=JobPreparation.Resolve(record.Label,instant);if(!string.IsNullOrEmpty(record.VariableValues)){if(string.IsNullOrEmpty(plan.VariableValues))plan.VariableValues=record.VariableValues;else if(plan.VariableValues!=record.VariableValues)plan.VariableValues=records[0].VariableValues+" → "+record.VariableValues;}if(!HasPrintableContent(frozen))throw new InvalidDataException(Loc.T("Dokument neobsahuje nič na tlač."));for(int i=0;i<record.Count;i++,slot++){WorkContext.Check();if(plan.Placements.Count>=MaxLabels)throw new InvalidDataException(Loc.T("Najviac 10000 etikiet"));int cell=slot%(cols*rows);plan.Placements.Add(new OutputPlacement{Page=slot/(cols*rows),Slot=cell+1,Record=record.Row,Label=frozen,Bounds=CellBounds(format,cell,cols,left,top,gapX,gapY)});}}if(plan.Placements.Count==0)throw new InvalidDataException(Loc.T("Dokument neobsahuje nič na tlač."));WorkContext.Report("Pripravujem tlačovú úlohu…",plan.Placements.Count,requested);return plan;
 }
 public static IReadOnlyList<RectangleF> ProjectSheetCells(LabelSettings format){
  if(format?.Layout?.Enabled!=true||
     !ValidSheetDimension(format.Width)||!ValidSheetDimension(format.Height)||
     !ValidSheetDimension(format.PageWidth)||!ValidSheetDimension(format.PageHeight))
   throw new InvalidDataException(Loc.T("Neplatné rozloženie hárka"));
  var (_,_,columns,rows,_,left,top,gapX,gapY)=ReadLayout(format,ignoreFirstSlot:true);
  var cells=new RectangleF[columns*rows];
  for(int cell=0;cell<cells.Length;cell++)
   cells[cell]=CellBounds(format,cell,columns,left,top,gapX,gapY);
  return cells;
 }
 public static OutputPlan CreateProjectSheet(IReadOnlyList<ProjectSheetSource> labels,LabelSettings format,
     IReadOnlyCollection<int> freeSlots,DateTime instant){
  ArgumentNullException.ThrowIfNull(labels);
  ArgumentNullException.ThrowIfNull(freeSlots);
  var cells=ProjectSheetCells(format);
  var orderedSlots=new SortedSet<int>();
  foreach(int slot in freeSlots){
   WorkContext.Check();
   if(slot<1||slot>cells.Count||!orderedSlots.Add(slot))
    throw new InvalidDataException(Loc.T("Neplatný výber voľných políčok."));
  }
  if(labels.Count==0)throw new InvalidDataException(Loc.T("Dokument neobsahuje nič na tlač."));
  long requested=0;
  foreach(var source in labels){
   WorkContext.Check();
   if(source?.Label==null)throw new InvalidDataException(Loc.T("Neplatná štruktúra projektu."));
   if(source.Quantity<1||source.Quantity>MaxLabels)
    throw new InvalidDataException(source.Name+" — "+Loc.T("Neplatný počet etikiet"));
   if(!ValidSheetDimension(source.Label.Width)||!ValidSheetDimension(source.Label.Height)||
      Math.Abs(source.Label.Width-format.Width)>.001||Math.Abs(source.Label.Height-format.Height)>.001)
    throw new InvalidDataException(string.Format(Loc.T("Etiketa „{0}“ má iné rozmery než políčka hárka."),source.Name));
   requested+=source.Quantity;
  }
  if(requested>orderedSlots.Count)
   throw new InvalidDataException(string.Format(Loc.T("Vybrané etikety ({0}) sa nezmestia na voľné miesta ({1})."),
    requested,orderedSlots.Count));
  var plan=new OutputPlan{
   RecordCount=labels.Count,PreparedAt=instant,Width=format.PageWidth,Height=format.PageHeight,
   sheetFreeSlots=orderedSlots
  };
  using var slots=orderedSlots.GetEnumerator();
  for(int record=0;record<labels.Count;record++){
   WorkContext.Report("Pripravujem tlačovú úlohu…",plan.Placements.Count,(int)requested);
   var source=labels[record];
   LabelSettings frozen;
   try{
    frozen=JobPreparation.Resolve(source.Label.WithoutPrintLayout(),instant);
    if(!HasPrintableContent(frozen))throw new InvalidDataException(Loc.T("Dokument neobsahuje nič na tlač."));
   }catch(Exception error) when(error is not OperationCanceledException){
    throw new InvalidDataException(source.Name+" — "+error.Message,error);
   }
   for(int copy=0;copy<source.Quantity;copy++){
    WorkContext.Check();
    slots.MoveNext();
    int slot=slots.Current;
    plan.Placements.Add(new OutputPlacement{Page=0,Record=record+1,Slot=slot,Label=frozen,Bounds=cells[slot-1]});
   }
  }
  WorkContext.Report("Pripravujem tlačovú úlohu…",plan.Placements.Count,(int)requested);
  return plan;
 }
 public IReadOnlyList<int> ProofSlots(LabelSettings format){
  if(sheetFreeSlots!=null)return new List<int>(sheetFreeSlots);
  var (_,_,columns,rows,first,_,_,_,_)=ReadLayout(format);
  var slots=new int[columns*rows-first];
  for(int i=0;i<slots.Length;i++)slots[i]=first+i+1;
  return slots;
 }
 public OutputPlan CreateProof(LabelSettings format,int placementIndex,int slot){
  var source=Placements[placementIndex];
  var (width,height,columns,rows,first,left,top,gapX,gapY)=ReadLayout(format);
  bool available=sheetFreeSlots?.Contains(slot)??(slot>first&&slot<=columns*rows);
  if(!available||slot<1||slot>columns*rows||Math.Abs(width-Width)>.001||Math.Abs(height-Height)>.001)
   throw new InvalidDataException(Loc.T("Neplatný výber voľných políčok."));
  var plan=new OutputPlan{Width=Width,Height=Height,PreparedAt=PreparedAt,RecordCount=1};
  var bounds=CellBounds(format,slot-1,columns,left,top,gapX,gapY);
  plan.Placements.Add(new OutputPlacement{
   Page=0,Record=source.Record,Slot=slot,Bounds=bounds,Label=JobPreparation.CloneForPreparation(source.Label)
  });
  return plan;
 }
 static bool ValidSheetDimension(double dimension)=>dimension>=10&&dimension<=500;
 internal static bool HasPrintableContent(LabelSettings label)=>!label.HideBarcode||
  label.Symbols.Exists(symbol=>symbol!=null&&(symbol.Table?.HasPrintableContent??true))||
  label.Texts.Exists(text=>!string.IsNullOrWhiteSpace(text.Text));
 static RectangleF CellBounds(LabelSettings format,int cell,int columns,double left,double top,double gapX,double gapY)=>
  new RectangleF((float)(left+cell%columns*(format.Width+gapX)),(float)(top+cell/columns*(format.Height+gapY)),
   (float)format.Width,(float)format.Height);
 public static void ValidateLayout(LabelSettings settings){
  _=ReadLayout(settings);
  if(!settings.Layout.Enabled&&settings.UsePaper&&
     (settings.MarginX+settings.MarginRight+settings.Width>settings.PageWidth+.001||
      settings.MarginY+settings.MarginBottom+settings.Height>settings.PageHeight+.001))
   throw new InvalidDataException(Loc.T("Na papier sa nezmestí ani jedna etiketa. Upravte rozmery alebo okraje."));
 }
 internal static object MediaLayoutKey(LabelSettings format)=>(format.Width,format.Height,format.Dpi,format.PaperPreset,ReadLayout(format));
 static (double Width,double Height,int Columns,int Rows,int Slot,double Left,double Top,double GapX,double GapY) ReadLayout(
    LabelSettings format,bool ignoreFirstSlot=false){
  var layout=format.Layout;
  bool sheet=layout.Enabled,usePaper=sheet||format.UsePaper||format.Sheet;
  double width=usePaper?format.PageWidth:format.Width,height=usePaper?format.PageHeight:format.Height;
  int cols=sheet?layout.Columns:Engine.Columns(format),rows=sheet?layout.Rows:Engine.Rows(format),
   slot=sheet&&!ignoreFirstSlot?layout.FirstSlot:0;
  double left=sheet?layout.Left:usePaper?format.MarginX:0,top=sheet?layout.Top:usePaper?format.MarginY:0;
  double gapX=sheet?layout.HorizontalGap:format.GapX,gapY=sheet?layout.VerticalGap:format.GapY;
  if(!double.IsFinite(left+top+gapX+gapY+layout.Right+layout.Bottom)||
     left<0||top<0||gapX<0||gapY<0||layout.Right<0||layout.Bottom<0||
     cols<1||rows<1||cols>100||rows>100||slot<0||slot>=cols*rows)
   throw new InvalidDataException(Loc.T("Neplatné rozloženie hárka"));
  if(sheet&&(left+cols*format.Width+(cols-1)*gapX+layout.Right>width+.001||
             top+rows*format.Height+(rows-1)*gapY+layout.Bottom>height+.001))
   throw new InvalidDataException(Loc.T("Etikety presahujú papier"));
  return (width,height,cols,rows,slot,left,top,gapX,gapY);
 }
 readonly object pageGate=new object();Dictionary<int,List<OutputPlacement>> pageIndex;int indexedCount=-1;
 public List<OutputPlacement> PlacementsForPage(int page){lock(pageGate){if(pageIndex==null||indexedCount!=Placements.Count){var index=new Dictionary<int,List<OutputPlacement>>();foreach(var placement in Placements){WorkContext.Check();List<OutputPlacement> items;if(!index.TryGetValue(placement.Page,out items)){items=new List<OutputPlacement>();index.Add(placement.Page,items);}items.Add(placement);}pageIndex=index;indexedCount=Placements.Count;}List<OutputPlacement> found;return pageIndex.TryGetValue(page,out found)?found:new List<OutputPlacement>();}}
 public VectorScene Scene(int page){return Scene(page,null);}
 internal VectorScene Scene(int page,Action<OutputPlacement,ArtShape,int,int> barcode){if(page<0||page>=PageCount)throw new ArgumentOutOfRangeException();var scene=new VectorScene{Width=Width,Height=Height};try{int element=0,slot=0;foreach(var p in PlacementsForPage(page))using(var source=VectorArt.Build(p.Label,barcode!=null)){slot++;var indices=new Dictionary<int,int>();foreach(var shape in source.Shapes){int key;if(!indices.TryGetValue(shape.Element,out key)){key=element++;indices.Add(shape.Element,key);}var copy=shape.Copy();using(var m=new Matrix()){m.Translate(p.Bounds.X,p.Bounds.Y);copy.Path.Transform(m);if(copy.Barcode!=null)copy.Barcode=copy.Barcode.Transform(m);}copy.Pivot=new PointF(copy.Pivot.X+p.Bounds.X,copy.Pivot.Y+p.Bounds.Y);var clip=copy.Clip;clip.Offset(p.Bounds.X,p.Bounds.Y);copy.Clip=clip;var image=copy.ImageBounds;image.Offset(p.Bounds.X,p.Bounds.Y);copy.ImageBounds=image;copy.CanvasClip=p.Bounds;copy.Element=key;scene.Shapes.Add(copy);if(copy.Barcode!=null)barcode(p,copy,shape.Element,p.Slot>0?p.Slot:slot);}}return scene;}catch{scene.Dispose();throw;}}
}
}
