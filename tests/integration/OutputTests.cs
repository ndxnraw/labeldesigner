using System;using System.IO;using System.Drawing;using System.Drawing.Printing;using System.Linq;using System.Text;using System.Xml.Linq;using EanEtikety;
class OutputTests{static string dir;static void Check(bool value,string text){if(!value)throw new Exception(text);}[STAThread]static void Main(string[] a){dir=Path.GetFullPath(a[0]);Directory.CreateDirectory(dir);try{PortabilityWarnings();PortableFonts();NativeColors();NativeTable();Run();File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS portable font warnings, scenario wrap/overflow/Unicode, matched replacement artwork in preview, Windows printing, PDF and ZPL; native colors, tables, SVG and existing output checks.");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"failed.txt"),e.ToString());Environment.ExitCode=1;}}
const string MissingProofFont="LabelDesigner Missing Font Test 37";
static void PortabilityWarnings(){
 var label=LabelSettings.Default();label.HideBarcode=true;label.Texts.Clear();
 label.Texts.Add(new TextItem{X=4,Y=4,Width=50,Height=15,FontName=MissingProofFont,Text="Šablóna"});
 Check(LabelChecks.Inspect(label).Any(issue=>issue.Element==0&&!issue.Blocking&&issue.Message.Contains(MissingProofFont)),
  "editor checks point to the element using a font absent on this computer");
 Check(PreflightReport.Inspect(OutputPlan.Create(label)).Issues.Any(issue=>issue.Record==0&&!issue.Blocking&&issue.Message.Contains(MissingProofFont)),
  "preflight preserves the missing font warning for the prepared artwork");
}
static void PortableFonts(){
 var template=LabelSettings.Default();template.HideBarcode=true;template.Texts.Clear();template.Dpi=254;
 var style=new NamedTextStyle{Name="Product heading",FontName=MissingProofFont,Size=14};
 template.NamedTextStyles.Add(style);
 var unused=new NamedTextStyle{Name="Alternate heading",FontName="Unused missing font"};
 template.NamedTextStyles.Add(unused);
 template.Texts.Add(new TextItem{X=5,Y=4,Width=48,Height=11,Size=14,FontName=MissingProofFont,Text="iiii iiiii"});
 template.Texts.Add(new TextItem{X=5,Y=17,Width=48,Height=13,Text="Pôvod etikety"});
 var headline=template.Texts[1];
 StyledText.Toggle(headline,0,5,TextEmphasis.Bold);
 StyledText.Toggle(headline,6,6,TextEmphasis.Italic);
 NamedTextStyle.Assign(template,new[]{1},style.Id);
 var inventory=FontPortability.Inventory(template);
 Check(inventory.Single(font=>font.Name==MissingProofFont) is { Available:false } use&&
  use.Elements.SequenceEqual(new[]{0,1})&&use.StyleIds.SequenceEqual(new[]{style.Id}),"missing face groups direct and named style uses");
 Check(inventory.Any(font=>!font.Available&&font.StyleIds.Contains(unused.Id)&&font.Elements.Count==0),"inventory includes a currently unused named style");
 var proposed=ProjectXml.Clone(template);
 var map=new System.Collections.Generic.Dictionary<string,string>{{MissingProofFont.ToUpperInvariant(),"Courier New"},{unused.FontName,"Arial"}};
 FontPortability.Replace(proposed,map);
 Check(template.Texts[0].FontName==MissingProofFont&&proposed.Texts.All(text=>text.FontName=="Courier New")&&
  proposed.NamedTextStyles.Single(item=>item.Id==unused.Id).FontName=="Arial", "confirmed family mapping replaces all uses case-insensitively on the copy");
 Check(NamedTextStyle.ForField(proposed,1).Id==style.Id&&StyledText.At(proposed.Texts[1],1)==TextEmphasis.Bold&&
  StyledText.At(proposed.Texts[1],7)==TextEmphasis.Italic,"replacement keeps named style association and rich text spans");
 var scenario=new LabelScenario{Name="Long product name",Values=new(){
  new LabelScenarioValue{Element=0,Value="iiii iiiii iiiii iiiii iiiii iiiii iiiii iiiii"},
  new LabelScenarioValue{Element=1,Value="Pôvod etikety iiii iiiii iiiii iiiii iiiii iiiii 🦄"}}};
 var instant=new DateTime(2026,12,10);
 var oldSample=QuickPrint.PrepareScenario(template,scenario,instant);
 var newSample=QuickPrint.PrepareScenario(proposed,scenario,instant);
 var issues=FontPortability.InspectPrepared(newSample.Label,oldSample.Label);
 Check(issues.Any(issue=>issue.Element==0&&issue.Message==Loc.T("Po náhrade písma sa zmenilo zalomenie textu.")),"font diagnostics detect a change of actual scenario line breaks");
 Check(issues.Any(issue=>issue.Element==0&&issue.Message==Loc.T("Text sa nezmestí do poľa")),"scenario reports overflow in the fixed field");
 Check(issues.Any(issue=>issue.Element==1&&issue.Message==Loc.T("Po náhrade písma sa zmenilo zalomenie textu.")),"line breaks are compared in formatted scenario text as well");
 Check(issues.Any(issue=>issue.Element==1&&issue.Message.Contains("U+1F984")&&issue.Message.Contains("Courier New")),"glyph coverage reports absent supplementary Unicode characters in formatted text");
 Check(!issues.Any(issue=>issue.Message.Contains("U+00F4")),"replacement covers the accented Slovak character");

 string file=Path.Combine(dir,"font-replacement.ean.xml");
 Engine.Save(file,proposed);
 var reloaded=Engine.Load(file);
 Check(FontPortability.Inventory(reloaded).All(font=>font.Available),"font replacement survives project round trip");
 var plan=OutputPlan.Create(reloaded);
 using var preview=VectorArt.Raster(reloaded,254,false);
 var expected=Ink(preview,60,45);
 using(var original=VectorArt.Raster(template,254,false))
  Check(Math.Abs(Ink(original,60,45).Width-expected.Width)>1,"replacement changes outlined text in the editor preview");
 string pdf=Path.Combine(dir,"portable-font.pdf"),windows=Path.Combine(dir,"portable-font-windows.pdf"),zpl=Path.Combine(dir,"portable-font.zpl");
 SceneOutput.Pdf(pdf,plan);
 using(var document=new LabelPrintDocument(reloaded,plan)){
  document.PrinterSettings.PrinterName="Microsoft Print to PDF";
  document.ValidatePrinter();
  document.DefaultPageSettings.PaperSize=document.PrinterSettings.PaperSizes.Cast<PaperSize>().First(paper=>paper.Kind==PaperKind.A4);
  document.PrinterSettings.PrintToFile=true;document.PrinterSettings.PrintFileName=windows;
  document.PrintController=new StandardPrintController();
  document.Print();
 }
 foreach(string output in new[]{pdf,windows}){
  var source=PdfLabelSource.Open(output);
  var size=source.PageSizeMm(0);
  using var bitmap=source.RenderPreview(0);
  EqualInk(Ink(bitmap,size.Width,size.Height),Path.GetFileName(output));
 }
 JobOutput.Export(zpl,"zpl",plan,254);
 using(var bitmap=ZplImport.Render(File.ReadAllText(zpl),254,60,45,out _))EqualInk(Ink(bitmap,60,45),"Zebra ZPL");

 static RectangleF Ink(Bitmap bitmap,double width,double height){
  int minX=bitmap.Width,minY=bitmap.Height,maxX=-1,maxY=-1;
  for(int y=0;y<Math.Min(bitmap.Height,Math.Ceiling(37*bitmap.Height/height));y++)
   for(int x=0;x<Math.Min(bitmap.Width,Math.Ceiling(55*bitmap.Width/width));x++){
    if(bitmap.GetPixel(x,y).R>=100)continue;
    minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);
   }
  Check(maxX>=minX&&maxY>=minY,"replacement output contains visible text");
  return RectangleF.FromLTRB((float)(minX*width/bitmap.Width),(float)(minY*height/bitmap.Height),
   (float)(maxX*width/bitmap.Width),(float)(maxY*height/bitmap.Height));
 }
 void EqualInk(RectangleF value,string output)=>Check(Math.Abs(value.Left-expected.Left)<.9&&Math.Abs(value.Top-expected.Top)<.9&&
  Math.Abs(value.Right-expected.Right)<.9&&Math.Abs(value.Bottom-expected.Bottom)<.9,output+" keeps the same replacement artwork bounds as preview");
}
static void NativeTable(){
 var label=LabelSettings.Default();
 label.HideBarcode=true;
 label.Dpi=254;
 label.Texts.Clear();
 var input=new TemplateInput{Name="Batch number",DefaultValue="000127"};
 label.Inputs.Add(input);
 var table=new SymbolItem{X=5,Y=5,Width=50,Height=30,Table=new LabelTableContent{LeftColumnPercent=40,FontSize=10}};
 table.Table.Rows.Add(new LabelTableRow{Left=new LabelTableCell{Text="Batch"},Right=new LabelTableCell{InputId=input.Id}});
 table.Table.Rows.Add(new LabelTableRow{Left=new LabelTableCell{Text="Weight"},Right=new LabelTableCell{Text="20 kg"}});
 table.Table.Rows.Add(new LabelTableRow{Left=new LabelTableCell{Text="Use by"},Right=new LabelTableCell{Text="2026-12-31"}});
 label.Symbols.Add(table);
 var symbolCopy=table.Copy();
 symbolCopy.Table.Rows[0].Right.Text="changed copy";
 Check(table.Table.Rows[0].Right.Text==""&&table.Table.Rows[0].Right.InputId==input.Id,"copied table owns its cells");

 string project=Path.Combine(dir,"table.ean.xml");
 Engine.Save(project,label);
 var loaded=Engine.Load(project);
 var body=loaded.Symbols.Single().Table;
 Check(body.LeftColumnPercent==40&&body.ShowDividers&&body.Rows.Count==3&&body.Rows[0].Right.InputId==input.Id,
  "table settings and named binding survive saving and loading");
 Check(!LabelChecks.Inspect(loaded).Any(),"ordinary text fits the fixed table");
 var plan=OutputPlan.Create(loaded);
 Check(plan.Placements.Count==1,"a label with only a table is printable");
 Check(plan.Placements[0].Label.Symbols[0].Table.Rows[0].Right.Text=="000127",
  "the shared output receives the bound cell value including leading zeros");

 bool HasInk(Bitmap bitmap,double widthMm,double heightMm,double x,double y,double tolerance=.1){
  int left=Math.Max(0,(int)Math.Floor((x-tolerance)*bitmap.Width/widthMm));
  int right=Math.Min(bitmap.Width-1,(int)Math.Ceiling((x+tolerance)*bitmap.Width/widthMm));
  int top=Math.Max(0,(int)Math.Floor((y-tolerance)*bitmap.Height/heightMm));
  int bottom=Math.Min(bitmap.Height-1,(int)Math.Ceiling((y+tolerance)*bitmap.Height/heightMm));
  for(int row=top;row<=bottom;row++)
   for(int column=left;column<=right;column++)
    if(bitmap.GetPixel(column,row).R<130)return true;
  return false;
 }
 void CheckRules(Bitmap image,double width,double height,string output,double tolerance=.1){
  Check(HasInk(image,width,height,25,32,tolerance)&&HasInk(image,width,height,45,15,tolerance)&&
   HasInk(image,width,height,45,25,tolerance)&&!HasInk(image,width,height,24,32,tolerance),
   output+" preserves the 40% divider and equal row heights");
  Check(HasInk(image,width,height,10,8,2.1)&&HasInk(image,width,height,29,8,2.1),
   output+" renders literal and bound cell text away from the separator lines");
 }
 using(var image=Engine.Render(loaded))CheckRules(image,60,45,"editor scene");
 using(var document=new LabelPrintDocument(loaded,plan))
 using(var image=new Bitmap(600,450)){
  image.SetResolution(254,254);
  using(var drawing=Graphics.FromImage(image)){drawing.Clear(Color.White);document.RenderPage(drawing,0);}
  CheckRules(image,60,45,"Windows print renderer");
 }
 string windowsPdf=Path.Combine(dir,"table-windows-driver.pdf");
 using(var document=new LabelPrintDocument(loaded,plan)){
  document.PrinterSettings.PrinterName="Microsoft Print to PDF";
  document.ValidatePrinter();
  document.DefaultPageSettings.PaperSize=document.PrinterSettings.PaperSizes.Cast<PaperSize>().First(paper=>paper.Kind==PaperKind.A4);
  document.PrinterSettings.PrintToFile=true;
  document.PrinterSettings.PrintFileName=windowsPdf;
  document.PrintController=new StandardPrintController();
  document.Print();
 }
 var driver=PdfLabelSource.Open(windowsPdf);
 var driverSize=driver.PageSizeMm(0);
 using(var image=driver.RenderPreview(0))CheckRules(image,driverSize.Width,driverSize.Height,"Windows PDF driver",.4);

 string pdf=Path.Combine(dir,"table.pdf");
 JobOutput.Export(pdf,"pdf",plan,loaded.Dpi);
 var exported=PdfLabelSource.Open(pdf);
 var page=exported.PageSizeMm(0);
 Check(Math.Abs(page.Width-60)<.1&&Math.Abs(page.Height-45)<.1,"PDF preserves the physical page size");
 using(var image=exported.RenderPreview(0))CheckRules(image,page.Width,page.Height,"vector PDF",.15);
 string svg=Path.Combine(dir,"table.svg");
 JobOutput.Export(svg,"svg",plan,loaded.Dpi);
 var root=XDocument.Load(svg).Root;
 var svgNamespace=root.Name.Namespace;
 var paths=root.Descendants(svgNamespace+"path").ToList();
 Check((string)root.Attribute("viewBox")=="0 0 60 45"&&paths.Count==7,"vector SVG exports the frame and six cells");
 var rules=(string)paths[0].Attribute("d");
 Check(rules.Contains("M24.875 5 L25.125 5")&&rules.Contains("M5 14.875")&&rules.Contains("M5 24.875"),
  "SVG preserves the divider and equal row heights");
 var rightSecondClip=root.Descendants(svgNamespace+"clipPath")
  .Single(clip=>(string)clip.Attribute("id")=="c4").Element(svgNamespace+"rect");
 Check((string)rightSecondClip.Attribute("x")=="25.7"&&(string)rightSecondClip.Attribute("y")=="15.7"&&
  (string)rightSecondClip.Attribute("width")=="28.6"&&(string)rightSecondClip.Attribute("height")=="8.6",
  "SVG clips the second right cell to its padded bounds");
 string zpl=Path.Combine(dir,"table.zpl");
 JobOutput.Export(zpl,"zpl",plan,loaded.Dpi);
 using(var image=ZplImport.Render(File.ReadAllText(zpl),254,60,45,out _)){
  Check(image.Size==new Size(600,450),"ZPL uses the exact page at its selected DPI");
  CheckRules(image,60,45,"Zebra ZPL");
 }

 var blank=ProjectXml.Clone(loaded);
 blank.Inputs[0].DefaultValue="";
 var blankTable=blank.Symbols[0].Table;
 blankTable.ShowDividers=false;
 foreach(var row in blankTable.Rows){row.Left.Text=" ";row.Right.Text="";}
 var blankDraft=QuickPrint.PrepareEditor(blank,DateTime.Today);
 Check(!blankDraft.CanPrint&&blankDraft.Issues.Any(issue=>issue.Message==Loc.T("Dokument neobsahuje nič na tlač.")),
  "a table without rules or resolved values is detected as blank");
 var blankBatch=BatchProcessing.Prepare(blank,null,false,new(),-1,1,DateTime.Today).Single();
 Check(blankBatch.Label==null&&blankBatch.Error==Loc.T("Dokument neobsahuje nič na tlač.")&&blankBatch.Row==1,
  "a blank resolved table produces an actionable batch row error");
 bool blankRejected=false;
 try{OutputPlan.Create(blank);}catch(InvalidDataException){blankRejected=true;}
 Check(blankRejected,"the output plan rejects a blank table-only label");
 blankTable.ShowDividers=true;
 Check(OutputPlan.Create(blank).Placements.Count==1,"dividers alone are genuine printable artwork");

 body.Rows[1].Right.Text=string.Join(" ",Enumerable.Repeat("Long description",15));
 var overflow=LabelChecks.Inspect(loaded).Single();
 Check(!overflow.Blocking&&overflow.Element==-3&&overflow.Message.Contains("2"),
  "table overflow identifies a specific cell in its original element");
 using(var scene=VectorArt.Build(loaded)){
  Check(scene.Shapes.All(shape=>shape.Element==-3&&shape.Clip.Left>=5&&shape.Clip.Right<=55&&shape.Clip.Top>=5&&shape.Clip.Bottom<=35),
   "overflow is clipped to the fixed table frame and never adds page artwork");
  Check(scene.Shapes.Any(shape=>shape.Clip.Top>15&&shape.Clip.Bottom<25&&shape.Clip.X>25),
   "right column overflow remains clipped in the second row");
 }
 loaded.Symbols[0].Table.ShowDividers=false;
 using(var image=Engine.Render(loaded))Check(!HasInk(image,60,45,25,32),"row and column rules can be hidden");
 loaded.Symbols[0].Table.LeftColumnPercent=double.NaN;
 bool invalid=false;
 try{Engine.ValidateDraft(loaded);}catch(InvalidDataException){invalid=true;}
 Check(invalid,"nonfinite column split is rejected in draft validation");
}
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
