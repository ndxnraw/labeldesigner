using System;
using System.IO;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using EanEtikety;
class ImportTests {
 static string folder;
 static void Assert(bool b,string message){if(!b)throw new Exception(message);}
 static void Reject(string text){bool rejected=false;try{string n;using(var b=ZplImport.Render(text,300,60,45,out n)){} }catch{rejected=true;}Assert(rejected,"Expected rejection: "+text);}
 static object Call(object o,string n,params object[] p){return o.GetType().GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,p);}
 static void Snap(Form form,string name){using(var b=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(folder,name+".png"));}}
 [STAThread]static void Main(string[] args){folder=args[0];Directory.CreateDirectory(folder);try{PdfImport();EditableConversion();Run();File.WriteAllText(Path.Combine(folder,"passed.txt"),"PASS: PDF import from A4 and rotated pages, locked printable crop, PDF and Windows print geometry, ZPL/PRN conversion, DPI and geometry, leading zeros, PDF/ZPL output, editable project reopening, current/legacy graphics and preview, unsupported input and unchanged editor state.");}catch(Exception ex){File.WriteAllText(Path.Combine(folder,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
 static void WritePdfFixture(string path){
  string Points(double mm)=>(mm*72/25.4).ToString("0.00000",CultureInfo.InvariantCulture);
  string Box(double x,double y,double width,double height,string color)=>
   $"{color} rg {Points(x)} {Points(297-y-height)} {Points(width)} {Points(height)} re f\n";
  string ink=Box(28,48,8,8,"1 0 0")+Box(66,65,8,8,"0 0 1")+Box(3,3,8,8,"0 1 0");
  string page=$"/Type /Page /Parent 2 0 R /MediaBox [0 0 {Points(210)} {Points(297)}] /Resources << >> /Contents 5 0 R";
  string[] objects={"<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Count 2 /Kids [3 0 R 4 0 R] >>",
   $"<< {page} >>",$"<< {page} /Rotate 90 >>",$"<< /Length {ink.Length} >>\nstream\n{ink}endstream"};
  var output=new StringBuilder("%PDF-1.4\n");
  var offsets=new int[objects.Length];
  for(int i=0;i<objects.Length;i++){
   offsets[i]=output.Length;
   output.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");
  }
  int xref=output.Length;
  output.Append($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n");
  foreach(int offset in offsets)output.Append(offset.ToString("D10",CultureInfo.InvariantCulture)).Append(" 00000 n \n");
  output.Append($"trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
  File.WriteAllText(path,output.ToString(),Encoding.ASCII);
 }
 static void PdfImport(){
  bool Near(double a,double b)=>Math.Abs(a-b)<.02;
  bool Match(Color a,Color b)=>Math.Abs(a.R-b.R)<24&&Math.Abs(a.G-b.G)<24&&Math.Abs(a.B-b.B)<24;
  void Marks(Bitmap image,SizeF mm,PointF red,PointF blue,string context){
   Color At(PointF point)=>image.GetPixel((int)(point.X*image.Width/mm.Width),(int)(point.Y*image.Height/mm.Height));
   Assert(Match(At(red),Color.Red)&&Match(At(blue),Color.Blue),context+" keeps both marks at their physical locations");
   Assert(Match(At(new PointF(mm.Width*.5f,mm.Height*.5f)),Color.White),context+" keeps unprinted areas white");
  }
  string sourcePath=Path.Combine(folder,"label-sheet.pdf");
  WritePdfFixture(sourcePath);
  byte[] original=File.ReadAllBytes(sourcePath);
  var pdf=PdfLabelSource.Open(sourcePath);
  Assert(pdf.PageCount==2,"both PDF pages are available");
  var portrait=pdf.PageSizeMm(0);
  var landscape=pdf.PageSizeMm(1);
  Assert(Near(portrait.Width,210)&&Near(portrait.Height,297)&&Near(landscape.Width,297)&&Near(landscape.Height,210),"real page size follows rotation");
  using(var preview=pdf.RenderPreview(0))Marks(preview,portrait,new PointF(32,52),new PointF(70,69),"portrait preview");
  using(var preview=pdf.RenderPreview(1))Marks(preview,landscape,new PointF(245,32),new PointF(228,70),"rotated preview");
  var a4=pdf.CreateLabel(0,new RectangleF(PointF.Empty,portrait),300);
  using(var document=new LabelPrintDocument(a4))
  using(var printPreview=document.CreatePreview(0,portrait))
   Assert(printPreview.Width>0&&printPreview.Height>0,"full A4 PDF artwork can be previewed for printing");

  var crops=new[]{new RectangleF(20,40,60,45),new RectangleF(215,21,47,63)};
  var reds=new[]{new PointF(12,12),new PointF(30,11)};
  var blues=new[]{new PointF(50,29),new PointF(13,49)};
  for(int page=0;page<crops.Length;page++){
   var crop=crops[page];
   var label=pdf.CreateLabel(page,crop,300);
   var layer=label.Symbols.Single();
   Assert(label.HideBarcode&&label.Texts.Count==0&&Elements.Locked(label,-3)&&Elements.Layer(label,-3)<0&&label.EditorReference==null,
    "the PDF is an embedded, locked printable image below editable elements");
   Assert(Near(label.Width,crop.Width)&&Near(label.Height,crop.Height)&&Near(layer.Width,crop.Width)&&Near(layer.Height,crop.Height)&&
    layer.X==0&&layer.Y==0&&Math.Abs(layer.Image.PixelWidth-crop.Width*300/25.4)<2,
    $"crop {crop.Width} × {crop.Height} mm produced {layer.Width} × {layer.Height} mm, {layer.Image.PixelWidth} × {layer.Image.PixelHeight} px");
   string projectPath=Path.Combine(folder,$"pdf-crop-{page}.ean.xml");
   Engine.Save(projectPath,label);
   var reopened=Engine.Load(projectPath);
   Assert(Elements.Locked(reopened,-3)&&reopened.Symbols.Single().Image.Data==layer.Image.Data,"XML retains the artwork and its lock");
   reopened.Texts.Add(new TextItem{Text="LOT 042",X=3,Y=crop.Height-9,Width=30,Height=7,Size=11});
   using(var scene=VectorArt.Build(reopened)){
    Assert(scene.Shapes[0].Element==-3&&scene.Shapes[0].Bitmap!=null&&
     scene.Shapes.Last().Element==0&&scene.Shapes.Last().Path.PointCount>0,"editable text draws above the locked PDF artwork");
   }
   using(var print=new LabelPrintDocument(reopened)){
    Assert(Near(print.WidthMm,crop.Width)&&Near(print.HeightMm,crop.Height),"physical print page follows the crop");
    const int pixelsPerMm=10;
    using var paper=new Bitmap((int)crop.Width*pixelsPerMm,(int)crop.Height*pixelsPerMm);
    paper.SetResolution(pixelsPerMm*25.4f,pixelsPerMm*25.4f);
    using(var graphics=Graphics.FromImage(paper)){
     graphics.Clear(Color.White);
     print.RenderPrinterPage(graphics,0,new RectangleF(0,0,crop.Width/.254f,crop.Height/.254f),0,0,false);
    }
    Marks(paper,crop.Size,reds[page],blues[page],"Windows print renderer");
    paper.Save(Path.Combine(folder,$"pdf-crop-{page}-print.png"));
   }
   string outputPath=Path.Combine(folder,$"pdf-crop-{page}-export.pdf");
   Engine.Pdf(outputPath,reopened);
   var exported=PdfLabelSource.Open(outputPath);
   var exportedSize=exported.PageSizeMm(0);
   Assert(exported.PageCount==1&&Near(exportedSize.Width,crop.Width)&&Near(exportedSize.Height,crop.Height),"exported PDF retains the exact crop dimensions");
   using var preview=exported.RenderPreview(0);
   Marks(preview,crop.Size,reds[page],blues[page],"exported PDF");
   preview.Save(Path.Combine(folder,$"pdf-crop-{page}-export.png"));
  }
  Assert(original.SequenceEqual(File.ReadAllBytes(sourcePath)),"PDF source is unchanged by import and output");
  bool outside=false;
  try{pdf.CreateLabel(0,new RectangleF(180,270,60,45),300);}
  catch(ArgumentException){outside=true;}
  Assert(outside,"a selection outside the page is rejected before rendering");

  string widePath=Path.Combine(folder,"large-pdf-page.pdf");
  var wideSource=new LabelSettings{Width=350,Height=330,HideBarcode=true};
  wideSource.Texts.Add(new TextItem{Text="Large sheet",X=30,Y=35,Width=40,Height=10,Size=15});
  Engine.Pdf(widePath,wideSource);
  var largeCrop=new RectangleF(20,25,300,300);
  var wide=PdfLabelSource.Open(widePath).CreateLabel(0,largeCrop,600);
  Engine.Validate(wide);
  Assert(wide.Dpi==300&&wide.Width==300&&wide.Height==300,
   "a large crop retains its physical size at a supported project resolution");
  using(var document=new LabelPrintDocument(wide))
  using(var printPreview=document.CreatePreview(0,largeCrop.Size))
   Assert(printPreview.Width>0&&printPreview.Height>0,"large PDF artwork can be previewed for printing");
 }
 static void EditableConversion(){
  string source="^XA^PW600^LL450^CI28^LH10,10^MD10"+
   "^FO20,20^A0N,30,30^FH^FD_C5_BDlt_C3_BD k_C3_B4_C5_88^FS"+
   "^FO20,60^GB400,5,5^FS^FO5,60^GB5,100,5^FS^FO20,70^GB100,30,2^FS"+
   "^FO40,105^BY3,3,95^BEN,95,Y,N^FD012345678901^FS"+
   "^FO50,250^BY2,3,85^BCN,85,N,N^FD000123^FS"+
   "^FO480,250^GFA,32,32,2,"+string.Concat(Enumerable.Repeat("AA55",16))+"^FS^PQ2^XZ";
  var sourcePath=Path.Combine(folder,"editable-source.prn");
  File.WriteAllText(sourcePath,source);
  LabelSettings Project(double dpi,string text=null){
   using var result=ZplImport.ConvertToProject(text??ZplImport.ReadFile(sourcePath),dpi,60,45);
   if(text==null)Assert(result.Original.Size==new Size(600,450)&&result.Note.Contains("Arial")&&
    result.Note.Contains(Loc.T("Nastavenia tlačiarne zo ZPL sa do projektu neprenášajú.")),
    "source raster keeps the printer dots and reports approximations and printer settings");
   return result.Project;
  }
  bool Near(double a,double b)=>Math.Abs(a-b)<.002;
  foreach(var dpi in new[]{203.2,304.8}){
   var label=Project(dpi);
   double scale=25.4/dpi;
   Assert(label.Dpi==dpi&&Near(label.Width,600*scale)&&Near(label.Height,450*scale)&&label.Copies==2,"DPI controls physical size and preserves copy count");
   Assert(label.HideBarcode&&label.Texts.Count==1&&label.Texts[0].Text=="Žltý kôň"&&Near(label.Texts[0].X,30*scale)&&Near(label.Texts[0].Y,30*scale),"UTF-8 text stays editable at the translated origin");
   var shapes=label.Symbols.Where(item=>item.Shape!=null).ToArray();
   Assert(shapes.Length==3&&Near(shapes[0].Height,5*scale)&&Near(shapes[1].Rotation,90)&&Near(shapes[2].Shape.Stroke,2*scale),"thin rules and rectangle survive with physical thickness");
   var codes=label.Symbols.Where(item=>item.Code!=null).ToArray();
   Assert(codes.Length==2&&codes[0].Code.Kind==13&&codes[0].Code.Ean=="012345678901"&&
    codes[1].Code.Kind==128&&codes[1].Code.Ean=="000123"&&Engine.Module(codes[1].Code.Settings())==2,
    "editable barcode data retains leading zeros, kind and module width");
   Assert(Engine.CodeBits(codes[1].Code.Settings()).Length==101&&Engine.Bits("000123",128).Length==68,
    "native ZPL Code 128 retains subset B without changing existing projects' encoder");
   Assert(Near(codes[0].X+Engine.Quiet(13)*3*scale,50*scale)&&Near(codes[0].Y,115*scale),"barcode quiet zone compensates the original ink origin");
   var image=label.Symbols.Single(item=>item.Image!=null);
   Assert(image.Image.PixelWidth==16&&image.Image.PixelHeight==16&&Near(image.X,490*scale)&&Near(image.Width,16*scale),"embedded graphic remains a separate image in its original frame");
  }
  var converted=Project(203.2);
  var project=Path.Combine(folder,"converted.ean.xml");
  Engine.Save(project,converted);
  var loaded=Engine.Load(project);
  loaded.Texts[0].Text="Changed text";
  var pdf=Path.Combine(folder,"converted.pdf");
  var zpl=Path.Combine(folder,"converted.zpl");
  Engine.Pdf(pdf,loaded);Engine.Zpl(zpl,loaded);
  var page=Regex.Match(Encoding.ASCII.GetString(File.ReadAllBytes(pdf)),@"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]");
  Assert(page.Success&&Near(double.Parse(page.Groups[1].Value,CultureInfo.InvariantCulture),75*72/25.4)&&
   Near(double.Parse(page.Groups[2].Value,CultureInfo.InvariantCulture),56.25*72/25.4),"PDF page uses converted dimensions");
  string exported=ZplImport.ReadFile(zpl);
  var reopened=ZplImport.Project(exported);
  Assert(exported.Contains("^PW600\n^LL450\n")&&reopened.Texts[0].Text=="Changed text"&&
   reopened.Symbols.Single(item=>item.Code?.Kind==128).Code.Ean=="000123"&&
   Engine.CodeBits(reopened.Symbols.Single(item=>item.Code?.Kind==128).Code.Settings()).Length==101,
   "ZPL dots and editable barcode data and width survive export");
  using(var printed=ZplImport.Render(exported,203.2,60,45,out _))Assert(printed.Size==new Size(600,450),"exported Zebra print data renders at the original dots");
  var fallback=Project(203.2,"^XA^FO5,5^A0N,30,30^FDLabel^FS^XZ");
  Assert(Near(fallback.Width,60)&&Near(fallback.Height,45),"missing dimensions retain the explicitly supplied fallback");
  using(var narrow=ZplImport.ConvertToProject("^XA^PW600^LL450^FO500,20^A0N,40,20^FDAAAAAAAA^FS^XZ",203.2,60,45)){
   var text=narrow.Project.Texts.Single();
   Assert(text.Text=="AAAAAAAA"&&text.X+text.Width<=narrow.Project.Width&&text.Size<40*.75*72/203.2&&
    narrow.Note.Contains(Loc.T("Šírka textu je prispôsobená písmu Arial.")),
    "a narrow printer font near the edge stays on the label and reports the substitution");
  }
  var repeated=Project(203.2,"^XA^PW600^LL450^BY2,3,80^FO50,50^BCN,25,N,N^FDAB^FS^FO50,150^BCN,,N,N^FDCD^FS^XZ");
  Assert(Near(repeated.Symbols[0].Code.BarHeight,25/8d)&&Near(repeated.Symbols[1].Code.BarHeight,80/8d),
   "a per-field height override leaves the default ^BY height intact");
  bool rejected=false;
  try{Project(203.2,source.Replace("^FO20,20","^FR^FO20,20"));}
  catch(Exception ex){rejected=ex.Message.Contains("^FR");}
  Assert(rejected,"unsupported command is reported before returning an editable project");
  Assert(File.ReadAllText(sourcePath)==source,"source PRN is unchanged by conversion and output");
 }
 static void Run(){
  var s=LabelSettings.Default();s.Unit="cm";s.DarkMode=false;s.Texts[0].FontName="Georgia";s.Texts[0].Text="Žltý kôň";s.Copies=4;string file=Path.Combine(folder,"roundtrip.zpl");Engine.Zpl(file,s);string source=ZplImport.ReadFile(file);var back=ZplImport.Project(source);Assert(back!=null&&back.Unit=="cm"&&back.Texts[0].Text=="Žltý kôň"&&back.Texts[0].FontName=="Georgia"&&!back.DarkMode&&back.Copies==4,"metadata roundtrip");Assert(ZplImport.Project(source.Replace("^PW709","^PW710"))==null,"changed source metadata must not be trusted");string note;
  using(var imported=ZplImport.Render(source,300,60,45,out note))using(var original=VectorArt.Raster(s,300,true)){imported.Save(Path.Combine(folder,"imported-debug.png"));original.Save(Path.Combine(folder,"original-debug.png"));Assert(imported.Size==original.Size,"raster dimensions");for(int y=0;y<original.Height;y++)for(int x=0;x<original.Width;x++)Assert(original.GetPixel(x,y).ToArgb()==imported.GetPixel(x,y).ToArgb(),"raster pixel mismatch "+x+","+y+" "+original.GetPixel(x,y)+" vs "+imported.GetPixel(x,y));imported.Save(Path.Combine(folder,"roundtrip.png"));}
  string legacy=File.ReadAllText("tests/fixtures/work/qa-2.0.1/ean13.zpl");Assert(ZplImport.Project(legacy)==null,"old ZPL has no project");using(var b=ZplImport.Render(legacy,300,60,45,out note)){Assert(b.Width==709&&b.Height==531,"legacy sizes");}
  var data=ZplImport.DecodeGraphic("HFA,:!!",8,2);Assert(data.Length==8&&data[0]==255&&data[1]==160&&data[2]==255&&data[3]==160&&data[4]==255&&data[7]==255,"compressed graphics");
  foreach(string format in new[]{"Z64","B64"}){var decoded=ZplImport.DecodeGraphic(File.ReadAllText(Path.Combine(folder,format+".txt")),80,4);for(int i=0;i<80;i++)Assert(decoded[i]==new byte[]{255,0,170,85}[i%4],format+" independent fixture");}
  string native="^XA^PW600^LL450^CI28^LH10,10^FO20,20^A0N,30,30^FH^FD_C5_BDlt_C3_BD k_C3_B4_C5_88^FS^FO20,60^GB500,5,5^FS^FO40,100^BY3,3,160^BEN,160,Y,N^FD858000000001^FS^PQ2^XZ";
  File.WriteAllText(Path.Combine(folder,"native.zpl"),native);using(var b=ZplImport.Render(native,300,60,45,out note)){Assert(note.Contains("približné"),"native font approximation notice");b.Save(Path.Combine(folder,"native.png"));}
  foreach(var pair in new[]{new[]{"BC","ABC123"},new[]{"B8","9638507"},new[]{"BU","03600029145"},new[]{"B2","123456"},new[]{"B3","ABC123"}}){string z="^XA^PW800^LL500^FO40,40^BY2,3,100^"+pair[0]+(pair[0]=="B3"?"N,N,100,Y,N":"N,100,Y,N")+"^FD"+pair[1]+"^FS^XZ";using(var b=ZplImport.Render(z,300,60,45,out note))Assert(b.Width==800,"barcode "+pair[0]);}
  using(var b=ZplImport.Render("^XA^FO2,2^GFA,2,2,1,FF00^FS^XZ",203.2,60,45,out note)){Assert(b.Size==new Size(480,360)&&note.Contains("Chýba"),"missing dimensions notice");}
  using(var b=ZplImport.Render("^XA^PW100^LL100^FO0,0^GB10,10,10^FS^FO0,0^GFA,1,1,1,00^FS^XZ",300,60,45,out note))Assert(b.GetPixel(0,0).R==0,"graphic white pixels transparent");
  Reject("garbage^XA^XZ");Reject("^XA^FO1,2^FDhi^FS^XZ^");Reject("^XA^FO1,2^FDhi^FS^XZjunk");Reject("^XA^PW50000^LL50000^FDhi^FS^XZ");Reject("^XA^FO2,2^BQN,2,5^FDMA,HELLO^FS^XZ");Reject("^XA^FO2,2^GFA,1,1,1,FFFF^FS^XZ");Reject("^XA^FO2,2^GFA,1,1,1,^FS^XZ");Reject("^XA^FO2,2^GFA,1,1,1,:^FS^XZ");Reject("^XA^FO2,2^FR^FDabc^FS^XZ");Reject(native+native);
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var form=new MainForm(Path.Combine(folder,"preferences.xml"))){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();Call(form,"OpenImportedFile",file);var current=(LabelSettings)Call(form,"Read");Assert(current.Texts[0].FontName=="Georgia"&&current.Unit=="cm","UI editable import");Assert(form.GetType().GetField("settingsPath",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form)==null,"import save must not overwrite ZPL");Snap(form,"editable-import");bool shown=false;Exception error=null;var timer=new Timer{Interval=100};timer.Tick+=delegate{timer.Stop();try{foreach(Form dialog in Application.OpenForms)if(dialog!=form){shown=true;Snap(dialog,"zpl-viewer");dialog.Close();break;}}catch(Exception e){error=e;}};timer.Start();Call(form,"OpenImportedFile",Path.Combine(folder,"native.zpl"));timer.Dispose();if(error!=null)throw error;Assert(shown,"viewer opened");Assert(((LabelSettings)Call(form,"Read")).Texts[0].Text=="Žltý kôň","preview changed editor");Call(form,"Apply",LabelSettings.Default());form.Close();}
 }
}
