using System;using System.IO;using System.Drawing;using System.Drawing.Printing;using System.Linq;using System.Text;using EanEtikety;
class OutputTests{static string dir;static void Check(bool value,string text){if(!value)throw new Exception(text);}[STAThread]static void Main(string[] a){dir=Path.GetFullPath(a[0]);Directory.CreateDirectory(dir);try{NativeColors();Run();File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS native RGB color, SVG, PDF, ZPL conversion, Windows printing, empty document, immutable snapshot, three pages and physical page sizes; Microsoft Print to PDF only.");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"failed.txt"),e.ToString());Environment.ExitCode=1;}}
static void NativeColors(){
 const string red="#CC2244",blue="#3366CC",gold="#F0CC44",green="#119944";
 var label=LabelSettings.Default();
 label.HideBarcode=true;
 label.Dpi=254;
 label.Texts.Clear();
 label.Texts.Add(new TextItem{Text="RED",X=6,Y=5,Width=32,Height=10,Size=16,ColorHex=red});
 label.Texts.Add(new TextItem{Text="GREEN",X=6,Y=14,Width=32,Height=10,Size=16,MinimumFitSize=10,ColorHex=green});
 label.Symbols.Add(new SymbolItem{X=8,Y=26,Width=24,Height=12,Shape=new ShapeContent{Stroke=2,Fill=ShapeFill.Black,StrokeColorHex=blue,FillColorHex=gold}});
 label.Symbols.Add(new SymbolItem{X=35,Y=27,Width=15,Height=1,Shape=new ShapeContent{IsLine=true,StrokeColorHex=green}});
 label.Palette.AddRange(new[]{red,blue,gold,green});
 string path=Path.Combine(dir,"color-template.ean.xml");
 Engine.Save(path,label);
 var loaded=Engine.Load(path);
 Check(loaded.Palette.SequenceEqual(label.Palette)&&loaded.Texts[0].ColorHex==red&&loaded.Symbols[0].Shape.FillColorHex==gold,"XML round-trip preserves RGB hex and palette order");
 using(var scene=VectorArt.Build(loaded)){
  Check(scene.Shapes.Any(shape=>shape.Element==0&&shape.Fill.ToArgb()==LabelColors.Resolve(red,Color.Black).ToArgb()),"direct text has its RGB color");
  Check(scene.Shapes.Any(shape=>shape.Element==1&&shape.Fill.ToArgb()==LabelColors.Resolve(green,Color.Black).ToArgb()),"fitted text has its RGB color");
 }
 using(var document=new LabelPrintDocument(loaded))
 using(var image=new Bitmap(600,450)){
  image.SetResolution(254,254);
  using(var drawing=Graphics.FromImage(image)){drawing.Clear(Color.White);document.RenderPage(drawing,0);}
  Check(LabelColors.Hex(image.GetPixel(88,320))==blue&&LabelColors.Hex(image.GetPixel(170,320))==gold&&LabelColors.Hex(image.GetPixel(390,275))==green,"the Windows renderer retains stroke, fill and line RGB color");
  image.Save(Path.Combine(dir,"color-windows-print.png"));
 }
 string windowsPdf=Path.Combine(dir,"color-windows-driver.pdf");
 using(var document=new LabelPrintDocument(loaded)){
  document.PrinterSettings.PrinterName="Microsoft Print to PDF";
  document.ValidatePrinter();
  document.DefaultPageSettings.PaperSize=document.PrinterSettings.PaperSizes.Cast<PaperSize>().First(paper=>paper.Kind==PaperKind.A4);
  document.DefaultPageSettings.Color=true;
  document.PrinterSettings.PrintToFile=true;
  document.PrinterSettings.PrintFileName=windowsPdf;
  document.PrintController=new StandardPrintController();
  document.Print();
 }
 var windowsOutput=PdfLabelSource.Open(windowsPdf);
 Check(windowsOutput.PageCount==1,"the Windows PDF driver prints one page");
 using(var image=windowsOutput.RenderPreview(0)){
  var remaining=new[]{red,blue,gold,green}.Select(color=>LabelColors.Resolve(color,Color.Black)).ToList();
  for(int y=0;y<image.Height/5&&remaining.Count>0;y++)
   for(int x=0;x<image.Width/3&&remaining.Count>0;x++){
    var pigment=image.GetPixel(x,y);
    remaining.RemoveAll(color=>Math.Abs(color.R-pigment.R)+Math.Abs(color.G-pigment.G)+Math.Abs(color.B-pigment.B)<=9);
   }
  Check(remaining.Count==0,"the Windows PDF driver preserves all four RGB colors");
 }
 string svg=VectorArt.Svg(loaded);
 foreach(string color in loaded.Palette)Check(svg.Contains("fill=\""+color+"\"",StringComparison.Ordinal),"SVG color "+color);
 string pdf=Path.Combine(dir,"color-native.pdf");
 VectorArt.Pdf(pdf,loaded);
 string operators=Encoding.ASCII.GetString(File.ReadAllBytes(pdf));
 foreach(string color in loaded.Palette){
  var rgb=LabelColors.Resolve(color,Color.Black);
  string expected=SceneOutput.F(rgb.R/255d)+" "+SceneOutput.F(rgb.G/255d)+" "+SceneOutput.F(rgb.B/255d)+" rg";
  Check(operators.Contains(expected,StringComparison.Ordinal),"native PDF vector color "+color);
 }
 string zplPath=Path.Combine(dir,"color-native.zpl");
 JobOutput.Export(zplPath,"zpl",OutputPlan.Create(loaded),loaded.Dpi);
 string zpl=File.ReadAllText(zplPath);
 using(var image=ZplImport.Render(zpl,loaded.Dpi,loaded.Width,loaded.Height,out _)){
  Check(zpl.Contains("^PW600\n^LL450\n",StringComparison.Ordinal)&&image.Size==new Size(600,450),
   "standalone ZPL preserves the exact 60 × 45 mm artwork at 254 DPI");
  Check(image.GetPixel(88,320).ToArgb()==Color.Black.ToArgb()&&image.GetPixel(170,320).ToArgb()==Color.White.ToArgb(),
   "standalone monochrome ZPL prints the dark outline and drops the light fill");
  bool textInk=false;
  for(int y=50;y<150&&!textInk;y++)
   for(int x=60;x<380&&!textInk;x++)textInk=image.GetPixel(x,y).ToArgb()==Color.Black.ToArgb();
  Check(textInk,"standalone monochrome ZPL prints the dark red text");
 }
 var legacy=LabelSettings.Default();
 legacy.Symbols.Add(new SymbolItem{X=6,Y=25,Width=10,Height=8,Shape=new ShapeContent{Stroke=1,Fill=ShapeFill.White}});
 Check(!ProjectXml.Encode(legacy).Contains("ColorHex")&&!ProjectXml.Encode(legacy).Contains("<Palette>"),"legacy defaults do not add RGB or palette fields to XML");
 var legacyLoad=ProjectXml.Decode<LabelSettings>(ProjectXml.Encode(legacy));
 using(var scene=VectorArt.Build(legacyLoad))Check(scene.Shapes.All(shape=>shape.Fill.ToArgb()==Color.Black.ToArgb()||shape.Fill.ToArgb()==Color.White.ToArgb()),"legacy blank color fields preserve black and white");
 var ean=LabelSettings.Default();
 ean.Texts.Clear();
 var box=new SymbolItem{X=4,Y=4,Width=52,Height=36,Shape=new ShapeContent{Stroke=0,Fill=ShapeFill.Black,FillColorHex="#FFFFFF"}};
 ean.Symbols.Add(box);
 bool QuietWarning()=>LabelChecks.Inspect(ean).Any(issue=>issue.Element==-3&&issue.Message==Loc.T("Prvok zasahuje do voľného priestoru kódu"));
 Check(!QuietWarning()&&LabelChecks.Inspect(ean).Any(issue=>issue.Element==-3&&issue.Message==Loc.T("Čiara alebo obdĺžnik prekrýva kód.")),
  "explicit RGB white leaves quiet space clear but can hide foreground bars");
 box.Shape.FillColorHex=blue;
 Check(QuietWarning(),"colored fill in the code's quiet area is reported");
 box.Shape.FillColorHex="#FFFFFF";
 box.Shape.Stroke=1;
 box.Shape.StrokeColorHex=blue;
 Check(!QuietWarning(),"only the colored part of a mixed-color shape occupies quiet space");
 loaded.Palette.Add(red.ToLowerInvariant());
 bool rejected=false;
 try{Engine.ValidateDraft(loaded);}catch(InvalidDataException){rejected=true;}
 Check(rejected,"duplicate palette colors are rejected independent of case");
 Check(LabelColors.TryNormalize("#0a3bc5",out string normalized)&&normalized=="#0A3BC5"&&
  !LabelColors.TryNormalize("#0070F0AA",out _)&&!LabelColors.TryNormalize("# 070F0",out _),
  "strict color entry canonicalizes RGB and rejects transparency and whitespace");
}
static void Run(){var empty=LabelSettings.Default();empty.Ean="";empty.Texts.Clear();bool rejected=false;try{using(var d=new LabelPrintDocument(empty)){} }catch(InvalidOperationException){rejected=true;}Check(rejected,"empty document");using(var cancelled=new LabelPrintDocument(LabelSettings.Default())){cancelled.PrintController=new PreviewPrintController();cancelled.BeginPrint+=delegate(object sender,PrintEventArgs e){e.Cancel=true;};cancelled.Print();Check(cancelled.Cancelled,"cancel before submission");}foreach(bool landscape in new[]{false,true}){var s=LabelSettings.Default();s.UsePaper=true;s.PageWidth=210;s.PageHeight=297;s.MarginX=12;s.MarginY=15;s.Copies=3;s.Symbols.Add(new SymbolItem{X=45,Y=28,Width=10,Height=10*DepositArt.Aspect});using(var doc=new LabelPrintDocument(s)){s.MarginX=90;Check(doc.LabelBounds(0).X==12,"snapshot immutable");doc.PrinterSettings.PrinterName="Microsoft Print to PDF";Check(doc.PrinterSettings.IsValid,"PDF driver");foreach(PaperSize size in doc.PrinterSettings.PaperSizes)if(size.Kind==PaperKind.A4){doc.DefaultPageSettings.PaperSize=size;break;}doc.DefaultPageSettings.Landscape=landscape;doc.ValidatePrinter();var control=new PreviewPrintController{UseAntiAlias=true};doc.PrintController=control;doc.Print();var pages=control.GetPreviewPageInfo();Check(pages.Length==3,"3 pages");int width=landscape?1170:827,height=landscape?827:1170;using(var bmp=new Bitmap(width,height))using(var g=Graphics.FromImage(bmp)){g.Clear(Color.White);g.DrawImage(pages[0].Image,new Rectangle(0,0,width,height));bmp.Save(Path.Combine(dir,landscape?"landscape-preview.png":"portrait-preview.png"));}foreach(var p in pages)p.Image.Dispose();doc.PrinterSettings.Copies=1;doc.PrinterSettings.PrintToFile=true;doc.PrinterSettings.PrintFileName=Path.Combine(dir,landscape?"landscape.pdf":"portrait.pdf");doc.PrintController=new StandardPrintController();doc.Print();}}}}
