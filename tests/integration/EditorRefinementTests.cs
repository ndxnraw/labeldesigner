using System;using System.IO;using System.Linq;using System.Drawing;using System.Windows.Forms;using System.Reflection;using EanEtikety;
class EditorRefinementTests {
 static void EditablePdfImport(string dir){
  using var owner=new MainForm(Path.Combine(dir,"pdf-import-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;
  owner.Location=new Point(-20000,-20000);
  owner.Show();
  string source=Path.Combine(dir,"source-a4-labels.pdf");
  var a4=new LabelSettings{Width=210,Height=297,Copies=2,HideBarcode=true};
  a4.Texts.Add(new TextItem{Text="PDF artwork",X=35,Y=45,Width=40,Height=10,Size=15});
  SceneOutput.Pdf(source,OutputPlan.Create(a4));
  byte[] original=File.ReadAllBytes(source);
  var starting=ProjectXml.Encode((LabelSettings)Call(owner,"Read"));
  string output=Path.Combine(dir,"pdf-label-project.ean.xml");
  typeof(MainForm).GetField("showExportSave",BindingFlags.Instance|BindingFlags.NonPublic)
   .SetValue(owner,(Func<SaveFileDialog,IWin32Window,DialogResult>)((picker,parent)=>{
    picker.FileName=output;
    return DialogResult.OK;
   }));
  T Find<T>(Form dialog,string name) where T:Control=>(T)dialog.Controls.Find(name,true).Single();
  void CheckLabel(LabelSettings label,string purpose){
   Check(Math.Abs(label.Width-60)<.01&&Math.Abs(label.Height-45)<.01&&label.HideBarcode&&
    label.Symbols.Count==1&&label.Symbols[0].Image!=null&&Elements.Locked(label,-3),purpose);
  }
  Drive(owner,"pdfImportPreview",dialog=>{
   var page=Find<NumericUpDown>(dialog,"pdfImportPage");
   Check(page.Value==1&&page.Maximum==2,"PDF dialog opens a two-page A4 document on page one");
   page.Value=2;
   var preview=Find<Control>(dialog,"pdfImportPreview");
   var paper=(RectangleF)Call(preview,"Paper");
   Point At(float x,float y)=>Point.Round(new PointF(paper.X+paper.Width*x/210,paper.Y+paper.Height*y/297));
   var dragStart=At(28,38);
   var dragEnd=At(91,86);
   Call(preview,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,dragStart.X,dragStart.Y,0));
   Call(preview,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,dragEnd.X,dragEnd.Y,0));
   Check(Math.Abs(Find<NumericUpDown>(dialog,"pdfImportCropWidth").Value-63)<2&&
    Math.Abs(Find<NumericUpDown>(dialog,"pdfImportCropHeight").Value-48)<2,"dragging on the PDF preview sets the physical crop");
   Find<NumericUpDown>(dialog,"pdfImportCropWidth").Value=60;
   Find<NumericUpDown>(dialog,"pdfImportCropHeight").Value=45;
   Find<NumericUpDown>(dialog,"pdfImportCropX").Value=30;
   Find<NumericUpDown>(dialog,"pdfImportCropY").Value=40;
   Check(Find<NumericUpDown>(dialog,"pdfImportCropX").Value==30&&Find<NumericUpDown>(dialog,"pdfImportCropY").Value==40,
    "A4 crop accepts an origin and paper dimensions in millimetres");
   Find<Button>(dialog,"pdfImportSaveProject").PerformClick();
   CheckLabel(Engine.Load(output),"PDF crop saves a real-size project with locked artwork");
   Drive(owner,"libraryTemplateName",template=>{
    Find<TextBox>(template,"libraryTemplateName").Text="Crop from A4 PDF";
    ((Button)template.AcceptButton).PerformClick();
   },()=>{Find<Button>(dialog,"pdfImportSaveTemplate").PerformClick();return null;});
   string templatePath=Path.Combine(F<WorkspaceStore>(owner,"workspace").TemplatesPath,"Crop from A4 PDF.ean.xml");
   var libraryLabel=Engine.Load(templatePath);
   CheckLabel(libraryLabel,"PDF import saves the same crop in the template library");
   Check(libraryLabel.Symbols[0].Image.Data==Engine.Load(output).Symbols[0].Image.Data,
    "project and template embed the same selected PDF artwork");
   Check(ProjectXml.Encode((LabelSettings)Call(owner,"Read"))==starting,"saving PDF import leaves the active project intact");
   Snapshot(dialog,Path.Combine(dir,"pdf-import-crop.png"));
   Find<Button>(dialog,"pdfImportOpen").PerformClick();
  },()=>Call(owner,"OpenImportedFile",source),dialog=>Find<Button>(dialog,"pdfImportOpen").Enabled);
  var opened=(LabelSettings)Call(owner,"Read");
  CheckLabel(opened,"PDF crop opens as a new real-size editor document");
  Check(F<string>(owner,"settingsPath")==null&&F<bool>(owner,"dirty")&&File.ReadAllBytes(source).SequenceEqual(original),
   "editing the imported graphics leaves the source PDF unchanged");
  Call(owner,"Apply",LabelSettings.Default());
  owner.Close();
 }
 static void EditableZplImport(string dir){
  using var owner=new MainForm(Path.Combine(dir,"zpl-import-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;
  owner.Location=new Point(-20000,-20000);
  owner.Show();
  var sourcePath=Path.Combine(dir,"external-label.prn");
  var source="^XA^PW480^LL320^FO32,32^A0N,24,24^FDPacking slip^FS^XZ";
  File.WriteAllText(sourcePath,source,new System.Text.UTF8Encoding(true));
  var originalBytes=File.ReadAllBytes(sourcePath);
  var starting=ProjectXml.Encode((LabelSettings)Call(owner,"Read"));
  T Find<T>(Form dialog,string name) where T:Control=>(T)dialog.Controls.Find(name,true).Single();
  const string originalPreview="zplImportOriginal";

  Drive(owner,originalPreview,dialog=>{
   var original=Find<PictureBox>(dialog,originalPreview);
   var converted=Find<PictureBox>(dialog,"zplImportConverted");
   var resolution=Find<ComboBox>(dialog,"zplImportDpi");
   Check(original.Image?.Size==new Size(480,320)&&converted.Image?.Size==original.Image.Size&&original.Size==converted.Size,
    "original and editable ZPL previews use the same dot dimensions and viewport");
   var previous=converted.Image;
   int other=resolution.SelectedIndex==2?1:2;
   resolution.SelectedIndex=other;
   Check(converted.Image!=null&&converted.Image!=previous&&converted.Image.Size==original.Image.Size,
    "changing printer DPI refreshes both previews");
   Check(!F<bool>(owner,"dirty")&&ProjectXml.Encode((LabelSettings)Call(owner,"Read"))==starting,
    "ZPL preview and DPI changes leave the current document intact");
   dialog.Size=dialog.MinimumSize;
   Application.DoEvents();
   foreach(string action in new[]{"zplImportOpen","zplImportSaveProject","zplImportSaveTemplate","zplImportCopySource","zplImportClose"}){
    var button=Find<Button>(dialog,action);
    Check(dialog.ClientRectangle.Contains(dialog.RectangleToClient(button.RectangleToScreen(button.ClientRectangle))),
     "ZPL import action is visible at minimum size: "+action);
   }
   Snapshot(dialog,Path.Combine(dir,"zpl-import-comparison.png"));
   Find<Button>(dialog,"zplImportClose").PerformClick();
  },()=>Call(owner,"OpenImportedFile",sourcePath));
  Check(!F<bool>(owner,"dirty")&&ProjectXml.Encode((LabelSettings)Call(owner,"Read"))==starting,
   "closing ZPL import leaves the current document intact");

  var savedPath=Path.Combine(dir,"converted-label.ean.xml");
  var copyPath=Path.Combine(dir,"copy-of-label.prn");
  string output=savedPath;
  typeof(MainForm).GetField("showExportSave",BindingFlags.Instance|BindingFlags.NonPublic)
   .SetValue(owner,(Func<SaveFileDialog,IWin32Window,DialogResult>)((picker,parent)=>{
    picker.FileName=output;
    return DialogResult.OK;
   }));
  Drive(owner,originalPreview,dialog=>{
   Find<ComboBox>(dialog,"zplImportDpi").SelectedIndex=2;
   Find<Button>(dialog,"zplImportSaveProject").PerformClick();
   var saved=Engine.Load(savedPath);
   Check(saved.Dpi==300&&Math.Abs(saved.Width-40.64)<.001&&saved.Texts.Single().Text=="Packing slip",
    "the import saves editable text and original-dot dimensions at the chosen DPI");
   Drive(owner,"libraryTemplateName",template=>{
    Find<TextBox>(template,"libraryTemplateName").Text="Editable Zebra label";
    ((Button)template.AcceptButton).PerformClick();
   },()=>{Find<Button>(dialog,"zplImportSaveTemplate").PerformClick();return null;});
   var templatePath=Path.Combine(F<WorkspaceStore>(owner,"workspace").TemplatesPath,"Editable Zebra label.ean.xml");
   Check(Engine.Load(templatePath).Texts.Single().Text=="Packing slip",
    "the template library receives the converted document rather than the current editor contents");
   output=sourcePath;
   Find<Button>(dialog,"zplImportCopySource").PerformClick();
   Check(File.ReadAllBytes(sourcePath).SequenceEqual(originalBytes),"saving a PRN copy over its source is rejected");
   output=copyPath;
   Find<Button>(dialog,"zplImportCopySource").PerformClick();
   Check(File.ReadAllBytes(copyPath).SequenceEqual(originalBytes),"saving a PRN copy preserves the original bytes");
   Check(!F<bool>(owner,"dirty")&&ProjectXml.Encode((LabelSettings)Call(owner,"Read"))==starting,
    "saving the converted project and template leaves the current editor intact");
   Find<Button>(dialog,"zplImportOpen").PerformClick();
  },()=>Call(owner,"OpenImportedFile",sourcePath));
  var opened=(LabelSettings)Call(owner,"Read");
  Check(opened.Dpi==300&&opened.Texts.Single().Text=="Packing slip"&&F<bool>(owner,"dirty")&&F<string>(owner,"settingsPath")==null,
   "opening the conversion in the editor creates a new unsaved document");
  Check(File.ReadAllBytes(sourcePath).SequenceEqual(originalBytes),"importing does not overwrite the PRN source");

  F<DataGridView>(owner,"grid").Rows[0].Cells[0].Value="Unsaved edits";
  var secondPath=Path.Combine(dir,"second-label.prn");
  File.WriteAllText(secondPath,source.Replace("Packing slip","Second label"));
  Drive(owner,originalPreview,dialog=>{
   var resolution=Find<ComboBox>(dialog,"zplImportDpi");
   resolution.SelectedIndex=1;
   Find<Button>(dialog,"zplImportOpen").PerformClick();
  },()=>Call(owner,"OpenImportedFile",secondPath));
  Check(((LabelSettings)Call(owner,"Read")).Texts.Single().Text=="Second label",
   "opening a second conversion creates a new project tab");
  Key(owner,Keys.Control|Keys.Shift|Keys.Tab);
  Check(((LabelSettings)Call(owner,"Read")).Texts.Single().Text=="Unsaved edits"&&F<bool>(owner,"dirty"),
   "opening the conversion in a new tab preserves the prior edits");

  var smallPath=Path.Combine(dir,"preview-only-label.zpl");
  var small="^XA^PW40^LL40^FO1,1^GB10,10,1^FS^XZ";
  File.WriteAllText(smallPath,small);
  Drive(owner,originalPreview,dialog=>{
   Check(Find<PictureBox>(dialog,originalPreview).Image!=null&&Find<PictureBox>(dialog,"zplImportConverted").Image==null,
    "a renderable label below the editor's size limits keeps its original preview");
   foreach(string action in new[]{"zplImportOpen","zplImportSaveProject","zplImportSaveTemplate"})
    Check(!Find<Button>(dialog,action).Enabled,"unsupported conversion disables "+action);
   Check(Find<TextBox>(dialog,"zplImportSource").Text==small&&Find<Button>(dialog,"zplImportCopySource").Enabled,
    "unsupported conversion retains the raw source and copy action");
   Snapshot(dialog,Path.Combine(dir,"zpl-import-read-only.png"));
  },()=>Call(owner,"OpenImportedFile",smallPath));
  Call(owner,"Apply",LabelSettings.Default());
 }

 static void ProductCatalogQuickPrint(string dir){
  var label=LabelSettings.Default();
  label.Kind=128;label.BarWidth=46;label.BarX=5;
  var code=new TemplateInput{Name="SKU",DefaultValue="00001",Required=true};
  var name=new TemplateInput{Name="Name",DefaultValue="Product"};
  var lot=new TemplateInput{Name="Lot",DefaultValue="LOT"};
  var expiry=new TemplateInput{Name="Expiry",Kind=TemplateInputKind.Date};
  label.Inputs.AddRange(new[]{code,name,lot,expiry});
  Elements.Meta(label,-1).InputBinding=new(){InputId=code.Id};
  Elements.Meta(label,0).InputBinding=new(){InputId=name.Id};
  var columns=new System.Collections.Generic.Dictionary<string,int>{{code.Id,0},{name.Id,1}};
  var invalid=BatchData.CsvText("SKU;Name\r\n00042;\"First\r\nitem\"\r\n00042;Duplicate\r\n;Missing code",';');
  var rejected=ProductCatalog.Import(invalid,true,0,1,columns,label,"catalog.csv");
  Check(rejected.Catalog==null&&rejected.Issues.Exists(issue=>issue.Row==2&&issue.Message.Contains("4"))&&
   rejected.Issues.Exists(issue=>issue.Row==4&&issue.Message.Contains("2"))&&rejected.Issues.Exists(issue=>issue.Row==5),
   "catalog rejects both occurrences of a duplicate and the missing code with original CSV line numbers");
  var valid=BatchData.CsvText("SKU;Name\r\n00042;Červený výrobok\r\n42;Blue item\r\n\r\n",';');
  var accepted=ProductCatalog.Import(valid,true,0,1,columns,label,"catalog.csv");
  Check(accepted.Issues.Count==0&&accepted.Catalog.Entries.Count==2,"catalog keeps distinct text codes and skips entirely empty rows");
  var item=accepted.Catalog.Find("cerveny").Single();
  Check(item.Code=="00042"&&accepted.Catalog.Find("00042").Single().Row==2,"search matches names without accents and preserves exact leading zeros");
  var values=accepted.Catalog.ValuesFor(item);
  Check(!values.ContainsKey(lot.Id),"selection supplies only mapped inputs");
  values[lot.Id]=new("LOT-99");
  var draft=QuickPrint.Prepare(label,null,DateTime.Today,null,values);
  Check(draft.CanPrint&&Engine.Caption(draft.Label)=="00042"&&draft.Label.Texts[0].Text=="Červený výrobok",
   "the same quick print preview and output use both catalog-mapped fields");
  Check(draft.CreatePlan(3).Placements.Count==3,"catalog selection keeps the requested print quantity");

  string workbook=Path.Combine(dir,"product-catalog.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(workbook,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string path,string xml){using var writer=new StreamWriter(zip.CreateEntry(path).Open());writer.Write(xml);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Stock' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='00000'/></numFmts><cellXfs><xf/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='A1' t='inlineStr'><is><t>SKU</t></is></c></row>"+
    "<row r='3'><c r='A3' s='1'><v>42</v></c><c r='B3' t='inlineStr'><is><t>Red</t></is></c></row>"+
    "<row r='7'><c r='A7' t='inlineStr'><is><t>00042</t></is></c><c r='B7' t='inlineStr'><is><t>Other</t></is></c></row>"+
    "</sheetData></worksheet>");
  }
  var sheet=BatchData.Xlsx(workbook)[0];
  var duplicate=ProductCatalog.Import(sheet,true,0,1,columns,label,"product-catalog.xlsx");
  Check(duplicate.Catalog==null&&duplicate.Issues.Exists(issue=>issue.Row==3)&&duplicate.Issues.Exists(issue=>issue.Row==7),
   "a padded XLSX number and the equivalent text code are duplicates with the original sheet rows");
  sheet.Rows.RemoveAt(6);
  var excel=ProductCatalog.Import(sheet,true,0,1,columns,label,"product-catalog.xlsx");
  Check(excel.Catalog.ValuesFor(excel.Catalog.Entries[0])[code.Id].Value=="00042"&&excel.Catalog.Entries[0].Row==3,
   "padded XLSX code is supplied as text without losing zeros or the source row");
  var invalidDate=ProductCatalog.Import(sheet,true,0,-1,new System.Collections.Generic.Dictionary<string,int>{{expiry.Id,0}},label,"product-catalog.xlsx");
  Check(invalidDate.Catalog==null&&invalidDate.Issues.Exists(issue=>issue.Row==3&&issue.Column==0),
   "worksheet number mapped to a date reports the original row and source column");

  label.Catalog=accepted.Catalog;
  string project=Path.Combine(dir,"catalog-template.ean.xml");
  Engine.Save(project,label);
  var opened=Engine.Load(project);
  opened.Inputs[0].Name="Renamed SKU";
  Check(opened.Catalog.ValuesFor(opened.Catalog.Find("00042").Single())[code.Id].Value=="00042",
   "product data and input mapping survive reopening the template and renaming the input");
  var history=new EditHistory();history.Reset(opened);opened.Catalog=excel.Catalog;history.Record(opened);
  Check(history.Undo().Catalog.Entries.Count==2&&history.Redo().Catalog.Entries.Count==1,"undo and redo restore catalog snapshots");
  Check(QuickPrint.Prepare(opened,null,DateTime.Today,null,values).Label.Catalog==null,
   "the print snapshot contains only selected values and no catalog payload");
  string zpl=Path.Combine(dir,"catalog-output.zpl");
  File.WriteAllText(zpl,"^XA^XZ");
  ZplImport.AddProject(zpl,opened);
  Check(ZplImport.Project(File.ReadAllText(zpl)) is {Catalog:null},
   "editable ZPL metadata does not carry the catalog");

  opened.Catalog=accepted.Catalog;
  using var owner=new MainForm(Path.Combine(dir,"catalog-quick-print.xml"));
  owner.StartPosition=FormStartPosition.Manual;
  owner.Location=new Point(-20000,-20000);
  owner.Show();
  using var timer=new Timer{Interval=80};
  Exception failure=null;
  int phase=0;
  Image original=null;
  var deadline=DateTime.UtcNow.AddSeconds(30);
  timer.Tick+=delegate{
   var forms=Application.OpenForms.Cast<Form>().ToArray();
   var quick=forms.FirstOrDefault(form=>form.Controls.Find("quickPrintCatalog",true).Length!=0);
   var picker=forms.FirstOrDefault(form=>form.Controls.Find("catalogSearch",true).Length!=0);
   try{
    if(DateTime.UtcNow>deadline)throw new Exception("catalog search or quick print preview did not complete");
    if(quick==null)return;
    Control Control(string id)=>quick.Controls.Find(id,true)[0];
    var picture=(PictureBox)Control("quickPrintPreview");
    if(phase==0&&picture.Image!=null){
     original=picture.Image;
     Control("quickPrintInput"+lot.Id).Text="LOT-UI";
     Control("quickPrintQuantity").Text="7";
     phase=1;
     ((Button)Control("quickPrintCatalog")).PerformClick();
    }else if(phase==1&&picker!=null){
     var search=picker.Controls.Find("catalogSearch",true)[0];
     var results=(ListBox)picker.Controls.Find("catalogSearchResults",true)[0];
     var use=(Button)picker.Controls.Find("useCatalogItem",true)[0];
     search.Text="4";
     Check(results.Items.Count==2&&results.SelectedIndex<0&&!use.Enabled,
      "an ambiguous search requires an explicit selection");
     search.Text="42";
     Check(use.Enabled&&((ProductCatalogEntry)results.SelectedItem).Code=="42",
      "an exact code is selected ahead of partial matches");
     search.Text="cerveny";
     Check(results.Items.Count==1&&((ProductCatalogEntry)results.SelectedItem).Code=="00042",
      "the real search dialog finds the item by name");
     phase=2;
     use.PerformClick();
    }else if(phase==2&&picture.Image!=null&&picture.Image!=original&&Control("quickPrintContinue").Enabled){
     Check(Control("quickPrintInput"+code.Id).Text=="00042"&&Control("quickPrintInput"+name.Id).Text=="Červený výrobok",
      "selecting a product updates the named fields and refreshes the real quick print preview");
     Check(Control("quickPrintInput"+lot.Id).Text=="LOT-UI"&&Control("quickPrintQuantity").Text=="7",
      "selecting a product preserves the operator's lot and quantity");
     phase=3;
     timer.Stop();
     quick.DialogResult=DialogResult.Cancel;
    }
   }catch(Exception ex){
    failure=ex;
    timer.Stop();
    if(picker!=null)picker.DialogResult=DialogResult.Cancel;
    if(quick!=null)quick.DialogResult=DialogResult.Cancel;
   }
  };
  timer.Start();
  Call(owner,"ShowQuickPrint",owner,opened);
  timer.Stop();
  if(failure!=null)throw failure;
  Check(phase==3,"catalog selection was verified in quick print");
  CatalogMappingDialog(owner,opened,code.Id,name.Id);
  CatalogLibraryUpdate(owner,opened);
  owner.Close();
 }

 static void CatalogLibraryUpdate(MainForm owner,LabelSettings template){
  var workspace=F<WorkspaceStore>(owner,"workspace");
  string path=Path.Combine(workspace.TemplatesPath,"catalog.ean.xml");
  Engine.Save(path,template);
  using var timer=new Timer{Interval=80};
  bool detached=false;
  timer.Tick+=delegate{
   var window=Application.OpenForms.Cast<Form>().FirstOrDefault(form=>form.Controls.Find("detachProductCatalog",true).Length>0);
   if(window==null)return;
   timer.Stop();
   detached=true;
   ((Button)window.Controls.Find("detachProductCatalog",true)[0]).PerformClick();
  };
  timer.Start();
  Call(owner,"ConfigureLibraryProductCatalog",owner,path);
  timer.Stop();
  Check(detached&&Engine.Load(path).Catalog==null&&Engine.Load(path+".bak").Catalog.Entries.Count==2,
   "catalog management updates an existing library template in place and keeps its previous file as backup");
 }

 static void CatalogMappingDialog(MainForm owner,LabelSettings previous,string code,string name){
  var table=BatchData.CsvText("Name;SKU\r\nReplacement;00099",';');
  using var timer=new Timer{Interval=80};
  Exception failure=null;
  var deadline=DateTime.UtcNow.AddSeconds(20);
  timer.Tick+=delegate{
   var window=Application.OpenForms.Cast<Form>().FirstOrDefault(form=>form.Controls.Find("catalogMapping",true).Length>0);
   if(window==null)return;
   try{
    if(DateTime.UtcNow>deadline)throw new Exception("catalog mapping dialog did not show a sample");
    var grid=(DataGridView)window.Controls.Find("catalogMapping",true)[0];
    if(grid.Rows[0].Cells[2].Value==null)return;
    Check((string)grid.Rows[0].Cells[2].Value=="00099"&&(string)grid.Rows[1].Cells[2].Value=="Replacement",
     "the catalog mapping dialog restores code and name columns by header and previews the first record");
    var save=(Button)window.Controls.Find("saveProductCatalog",true)[0];
    Check(save.Enabled,"a restored mapping can import a replacement catalog");
    timer.Stop();
    save.PerformClick();
   }catch(Exception ex){
    failure=ex;timer.Stop();window.DialogResult=DialogResult.Cancel;
   }
  };
  timer.Start();
  var imported=(ProductCatalog)Call(owner,"MapProductCatalog",owner,previous,
   new System.Collections.Generic.List<DataTableSource>{table},true,"replacement.csv");
  timer.Stop();
  if(failure!=null)throw failure;
  Check(imported!=null&&imported.Entries.Count==1&&previous.Catalog.Entries.Count==2,
   "import prepares a replacement without changing the current catalog until confirmed");
  var values=imported.ValuesFor(imported.Entries[0]);
  Check(values[code].Value=="00099"&&values[name].Value=="Replacement","restored input mappings follow reordered columns");
 }

 static void NamedInputArtworkBindings(string dir){
  var label=LabelSettings.Default();
  label.Width=100;label.Height=80;
  label.Kind=128;label.Ean="ORIGINAL";label.BarX=5;label.BarY=18;label.BarWidth=55;label.BarHeight=18;
  label.Texts[0].Text="Original text";
  label.Texts[0].AutoWidth=false;label.Texts[0].X=5;label.Texts[0].Y=3;label.Texts[0].Width=80;
  label.Symbols.Add(new SymbolItem{X=68,Y=22,Width=23,Height=23,Matrix=new MatrixContent{Type="QR",Data="Original QR"}});
  var additionalCode=BarcodeContent.From(label);
  additionalCode.Kind=39;additionalCode.Ean="ORIGINAL";
  label.Symbols.Add(new SymbolItem{X=5,Y=52,Width=55,Height=20,Code=additionalCode});
  var input=new TemplateInput{Name="Product code",Kind=TemplateInputKind.Text,DefaultValue="00123",Required=true};
  label.Inputs.Add(input);
  Elements.Meta(label,0).InputBinding=new NamedInputBinding{InputId=input.Id,Prefix="Product [",Suffix="]"};
  foreach(int index in new[]{-1,-3,-4})Elements.Meta(label,index).InputBinding=new NamedInputBinding{InputId=input.Id};
  label.QuickPrintFields.AddRange(new[]{0,-1,-3,-4});
  var instant=DateTime.Today;

  void BoundArtwork(LabelSettings prepared,string expected,string route){
   Check(prepared!=null&&prepared.Texts[0].Text=="Product ["+expected+"]"&&
    Engine.Caption(prepared)==expected&&prepared.Symbols[0].Matrix.Data==expected&&prepared.Symbols[1].Code.Ean==expected,
    route+" feeds text, the main linear code, QR and a movable linear code without losing leading zeros");
  }

  var draft=QuickPrint.PrepareEditor(label,instant);
  Check(draft.CanPrint,"bound defaults produce a valid preview");
  BoundArtwork(draft.Label,"00123","The editor preview");
  BoundArtwork(new PreparedLabelJob(label,instant).Plan.Placements[0].Label,"00123","The print plan");
  var supplied=new System.Collections.Generic.Dictionary<string,TemplateInputValue>{{input.Id,new("000019")}};
  var quick=QuickPrint.Prepare(label,null,instant,null,supplied);
  Check(quick.CanPrint,"a valid named quick-fill override can be printed");
  Check(QuickPrint.InputFields(label).Count==0,"previously editable linked artwork does not duplicate the named input in quick fill");
  BoundArtwork(quick.CreatePlan(1).Placements[0].Label,"000019","Quick fill");
  var scenario=new LabelScenario{Name="Linked sample",Values=new(){
   new(){InputId=input.Id,Element=-2,Value="000067"}
  }};
  BoundArtwork(QuickPrint.PrepareScenario(label,scenario,instant).Label,"000067","A test scenario");
  Check(label.Texts[0].Text=="Original text"&&label.Ean=="ORIGINAL"&&
   label.Symbols[0].Matrix.Data=="Original QR","preparation leaves the template artwork unchanged");

  supplied[input.Id]=new("Ž");
  var invalidQuick=QuickPrint.Prepare(label,null,instant,null,supplied);
  Check(!invalidQuick.CanPrint&&invalidQuick.SourceIssues().Exists(issue=>
   issue.Blocking&&issue.Element==-1&&issue.InputId==input.Id),
   "quick fill identifies the affected barcode and its named input when the format rejects the value");
  var fixedText=LabelSettings.Default();
  fixedText.Inputs.Add(input.Copy());
  fixedText.Texts[0].AutoWidth=false;fixedText.Texts[0].Width=12;fixedText.Texts[0].Height=5;
  fixedText.Texts[0].MinimumFitSize=0;
  Elements.Meta(fixedText,0).InputBinding=new NamedInputBinding{InputId=input.Id};
  supplied[input.Id]=new("This line is too wide\nThis is another line\nAnd another one");
  var overflowing=QuickPrint.Prepare(fixedText,null,instant,null,supplied);
  Check(!overflowing.CanPrint&&overflowing.SourceIssues().Exists(issue=>issue.Blocking&&issue.Element==0&&
   issue.InputId==input.Id&&issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),
   "quick fill blocks overflowing linked fixed text and identifies the input to repair");
  var longRows=BatchData.CsvText("Product code\r\n\"This line is too wide\r\nAnd another long line\r\nOne more long line\"",';');
  var longRow=BatchProcessing.Prepare(fixedText,longRows,true,
   new(){new(){Target=TemplateInput.Target(input.Id),Column=0}},-1,0,instant)[0];
  Check(longRow.Issues.Exists(issue=>!issue.Blocking&&issue.Row==2&&issue.Column==0&&
   issue.Message.Contains(input.Name)&&issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),
   "batch validation identifies overflowing linked text at the original source row and input column");

  var bindings=new System.Collections.Generic.List<ColumnBinding>{
   new(){Target=TemplateInput.Target(input.Id),Column=1},
   new(){Target="text:0",Column=0},new(){Target="code",Column=0},
   new(){Target="symbol:0",Column=0},new(){Target="symbol:1",Column=0}
  };
  var csv=BatchData.CsvText("Note;Product code\r\n\"multiline\r\nnote\";000073\r\ninvalid;Ž",';');
  var csvRows=BatchProcessing.Prepare(label,csv,true,bindings,-1,0,instant);
  BoundArtwork(csvRows[0].Label,"000073","CSV");
  Check(csvRows[1].Row==4&&csvRows[1].Label==null&&
   csvRows[1].Issues.Exists(issue=>issue.Blocking&&issue.Row==4&&issue.Column==1),
   "a code rejected in CSV retains the physical line and mapped input column after a multiline cell");

  string workbook=Path.Combine(dir,"named-artwork-bindings.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(workbook,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string name,string body){using var writer=new StreamWriter(zip.CreateEntry(name).Open());writer.Write(body);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Product codes' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf numFmtId='0'/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='B1' t='inlineStr'><is><t>Product code</t></is></c></row>"+
    "<row r='2'><c r='B2' s='1'><v>42</v></c></row>"+
    "<row r='3'><c r='B3' t='inlineStr'><is><t>000089</t></is></c></row>"+
    "<row r='5'><c r='B5' t='inlineStr'><is><t>Ž</t></is></c></row>"+
    "</sheetData></worksheet>");
  }
  var sheet=BatchData.Xlsx(workbook)[0];
  var xlsxRows=BatchProcessing.Prepare(label,sheet,true,bindings,-1,0,instant);
  BoundArtwork(xlsxRows[0].Label,"000042","An Excel cell using number format 000000");
  BoundArtwork(xlsxRows[1].Label,"000089","An Excel text cell");
  var invalidRow=xlsxRows.Find(row=>row.Row==5);
  Check(invalidRow!=null&&invalidRow.Label==null&&invalidRow.Issues.Exists(issue=>
   issue.Blocking&&issue.Row==5&&issue.Column==1),
   "a code rejected in XLSX retains the original worksheet row and the mapped input column");

  string saved=Path.Combine(dir,"named-artwork-bindings.ean.xml");
  Engine.Save(saved,label);
  var reloaded=Engine.Load(saved);
  BoundArtwork(QuickPrint.PrepareEditor(reloaded,instant).Label,"00123","A reopened template");
  Check(reloaded.Inputs[0].IsReferenced(reloaded),"direct artwork bindings are counted as input references");
  var block=LabelBlock.Capture(reloaded,new[]{0},"Linked product text");
  var destination=LabelSettings.Default();
  int inserted=block.Insert(destination)[0];
  Check(destination.Inputs.Count==1&&destination.Inputs[0].Id==input.Id&&
   QuickPrint.PrepareEditor(destination,instant).Label.Texts[inserted].Text=="Product [00123]",
   "a reusable block carries a directly linked input and its text wrappers into another template");
  Elements.Remove(reloaded,new(){0,-1,-3,-4});
  Check(!reloaded.Inputs[0].IsReferenced(reloaded),"removing the bound elements releases the input references");

  var formatted=ProjectXml.Clone(label);
  Elements.Meta(formatted,0).DataFormat=new LabelDataFormat{Kind=TextDataKind.Number,Decimals=2};
  Check(QuickPrint.PrepareEditor(formatted,instant).Label.Texts[0].Text=="Product [00123]",
   "a text input stays verbatim even if the destination previously had numeric formatting");
  var amount=new TemplateInput{Name="Weight",Kind=TemplateInputKind.Number,DefaultValue="1,25"};
  formatted.Inputs.Add(amount);
  var textMeta=Elements.Meta(formatted,0);
  textMeta.InputBinding=new(){InputId=amount.Id,Prefix="Weight [",Suffix=" kg]"};
  formatted.Languages=new(){Codes=new(){"SK"},Selected="SK"};
  textMeta.Translations=new(){new(){Language="SK",Text="8"}};
  Check(QuickPrint.PrepareEditor(formatted,instant).Label.Texts[0].Text=="Weight [1,25 kg]",
   "typed text is formatted before adding wrappers and overrides the authored translation while linked");
  textMeta.InputBinding=null;
  Check(QuickPrint.PrepareEditor(formatted,instant).Label.Texts[0].Text=="8,00",
   "unlinking restores the authored translation and its format");

  var compact=ProjectXml.Clone(label);
  Elements.Meta(compact,-3).Visibility=new VisibilityRule{InputId=input.Id,Mode=VisibilityMode.EqualsValue,Value="keep"};
  var compactRow=BatchProcessing.Prepare(compact,csv,true,bindings,-1,0,instant)[1];
  Check(compactRow.Issues.Exists(issue=>issue.Blocking&&issue.Row==4&&issue.Column==1&&
   issue.Message.Contains(input.Name)&&issue.Message.Contains(QuickPrint.Name(compact,-4))),
   "a hidden earlier symbol does not lose the affected symbol or the original input column");
  var optionalCode=ProjectXml.Clone(label);
  optionalCode.Inputs[0].Required=false;
  optionalCode.Inputs[0].DefaultValue="";
  foreach(int index in new[]{-1,-3,-4})Elements.Meta(optionalCode,index).Visibility=new VisibilityRule{
   Field=index,Mode=VisibilityMode.Filled
  };
  optionalCode.Texts.Add(new TextItem{Text="Other artwork"});
  var optionalDraft=QuickPrint.PrepareEditor(optionalCode,instant);
  Check(optionalDraft.CanPrint&&optionalDraft.Hidden.Contains(-1)&&optionalDraft.Hidden.Contains(-3)&&optionalDraft.Hidden.Contains(-4),
   "optional blank linked codes can be hidden by their own filled-value rules");

  var gs1=LabelSettings.Default();
  gs1.Kind=128;gs1.Gs1Mode=true;
  gs1.ApplicationIdentifiers.Add(new AiValue{AI="01",Data="00000000000000"});
  gs1.ApplicationIdentifiers.Add(new AiValue{AI="10",Data="LOT-42"});
  var gtin=new TemplateInput{Name="GTIN",Kind=TemplateInputKind.Text,DefaultValue="09506000134352"};
  gs1.Inputs.Add(gtin);
  Elements.Meta(gs1,-1).InputBinding=new NamedInputBinding{InputId=gtin.Id,ApplicationIdentifier="01"};
  var gs1Draft=QuickPrint.PrepareEditor(gs1,instant);
  Check(gs1Draft.CanPrint&&Engine.Caption(gs1Draft.Label)=="(01)09506000134352(10)LOT-42",
   "a GS1 binding preserves the leading zero and only replaces its selected application identifier");
  var itf=ProjectXml.Clone(gs1);
  itf.Kind=14;itf.Gs1Mode=false;itf.Ean="";
  Elements.Meta(itf,-1).InputBinding.ApplicationIdentifier=null;
  var frame=ElementTransform.Get(itf,-1);
  frame.Height+=3;
  Elements.Set(itf,frame);
  var resolvedItf=QuickPrint.PrepareEditor(itf,instant);
  Check(resolvedItf.CanPrint&&Math.Abs(Engine.BarcodeHeight(resolvedItf.Label)-frame.Height)<0.001,
   "a linked ITF-14 can be resized with the bearer bars included before resolving its payload");

  using var owner=new MainForm(Path.Combine(dir,"named-artwork-bindings-ui.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  var validBinding=ProjectXml.Clone(label);
  validBinding.Ean="";
  Call(owner,"Apply",validBinding);
  F<PreviewPanel>(owner,"preview").SelectElement(-1);
  var copy=ElementTransfer.Decode((string)Call(owner,"CopyElementData"));
  Check(copy.InputBinding.InputId==input.Id&&copy.Symbol.Height>0,
   "copying a bound main barcode preserves its binding when the authored fallback is blank");
  var grouped=ProjectXml.Clone(label);
  Elements.Meta(grouped,0).Group=Elements.Meta(grouped,-3).Group="product";
  Call(owner,"Apply",grouped);Call(owner,"DocumentOpened");
  var canvas=F<PreviewPanel>(owner,"preview");
  canvas.SelectElement(0);
  Check(canvas.Selection.Count==2,"the linked text and QR remain selected as one group");
  using var timer=new Timer{Interval=80};
  Exception failure=null;
  bool changed=false,verified=false;
  DateTime deadline=DateTime.UtcNow.AddSeconds(20);
  timer.Tick+=delegate{
   foreach(Form dialog in Application.OpenForms){
    if(dialog==owner)continue;
    var source=dialog.Controls.Find("namedInputBindingSource",true);
    if(source.Length==0){
     if(DateTime.UtcNow>deadline){
      failure=new Exception("the named input binding dialog did not open");
      timer.Stop();dialog.DialogResult=DialogResult.Cancel;
      break;
     }
     continue;
    }
    try{
     var sample=dialog.Controls.Find("namedInputBindingSample",true)[0];
     if(!changed&&sample.Text.Contains("Product [00123]")){
      Check(((ComboBox)source[0]).SelectedIndex>0,"the binding dialog restores the saved named input");
      dialog.Controls.Find("namedInputBindingPrefix",true)[0].Text="SKU [";
      changed=true;
     }else if(changed&&sample.Text.Contains("SKU [00123]")){
      verified=true;timer.Stop();dialog.DialogResult=DialogResult.Cancel;
     }else if(DateTime.UtcNow>deadline)throw new Exception("the binding dialog did not refresh its resolved preview");
    }catch(Exception ex){failure=ex;timer.Stop();dialog.DialogResult=DialogResult.Cancel;}
    break;
   }
  };
  timer.Start();Call(owner,"BeginInlineText",0);
  if(failure!=null)throw failure;
  Check(verified,"editing grouped text opens the binding dialog and changing wrappers updates its preview");
  owner.Close();
 }

 static void NamedTemplateInputs(string dir){
  var label=LabelSettings.Default();
  label.HideBarcode=true;
  label.Texts[0].AutoWidth=false;
  var amount=new TemplateInput{Name="Amount",Kind=TemplateInputKind.Number,DefaultValue="2,5",Required=true};
  var show=new TemplateInput{Name="Show result",DefaultValue="yes"};
  label.Inputs.AddRange(new[]{amount,show});
  var meta=Elements.Meta(label,0);
  meta.Calculation=new(){Operation=CalculationOperation.Multiply,Left=new(){InputId=amount.Id},Right=new(){Literal="2"}};
  meta.Visibility=new(){InputId=show.Id,Mode=VisibilityMode.EqualsValue,Value="yes"};
  var date=DateTime.Today;
  var draft=QuickPrint.PrepareEditor(label,date);
  Check(draft.CanPrint&&draft.Label.Texts[0].Text=="5"&&draft.Label.Inputs.Count==0,"named defaults feed formulas and are cleared from prepared output");
  var values=new System.Collections.Generic.Dictionary<string,TemplateInputValue>{{amount.Id,new("3.25")}};
  var quick=QuickPrint.Prepare(label,null,date,null,values);
  Check(quick.Label.Texts[0].Text=="6.5","quick fill overrides a named numeric input");
  values[amount.Id]=new("");
  Check(QuickPrint.Prepare(label,null,date,null,values).Issues.Exists(i=>i.Blocking&&i.InputId==amount.Id),"an empty override does not reuse a required default");
  var scenario=new LabelScenario{Name="Hide",Values=new(){new(){InputId=show.Id,Element=-2,Value="no"}}};
  Check(QuickPrint.PrepareScenario(label,scenario,date).Hidden.Contains(0),"a scenario can use a named visibility input");
  var rows=BatchProcessing.Prepare(label,BatchData.CsvText("Amount\r\n3,5\r\ninvalid",';'),true,
   new(){new(){Target=TemplateInput.Target(amount.Id),Column=0}},-1,0,date);
  Check(rows[0].Label.Texts[0].Text=="7"&&rows[1].Label==null&&rows[1].Issues.Exists(i=>i.Row==3&&i.Column==0&&i.Blocking),
   "invalid named CSV input reports the original row and column");
  Check(new PreparedLabelJob(label,date).Plan.Placements[0].Label.Texts[0].Text=="5"&&
   quick.CreatePlan(1).Placements[0].Label.Texts[0].Text=="6.5"&&
   OutputPlan.Create(new(){rows[0]},label,date).Placements[0].Label.Texts[0].Text=="7",
   "single, quick and batch print plans freeze the correct input values");
  var blank=ProjectXml.Clone(label);
  blank.Inputs[0].DefaultValue="";blank.Layout.Enabled=true;
  blank.Layout.Columns=2;blank.Layout.Rows=2;
  OutputPlan.ValidateLayout(blank);
  Check(!QuickPrint.PrepareEditor(blank,date).CanPrint,"layout can be configured while a required input awaits data");
  string file=Path.Combine(dir,"named-inputs.ean.xml");Engine.Save(file,label);
  Check(Engine.Load(file).Inputs[0].Id==amount.Id,"named input identity survives saving");
  var table=BatchData.CsvText("Amount\r\n3,5",';');
  label.Batch.Bindings.Add(new ColumnBinding{Target=TemplateInput.Target(amount.Id),Column=0});
  var preset=BatchPresets.Capture("Named",label.Batch,table,false);
  label.Batch.Presets.Add(preset);
  amount.Name="Renamed amount";
  Check(BatchPresets.Resolve(preset,table,1).Columns[TemplateInput.Target(amount.Id)]==0&&
   QuickPrint.PrepareEditor(label,date).Label.Texts[0].Text=="5","renaming preserves formula and batch bindings");
  var copied=LabelBlock.Capture(label,new[]{0},"Named block");
  var destination=LabelSettings.Default();
  int inserted=copied.Insert(destination)[0];
  Check(destination.Inputs.Count==2&&QuickPrint.PrepareEditor(destination,date).Label.Texts[inserted].Text=="5",
   "a reusable block carries the input definitions it uses");

  var dateLabel=ProjectXml.Clone(label);
  dateLabel.Inputs.Clear();dateLabel.Batch=new BatchSetup();
  var start=new TemplateInput{Name="Start",Kind=TemplateInputKind.Date,Required=true,DefaultValue="2028-02-28"};
  var offset=new TemplateInput{Name="Offset",Kind=TemplateInputKind.Number,DefaultValue="1"};
  var optional=new TemplateInput{Name="Optional note"};
  dateLabel.Inputs.AddRange(new[]{start,offset,optional});
  var dateMeta=Elements.Meta(dateLabel,0);dateMeta.Visibility=null;
  dateMeta.Calculation=new(){Operation=CalculationOperation.AddDays,Left=new(){InputId=start.Id},Right=new(){InputId=offset.Id}};
  string xlsx=Path.Combine(dir,"named-inputs.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(xlsx,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string name,string body){using var writer=new StreamWriter(zip.CreateEntry(name).Open());writer.Write(body);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Input' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/styles.xml","<styleSheet><cellXfs><xf numFmtId='0'/><xf numFmtId='14'/></cellXfs></styleSheet>");
   int serial=(int)new DateTime(2028,2,28).ToOADate();
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Start</t></is></c>"+
    "<c r='B1' t='inlineStr'><is><t>Offset</t></is></c><c r='C1' t='inlineStr'><is><t>Note</t></is></c></row>"+
    "<row r='2'><c r='A2' s='1'><v>"+serial+"</v></c><c r='B2'><v>2</v></c></row>"+
    "<row r='3'><c r='A3' s='1'><v>"+serial+"</v></c><c r='B3'><v>2</v></c><c r='C3' t='inlineStr'><is><t>!ERROR: literal text</t></is></c></row>"+
    "<row r='4'><c r='A4' s='1'><v>"+serial+"</v></c><c r='B4'><v>2</v></c><c r='C4' t='e'><v>#VALUE!</v></c></row>"+
    "<row r='5'><c r='A5'><v>"+serial+"</v></c><c r='B5'><v>1</v></c></row></sheetData></worksheet>");
  }
  var sheet=BatchData.Xlsx(xlsx)[0];
  var dates=BatchProcessing.Prepare(dateLabel,sheet,true,new(){
   new(){Target=TemplateInput.Target(start.Id),Column=0},new(){Target=TemplateInput.Target(offset.Id),Column=1},
   new(){Target=TemplateInput.Target(optional.Id),Column=2}
  },-1,0,date);
  Check(dates[0].Label.Texts[0].Text=="2028-03-01"&&dates[^1].Label==null&&
   dates[^1].Issues.Exists(i=>i.Row==5&&i.Column==0&&i.Blocking),
   "XLSX typed dates and numbers calculate correctly and invalid cells retain the physical row");
  Check(dates[1].Label!=null&&dates[2].Label==null&&dates[2].Issues.Exists(i=>i.Row==4&&i.Column==2&&i.Blocking),
   "worksheet text beginning with the error prefix stays valid while an actual cell error blocks the row");
  var sourced=new LabelScenario{Name="Worksheet row",Values=new(){LabelScenario.FromCell(sheet,1,0,-2,start.Id),
   LabelScenario.FromCell(sheet,1,1,-2,offset.Id)}};
  Check(QuickPrint.PrepareScenario(dateLabel,sourced,date).Label.Texts[0].Text=="2028-03-01",
   "scenario retains typed named values imported from a sheet");
  Check(LabelScenario.FromCell(sheet,1,2,-2,optional.Id).SourceError==null,
   "a sparse trailing XLSX cell is an empty named value");

  using var owner=new MainForm(Path.Combine(dir,"named-inputs-ui.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",label);Call(owner,"DocumentOpened");
  Exception failure=null;bool opened=false;
  using(var timer=new Timer{Interval=60}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner||dialog.Controls.Find("templateInputName",true).Length==0)continue;
     timer.Stop();opened=true;
     try{
      var name=(TextBox)dialog.Controls.Find("templateInputName",true)[0];
      name.Text=show.Name;
      Check(!((Button)dialog.AcceptButton).Enabled,"duplicate names cannot be applied");
      name.Text="Number of units";
      Check(((Button)dialog.AcceptButton).Enabled,"unique typed input can be saved");
      dialog.AcceptButton.PerformClick();
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();
   var edited=(TemplateInput)Call(owner,"EditTemplateInput",owner,amount,label.Inputs);
   if(failure!=null)throw failure;
   Check(opened&&edited.Id==amount.Id&&edited.Name=="Number of units","editing preserves the input identity");
  }
  using(var timer=new Timer{Interval=80}){
   int phase=0;var deadline=DateTime.UtcNow.AddSeconds(20);
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     var editor=dialog.Controls.Find("quickPrintInput"+amount.Id,true);
     if(dialog==owner||editor.Length==0)continue;
     try{
      var proceed=(Button)dialog.Controls.Find("quickPrintContinue",true)[0];
      if(phase==0&&proceed.Enabled){
       Check(editor[0].Text=="2,5","quick fill shows the named default");
       editor[0].Text="";phase=1;
      }else if(phase==1&&dialog.Controls.Find("quickPrintInputError"+amount.Id,true)[0].Visible){
       Check(!proceed.Enabled,"the named validation message disables quick printing");phase=2;
       timer.Stop();dialog.DialogResult=DialogResult.Cancel;
      }else if(DateTime.UtcNow>deadline)throw new Exception("named input quick-print preview did not update");
     }catch(Exception ex){failure=ex;timer.Stop();dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();Call(owner,"ShowQuickPrint",owner,label);
   if(failure!=null)throw failure;
   Check(phase==2,"quick fill updates validation for named inputs");
  }
  using(var timer=new Timer{Interval=60}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner||dialog.Controls.Find("scenarioMapping",true).Length==0)continue;
     timer.Stop();
     try{
      var grid=(DataGridView)dialog.Controls.Find("scenarioMapping",true)[0];
      foreach(DataGridViewRow row in grid.Rows)if(Equals(row.Tag,start.Id))
       row.Cells[1].Value=((DataGridViewComboBoxColumn)grid.Columns[1]).Items[1];
      dialog.AcceptButton.PerformClick();
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();var sample=(LabelScenario)Call(owner,"PickScenarioRow",owner,dateLabel,
    new System.Collections.Generic.List<DataTableSource>{sheet},false);
   if(failure!=null)throw failure;
   Check(sample?.Values[0].InputId==start.Id&&sample.Values[0].InputKind==TextInputKind.WorksheetDate,
    "the scenario mapping dialog can select and preserve a typed named cell");
  }
  owner.Close();
 }
 static void CalculatedFields(string dir){
  var label=LabelSettings.Default();
  label.HideBarcode=true;label.Height=80;
  label.Texts.Clear();
  foreach(string value in new[]{"2","1,25","Mass","28.02.2028","1","Date"})
   label.Texts.Add(new TextItem{Text=value,X=3,Y=5+label.Texts.Count*8,Width=48,Height=6});
  Elements.Meta(label,1).DataFormat=new LabelDataFormat{DecimalInput=TextDecimalInput.Comma};
  Elements.Meta(label,2).Calculation=new FieldCalculation{Operation=CalculationOperation.Multiply,Left=new(){Field=0},Right=new(){Field=1}};
  Elements.Meta(label,2).DataFormat=new LabelDataFormat{Unit="kg"};
  Elements.Meta(label,3).DataFormat=new LabelDataFormat{Kind=TextDataKind.Date,DateInput=TextDateOrder.DayMonthDot};
  Elements.Meta(label,5).Calculation=new FieldCalculation{Operation=CalculationOperation.AddDays,Left=new(){Field=3},Right=new(){Field=4}};
  Elements.Meta(label,5).DataFormat=new LabelDataFormat{Kind=TextDataKind.Date,DateOutput=TextDateDisplay.Iso};
  var day=new DateTime(2026,11,27);
  var preview=QuickPrint.PrepareEditor(label,day);
  Check(preview.CanPrint&&preview.Label.Texts[2].Text=="2,50 kg"&&preview.Label.Texts[5].Text=="2028-02-29","editor computes number and leap date before formatting");
  Check(!QuickPrint.Editable(label).Contains(2)&&QuickPrint.InputFields(label).Contains(0),"results are derived and their inputs appear in quick print");
  var quick=QuickPrint.Prepare(label,new System.Collections.Generic.Dictionary<int,string>{{0,"4"},{4,"2"}},day);
  Check(quick.CanPrint&&quick.Label.Texts[2].Text=="5,00 kg"&&quick.Label.Texts[5].Text=="2028-03-01","quick print recalculates changed operands");
  var csv=BatchData.CsvText("Count;Mass\r\n3;1,25\r\ninvalid;2,00",';');
  var rows=BatchProcessing.Prepare(label,csv,true,new(){
   new(){Target="text:0",Column=0},new(){Target="text:1",Column=1}
  },-1,0,day);
  Check(rows[0].Label.Texts[2].Text=="3,75 kg"&&rows[1].Label==null&&
   rows[1].Issues.Exists(issue=>issue.Row==3&&issue.Column==0&&issue.Blocking),"invalid CSV operand reports its original row and column");
  string path=Path.Combine(dir,"calculations.ean.xml");
  Engine.Save(path,label);
  Check(Engine.Load(path).Metadata.Find(meta=>meta.Index==2).Calculation.Operation==CalculationOperation.Multiply,"calculations persist in templates");
  string xlsx=Path.Combine(dir,"calculations.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(xlsx,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string name,string body){using var writer=new StreamWriter(zip.CreateEntry(name).Open());writer.Write(body);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Values' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/styles.xml","<styleSheet><cellXfs><xf numFmtId='0'/><xf numFmtId='14'/></cellXfs></styleSheet>");
   int serial=(int)new DateTime(2028,2,28).ToOADate();
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Count</t></is></c></row>"+
    "<row r='2'><c r='A2'><v>3</v></c><c r='B2'><v>1.25</v></c><c r='C2' s='1'><v>"+serial+"</v></c></row>"+
    "<row r='4'><c r='A4'><v>3</v></c><c r='B4'><v>1.25</v></c><c r='C4' t='inlineStr'><is><t>invalid</t></is></c></row></sheetData></worksheet>");
  }
  var workbook=BatchData.Xlsx(xlsx)[0];
  var sheetRows=BatchProcessing.Prepare(label,workbook,true,new(){
   new(){Target="text:0",Column=0},new(){Target="text:1",Column=1},new(){Target="text:3",Column=2}
  },-1,0,day);
  Check(sheetRows[0].Label.Texts[2].Text=="3,75 kg"&&sheetRows[0].Label.Texts[5].Text=="2028-02-29",
   "worksheet numeric and date types bypass text-only input formats");
  Check(sheetRows[^1].Label==null&&sheetRows[^1].Issues.Exists(issue=>issue.Row==4&&issue.Column==2&&issue.Blocking),
   "worksheet error retains the physical row after a gap");
  var scenario=new LabelScenario{Name="Computed example",Values=new(){new(){Element=0,Value="8"}}};
  Check(QuickPrint.PrepareScenario(label,scenario,day).Label.Texts[2].Text=="10,00 kg","test scenarios recalculate their sample values");
  var derived=ProjectXml.Clone(label);
  derived.Texts.Add(new TextItem{Text="Chained",X=3,Y=53,Width=48});
  Elements.Meta(derived,6).Calculation=new(){Operation=CalculationOperation.Divide,Left=new(){Field=2},Right=new(){Literal="2"}};
  Check(QuickPrint.PrepareEditor(derived,day).Label.Texts[6].Text=="1.25","chained calculation reads the unformatted numeric value");
  var hiddenSource=ProjectXml.Clone(derived);
  Elements.Meta(hiddenSource,2).Visibility=new VisibilityRule{Field=1,Mode=VisibilityMode.EqualsValue,Value="hidden"};
  var chain=BatchProcessing.Prepare(hiddenSource,csv,true,new(){new(){Target="text:0",Column=0}},-1,0,day);
  Check(chain[1].Issues.Exists(issue=>issue.Row==3&&issue.Column==0&&issue.Blocking&&issue.Message.Contains("7")),
   "visible result retains the original source column through a hidden calculation");
  var wide=ProjectXml.Clone(label);
  wide.Width=100;
  wide.Texts[2].Text="X";wide.Texts[2].Width=3;wide.Texts[2].AutoWidth=true;
  Elements.Meta(wide,2).Calculation=new(){Operation=CalculationOperation.Multiply,Left=new(){Literal="12345678"},Right=new(){Literal="12345678"}};
  var wideEditor=QuickPrint.PrepareEditor(wide,day);
  var widePrint=QuickPrint.Prepare(wide,null,day);
  Check(widePrint.CanPrint&&widePrint.Label.Texts[2].Width>3&&widePrint.Label.Texts[2].Width==wideEditor.Label.Texts[2].Width,
   "quick print fits the calculated result to the same auto-width frame as the editor");
  var rounded=ProjectXml.Clone(label);
  Elements.Meta(rounded,2).Calculation=new(){Operation=CalculationOperation.Round,Left=new(){Literal="-1.25"},Right=new(){Literal="1"}};
  Check(QuickPrint.PrepareEditor(rounded,day).Label.Texts[2].Text=="-1,30 kg","rounding handles negative midpoints consistently");
  Elements.Meta(derived,6).Calculation.Right.Literal="0";
  Check(QuickPrint.PrepareEditor(derived,day).SourceIssues().Exists(i=>i.Element==6&&i.Blocking&&i.Message.Contains(Loc.T("Delenie nulou."))),
   "division by zero blocks output and identifies the calculation");
  Elements.Meta(derived,2).Calculation.Left.Field=6;
  Check(QuickPrint.PrepareEditor(derived,day).SourceIssues().Exists(i=>i.Blocking&&i.Message.Contains(Loc.T("Polia výpočtu tvoria cyklus."))),
   "cyclic expressions report an error without recursion failures");
  Elements.Remove(derived,new(){1});
  Check(Elements.Meta(derived,1).Calculation.Right.Field==-2,"deleting an operand does not silently attach the calculation to a different field");

  using var owner=new MainForm(Path.Combine(dir,"calculation-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",wide);
  Check(F<PreviewPanel>(owner,"preview").Element(2).Width>3,"canvas hit bounds use the calculated auto-width geometry");
  Call(owner,"Apply",label);Call(owner,"DocumentOpened");
  F<PreviewPanel>(owner,"preview").SelectElement(2);
  Exception failure=null;bool opened=false;
  using(var timer=new Timer{Interval=60}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner||dialog.Controls.Find("calculationOperation",true).Length==0)continue;
     timer.Stop();opened=true;
     try{
      var result=(Label)dialog.Controls.Find("calculationResult",true)[0];
      Check(result.Text.Contains("2,50 kg"),"calculation dialog shows the current formatted result");
      ((ComboBox)dialog.Controls.Find("calculationOperation",true)[0]).SelectedIndex=1;
      Check(result.Text.Contains("3,25 kg"),"operation change updates the sample immediately");
      dialog.AcceptButton.PerformClick();
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();Call(owner,"EditFieldCalculation");
  }
  if(failure!=null)throw failure;
  Check(opened&&FieldCalculation.ForField((LabelSettings)Call(owner,"Read"),2).Operation==CalculationOperation.Add,
   "accepting the dialog saves the new calculation");
  Call(owner,"StepHistory",false);
  F<PreviewPanel>(owner,"preview").SelectElement(5);
  using(var timer=new Timer{Interval=60}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner||dialog.Controls.Find("dataFormatKind",true).Length==0)continue;
     timer.Stop();
     try{
      Check(((ComboBox)dialog.Controls.Find("dataFormatKind",true)[0]).Items.Count==2,
       "a date calculation cannot be formatted as a number");
      Check(((Label)dialog.Controls.Find("dataFormatResult",true)[0]).Text.Contains("2028-02-29"),
       "the formatter samples the actual calculation result");
     }catch(Exception ex){failure=ex;}
     dialog.DialogResult=DialogResult.Cancel;
     break;
    }
   };
   timer.Start();Call(owner,"EditTextDataFormat");
  }
  if(failure!=null)throw failure;
  owner.Close();
 }
 static void VerticalStacks(string dir){
  var template=LabelSettings.Default();
  template.Width=90;template.Height=100;
  template.Texts[0].AutoWidth=false;template.Texts[0].Width=28;template.Texts[0].Height=5;
  template.Texts[0].Text="Short";
  template.Texts.Add(new TextItem{Text="Optional",Width=23,Height=5,X=30,Y=22});
  template.Texts.Add(new TextItem{Text="show",Width=15,X=65,Y=4});
  template.Symbols.Add(new SymbolItem{X=40,Y=51,Width=19,Height=19,Rotation=90,Matrix=new MatrixContent{Data="https://example.com"}});
  foreach(int index in new[]{0,1,-1,-3})Elements.Meta(template,index).Group="flow";
  Elements.Meta(template,1).Visibility=new VisibilityRule{Field=2,Mode=VisibilityMode.EqualsValue,Value="show"};
  template.VerticalStacks.Add(new VerticalStack{Group="flow",X=8,Y=4,Width=50,Height=52,Gap=2,Order=new(){0,1,-1,-3}});
  template.QuickPrintFields.Add(0);
  var baseline=QuickPrint.PrepareEditor(template,DateTime.Today);
  Check(baseline.Label.BarY==18&&baseline.Label.BarX==8,"stack places main barcode after two text fields and two gaps");
  Check(baseline.Label.BarWidth==template.BarWidth&&baseline.Label.BarHeight==template.BarHeight&&
   baseline.Label.Symbols[0].Width==19&&baseline.Label.Symbols[0].Height==19&&baseline.Label.Symbols[0].Rotation==90,
   "stack preserves both barcode frames and orientation");
  var scenario=new LabelScenario{Name="Hide optional",Values=new(){new(){Element=2,Value=""}}};
  var hidden=QuickPrint.PrepareScenario(template,scenario,DateTime.Today);
  Check(hidden.Hidden.Contains(1)&&hidden.Label.BarY==11,"hidden field consumes neither height nor spacing");
  Check(baseline.SourceIssues().Exists(i=>i.Element==-3&&!i.Blocking&&i.Message.Contains(Loc.T("Zvislá skupina"))),
   "overflow on the final code is navigable");
  Check(template.BarX==10&&template.BarY==10&&template.Symbols[0].X==40,"layout never changes the stored design geometry");
  var resized=LabelResize.Apply(template,110,120,new System.Collections.Generic.Dictionary<int,ResizeAnchor>{
   {-1,new(ResizeEdge.End,ResizeEdge.End)}
  });
  Check(!LabelResize.CanAnchor(template,-1)&&resized.VerticalStacks[0].X==8&&resized.BarX==10,
   "resize retains the fixed frame rather than applying individual anchors to its members");
  string project=Path.Combine(dir,"vertical-stack.ean.xml");
  Engine.Save(project,template);
  Check(Engine.Load(project).VerticalStacks[0].Order[3]==-3,"stack order and frame survive project XML");

  const string longer="A much longer description that wraps over several lines in the fixed frame";
  var sameDay=DateTime.Today;
  var quick=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,longer}},sameDay);
  Check(quick.CanPrint&&quick.Label.Texts[0].Height>5&&quick.Label.BarY>baseline.Label.BarY,
   "quick print expands wrapped text before placing later elements and accepts the fitted text");
  var localized=ProjectXml.Clone(template);
  localized.Languages=new(){Codes=new(){"SK","CZ"},Selected="SK"};
  Elements.Meta(localized,0).Translations=new(){new(){Language="SK",Text="Short"},new(){Language="CZ",Text=longer}};
  Check(QuickPrint.PrepareEditor(localized,sameDay,"CZ").Label.BarY>baseline.Label.BarY&&
   QuickPrint.PrepareEditor(localized,sameDay,"SK").Label.BarY==baseline.Label.BarY,"selected translation drives the height");

  var data=BatchData.CsvText("Name;Toggle\r\nShort;show\r\n"+longer+";hide",';');
  var records=BatchProcessing.Prepare(template,data,true,new(){
   new(){Target="text:0",Column=0},new(){Target="text:2",Column=1}
  },-1,0,sameDay);
  Check(records.Count==2&&records[0].Label.BarY==18&&records[1].Label.Texts.Count==2&&
   records[1].Label.BarY>18,"batch recomputes text height and visibility separately per row");
  Check(records[0].Issues.Exists(i=>!i.Blocking&&i.Message.Contains(Loc.T("Zvislá skupina presahuje rám."))),
   "batch record retains the overflow warning");
  var output=OutputPlan.Create(records,template,sameDay);
  Check(PreflightReport.Inspect(output).Issues.Exists(i=>i.Element==-3&&i.Record==records[0].Row&&!i.Blocking&&
   i.Message==Loc.T("Zvislá skupina presahuje rám.")),"print review preserves the original element and source row");
  using(var printing=new LabelPrintDocument(template,output))
  using(var frozenPrinting=new LabelPrintDocument(baseline.Label)){
   byte[] Raster(LabelPrintDocument document,bool previewMode){
    using var bitmap=new Bitmap(420,480);
    using(var graphics=Graphics.FromImage(bitmap)){
     graphics.Clear(Color.White);
     document.RenderPrinterPage(graphics,0,new RectangleF(0,0,400,440),0,0,previewMode);
    }
    using var memory=new MemoryStream();bitmap.Save(memory,System.Drawing.Imaging.ImageFormat.Png);return memory.ToArray();
   }
   Check(Raster(printing,false).AsSpan().SequenceEqual(Raster(frozenPrinting,false))&&
    Raster(printing,true).AsSpan().SequenceEqual(Raster(frozenPrinting,true)),
    "Windows print and print preview match the resolved group placement");
  }

  string originalPath=Path.Combine(dir,"vertical-stack"),frozenPath=originalPath+"-resolved";
  Engine.Pdf(originalPath+".pdf",template);Engine.Pdf(frozenPath+".pdf",baseline.Label);
  Engine.Svg(originalPath+".svg",template);Engine.Svg(frozenPath+".svg",baseline.Label);
  Engine.Zpl(originalPath+".zpl",template);Engine.Zpl(frozenPath+".zpl",baseline.Label);
  Engine.Docx(originalPath+".docx",template);Engine.Docx(frozenPath+".docx",baseline.Label);
  foreach(string extension in new[]{".pdf",".svg",".zpl"})
   Check(File.ReadAllBytes(originalPath+extension).AsSpan().SequenceEqual(File.ReadAllBytes(frozenPath+extension)),
    extension+" exports the same artwork as the resolved preview");
  using(var a=System.IO.Compression.ZipFile.OpenRead(originalPath+".docx"))
  using(var b=System.IO.Compression.ZipFile.OpenRead(frozenPath+".docx")){
   Check(a.Entries.Count==b.Entries.Count,"Word contains all resolved artwork parts");
   foreach(var entry in a.Entries){
    using var left=entry.Open();using var right=b.GetEntry(entry.FullName).Open();
    using var lm=new MemoryStream();using var rm=new MemoryStream();
    left.CopyTo(lm);right.CopyTo(rm);
    Check(lm.ToArray().AsSpan().SequenceEqual(rm.ToArray()),"Word part matches the resolved preview: "+entry.FullName);
   }
  }
  var zpl=ZplImport.Project(File.ReadAllText(originalPath+".zpl"));
  Check(zpl!=null&&zpl.VerticalStacks.Count==0&&zpl.BarY==18&&zpl.BarWidth==template.BarWidth,
   "ZPL reopens with the final coordinates and unchanged barcode size");
  JobOutput.Export(originalPath+"-batch.zpl","zpl",output,template.Dpi);
  JobOutput.Export(frozenPath+"-batch.zpl","zpl",OutputPlan.Create(
   new(){new(){Label=baseline.Label},new(){Label=records[1].Label}},template,sameDay),template.Dpi);
  Check(File.ReadAllText(originalPath+"-batch.zpl")==File.ReadAllText(frozenPath+"-batch.zpl"),
   "batch ZPL uses each row's final geometry");

  var removed=ProjectXml.Clone(template);
  Elements.Remove(removed,new(){0});
  Check(removed.VerticalStacks[0].Order[0]==0&&removed.VerticalStacks[0].Order.Count==3&&
   QuickPrint.PrepareEditor(removed,sameDay).Label.BarY==11,"deletion remaps the remaining order");
  var block=LabelBlock.Capture(template,new[]{0,1,2,-1,-3},"Complete stack");
  var destination=new LabelSettings{HideBarcode=true,Width=120,Height=120};
  block.Insert(destination);
  Check(destination.VerticalStacks.Count==1&&destination.VerticalStacks[0].Order.Count==4&&
   destination.VerticalStacks[0].Group!="flow","complete reusable block gets a separate stack and member references");

  using var owner=new MainForm(Path.Combine(dir,"stack-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",template);
  Call(owner,"DocumentOpened");
  var editor=F<PreviewPanel>(owner,"preview");
  Call(owner,"SelectEditorIssue",baseline.SourceIssues().Find(i=>i.Element==-3&&i.Message==Loc.T("Zvislá skupina presahuje rám.")));
  Check(editor.SelectedIndex==-3&&editor.Selection.Count==1&&editor.Element(-3).Y>40&&editor.Handles().Length==0,
   "editor selects the moved overflow element at the visible coordinates");
  using(var timer=new Timer{Interval=60}){
   Exception failure=null;bool opened=false;
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner||dialog.Controls.Find("stackGap",true).Length==0)continue;
     timer.Stop();opened=true;
     try{((NumericUpDown)dialog.Controls.Find("stackGap",true)[0]).Value=3;dialog.AcceptButton.PerformClick();}
     catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();Call(owner,"ConfigureStack");
   if(failure!=null)throw failure;
   var updated=(LabelSettings)Call(owner,"Read");
   Check(opened&&updated.VerticalStacks[0].Gap==3&&editor.Element(-1).Y==20&&updated.BarY==10,
    "editing the frame updates the preview and preserves authored coordinates");
   Call(owner,"StepHistory",false);
   Check(editor.Element(-1).Y==18,"stack settings are undoable");
  }
  editor.SelectElement(-3);
  Call(owner,"SetSelectedRotation",180d);
  var rotated=(LabelSettings)Call(owner,"Read");
  Check(rotated.Symbols[0].Rotation==180&&editor.Element(-3).Rotation==180&&
   rotated.Symbols[0].X==40&&rotated.Symbols[0].Width==19,"explicit rotation keeps authored position and dimensions");
  Call(owner,"StepHistory",false);
  owner.Close();
 }
 static void TemplateScenarios(string dir){
  var template=LabelSettings.Default();
  template.Texts[0].AutoWidth=false;
  template.Texts.Add(new TextItem{Text="Original",X=4,Y=34,Width=14,Height=4,MinimumFitSize=9});
  Elements.Meta(template,0).Visibility=new VisibilityRule{Field=1,Mode=VisibilityMode.EqualsValue,Value="Original"};
  var source=BatchData.CsvText("Product;EAN\r\nA long description for a tiny fixed field;broken",';');
  var scenario=new LabelScenario{Name="Overflow"};
  scenario.Values.Add(LabelScenario.FromCell(source,1,0,1));
  scenario.Values.Add(LabelScenario.FromCell(source,1,1,-1));
  template.Scenarios.Add(scenario);
  string path=Path.Combine(dir,"scenarios.ean.xml");Engine.Save(path,template);
  template=Engine.Load(path);scenario=template.Scenarios[0];
  var draft=QuickPrint.PrepareScenario(template,scenario,DateTime.Today);
  Check(draft.Hidden.Contains(0)&&draft.Label.Texts[0].Text.StartsWith("A long"),"scenario overrides drive visibility before rendering");
  Check(draft.Issues.Exists(i=>Elements.SourceIndex(draft.Label,i.Element)==1&&!i.Blocking),"scenario issues retain original element indices");
  Check(!draft.CanPrint&&QuickPrint.PrepareEditor(template,DateTime.Today).CanPrint&&
   JobPreparation.Resolve(template,DateTime.Today).Texts[1].Text=="Original","scenario errors and sample values stay out of output");
  var reduced=ProjectXml.Clone(template);Elements.Remove(reduced,new(){0});
  Check(reduced.Scenarios[0].Values.Exists(v=>v.Element==0)&&
   !reduced.Scenarios[0].Values.Exists(v=>v.Element==1),"removing an element remaps scenario targets");
  string zpl=Path.Combine(dir,"scenarios.zpl"),baseline=Path.Combine(dir,"scenarios-baseline.zpl");
  Engine.Zpl(zpl,template);Engine.Zpl(baseline,template.WithoutScenarios());
  Check(File.ReadAllBytes(zpl).AsSpan().SequenceEqual(File.ReadAllBytes(baseline)),"ZPL excludes scenario data, including embedded XML");

  using var owner=new MainForm(Path.Combine(dir,"scenario-studio.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",template);
  var picker=(ComboBox)owner.Controls.Find("canvasScenario",true)[0];
  var preview=F<PreviewPanel>(owner,"preview");
  picker.SelectedIndex=1;
  Check(preview.HiddenElements.Contains(0)&&preview.ProblemElements.Contains(1)&&
   F<Button>(owner,"printPrimary").Enabled&&!F<bool>(owner,"dirty"),"canvas switches samples without dirtying the document or disabling print");
  picker.SelectedIndex=0;
  Check(!preview.HiddenElements.Contains(0),"ordinary canvas preview restores template values");
  Drive(owner,"templateScenarios",manager=>{
   Drive(owner,"scenarioFindings",report=>{
    var list=(ListBox)report.Controls.Find("scenarioFindings",true)[0];
    for(int i=0;i<list.Items.Count;i++)if(list.Items[i].ToString().Contains(Loc.T("Text sa nezmestí do poľa"))){
     list.SelectedIndex=i;break;
    }
    report.AcceptButton.PerformClick();
   },()=>{((Button)manager.Controls.Find("checkScenarios",true)[0]).PerformClick();return null;});
  },()=>{Call(owner,"ManageScenarios");return null;});
  Check(picker.SelectedIndex==1&&preview.SelectedIndex==1,"combined review opens the selected scenario and original element");
  picker.SelectedIndex=0;

  var manual=(LabelScenario)Drive(owner,"scenarioName",dialog=>{
   ((TextBox)dialog.Controls.Find("scenarioName",true)[0]).Text="Manual";
   var grid=(DataGridView)dialog.Controls.Find("scenarioValues",true)[0];
   grid.Rows[0].Cells[0].Value=true;
   grid.Rows[0].Cells[2].Value="Manual data";
   dialog.AcceptButton.PerformClick();
  },()=>Call(owner,"EditScenario",owner,template,new LabelScenario()));
  Check(manual.Name=="Manual"&&manual.Values[0].Value=="Manual data","scenario editor accepts manually entered values");

  var csv=(LabelScenario)Drive(owner,"scenarioMapping",dialog=>{
   var grid=(DataGridView)dialog.Controls.Find("scenarioMapping",true)[0];
   grid.Rows[1].Cells[1].Value=((DataGridViewComboBoxColumn)grid.Columns[1]).Items[1];
   Check(Convert.ToString(grid.Rows[1].Cells[2].Value)==source.Rows[1][0],"CSV mapping previews the selected data row");
   dialog.AcceptButton.PerformClick();
  },()=>Call(owner,"PickScenarioRow",owner,template,new System.Collections.Generic.List<DataTableSource>{source},true));
  Check(csv.Values[0].Element==1&&csv.Values[0].Value==source.Rows[1][0],"CSV mapping stores a copy of the chosen value");

  template.Languages=new LabelLanguages{Codes=new(){"SK","CZ"},Selected="SK"};
  Elements.Meta(template,1).Translations=new(){new(){Language="SK",Text="Slovenský text"}};
  string workbookPath=Path.Combine(dir,"scenario-source.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(workbookPath,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string name,string body){using var writer=new StreamWriter(zip.CreateEntry(name).Open());writer.Write(body);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Variants' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Language</t></is></c></row>"+
    "<row r='2'><c r='A2' t='inlineStr'><is><t>CZ</t></is></c></row></sheetData></worksheet>");
  }
  var xlsx=(LabelScenario)Drive(owner,"scenarioMapping",dialog=>{
   var grid=(DataGridView)dialog.Controls.Find("scenarioMapping",true)[0];
   grid.Rows[grid.Rows.Count-1].Cells[1].Value=((DataGridViewComboBoxColumn)grid.Columns[1]).Items[1];
   dialog.AcceptButton.PerformClick();
  },()=>Call(owner,"PickScenarioRow",owner,template,BatchData.Xlsx(workbookPath),false));
  Check(xlsx.Language=="CZ"&&QuickPrint.PrepareScenario(template,xlsx,DateTime.Today).SourceIssues().Exists(i=>i.Element==1&&i.Blocking),
   "XLSX scenario language reports missing translations on the original element");

  owner.Close();
 }

 static object Drive(Form owner,string control,Action<Form> work,Func<object> show,Func<Form,bool> ready=null){
  Exception failure=null;bool handled=false;
  var expires=DateTime.UtcNow.AddSeconds(40);
  using var clock=new Timer{Interval=60};
  clock.Tick+=delegate{
   var dialogs=Application.OpenForms.Cast<Form>().Where(form=>form!=owner).ToArray();
   if(DateTime.UtcNow>=expires){
    failure??=new TimeoutException(control);
    clock.Stop();
    foreach(var dialog in dialogs.Reverse())dialog.DialogResult=DialogResult.Cancel;
    return;
   }
   if(handled)return;
   foreach(var dialog in dialogs){
    if(dialog.Controls.Find(control,true).Length==0||ready!=null&&!ready(dialog))continue;
    handled=true;
    try{work(dialog);}
    catch(Exception ex){failure=ex;}
    if(dialog.DialogResult==DialogResult.None)dialog.DialogResult=DialogResult.Cancel;
    break;
    }
  };
  clock.Start();
  var result=show();
  clock.Stop();
  if(failure!=null)throw failure;
  Check(handled,"dialog opened for "+control);
  return result;
 }
 static void SafetyZones(string dir){
  var label=LabelSettings.Default();label.HideBarcode=true;
  var text=label.Texts[0];text.AutoWidth=false;text.X=4;text.Y=10;text.Width=20;text.Height=8;
  label.Safety=new LabelSafetyZones{Left=5,Right=2,Top=3,Bottom=4,Snap=true,Zones=new(){
   new ReservedLabelZone{Name="Logo",X=20,Y=11,Width=12,Height=6},
   new ReservedLabelZone{Name="Opening",X=35,Y=30,Width=10,Height=10}
  }};
  string path=Path.Combine(dir,"safety-zones.ean.xml");Engine.Save(path,label);label=Engine.Load(path);
  var issues=LabelChecks.Inspect(label);
  Check(issues.Exists(i=>i.Element==0&&i.SafetyZone==-1&&!i.Blocking)&&
   issues.Exists(i=>i.Element==0&&i.SafetyZone==0&&i.Message.Contains("Logo"))&&
   !issues.Exists(i=>i.SafetyZone==1),"safety checks identify the frame and each affected region");
  var report=PreflightReport.Inspect(OutputPlan.Create(label));
  Check(report.Issues.Exists(i=>i.Element==0&&i.SafetyZone==0)&&report.HasWarnings&&!report.Blocking,"preflight keeps the zone identity as a warning");
  var optional=ProjectXml.Clone(label);
  optional.Texts.Add(new TextItem{X=40,Y=2,Text="Keep",Width=10});
  Elements.Meta(optional,0).Visibility=new VisibilityRule{Field=1,Mode=VisibilityMode.EqualsValue,Value="other"};
  Check(!QuickPrint.PrepareEditor(optional,DateTime.Today).Issues.Exists(i=>i.SafetyZone==0),"hidden elements never trigger reserved-zone warnings");
  var plain=ProjectXml.Clone(label);plain.Safety=null;
  Check(VectorArt.Svg(label)==VectorArt.Svg(plain),"SVG contains no safety marks");
  string z1=Path.Combine(dir,"safety.zpl"),z2=Path.Combine(dir,"safety-baseline.zpl");
  Engine.Zpl(z1,label);Engine.Zpl(z2,plain);
  Check(File.ReadAllText(z1)==File.ReadAllText(z2),"ZPL and its embedded metadata contain no safety marks");
  string p1=Path.Combine(dir,"safety.pdf"),p2=Path.Combine(dir,"safety-baseline.pdf");
  Engine.Pdf(p1,label);Engine.Pdf(p2,plain);
  Check(File.ReadAllBytes(p1).AsSpan().SequenceEqual(File.ReadAllBytes(p2)),"PDF contains no safety marks");
  var moving=new ElementEdit{Index=0,X=5.2,Y=18,Width=7,Height=4};
  var snap=SmartGuides.CalculateSnap(moving,Array.Empty<ElementEdit>(),label.Width,label.Height,20,20,true,
   boundaries:label.Safety.SnapBounds(label));
  Check(Math.Abs(snap.Element.X-5)<.001&&snap.X.Position==5,"safe margin snaps a frame edge within screen tolerance");
  label.Safety.Snap=false;
  Check(SmartGuides.CalculateSnap(moving,Array.Empty<ElementEdit>(),label.Width,label.Height,20,20,true,
   boundaries:label.Safety.SnapBounds(label)).Element.X==moving.X,"safety snapping can be disabled independently");
  label.Safety.Snap=true;
  moving.X=34.8;
  Check(Math.Abs(SmartGuides.CalculateSnap(moving,Array.Empty<ElementEdit>(),label.Width,label.Height,20,20,true,
   boundaries:label.Safety.SnapBounds(label)).Element.X-35)<.001,"named zone edges also snap");
  var rotated=ProjectXml.Clone(label);
  rotated.Texts[0].X=10;rotated.Texts[0].Y=10;rotated.Texts[0].Width=10;rotated.Texts[0].Height=4;
  rotated.Texts[0].Rotation=45;
  rotated.Safety.Zones=new(){new(){Name="Empty corner",X=10.2,Y=16.2,Width=.4,Height=.4},
   new(){Name="Inside",X=14.5,Y=11.5,Width=1,Height=1}};
  var rotatedIssues=LabelChecks.Inspect(rotated);
  Check(!rotatedIssues.Exists(issue=>issue.SafetyZone==0)&&rotatedIssues.Exists(issue=>issue.SafetyZone==1),
   "rotated frames use their true corners rather than the enclosing axis-aligned box");

  using var owner=new MainForm(Path.Combine(dir,"safety-ui.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",label);
  var preview=F<PreviewPanel>(owner,"preview");
  Call(owner,"SelectEditorIssue",issues.Find(i=>i.SafetyZone==0));
  Check(preview.SelectedIndex==0&&(int?)typeof(PreviewPanel).GetField("HighlightedSafetyZone",BindingFlags.Instance|BindingFlags.NonPublic)
   .GetValue(preview)==0,"selecting the issue highlights the element and the named zone");
  var view=F<ContextMenuStrip>(owner,"viewMenu");
  foreach(ToolStripItem item in view.Items)if(item.Text==Loc.T("Vyznačiť voľnú zónu…")){item.PerformClick();break;}
  bool opened=false;Exception failure=null;
  using(var timer=new Timer{Interval=70}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner)continue;
     timer.Stop();
     try{
      var grid=(DataGridView)dialog.Controls.Find("safetyZoneGrid",true)[0];
      Check(grid.Rows.Count==3,"drawing on the editor creates a reserved rectangle in settings");
      grid.Rows[2].Cells[0].Value="Date stamp";
      Snapshot(dialog,Path.Combine(dir,"safety-zones-settings.png"));
      opened=true;dialog.AcceptButton.PerformClick();
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   void Draw(string method,float x,float y){
    var point=preview.ScreenPoint(new PointF(x,y));
    typeof(PreviewPanel).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)
     .Invoke(preview,new object[]{new MouseEventArgs(MouseButtons.Left,1,(int)point.X,(int)point.Y,0)});
   }
   timer.Start();Draw("OnMouseDown",29,21);Draw("OnMouseMove",42,25);Draw("OnMouseUp",42,25);
  }
  if(failure!=null)throw failure;
  var saved=(LabelSettings)Call(owner,"Read");
  Check(opened&&saved.Safety.Zones[2].Name=="Date stamp"&&Math.Abs(saved.Safety.Zones[2].X-29)<1,
   "the drawn region can be named and is saved in physical millimetres");
  Snapshot(preview,Path.Combine(dir,"safety-zones-canvas.png"));
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static void ReferenceUnderlay(string dir){
  var label=LabelSettings.Default();label.HideBarcode=true;
  string png=Path.Combine(dir,"reference-source.png"),jpg=Path.Combine(dir,"reference-source.jpg");
  using(var image=new Bitmap(120,80))using(var graphics=Graphics.FromImage(image)){
   graphics.Clear(Color.Red);image.Save(png,System.Drawing.Imaging.ImageFormat.Png);
   image.Save(jpg,System.Drawing.Imaging.ImageFormat.Jpeg);
  }
  var reference=EditorReference.Import(png,label.Width,label.Height) with {X=7,Y=15,Width=24,Height=16,Opacity=50,Locked=true};
  Check(EditorReference.Import(jpg,label.Width,label.Height).Width==60,"JPEG keeps its aspect ratio on import");
  label.EditorReference=reference;
  string project=Path.Combine(dir,"reference.ean.xml");
  Engine.Save(project,label);File.Delete(png);File.Delete(jpg);
  label=Engine.Load(project);
  Check(label.EditorReference==reference,"the reference image and settings survive project reopening without source files");
  var plain=ProjectXml.Clone(label);plain.EditorReference=null;
  var plan=OutputPlan.Create(label);
  Check(plan.Placements[0].Label.EditorReference==null&&QuickPrint.PrepareEditor(label,DateTime.Today).Label.EditorReference==null,
   "print and quick print plans do not copy editor-only image bytes");
  Check(PreflightReport.Inspect(plan).Fingerprint==PreflightReport.Inspect(OutputPlan.Create(plain)).Fingerprint,
   "preflight only checks printable artwork");
  Check(VectorArt.Svg(label)==VectorArt.Svg(plain),"SVG does not include editor-only artwork");
  string output=Path.Combine(dir,"reference-output"),expected=Path.Combine(dir,"reference-plain");
  Engine.Zpl(output+".zpl",label);Engine.Zpl(expected+".zpl",plain);
  Check(File.ReadAllText(output+".zpl")==File.ReadAllText(expected+".zpl")&&ZplImport.Project(File.ReadAllText(output+".zpl")).EditorReference==null,
   "ZPL raster and embedded metadata exclude the editor reference");
  Engine.Pdf(output+".pdf",label);Engine.Pdf(expected+".pdf",plain);
  Check(File.ReadAllBytes(output+".pdf").AsSpan().SequenceEqual(File.ReadAllBytes(expected+".pdf")),"PDF artwork excludes the editor reference");
  Engine.Docx(output+".docx",label);Engine.Docx(expected+".docx",plain);
  using(var actual=System.IO.Compression.ZipFile.OpenRead(output+".docx"))
  using(var baseline=System.IO.Compression.ZipFile.OpenRead(expected+".docx")){
   Check(actual.Entries.Count==baseline.Entries.Count,"Word adds no reference image parts");
   foreach(var entry in actual.Entries){
    using var a=entry.Open();
    using var b=baseline.GetEntry(entry.FullName).Open();
    using var left=new MemoryStream();using var right=new MemoryStream();
    a.CopyTo(left);b.CopyTo(right);
    Check(left.ToArray().AsSpan().SequenceEqual(right.ToArray()),"Word part excludes the reference: "+entry.FullName);
   }
  }
  byte[] PrintRaster(LabelSettings settings,bool previewMode){
   using var document=new LabelPrintDocument(settings);
   using var image=new Bitmap(300,240);
   using(var graphics=Graphics.FromImage(image)){
    graphics.Clear(Color.White);document.RenderPrinterPage(graphics,0,new RectangleF(0,0,300,300),0,0,previewMode);
   }
   using var result=new MemoryStream();image.Save(result,System.Drawing.Imaging.ImageFormat.Png);return result.ToArray();
  }
  Check(PrintRaster(label,false).AsSpan().SequenceEqual(PrintRaster(plain,false))&&
   PrintRaster(label,true).AsSpan().SequenceEqual(PrintRaster(plain,true)),"Windows print and print preview render identical artwork with and without the reference");

  using var owner=new MainForm(Path.Combine(dir,"reference-ui.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",label);
  var preview=F<PreviewPanel>(owner,"preview");
  Color Pixel(float x,float y){
   using var frame=new Bitmap(preview.Width,preview.Height);
   preview.DrawToBitmap(frame,new Rectangle(Point.Empty,frame.Size));
   var point=preview.ScreenPoint(new PointF(x,y));
   return frame.GetPixel((int)point.X,(int)point.Y);
  }
  var blend=Pixel(10,19);
  Check(blend.R>240&&blend.G is >110 and <145&&Pixel(5,19).ToArgb()==Color.White.ToArgb(),"editor draws the reference at its position, scale and opacity");
  bool inspected=false;Exception failure=null;
  using(var timer=new Timer{Interval=75}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner)continue;
     timer.Stop();
     try{
      Control Find(string name)=>dialog.Controls.Find(name,true)[0];
      var x=(NumericUpDown)Find("referenceX");
      var locked=(CheckBox)Find("referenceLocked");
      Check(locked.Checked&&!x.Enabled&&!Find("referenceWidth").Enabled,"locked reference prevents changes to position and dimensions");
      Snapshot(dialog,Path.Combine(dir,"reference-settings.png"));
      locked.Checked=false;
      Check(x.Enabled&&Find("referenceWidth").Enabled,"unlocking restores reference geometry controls");
      x.Value=18;
      ((NumericUpDown)Find("referenceOpacity")).Value=60;
      inspected=true;dialog.AcceptButton.PerformClick();
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();Call(owner,"EditEditorReference");
  }
  if(failure!=null)throw failure;
  Check(inspected&&((LabelSettings)Call(owner,"Read")).EditorReference.X==18&&Pixel(10,19).ToArgb()==Color.White.ToArgb()&&
   Pixel(21,19).G is >86 and <117,"position and opacity changes apply to the canvas");
  var view=F<ContextMenuStrip>(owner,"viewMenu");
  view.Items["editorReferenceVisible"].PerformClick();
  Check(((LabelSettings)Call(owner,"Read")).EditorReference.Hidden&&Pixel(21,19).ToArgb()==Color.White.ToArgb(),"hiding removes the reference from the editor");
  Call(owner,"StepHistory",false);
  Check(!((LabelSettings)Call(owner,"Read")).EditorReference.Hidden&&Pixel(21,19).G<117,"undo restores the reference display");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static void EditorCommandSearch(string dir){
  using var owner=new MainForm(Path.Combine(dir,"command-search.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
  owner.Show();owner.Hide();owner.Show();Application.DoEvents();
  var canvas=F<PreviewPanel>(owner,"preview");
  canvas.Focus();
  int before=((LabelSettings)Call(owner,"Read")).Texts.Count;
  Drive(owner,"commandSearchQuery",dialog=>{
   var query=(TextBox)dialog.Controls.Find("commandSearchQuery",true).Single();
   var results=(ListView)dialog.Controls.Find("commandSearchResults",true).Single();
   Check(query.Focused,"Ctrl+K focuses the command search field");
   query.Text="Pridat ciaru";
   Check(results.Items.Count==1&&results.Items[0].Text==Loc.T("Pridať čiaru…"),
    "command search matches a localized caption without diacritics");
   query.Text="exportovat";
   Check(results.Items.Count==4&&results.SelectedIndices[0]==0,"the menu path is searchable without accents");
   Key(dialog,Keys.Down);
   Check(query.Focused&&results.SelectedIndices[0]==1,"Down moves the result selection while text input owns focus");
   Key(dialog,Keys.Up);
   Check(results.SelectedIndices[0]==0,"Up returns to the preceding result");
   query.Text="pridat text";
   Check(results.Items.Count==1&&results.Items[0].Text==Loc.T("Pridať text"),"the named editor action is discoverable");
   Key(dialog,Keys.Enter);
  },()=>{Key(owner,Keys.Control|Keys.K);return null;});
  Check(((LabelSettings)Call(owner,"Read")).Texts.Count==before+1,"Enter runs the ordinary Add text command");
  Call(owner,"Apply",LabelSettings.Default());Call(owner,"ResetHistory",true);
  F<TextBox>(owner,"ean").Text="invalid";
  Call(owner,"UpdatePreview");
  Drive(owner,"commandSearchQuery",dialog=>{
   var query=(TextBox)dialog.Controls.Find("commandSearchQuery",true).Single();
   var results=(ListView)dialog.Controls.Find("commandSearchResults",true).Single();
   query.Text="pdf";
   Check(results.Items.Count==1&&!((Button)dialog.AcceptButton).Enabled,"a blocked export is visible and unavailable");
   Key(dialog,Keys.Enter);
   Check(dialog.Visible,"Enter cannot run the unavailable command");
   Key(dialog,Keys.Escape);
  },()=>{Key(owner,Keys.Control|Keys.K);return null;});
  F<TextBox>(owner,"ean").Text=LabelSettings.Default().Ean;
  Check(!F<Button>(owner,"pdf").Enabled,"the output preview is due for refresh");
  Drive(owner,"commandSearchQuery",dialog=>{
   ((TextBox)dialog.Controls.Find("commandSearchQuery",true).Single()).Text="pdf";
   Check(((Button)dialog.AcceptButton).Enabled,"opening command search refreshes pending document validation");
   Key(dialog,Keys.Escape);
  },()=>{Key(owner,Keys.Control|Keys.K);return null;});
  Call(owner,"Apply",LabelSettings.Default());Call(owner,"ResetHistory",true);
  Keys custom=Keys.Control|Keys.Shift|Keys.J;
  canvas.Focus();
  Drive(owner,"shortcutCapture",dialog=>{
   var commands=(ListBox)dialog.Controls.Find("shortcutCommands",true).Single();
   commands.SelectedItem=commands.Items.Cast<object>().Single(item=>item.ToString()==Loc.T("Pridať text"));
   var capture=(TextBox)dialog.Controls.Find("shortcutCapture",true).Single();
   Check(capture.Focus(),"keyboard capture can take focus");
   Key(capture,custom);
   Check(capture.Text=="Ctrl+Shift+J","the custom chord is displayed");
   Check((bool)Call(dialog,"ProcessDialogKey",Keys.Enter),"Enter saves the custom shortcut without the mouse");
  },()=>Drive(owner,"commandSearchQuery",dialog=>{
   ((TextBox)dialog.Controls.Find("commandSearchQuery",true).Single()).Text="klavesove skratky";
   Key(dialog,Keys.Enter);
  },()=>{Key(owner,Keys.Control|Keys.K);return null;}));
  Call(owner,"BuildInsertMenu");
  Check(((ToolStripMenuItem)F<ContextMenuStrip>(owner,"insertMenu").Items[0]).ShortcutKeyDisplayString=="Ctrl+Shift+J",
   "the editor menu shows the assigned shortcut");
  canvas.Focus();
  Key(owner,custom);
  Check(((LabelSettings)Call(owner,"Read")).Texts.Count==before+1,"the custom shortcut runs the editor action");
  canvas.SelectElement(0);
  var input=F<TextBox>(owner,"inspectText");
  Key(owner,Keys.F4);
  Check(input.Focused,"F4 focuses text editing after command search: visible="+input.Visible+
   ", enabled="+input.Enabled+", selection="+canvas.SelectedIndex+", active="+owner.ActiveControl?.GetType().Name+
   ", ownerActive="+(Form.ActiveForm==owner)+", canFocus="+input.CanFocus+", containsFocus="+owner.ContainsFocus);
  foreach(var key in new[]{custom,Keys.Control|Keys.C,Keys.Control|Keys.V,Keys.Control|Keys.X,Keys.Control|Keys.Z,Keys.Control|Keys.Y})
   Check(!(bool)Call(owner,"ProcessCmdKey",new Message(),key),"the editor leaves the chord to text editing: "+key);
  Check(((LabelSettings)Call(owner,"Read")).Texts.Count==before+1,"the custom shortcut cannot run while typing");
  bool wasBold=StyledText.At(((LabelSettings)Call(owner,"Read")).Texts[0],0).HasFlag(TextEmphasis.Bold);
  input.Select(0,2);
  Key(input,Keys.Control|Keys.B);
  var formatted=((LabelSettings)Call(owner,"Read")).Texts[0];
  Check(StyledText.At(formatted,0).HasFlag(TextEmphasis.Bold)!=wasBold&&
   StyledText.At(formatted,2).HasFlag(TextEmphasis.Bold)==wasBold,
   "the native editor's formatting chord still toggles bold only on the selection");
  var layers=F<ListBox>(owner,"elementList");
  layers.Focus();
  Check(layers.Focused,"the layer list receives keyboard focus after editing properties");
  Key(owner,Keys.Enter);
  var inline=F<RichTextBox>(owner,"inlineText");
  Check(inline?.Focused==true&&!(bool)Call(owner,"ProcessCmdKey",new Message(),custom),
   "the custom shortcut cannot run while editing text directly on the canvas");
  Key(inline,Keys.Control|Keys.I);
  Key(inline,Keys.Enter);
  Check(StyledText.At(((LabelSettings)Call(owner,"Read")).Texts[0],0).HasFlag(TextEmphasis.Italic),
   "inline formatting and confirmation still use their keyboard shortcuts");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static void CanvasImages(string dir){
  string source=Path.Combine(dir,"canvas-image.svg");
  File.WriteAllText(source,"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 50'><rect width='45' height='50'/><rect x='90' width='10' height='50'/></svg>");
  var template=LabelSettings.Default();
  template.HideBarcode=true;template.Texts.Clear();template.Dpi=203.2;
  template.Variables.Add(new VariableField{Name="review_date",Type="Date"});
  var image=Assets.Import(source);
  template.Symbols.Add(new SymbolItem{Image=image,X=18,Y=14,Width=24,Height=12,Rotation=90});
  Elements.Meta(template,-3).Layer=123;
  using var owner=new MainForm(Path.Combine(dir,"canvas-image-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
  owner.Show();Application.DoEvents();
  var now=new DateTime(2026,1,1);
  typeof(MainForm).GetField("currentTime",BindingFlags.Instance|BindingFlags.NonPublic)
   .SetValue(owner,(Func<DateTime>)(()=>now));
  Call(owner,"Apply",template);Call(owner,"ResetHistory",true);
  var preview=F<PreviewPanel>(owner,"preview");
  const int index=-3;
  SymbolItem ReadImage()=>((LabelSettings)Call(owner,"Read")).Symbols[0];
  PointF World(double x,double y){
   var frame=preview.Element(index);
   return ElementTransform.Rotate(new PointF((float)(frame.X+frame.Width*x),(float)(frame.Y+frame.Height*y)),
    ElementTransform.Center(frame),frame.Rotation);
  }
  MouseEventArgs At(double x,double y,int clicks=1){
   var point=Point.Round(preview.ScreenPoint(World(x,y)));
   return new MouseEventArgs(MouseButtons.Left,clicks,point.X,point.Y,0);
  }
  void Drag(double x,double y,double nextX,double nextY){
   Call(preview,"OnMouseDown",At(x,y));
   Call(preview,"OnMouseMove",At(nextX,nextY));
   Call(preview,"OnMouseUp",At(nextX,nextY));
  }
  var action=owner.Controls.Find("imageCropApply",true);
  Check(action.Length==1,"the canvas exposes a visual image crop mode");
  var apply=(Button)action[0];
  void OpenCrop(){
   Call(preview,"OnMouseDoubleClick",At(.5,.5,2));
   Application.DoEvents();
   Check(apply.Visible,"double-clicking an editable image opens crop mode at the canvas");
  }
  OpenCrop();
  now=now.AddDays(1);
  Call(owner,"RefreshDatePreview");
  Check(apply.Visible,"the background date refresh leaves the crop session intact");
  Drag(0,.5,.35,.5);
  Drag(.55,.55,.72,.55);
  Check(ReadImage().Image.CropX==0&&!F<bool>(owner,"dirty"),"the canvas shows the pending gestures without changing the saved image");
  using(var live=new Bitmap(preview.Width,preview.Height)){
   preview.DrawToBitmap(live,preview.ClientRectangle);
   var blank=Point.Round(preview.ScreenPoint(World(.10,.60)));
   var ink=Point.Round(preview.ScreenPoint(World(.29,.50)));
   Check(live.GetPixel(blank.X,blank.Y).R>230&&live.GetPixel(ink.X,ink.Y).R<32,
    "the canvas paints the pending crop inside the original rotated frame");
  }
  Key(preview,Keys.Enter);
  var edited=ReadImage();
  Check(edited.Image.CropX is >.15 and <.22&&edited.Image.CropWidth is >.61 and <.69&&edited.Image.CropHeight==1&&
   edited.Image.FitFrame&&edited.Image.Data==image.Data&&edited.Width==24&&edited.Height==12&&edited.X==18&&edited.Y==14&&edited.Rotation==90,
   "crop and pan follow a rotated frame and preserve its position, size, rotation and original artwork");
  var outside=World(.08,.5);var inside=World(.29,.5);
  var editedLabel=(LabelSettings)Call(owner,"Read");
  var sceneShape=preview.Scene.Shapes.First(shape=>shape.Element==index);
  Check(sceneShape.Clip.X>edited.X+2&&Math.Abs(sceneShape.Clip.Height-edited.Height)<.01,
   "the canvas preview uses the new crop fitted within the unchanged frame");
  using(var printed=new Bitmap(480,360)){
   printed.SetResolution(203.2f,203.2f);
   using var g=Graphics.FromImage(printed);
   using var document=new LabelPrintDocument(editedLabel);
   g.Clear(Color.White);
   var occupied=document.RenderPage(g,0);
   Check(occupied==1&&printed.GetPixel((int)(outside.X*8),(int)(outside.Y*8)).R>230&&
    printed.GetPixel((int)(inside.X*8),(int)(inside.Y*8)).R<32,"the Windows print renderer keeps the fitted crop and rotation");
  }
  var export=typeof(MainForm).GetField("showExportSave",BindingFlags.Instance|BindingFlags.NonPublic);
  string ExportImage(string format){
   string path=Path.Combine(dir,"canvas-cropped-image."+format);
   export.SetValue(owner,(Func<SaveFileDialog,IWin32Window,DialogResult>)((dialog,parent)=>{
    dialog.FileName=path;return DialogResult.OK;
   }));
   Call(owner,"Export",format);
   Check(File.Exists(path),"the editor saved "+format);
   return path;
  }
  var pdf=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(ExportImage("pdf")));
  var clip=sceneShape.Clip;
  Check(pdf.Contains(ElementTransform.Pdf(sceneShape)+SceneOutput.F(clip.X)+" "+SceneOutput.F(clip.Y)+" "+
   SceneOutput.F(clip.Width)+" "+SceneOutput.F(clip.Height)+" re W n"),"PDF contains the applied crop in the original rotated frame");
  var zpl=File.ReadAllText(ExportImage("zpl"));
  bool ZplInk(PointF point){
   int x=(int)(point.X*8),y=(int)(point.Y*8);
   foreach(System.Text.RegularExpressions.Match strip in System.Text.RegularExpressions.Regex.Matches(zpl,
     @"\^FO0,(\d+)\^GFA,(\d+),\d+,(\d+),([0-9A-F]+)\^FS")){
    int start=int.Parse(strip.Groups[1].Value),bytes=int.Parse(strip.Groups[2].Value),stride=int.Parse(strip.Groups[3].Value);
    if(y<start||y>=start+bytes/stride)continue;
    int offset=2*((y-start)*stride+x/8);
    return (Convert.ToByte(strip.Groups[4].Value.Substring(offset,2),16)&(128>>(x%8)))!=0;
   }
   throw new InvalidDataException("Missing ZPL raster row");
  }
  Check(!ZplInk(outside)&&ZplInk(inside),"ZPL raster contains the corresponding crop and rotation");

  OpenCrop();Drag(.55,.55,.62,.55);Key(preview,Keys.Escape);
  Check(ReadImage().Image.CropX==edited.Image.CropX,"Escape discards the pending pan");
  OpenCrop();
  ((Button)owner.Controls.Find("imageCropReset",true).Single()).PerformClick();
  apply.PerformClick();
  Check(ReadImage().Image.CropX==0&&ReadImage().Image.CropWidth==1&&ReadImage().Image.Data==image.Data,
   "reset restores the full original image without replacing its source");
  Call(owner,"StepHistory",false);
  Check(ReadImage().Image.CropX==edited.Image.CropX,"undo restores the previous crop in one step");
  OpenCrop();
  Call(preview,"BeginSafetyZone",(Action<RectangleF>)(_=>{}),(Action)(()=>{}));
  Check(!apply.Visible,"starting safety-zone drawing ends crop mode");
  Key(preview,Keys.Escape);

  string replacement=Path.Combine(dir,"canvas-replacement.svg");
  File.WriteAllText(replacement,"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 20 60'><rect width='20' height='60'/></svg>");
  var newImage=Assets.Import(replacement);
  Call(owner,"ReplaceImageContent",index,newImage);
  var replaced=ReadImage();
  Check(replaced.Image.Data==newImage.Data&&replaced.Image.CropX==0&&replaced.Image.CropWidth==1&&replaced.Image.FitFrame&&
   replaced.Width==24&&replaced.Height==12&&replaced.X==18&&replaced.Y==14&&replaced.Rotation==90&&
   Elements.Layer((LabelSettings)Call(owner,"Read"),index)==123,"replacement retains the frame and layer and fits the new artwork");
  var legacy=ProjectXml.Clone(template);
  legacy.Symbols[0].Width=20;
  legacy.Symbols[0].Image.KeepAspect=false;
  Call(owner,"Apply",legacy);Call(owner,"ResetHistory",true);
  OpenCrop();
  ((Button)owner.Controls.Find("imageCropReset",true).Single()).PerformClick();
  apply.PerformClick();
  Check(!ReadImage().Image.FitFrame&&ReadImage().Width==20&&!F<bool>(owner,"dirty"),
   "resetting a complete legacy crop preserves intentional stretching and creates no edit");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static LabelSettings LayoutVariantFixture(){
  var template=LabelSettings.Default();
  template.HideBarcode=true;template.Dpi=203.2;
  template.Texts.Clear();
  template.Texts.Add(new TextItem{Text="Item",X=6,Y=5,Width=30,Height=7,Size=10});
  template.Texts.Add(new TextItem{Text="Second",X=8,Y=15,Width=24,Height=9,Size=10});
  template.QuickPrintFields.Add(0);
  template.Scenarios.Add(new LabelScenario{Name="Long name",Values=new(){new(){Element=0,
   Value=string.Concat(Enumerable.Repeat("Long description ",12))}}});
  var smaller=LabelResize.Apply(template,45,30,new System.Collections.Generic.Dictionary<int,ResizeAnchor>());
  smaller.Texts[0].X=3;smaller.Texts[0].Width=15;smaller.Texts[1].Y=11;
  var variant=LabelLayoutVariant.Capture(smaller,"Compact");
  variant.Printer="Test printer";variant.MediaProfile="Small roll";
  template.LayoutVariants.Add(variant);
  template.Texts[0].Text="Shared";
  return template;
 }
 static void LayoutVariants(string dir){
  var template=LayoutVariantFixture();
  var variant=template.LayoutVariants.Single();
  var path=Path.Combine(dir,"layout-variants.ean.xml");
  Engine.Save(path,template);template=Engine.Load(path);
  var projected=LabelLayoutVariant.Project(template,variant.Id);
  Check(template.Width==60&&template.Height==45&&template.Texts[0].Width==30&&
   projected.Width==45&&projected.Height==30&&projected.Texts[0].X==3&&projected.Texts[0].Width==15&&
   projected.Texts[0].Text=="Shared"&&projected.LayoutVariants.Count==0&&
   LabelLayoutVariant.Find(template,variant.Id).MediaProfile=="Small roll",
   "a variant projects only its authored layout and media reference while the template retains shared content");
  Check(QuickPrint.PrepareScenario(projected,template.Scenarios[0],DateTime.Today).SourceIssues().Exists(issue=>
   issue.Element==0&&issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),
   "scenario review checks overflow at the variant's smaller field");
  var quick=QuickPrint.Prepare(projected,null,DateTime.Today);
  var record=BatchData.Record(projected,Array.Empty<string>(),new(),-1,0,3,DateTime.Today);
  Check(quick.CanPrint&&record.Error==null&&quick.Label.Width==45&&record.Label.Height==30&&
   record.Label.Texts[1].Y==11,"quick print and batch prepare the chosen layout");
  var plan=quick.CreatePlan(1);
  var compactPdf=Path.Combine(dir,"layout-variant.pdf");
  var compactZpl=Path.Combine(dir,"layout-variant.zpl");
  JobOutput.Export(compactPdf,"pdf",plan,203.2);
  JobOutput.Export(compactZpl,"zpl",plan,203.2);
  var pdf=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(compactPdf));
  Check(pdf.Contains("/MediaBox [0 0 127.559")&&File.ReadAllText(compactZpl).Contains("^PW360\n^LL240\n"),
   "PDF and ZPL use the actual label size of the selected variant");
  Elements.Remove(template,new(){0});
  Check(LabelLayoutVariant.Project(template,variant.Id).Texts[0].Y==11,
   "removing a shared field remaps the remaining placements without overwriting their geometry");
  var codes=LabelSettings.Default();
  var shifted=LabelLayoutVariant.Capture(codes,"Shifted code");
  var barcode=shifted.Elements.Single(item=>item.Index==-1);
  barcode.X=4;barcode.Width=20;barcode.Height=15;
  codes.LayoutVariants.Add(shifted);
  var projectedCodes=LabelLayoutVariant.Project(codes,shifted.Id);
  Check(projectedCodes.BarX==4&&projectedCodes.BarWidth==codes.BarWidth&&projectedCodes.BarHeight==codes.BarHeight,
   "variants reposition codes without scaling their dimensions");
  var sheet=LayoutVariantFixture();
  sheet.Scenarios[0].Values.Clear();
  sheet.Layout=new SheetLayout{Enabled=true,Columns=2,Rows=1,Count=2};
  sheet.PageWidth=145;sheet.PageHeight=70;
  OutputPlan.ValidateLayout(sheet);
  sheet.LayoutVariants[0].Width=70;
  var invalidSheet=LabelLayoutVariant.Project(sheet,sheet.LayoutVariants[0].Id);
  var findings=(System.Collections.IEnumerable)typeof(MainForm).GetMethod("InspectScenarios",BindingFlags.Static|BindingFlags.NonPublic)
   .Invoke(null,new object[]{invalidSheet,DateTime.Today});
  Check(findings.Cast<object>().Any(finding=>finding.GetType().GetProperty("Issue").GetValue(finding) is LabelIssue issue&&
   issue.Element==-2&&issue.Blocking&&issue.Message==Loc.T("Etikety presahujú papier")),
   "scenario review flags a larger variant that cannot fit on the configured sheet");
 }

 static void LayoutVariantWindows(string dir){
  using var owner=new MainForm(Path.Combine(dir,"layout-variant-editor.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  var template=LayoutVariantFixture();
  var variant=template.LayoutVariants.Single();
  variant.Printer="Microsoft Print to PDF";
  var profile=new PrinterProfile{Printer=variant.Printer,Name=variant.MediaProfile,Paper="Small roll",
   Width=177,Height=118,ZebraZpl=true,ZplDpi=300};
  var workspace=F<WorkspaceStore>(owner,"workspace");
  new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Save(profile);
  Call(owner,"Apply",template);Call(owner,"ResetHistory",true);
  Control Find(Form dialog,string name)=>dialog.Controls.Find(name,true)[0];
  var canvas=(Button)Find(owner,"canvasLayoutVariant");
  var canvasLayouts=F<ContextMenuStrip>(owner,"canvasLayoutMenu");
  void SelectCanvasLayout(int index){
   canvas.PerformClick();
   ((ToolStripMenuItem)canvasLayouts.Items[index]).PerformClick();
   canvasLayouts.Close();
  }
  var scenario=(ComboBox)Find(owner,"canvasScenario");
  var preview=F<PreviewPanel>(owner,"preview");
  canvas.PerformClick();
  Check(canvasLayouts.Items.Count==4&&((ToolStripMenuItem)canvasLayouts.Items[0]).Checked,
   "the canvas menu starts with the base layout and offers a profile variant and management");
  canvasLayouts.Close();
  SelectCanvasLayout(1);
  Check(preview.Settings.Width==45&&preview.Settings.Height==30&&
   ((LabelSettings)Call(owner,"Read")).Width==60&&!F<bool>(owner,"dirty"),
   "switching the canvas variant projects the dimensions without editing the shared template");
  scenario.SelectedIndex=1;
  Check(preview.ProblemElements.Contains(0)&&preview.Settings.Width==45,
   "the canvas scenario checks overflow on the current variant");
  scenario.SelectedIndex=0;
  var exportDialog=typeof(MainForm).GetField("showExportSave",BindingFlags.Instance|BindingFlags.NonPublic);
  void ExportTo(string path,int formatIndex,Action run){
   exportDialog.SetValue(owner,(Func<SaveFileDialog,IWin32Window,DialogResult>)((dialog,parent)=>{
    dialog.FileName=path;
    if(formatIndex>0)dialog.FilterIndex=formatIndex;
    return DialogResult.OK;
   }));
   run();
   Check(File.Exists(path),"the export saved "+Path.GetFileName(path));
  }
  var editorPdf=Path.Combine(dir,"layout-variant-editor.pdf");
  var editorZpl=Path.Combine(dir,"layout-variant-editor.zpl");
  ExportTo(editorPdf,0,()=>Call(owner,"Export","pdf"));
  ExportTo(editorZpl,0,()=>Call(owner,"Export","zpl"));
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(editorPdf)).Contains("/MediaBox [0 0 127.559")&&
   File.ReadAllText(editorZpl).Contains("^PW531\n^LL354\n"),"canvas PDF uses the layout size and ZPL uses the saved Zebra DPI");
  SelectCanvasLayout(0);

  Drive(owner,"quickPrintLayoutVariant",dialog=>{
   var picker=(ComboBox)Find(dialog,"quickPrintLayoutVariant");
   picker.SelectedIndex=1;
   var proceed=(Button)Find(dialog,"quickPrintContinue");
   var expires=DateTime.UtcNow.AddSeconds(15);
   while(!proceed.Enabled&&DateTime.UtcNow<expires){
    Application.DoEvents();System.Threading.Thread.Sleep(10);
   }
   var image=((PictureBox)Find(dialog,"quickPrintPreview")).Image;
   Check(proceed.Enabled&&image!=null&&Math.Abs((double)image.Width/image.Height-1.5)<.01&&
    Find(dialog,"quickPrintLayoutMedia").Text.Contains(profile.DisplayName),
    "quick print previews the selected dimensions and shows the matching profile");
   VerifyLayoutPrintWindow(owner,proceed.PerformClick,profile);
   dialog.DialogResult=DialogResult.Cancel;
  },()=>Call(owner,"ShowQuickPrint",owner,template));

  var catalogTemplate=ProjectXml.Clone(template);
  catalogTemplate.LayoutVariants[0].Printer=catalogTemplate.LayoutVariants[0].MediaProfile=null;
  var catalogJobType=typeof(MainForm).GetNestedType("CatalogQuickPrintJob",BindingFlags.NonPublic);
  var catalogJob=Activator.CreateInstance(catalogJobType,"Products","Packing label",catalogTemplate,
   new ProductCatalogEntry{Code="00012",Name="Sample"},new System.Collections.Generic.Dictionary<string,TemplateInputValue>(),profile);
  Drive(owner,"quickPrintLayoutVariant",dialog=>{
   ((ComboBox)Find(dialog,"quickPrintLayoutVariant")).SelectedIndex=1;
   var proceed=(Button)Find(dialog,"quickPrintContinue");
   var expires=DateTime.UtcNow.AddSeconds(15);
   while(!proceed.Enabled&&DateTime.UtcNow<expires){
    Application.DoEvents();System.Threading.Thread.Sleep(10);
   }
   var route=Find(dialog,"quickPrintCatalogRoute").Text;
   Check(proceed.Enabled&&route.Contains(Loc.T("Rozmery dokumentu"))&&!route.Contains(profile.DisplayName),
    "a catalog layout with document media clears the profile assigned to the base layout");
   VerifyLayoutPrintWindow(owner,proceed.PerformClick,null);
   dialog.DialogResult=DialogResult.Cancel;
  },()=>Call(owner,"RunQuickPrint",owner,catalogTemplate,catalogJob,null,null,null,null));

  var type=typeof(MainForm).GetNestedType("BatchWindow",BindingFlags.NonPublic);
  using var batch=(IDisposable)Activator.CreateInstance(type,owner);
  var window=F<Form>(batch,"window");
  Drive(owner,"batchLayoutVariant",dialog=>{
   var choice=(ComboBox)Find(dialog,"batchLayoutVariant");
   choice.SelectedIndex=1;
   Call(batch,"Prepare");
   var planArgs=new object[]{null,null};
   Check((bool)Call(batch,"Plan",planArgs)&&planArgs[0] is OutputPlan plan&&plan.Width==45&&plan.Height==30&&
    Find(dialog,"batchLayoutMedia").Text.Contains(profile.DisplayName),
    "the ordinary batch builds its plan from the selected layout and shows the profile");
   VerifyLayoutPrintWindow(owner,()=>Call(batch,"Print"),profile);
   var pdf=Path.Combine(dir,"layout-variant-batch.pdf");
   var zpl=Path.Combine(dir,"layout-variant-batch.zpl");
   ExportTo(pdf,1,()=>Call(batch,"Export"));
   ExportTo(zpl,4,()=>Call(batch,"Export"));
   Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pdf)).Contains("/MediaBox [0 0 127.559")&&
    File.ReadAllText(zpl).Contains("^PW531\n^LL354\n"),"batch PDF and ZPL retain the layout size and saved Zebra DPI");
   choice.SelectedIndex=0;
   Check(F<DataGridView>(batch,"records").RowCount==0,"changing the batch layout invalidates the old prepared records");
   dialog.DialogResult=DialogResult.Cancel;
  },()=>window.ShowDialog(owner));
  Drive(owner,"layoutVariants",manager=>{
   Drive(owner,"resizeWidth",wizard=>{
    ((NumericUpDown)Find(wizard,"resizeWidth")).Value=50;
    ((NumericUpDown)Find(wizard,"resizeHeight")).Value=35;
    var save=(Button)Find(wizard,"resizeSave");
    var expires=DateTime.UtcNow.AddSeconds(15);
    while(!save.Enabled&&DateTime.UtcNow<expires){
     Application.DoEvents();System.Threading.Thread.Sleep(10);
    }
    Check(save.Enabled,"the resize review is ready to create a variant");
    Drive(owner,"layoutVariantName",edit=>{
     ((TextBox)Find(edit,"layoutVariantName")).Text="Wide roll";
     var media=(ComboBox)Find(edit,"layoutVariantMediaProfile");
     media.SelectedItem=media.Items.Cast<object>().Single(choice=>choice.ToString().Contains(profile.DisplayName));
     edit.AcceptButton.PerformClick();
     Check(edit.DialogResult==DialogResult.OK,"the editor accepts the new variant and profile");
    },()=>{save.PerformClick();return null;});
   },()=>{((Button)Find(manager,"addLayoutVariant")).PerformClick();return null;});
   Check(((ListBox)Find(manager,"layoutVariants")).Items.Count==3,"the manager stages the new variant");
   ((Button)Find(manager,"showLayoutVariant")).PerformClick();
  },()=>{
   canvas.PerformClick();
   ((ToolStripMenuItem)canvasLayouts.Items[canvasLayouts.Items.Count-1]).PerformClick();
   canvasLayouts.Close();
   return null;
  });
  var added=((LabelSettings)Call(owner,"Read")).LayoutVariants.Single(item=>item.Name=="Wide roll");
  Check(added.Width==50&&added.Height==35&&added.MediaProfile==profile.DisplayName&&preview.Settings.Width==50,
   "creating a variant through the canvas menu stores geometry and media and selects it");
  Call(owner,"Apply",LabelSettings.Default());
  owner.Close();
 }

 static void VerifyLayoutPrintWindow(Form owner,Action open,PrinterProfile expected){
  using var timer=new Timer{Interval=60};
  bool checkedPrint=false;
  Exception failure=null;
  var expires=DateTime.UtcNow.AddSeconds(20);
  timer.Tick+=delegate{
   foreach(Form form in Application.OpenForms){
    if(form==owner||form.Controls.Count!=1||form.Controls[0] is not PrintPanel panel)continue;
    timer.Stop();
    try{
     var format=F<PrinterProfile>(panel,"routedProfile");
     var plan=F<OutputPlan>(panel,"outputPlan");
     Check(plan.Width==45&&plan.Height==30&&format?.Printer==expected?.Printer&&format?.DisplayName==expected?.DisplayName&&
      F<bool>(panel,"routedMedia"),"the print window receives the selected variant and its media");
     checkedPrint=true;
    }catch(Exception ex){failure=ex;}
    form.Close();
    return;
   }
   if(DateTime.UtcNow<expires)return;
   timer.Stop();
   failure=new TimeoutException("variant print window");
   foreach(var form in Application.OpenForms.Cast<Form>().Where(form=>form!=owner).ToArray().Reverse())
    form.DialogResult=DialogResult.Cancel;
  };
  timer.Start();open();timer.Stop();
  if(failure!=null)throw failure;
  Check(checkedPrint,"the variant opened a real print window");
 }

 static void ResizeLabel(string dir){
  var original=LabelSettings.Default();original.Width=100;original.Height=60;original.PageWidth=100;original.PageHeight=60;
  original.BarX=54;original.BarY=25;
  original.Texts.Clear();
  original.Texts.Add(new TextItem{X=5,Y=4,Width=85,Height=8,Text="Original",Size=12,MinimumFitSize=8,AutoWidth=true});
  original.Texts.Add(new TextItem{X=91,Y=4,Width=8,Height=5,Text="Side"});
  original.Symbols.Add(new SymbolItem{X=70,Y=40,Width=12,Height=12,Matrix=new MatrixContent{Type="QR",Data="123456"}});
  original.Symbols.Add(new SymbolItem{X=74,Y=8,Width=14,Height=10,Shape=new ShapeContent()});
  Elements.Meta(original,-4).Locked=true;
  original.Languages=new LabelLanguages{Codes=new(){"SK","EN"},Selected="SK"};
  Elements.Meta(original,0).Translations=new(){new LanguageTranslation{Language="SK",Text="Krátky text"},new LanguageTranslation{Language="EN",Text=new string('W',140)}};
  Elements.Meta(original,-3).Visibility=new VisibilityRule{Field=0,Mode=VisibilityMode.Filled};
  string imagePath=Path.Combine(dir,"resized-logo.svg");
  File.WriteAllText(imagePath,"<svg xmlns='http://www.w3.org/2000/svg' width='20' height='12'><rect width='20' height='12' fill='black'/></svg>");
  var image=Assets.Import(imagePath);
  original.Symbols.Add(new SymbolItem{X=25,Y=16,Width=10,Height=6,Image=image});
  var options=new System.Collections.Generic.Dictionary<int,ResizeAnchor>{
   {0,new(ResizeEdge.Stretch,ResizeEdge.Start)},{-1,new(ResizeEdge.End,ResizeEdge.End)},
   {-3,new(ResizeEdge.Center,ResizeEdge.End)},{-4,new(ResizeEdge.End,ResizeEdge.End)}
  };
  var resized=LabelResize.Apply(original,70,45,options);
  Check(resized.PageWidth==70&&resized.PageHeight==45&&original.Width==100&&original.Texts[0].Width==85,"resizing a single label updates its media and leaves the source intact");
  Check(resized.BarX==24&&resized.BarY==10&&resized.BarWidth==original.BarWidth&&resized.BarHeight==original.BarHeight&&resized.DigitSize==original.DigitSize,
   "right and bottom anchors move the main code while preserving its dimensions");
  Check(resized.Symbols[0].X==55&&resized.Symbols[0].Y==25&&resized.Symbols[0].Width==12&&resized.Symbols[0].Height==12&&
   resized.Symbols[1].X==74,"center offset is preserved and locked objects keep position");
  Check(resized.Texts[0].Width==55&&resized.Texts[0].MinimumFitSize==8&&!resized.Texts[0].AutoWidth,"stretch preserves margins and fixed-text fitting");
  string path=Path.Combine(dir,"resized-check.ean.xml");Engine.Save(path,resized);
  resized=Engine.Load(path);
  var review=LabelResize.Inspect(resized,new DateTime(2026,11,26));
  Check(review.Exists(problem=>problem.Language=="EN"&&problem.Issue.Element==0&&problem.Issue.Message==Loc.T("Text sa nezmestí do poľa"))&&
   review.Exists(problem=>problem.Issue.Element==1&&problem.Issue.Message==Loc.T("Prvok presahuje etiketu")),"captures text overflow in another language and identifies clipped elements");
  Check(review.Exists(problem=>problem.Issue.Element==-5&&problem.Issue.Message==Loc.T("Prvok zasahuje do voľného priestoru kódu")),
   "reports a new quiet-zone overlap after anchoring the code");
  Check(resized.Languages.Codes.Count==2&&Elements.Meta(resized,-3).Visibility.Field==0&&resized.Symbols[2].Image.Data==image.Data,
   "translations, visibility and embedded images survive a resized template round trip");
  var sheet=ProjectXml.Clone(original);sheet.Layout.Enabled=true;sheet.Layout.Columns=2;sheet.Layout.Rows=1;
  sheet.PageWidth=170;sheet.PageHeight=90;
  var wider=LabelResize.Apply(sheet,85,45,options);
  Check(wider.PageWidth==170&&wider.Layout.Columns==2&&LabelResize.Inspect(wider,DateTime.Today).Exists(p=>p.Issue.Message==Loc.T("Etikety presahujú papier")),
   "sheet dimensions stay fixed and an oversized grid is reported");

  string preferences=Path.Combine(dir,"resize-ui.xml");
  using var owner=new MainForm(preferences);
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",original);
  int step=0;Exception error=null;Form wizard=null;
  var clock=System.Diagnostics.Stopwatch.StartNew();
  using(var timer=new Timer{Interval=75}){
   timer.Tick+=delegate{
    try{
     if(clock.ElapsedMilliseconds>25000)throw new Exception("Resize wizard verification timed out.");
     if(step<=2){
      foreach(Form window in Application.OpenForms)
       if(window.Controls.Find("resizeWidth",true).Length>0){wizard=window;break;}
      if(wizard==null)return;
      Control Find(string name)=>wizard.Controls.Find(name,true)[0];
      var save=(Button)Find("resizeSave");
      var elements=(ListBox)Find("resizeElements");
      if(step==0){
       ((NumericUpDown)Find("resizeWidth")).Value=70;
       ((NumericUpDown)Find("resizeHeight")).Value=45;
       elements.SelectedIndex=2;
       ((ComboBox)Find("resizeAnchorX")).SelectedIndex=2;
       ((ComboBox)Find("resizeAnchorY")).SelectedIndex=2;
       elements.SelectedIndex=0;
       ((ComboBox)Find("resizeAnchorX")).SelectedIndex=3;
       step=1;
      }else if(step==1&&save.Enabled){
       var problems=(ListBox)Find("resizeIssues");
       int problem=-1;
       for(int i=0;i<problems.Items.Count;i++)
        if(problems.Items[i] is ResizeProblem item&&item.Language=="EN"&&item.Issue.Element==0){problem=i;break;}
       Check(problem>=0,"wizard lists overflow for the English translation");
       problems.SelectedIndex=problem;
       Check(((ComboBox)Find("resizeLanguage")).SelectedItem as string=="EN"&&
        (int)Find("resizeAfter").GetType().GetField("FocusedElement").GetValue(Find("resizeAfter"))==0,"selecting a problem highlights its element and chooses its language");
       step=2;
      }else if(step==2&&save.Enabled){
       Check(Find("resizeBefore").GetType().GetField("Scene").GetValue(Find("resizeBefore")) is VectorScene&&
        Find("resizeAfter").GetType().GetField("Scene").GetValue(Find("resizeAfter")) is VectorScene,"before and after previews are rendered");
       wizard.Size=wizard.MinimumSize;wizard.PerformLayout();
       bool VisibleInParents(Control control){
        var area=control.RectangleToScreen(control.ClientRectangle);
        for(var parent=control.Parent;parent!=null;parent=parent.Parent)
         if(!parent.RectangleToScreen(parent.ClientRectangle).Contains(area))return false;
        return true;
       }
       Check(Find("resizeBefore").Width>=150&&Find("resizeAfter").Height>=100&&
        VisibleInParents(Find("resizeBefore"))&&VisibleInParents(Find("resizeAfter"))&&
        VisibleInParents(Find("resizeAnchorX"))&&VisibleInParents(Find("resizeAnchorY"))&&VisibleInParents(save),
        "both previews, anchor controls and saving remain visible at the minimum size");
       Snapshot(wizard,Path.Combine(dir,"resize-wizard.png"));
       step=3;save.PerformClick();
      }
     }else if(step==3){
      foreach(Form window in Application.OpenForms){
       var fields=window.Controls.Find("libraryTemplateName",true);
       if(fields.Length==0)continue;
       ((TextBox)fields[0]).Text="Resized label";
       step=4;timer.Stop();window.AcceptButton.PerformClick();break;
      }
     }
    }catch(Exception ex){error=ex;timer.Stop();if(wizard!=null)wizard.DialogResult=DialogResult.Cancel;}
   };
   timer.Start();Call(owner,"ShowResizeLabel");
  }
  if(error!=null)throw error;
  var saved=Engine.Load(Path.Combine(preferences+".workspace","Templates","Resized label.ean.xml"));
  Check(step==4&&saved.Width==70&&saved.Height==45&&saved.BarX==24&&saved.BarY==10&&saved.Texts[0].Width==55&&saved.Languages.Selected=="SK"&&
   ((LabelSettings)Call(owner,"Read")).Width==100,"wizard saves the resized copy to the library and leaves the editor on the original");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static void ReusableBlocks(string dir){
  var source=LabelSettings.Default();source.HideBarcode=true;source.Texts.Clear();
  source.Texts.Add(new TextItem{X=13,Y=9,Width=16,Height=7,Text="Lead"});
  source.Texts.Add(new TextItem{X=33,Y=9,Width=18,Height=7,Text="Base"});
  source.Languages=new LabelLanguages{Codes=new(){ "SK","EN" },Selected="SK"};
  source.Variables.Add(new VariableField{Name="lot",Type="Fixed",FixedValue="012"});
  Elements.Meta(source,1).Translations=new(){new LanguageTranslation{Language="SK",Text="Šarža {lot}"},new LanguageTranslation{Language="EN",Text="Lot {lot}"}};
  foreach(int index in new[]{0,1}){
   var meta=Elements.Meta(source,index);meta.Group="source";meta.GroupVisibility=new VisibilityRule{Field=0,Mode=VisibilityMode.Filled};
  }
  bool rejected=false;
  try{LabelBlock.Capture(source,new[]{1},"Partial");}catch(InvalidDataException){rejected=true;}
  Check(rejected,"blocks require field dependencies in the selection");
  var block=LabelBlock.Capture(source,new[]{0,1},"Lot label");
  string path=Path.Combine(dir,"lot-block.xml");block.Save(path);
  block=LabelBlock.Load(path);
  Check(Math.Abs(block.Width-38)<.01&&Math.Abs(block.Height-7)<.01,"saved block uses selection bounds");
  var destination=LabelSettings.Default();destination.HideBarcode=true;
  var first=block.Insert(destination);
  var second=block.Insert(destination);
  Check(first.Count==2&&second.Count==2&&first[0]!=second[0],"block inserts independent instances");
  var a=Elements.Meta(destination,first[1]);var b=Elements.Meta(destination,second[1]);
  Check(a.Group!=b.Group&&a.GroupVisibility.Field==first[0]&&b.GroupVisibility.Field==second[0],"block groups and their field references are local to each copy");
  Check(destination.Languages.Selected=="SK"&&destination.Variables.Exists(v=>v.Name=="lot"),"block brings language and variable defaults");
  var english=QuickPrint.Prepare(destination,null,new DateTime(2026,11,26),"EN");
  Check(english.CanPrint&&english.Label.Texts[first[1]].Text=="Lot 012","inserted block resolves its stored translation and variable");
  a.Translations[1].Text="Edited";
  destination.Texts[first[0]].Text="";
  var preview=QuickPrint.PrepareEditor(destination,new DateTime(2026,11,26));
  Check(b.Translations[1].Text=="Lot {lot}"&&block.Artwork.Metadata.Exists(m=>m.Translations?.Exists(t=>t.Text=="Lot {lot}")==true)&&
   preview.Hidden.Contains(first[1])&&!preview.Hidden.Contains(second[1]),"changes and visibility in one insert leave the library and second copy intact");
  var customized=LabelSettings.Default();customized.HideBarcode=true;
  customized.Languages=new LabelLanguages{Codes=new(){"EN","CZ"},Selected="EN",Fallback="CZ"};
  customized.Variables.Add(new VariableField{Name="lot",Type="Fixed",FixedValue="999"});
  var customizedIndices=block.Insert(customized);
  Check(customized.Languages.Selected=="EN"&&customized.Languages.Fallback=="CZ"&&customized.Languages.Codes.Contains("SK")&&
   QuickPrint.Prepare(customized,null,new DateTime(2026,11,26)).Label.Texts[customizedIndices[1]].Text=="Lot 999",
   "insert reuses existing variable definitions and preserves destination language choices");
  var mapped=LabelSettings.Default();
  var assetPath=Path.Combine(dir,"reusable-logo.svg");
  File.WriteAllText(assetPath,"<svg xmlns='http://www.w3.org/2000/svg' width='30' height='10'><rect width='30' height='10' fill='black'/></svg>");
  var logo=Assets.Import(assetPath);
  mapped.Symbols.Add(new SymbolItem{X=5,Y=37,Width=20,Height=7,ImageMapping=new ImageMapping{Field=-1,Variants=new(){
   new ImageVariant{Key=mapped.Ean,Image=logo}}}});
  var artwork=LabelBlock.Capture(mapped,new[]{-1,-3},"Code and logo");
  var placed=LabelSettings.Default();
  var positions=artwork.Insert(placed);
  Check(placed.Symbols[-3-positions[0]].Code?.Ean==mapped.Ean&&placed.Symbols[-3-positions[1]].ImageMapping.Field==positions[0]&&
   QuickPrint.PrepareEditor(placed,new DateTime(2026,11,26)).Label.Symbols[-3-positions[1]].Image?.Data==logo.Data,
   "captured primary barcode and mapped image become editable symbols and retain the source link");
  string preferences=Path.Combine(dir,"blocks-ui.xml");
  using var owner=new MainForm(preferences);
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  Call(owner,"Apply",source);
  F<PreviewPanel>(owner,"preview").SelectMany(new[]{0,1},true);
  void Open(string command,Action<Form> act){
   Exception failure=null;
   bool opened=false;
   using var timer=new Timer{Interval=75};
   timer.Tick+=delegate{
    foreach(Form window in Application.OpenForms)if(window!=owner){
     timer.Stop();opened=true;
     try{act(window);window.AcceptButton.PerformClick();}
     catch(Exception ex){failure=ex;window.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();Call(owner,command);
   if(failure!=null)throw failure;
   Check(opened,command+" opens the expected dialog");
  }
  Open("SaveSelectionAsBlock",dialog=>((TextBox)dialog.Controls.Find("blockName",true)[0]).Text="Reusable lot");
  var savedPath=Path.Combine(preferences+".workspace","Blocks","Reusable lot.block.xml");
  Check(File.Exists(savedPath),"selection saves to the offline workspace library");
  Call(owner,"Apply",LabelSettings.Default());
  Open("ShowBlockLibrary",dialog=>{
   var list=(ListBox)dialog.Controls.Find("blockList",true)[0];
   var image=((PictureBox)dialog.Controls.Find("blockPreview",true)[0]).Image;
   var insert=(Button)dialog.Controls.Find("insertBlock",true)[0];
   Check(list.Items.Count==1&&image!=null&&image.Width>image.Height&&insert.Enabled,"block library lists saved block with usable preview");
  });
  var result=(LabelSettings)Call(owner,"Read");
  Check(result.Texts.Count==3&&result.Metadata.Exists(meta=>meta.Translations?.Count==2),"library command inserts editable translated artwork");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static LabelSettings ConditionalTemplate(){
  var label=LabelSettings.Default();
  label.Texts[0].Text="   ";
  label.Texts.Add(new TextItem{X=3,Y=32,Width=30,Height=8,Text="Visible"});
  label.Symbols.Add(new SymbolItem{X=36,Y=24,Width=18,Height=18,Matrix=new MatrixContent{Data=""}});
  label.QuickPrintFields.AddRange(new[]{0,-3});
  var xml=ProjectXml.Encode(label).Replace("<Metadata />",
   "<Metadata><ElementMeta><Index>0</Index><Group>optional</Group><Layer>0</Layer><GroupVisibility><Field>0</Field><Mode>Filled</Mode></GroupVisibility></ElementMeta>"+
   "<ElementMeta><Index>-3</Index><Group>optional</Group><Layer>103</Layer><GroupVisibility><Field>0</Field><Mode>Filled</Mode></GroupVisibility></ElementMeta></Metadata>");
  return ProjectXml.Decode<LabelSettings>(xml);
 }
 static void TextLanguages(string dir){
  var label=LabelSettings.Default();label.HideBarcode=true;
  label.Texts[0].AutoWidth=false;label.Texts[0].Height=14;
  var xml=ProjectXml.Encode(label).Replace("<Metadata />","<Metadata><ElementMeta><Index>0</Index><Translations>"+
   "<LanguageTranslation><Language>SK</Language><Text>Príklad etikety</Text></LanguageTranslation>"+
   "<LanguageTranslation><Language>CZ</Language><Text>Příliš žluťoučký kůň</Text></LanguageTranslation></Translations></ElementMeta></Metadata>")
   .Replace("</LabelSettings>","<Languages><Codes><string>SK</string><string>CZ</string></Codes><Selected>SK</Selected></Languages></LabelSettings>");
  var template=ProjectXml.Decode<LabelSettings>(xml);
  var date=new DateTime(2026,11,26);
  var batch=BatchData.Record(template,new[]{"CZ"},new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Target="language",Column=0}},-1,0,2,date);
  Check(batch.Error==null&&batch.Label.Texts[0].Text=="Příliš žluťoučký kůň","mapped language chooses the saved Czech text");
  template.Languages.Codes.Add("EN");
  template.Texts[0].Width=30;template.Texts[0].Size=14;template.Texts[0].MinimumFitSize=5;
  template.Variables.Add(new VariableField{Name="lot",Type="Fixed",FixedValue="ABC"});
  template.Metadata[0].Translations[1].Text="Minimální trvanlivost do {lot}";
  template.QuickPrintFields.Add(0);
  string project=Path.Combine(dir,"translations.ean.xml");
  Engine.Save(project,template);
  template=Engine.Load(project);
  Check(template.Languages.Codes.Count==3&&template.Metadata[0].Translations.Count==2,"languages and translations survive project round trip");
  var quick=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,"override"}},date," cz ");
  var field=quick.Label.Texts[0];
  Check(quick.CanPrint&&field.Text=="Minimální trvanlivost do ABC"&&quick.Label.Languages==null,"quick print uses normalized language then expands variables");
  double fitted=FixedTextLayout.Resolve(field,out bool fits);
  Check(field.Width==template.Texts[0].Width&&field.Height==template.Texts[0].Height&&
   field.X==template.Texts[0].X&&fits&&fitted>=field.MinimumFitSize,"long translation keeps the fixed field and fits");

  var source=BatchData.CsvText("Jazyk;Dáta\nSK;a\ncz;b\nEN;c",';');
  var bindings=new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Target=LabelLanguages.BatchTarget,Column=0}};
  var preset=BatchPresets.Capture("Languages",new BatchSetup{Header=true,Separator=';',Bindings=bindings},source,false);
  var reordered=BatchData.CsvText("Dáta;Jazyk\na;CZ",';');
  Check(BatchPresets.Resolve(preset,reordered,2).Columns[LabelLanguages.BatchTarget]==1,"preset restores language by column heading");
  var records=BatchProcessing.Prepare(template,source,true,bindings,-1,0,date);
  Check(records[0].Label.Texts[0].Text=="Príklad etikety"&&records[1].Label.Texts[0].Text==field.Text,"CSV selects each row's language");
  Check(records[2].Row==4&&records[2].Label==null&&records[2].Issues.Exists(issue=>issue.Blocking&&issue.Column==0&&issue.Message.Contains("EN")),"missing translation retains original CSV row and language column");
  Check(!QuickPrint.Prepare(template,null,date,"EN").CanPrint,"missing translation blocks quick print");
  template.Languages.Fallback="SK";
  Check(QuickPrint.Prepare(template,null,date,"EN").Label.Texts[0].Text=="Príklad etikety","explicit fallback fills a missing translation");
  template.Languages.Fallback=null;
  var optional=ProjectXml.Clone(template);
  optional.Texts.Add(new TextItem{Text="Keep",X=4,Y=28});
  Elements.Meta(optional,0).Visibility=new VisibilityRule{Field=1,Mode=VisibilityMode.EqualsValue,Value="show"};
  Check(QuickPrint.Prepare(optional,null,date,"EN").CanPrint,"a hidden field does not require a translation");

  string xlsx=Path.Combine(dir,"languages.xlsx");
  using(var zip=System.IO.Compression.ZipFile.Open(xlsx,System.IO.Compression.ZipArchiveMode.Create)){
   void Entry(string name,string body){using(var writer=new StreamWriter(zip.CreateEntry(name).Open()))writer.Write(body);}
   Entry("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Labels' r:id='r1'/></sheets></workbook>");
   Entry("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry("xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Jazyk</t></is></c></row>"+
    "<row r='2'><c r='A2' t='inlineStr'><is><t>CZ</t></is></c></row></sheetData></worksheet>");
  }
  var workbook=BatchData.Xlsx(xlsx)[0];
  Check(BatchProcessing.Prepare(template,workbook,true,bindings,-1,0,date)[0].Label.Texts[0].Text==field.Text,"XLSX language mapping renders the same text");
  var both=OutputPlan.Create(records.GetRange(0,2),template,date);
  Check(!PreflightReport.Inspect(both).Blocking,"both languages pass output inspection");
  var single=JobPreparation.Resolve(template,date);
  Check(single.Texts[0].Text=="Príklad etikety"&&quick.CreatePlan(2).Placements.Count==2,
   "single print uses project language and quick print keeps the requested quantity");
  string export=Path.Combine(dir,"language-export");
  Engine.Pdf(export+".pdf",quick.Label);Engine.Docx(export+".docx",quick.Label);
  Engine.Svg(export+".svg",quick.Label);Engine.Zpl(export+".zpl",quick.Label);
  Engine.Zpl(export+"-selected.zpl",template);Engine.Zpl(export+"-resolved.zpl",single);
  Check(File.ReadAllText(export+"-selected.zpl")==File.ReadAllText(export+"-resolved.zpl"),"direct ZPL export uses the selected project language");
  JobOutput.Export(export+"-batch.zpl","zpl",both,template.Dpi);
  var pages=File.ReadAllText(export+"-batch.zpl").Split(new[]{"^XA"},StringSplitOptions.RemoveEmptyEntries);
  Check(pages.Length==2&&pages[0]!=pages[1]&&pages[0].Contains("^GFA")&&pages[1].Contains("^GFA"),"ZPL raster preserves per-label translated text");
  using(var owner=new MainForm(Path.Combine(dir,"label-language-ui.xml"))){
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
   Call(owner,"Apply",template);Application.DoEvents();
   var preview=F<PreviewPanel>(owner,"preview");
   string before=VectorArt.PathData(preview.Scene.Shapes[0].Path,true);
   void EditLanguageDialog(string command,Action<Form> edit){
    Exception error=null;
    bool opened=false;
    using(var timer=new Timer{Interval=75}){
     timer.Tick+=delegate{
      foreach(Form window in Application.OpenForms)if(window!=owner){
       timer.Stop();opened=true;
       try{edit(window);window.AcceptButton.PerformClick();}
       catch(Exception ex){error=ex;window.DialogResult=DialogResult.Cancel;}
       break;
      }
     };
     timer.Start();Call(owner,command);
    }
    if(error!=null)throw error;
    Check(opened,command+" opens the language editor");
   }
   EditLanguageDialog("EditLabelLanguages",dialog=>
    ((ComboBox)dialog.Controls.Find("selectedLabelLanguage",true)[0]).SelectedIndex=1);
   Check(VectorArt.PathData(preview.Scene.Shapes[0].Path,true)!=before,"editor repaints after selecting another label language");
   preview.SelectElement(0);
   EditLanguageDialog("EditTextTranslations",dialog=>
    ((TextBox)dialog.Controls.Find("textTranslation-CZ",true)[0]).Text="Změněný text");
   var edited=(LabelSettings)Call(owner,"Read");
   Check(edited.Languages.Selected=="CZ"&&edited.Metadata[0].Translations[1].Text=="Změněný text","language dialog saves changes to the template");
   int step=0;Exception failure=null;Image first=null;
   var clock=System.Diagnostics.Stopwatch.StartNew();
   using(var timer=new Timer{Interval=75}){
    timer.Tick+=delegate{
     foreach(Form window in Application.OpenForms)if(window!=owner){
      try{
       var picker=(ComboBox)window.Controls.Find("quickPrintLabelLanguage",true)[0];
       var picture=(PictureBox)window.Controls.Find("quickPrintPreview",true)[0];
       var proceed=(Button)window.Controls.Find("quickPrintContinue",true)[0];
       if(clock.ElapsedMilliseconds>18000)throw new Exception("Quick print language preview timeout");
       if(step==0&&picture.Image!=null&&proceed.Enabled){first=picture.Image;step=1;picker.SelectedIndex=1;}
       else if(step==1&&picture.Image!=null&&picture.Image!=first&&proceed.Enabled){
        step=2;timer.Stop();window.DialogResult=DialogResult.Cancel;
       }
      }catch(Exception ex){failure=ex;timer.Stop();window.DialogResult=DialogResult.Cancel;}
      break;
     }
    };
    timer.Start();Call(owner,"ShowQuickPrint",owner,template);
   }
   if(failure!=null)throw failure;
   Check(step==2,"quick print language chooser refreshes the live preview");
   Call(owner,"Apply",template);owner.Close();
  }
 }
 static void MappedArtwork(string dir){
  var label=LabelSettings.Default();label.HideBarcode=true;
  label.Texts[0].Text="North";label.QuickPrintFields.Add(0);
  string svgPath=Path.Combine(dir,"mapped-logo-source.svg");
  File.WriteAllText(svgPath,"<svg xmlns='http://www.w3.org/2000/svg' width='96' height='32'><rect width='96' height='32' fill='#223344'/></svg>");
  var embedded=Assets.Import(svgPath);
  var image=ProjectXml.Encode(embedded);
  image=image.Substring(image.IndexOf("<ImageContent",StringComparison.Ordinal)).Replace("ImageContent","Image");
  var xml=ProjectXml.Encode(label).Replace("<Symbols />","<Symbols><SymbolItem><X>21</X><Y>17</Y><Width>24</Width><Height>18</Height>"+
   "<ImageMapping><Field>0</Field><Missing>Error</Missing><Variants><ImageVariant><Key>North</Key><Name>logo.svg</Name>"+image+
   "</ImageVariant></Variants></ImageMapping></SymbolItem></Symbols>");
  var template=ProjectXml.Decode<LabelSettings>(xml);
  var date=new DateTime(2026,11,26);
  var current=QuickPrint.Prepare(template,null,date);
  Check(current.CanPrint&&current.Label.Symbols[0].Image?.Data==embedded.Data,"quick print selects the embedded image");
  string pngPath=Path.Combine(dir,"mapped-logo-source.png");
  using(var bitmap=new Bitmap(32,96))using(var g=Graphics.FromImage(bitmap)){
   g.Clear(Color.Black);bitmap.Save(pngPath);
  }
  var tall=Assets.Import(pngPath);
  template.Symbols[0].ImageMapping.Variants.Add(new ImageVariant{Key="South",Name="tall.png",Image=tall});
  string project=Path.Combine(dir,"mapped-images.ean.xml");
  Engine.Save(project,template);
  File.Delete(svgPath);File.Delete(pngPath);
  template=Engine.Load(project);
  Check(template.Symbols[0].ImageMapping.Variants.Count==2,"both images round-trip without their source files");
  var south=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0," South "}},date);
  Check(south.CanPrint&&south.Label.Symbols[0].Image.Data==tall.Data&&south.Label.Symbols[0].ImageMapping==null,"quick print uses filled field and freezes the chosen image");
  using(var wideScene=VectorArt.Build(template))
  using(var tallScene=VectorArt.Build(south.Label)){
   var wideShape=wideScene.Shapes.Find(shape=>shape.Element==-3);
   var tallShape=tallScene.Shapes.Find(shape=>shape.Element==-3);
   Check(wideShape.Clip==new RectangleF(21,22,24,8)&&tallShape.ImageBounds==new RectangleF(30,17,6,18),"SVG and PNG are centered proportionally inside the fixed frame");
  }
  var binding=new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Target="text:0",Column=0}};
  var northRow=BatchData.Record(template,new[]{"North"},binding,-1,0,6,date);
  var southRow=BatchData.Record(template,new[]{"South"},binding,-1,1,7,date);
  var missing=BatchData.Record(template,new[]{"south"},binding,-1,2,8,date);
  Check(northRow.Label?.Symbols[0].Image.Data==embedded.Data&&southRow.Label?.Symbols[0].Image.Data==tall.Data,"batch selects independently per row");
  Check(missing.Error!=null&&missing.Row==8&&missing.Issues.Exists(issue=>issue.Column==0&&issue.Blocking),"unmapped value reports its original row and column");
  var optional=ProjectXml.Clone(template);
  optional.Symbols[0].ImageMapping.Missing=MissingImage.Blank;
  Check(BatchData.Record(optional,new[]{"other"},binding,-1,2,8,date).Label.Symbols.Count==0,"optional unknown value leaves the frame blank");
  optional.Symbols[0].ImageMapping.Missing=MissingImage.Fallback;
  optional.Symbols[0].ImageMapping.FallbackKey="South";
  Check(BatchData.Record(optional,new[]{""},binding,-1,2,8,date).Label.Symbols[0].Image.Data==tall.Data,"empty value uses embedded fallback");
  Elements.Remove(optional,new System.Collections.Generic.List<int>{0});
  Check(!QuickPrint.Prepare(optional,null,date).CanPrint,"a removed source is reported even when fallback is selected");
  var byVariable=ProjectXml.Clone(template);
  byVariable.Variables.Add(new VariableField{Name="brand",Type="Fixed",FixedValue="South"});
  byVariable.Symbols[0].ImageMapping.Variable="brand";
  Check(JobPreparation.Resolve(byVariable,date).Symbols[0].Image.Data==tall.Data,"generated data can select a variant");
  var hidden=ProjectXml.Clone(template);
  Elements.Meta(hidden,0).Visibility=new VisibilityRule{Field=0,Mode=VisibilityMode.EqualsValue,Value="never"};
  Check(QuickPrint.Prepare(hidden,null,date).Label.Symbols[0].Image.Data==embedded.Data,"source data survives conditional hiding of its field");
  Elements.Meta(hidden,-3).Visibility=new VisibilityRule{Field=0,Mode=VisibilityMode.EqualsValue,Value="never"};
  Check(BatchData.Record(hidden,new[]{"unknown"},binding,-1,3,9,date).Error==null,"hidden artwork does not require a mapping match");
  var artworkOnly=ProjectXml.Clone(template);
  Elements.Meta(artworkOnly,0).Visibility=new VisibilityRule{Field=0,Mode=VisibilityMode.EqualsValue,Value="never"};
  var batch=OutputPlan.Create(new System.Collections.Generic.List<BatchRecord>{
   BatchData.Record(artworkOnly,new[]{"North"},binding,-1,0,6,date),
   BatchData.Record(artworkOnly,new[]{"South"},binding,-1,1,7,date)},template,date);
  Check(!PreflightReport.Inspect(batch).Blocking,"preflight accepts both resolved images");
  string output=Path.Combine(dir,"mapped-output");
  Engine.Pdf(output+".pdf",template);Engine.Docx(output+".docx",template);Engine.Svg(output+".svg",template);Engine.Zpl(output+".zpl",template);
  Check(File.ReadAllText(output+".svg").Contains("#223344"),"SVG export includes the selected vector image");
  using(var word=System.IO.Compression.ZipFile.OpenRead(output+".docx"))
   Check(System.Linq.Enumerable.Any(word.Entries,entry=>entry.FullName.StartsWith("word/media/",StringComparison.Ordinal)),"Word output contains embedded artwork");
  JobOutput.Export(output+"-batch.zpl","zpl",batch,template.Dpi);
  var pages=File.ReadAllText(output+"-batch.zpl").Split(new[]{"^XA"},StringSplitOptions.RemoveEmptyEntries);
  Check(pages.Length==2&&pages[0]!=pages[1]&&pages[0].Contains("^GFA")&&pages[1].Contains("^GFA"),"ZPL exports distinct raster artwork per label");
  var geometry=new PrinterPageGeometry(new Rectangle(0,0,237,178),new RectangleF(0,0,237,178),0,0,false);
  using(var document=new LabelPrintDocument(template,batch))using(var stream=new MemoryStream()){
   ZebraPrint.Render(document,geometry,new ZebraSettings{Enabled=true,Dpi=203.2},1,stream);
   var printed=System.Text.Encoding.ASCII.GetString(stream.ToArray()).Split(new[]{"^XA"},StringSplitOptions.RemoveEmptyEntries);
   Check(printed.Length==2&&printed[0]!=printed[1],"direct Zebra path prints distinct artwork per record");
  }
  using(var owner=new MainForm(Path.Combine(dir,"mapped-images-ui.xml"))){
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
   Call(owner,"Apply",template);Application.DoEvents();
   var preview=F<PreviewPanel>(owner,"preview");
   Check(preview.Scene.Shapes.Exists(shape=>shape.Element==-3&&shape.Clip==new RectangleF(21,22,24,8)),"editor preview uses the mapped SVG");
   bool opened=false;Exception failure=null;
   using(var timer=new Timer{Interval=75}){
    timer.Tick+=delegate{
     foreach(Form window in Application.OpenForms)if(window!=owner){
      timer.Stop();
      try{
       var options=(DataGridView)window.Controls.Find("imageVariants",true)[0];
       var source=(ComboBox)window.Controls.Find("imageDataSource",true)[0];
       opened=options.Rows.Count==2&&source.SelectedIndex>=0;
       Snapshot(window,Path.Combine(dir,"mapped-image-dialog.png"));
       ((ComboBox)window.Controls.Find("imageMissingPolicy",true)[0]).SelectedIndex=(int)MissingImage.Fallback;
       ((ComboBox)window.Controls.Find("imageFallback",true)[0]).SelectedIndex=1;
       window.DialogResult=DialogResult.OK;
      }catch(Exception ex){failure=ex;window.DialogResult=DialogResult.Cancel;}
      break;
     }
    };
    timer.Start();Call(owner,"EditMappedImage",-3);
   }
   if(failure!=null)throw failure;
   var edited=(LabelSettings)Call(owner,"Read");
   Check(opened&&edited.Symbols[0].ImageMapping.FallbackKey=="South","mapping dialog applies the selected offline fallback");
   Call(owner,"Apply",template);owner.Close();
  }
 }
 static void ConditionalOutput(string dir){
  var template=ConditionalTemplate();var instant=new DateTime(2026,11,26);
  var quick=QuickPrint.Prepare(template,null,instant);
  Check(quick.CanPrint&&quick.Label.Symbols.Count==0&&quick.Label.Texts.Count==1,"empty field hides the group before validation");
  Check(quick.Label.Texts[0].Y==32&&template.Texts.Count==2&&template.Symbols.Count==1,"fixed geometry and template unchanged");
  var shown=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,"Lot"},{-3,"https://example.com"}},instant);
  Check(shown.CanPrint&&shown.Label.Symbols.Count==1,"quick print restores visible group from entered data");
  var invalid=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,"Lot"}},instant);
  Check(!invalid.CanPrint,"visible invalid QR still blocks quick print");
  var mapped=new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Target="text:0",Column=0},new ColumnBinding{Target="symbol:0",Column=1}};
  var absent=BatchData.Record(template,new[]{"",""},mapped,-1,0,2,instant);
  var present=BatchData.Record(template,new[]{"Lot","https://example.com"},mapped,-1,1,3,instant);
  Check(absent.Error==null&&absent.Label.Symbols.Count==0&&present.Error==null&&present.Label.Symbols.Count==1,"batch evaluates each mapped record");
  var ignored=BatchData.Record(template,new[]{"","!ERROR: invalid optional content"},mapped,-1,2,4,instant);
  var badSource=BatchData.Record(template,new[]{"!ERROR: invalid source",""},mapped,-1,3,5,instant);
  Check(ignored.Error==null&&badSource.Error!=null,"hidden content can be ignored but a faulty rule source blocks output");
  var exact=ProjectXml.Clone(template);
  exact.Variables.Add(new VariableField{Name="segment",Type="Fixed",FixedValue="  promo  "});
  foreach(var meta in exact.Metadata)meta.GroupVisibility=new VisibilityRule{Variable="segment",Mode=VisibilityMode.EqualsValue,Value="promo"};
  exact.Symbols[0].Matrix.Data="https://example.com";
  Check(JobPreparation.Resolve(exact,instant).Symbols.Count==1,"equals trims whitespace from resolved variable");
  exact.Variables[0].FixedValue="Promo";
  Check(JobPreparation.Resolve(exact,instant).Symbols.Count==0,"equals is deterministic and case-sensitive");
  string project=Path.Combine(dir,"conditional.ean.xml");
  Engine.Save(project,template);
  Check(ConditionalVisibility.HasRules(Engine.Load(project)),"project round trip preserves group rule");
  var removed=Engine.Load(project);
  Elements.Remove(removed,new System.Collections.Generic.List<int>{0});
  Check(QuickPrint.Prepare(removed,null,instant).Issues.Exists(i=>i.Blocking&&i.Message==Loc.T("Zdroj pravidla zobrazenia už nie je dostupný.")),"removed data source is actionable");
  var plan=quick.CreatePlan(1);
  Check(!PreflightReport.Inspect(plan).Blocking,"preflight inspects output only");
  string file=Path.Combine(dir,"conditional");
  Engine.Pdf(file+".pdf",template);Engine.Docx(file+".docx",template);
  Engine.Svg(file+".svg",template);Engine.Zpl(file+".zpl",template);
  var expected=ProjectXml.Clone(quick.Label);
  Check(File.ReadAllText(file+".svg")==VectorArt.Svg(expected),"SVG uses the same visible geometry");
  Engine.Zpl(file+"-visible.zpl",expected);
  Check(File.ReadAllText(file+".zpl").Split(new[]{"^XZ"},StringSplitOptions.None)[0]==
   File.ReadAllText(file+"-visible.zpl").Split(new[]{"^XZ"},StringSplitOptions.None)[0],"Zebra raster contains only visible, fixed-position artwork");
  var batchPlan=OutputPlan.Create(new System.Collections.Generic.List<BatchRecord>{absent,present},template,instant);
  JobOutput.Export(file+"-batch.zpl","zpl",batchPlan,template.Dpi);
  var pages=File.ReadAllText(file+"-batch.zpl").Split(new[]{"^XA"},StringSplitOptions.RemoveEmptyEntries);
  Check(pages.Length==2&&pages[0]!=pages[1],"batch Zebra output resolves visibility per label");
  using(var form=new MainForm(Path.Combine(dir,"conditional-ui.xml"))){
   form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
   form.Show();Call(form,"Apply",template);Application.DoEvents();
   var preview=F<PreviewPanel>(form,"preview");
   Check(preview.HiddenElements.SetEquals(new[]{0,-3})&&preview.Scene.Shapes.Exists(s=>s.Element==1)&&!preview.Scene.Shapes.Exists(s=>s.Element==0||s.Element==-3),"editor preserves identities for visible and hidden artwork");
   var list=F<ListBox>(form,"elementList");
   Check(list.Items.Count==4&&Convert.ToString(list.Items[0]).Contains(Loc.T("Skryté pravidlom")),"layers retain conditional elements");
   var print=All<ModernButton>(form).Find(b=>b.Name=="printCommand");
   var glyph=typeof(ModernButton).GetProperty("Glyph",BindingFlags.Instance|BindingFlags.NonPublic);
   Check(print!=null&&(HeaderIcon)glyph.GetValue(print)==HeaderIcon.Print&&!string.IsNullOrEmpty(print.AccessibleName),"toolbar restores print icon and keeps accessible name");
   preview.SelectElement(0);
   bool visited=false;
   using(var timer=new Timer{Interval=75}){
    timer.Tick+=delegate {
     foreach(Form dialog in Application.OpenForms)if(dialog!=form){
      timer.Stop();
      var mode=(ComboBox)dialog.Controls.Find("visibilityMode",true)[0];
      var source=(ComboBox)dialog.Controls.Find("visibilitySource",true)[0];
      visited=mode.SelectedIndex==1&&source.SelectedIndex>=0&&source.AccessibleName==Loc.T("Zdroj údajov");
      dialog.DialogResult=DialogResult.Cancel;
      break;
     }
    };
    timer.Start();Call(form,"EditVisibility");
   }
   Check(visited,"visibility editor opens for selected group with its current rule");
   Snapshot(form,Path.Combine(dir,"conditional-toolbar.png"));
   string copied=(string)Call(form,"CopyElementData");
   Call(form,"PasteElementData",copied);
   Check(preview.HiddenElements.SetEquals(new[]{0,-3,2,-4}),"pasted group keeps its rules and remaps its data source");
   Call(form,"Apply",template);
   form.Close();
  }
 }
 static void Gs1Theme(string dir){using(var owner=new MainForm(Path.Combine(dir,"gs1-theme.xml")))using(var dialog=new Gs1EditorDialog(new System.Collections.Generic.List<AiValue>{new AiValue{AI="01",Data="09506000134352"}})){dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-20000,-20000);dialog.Show();Application.DoEvents();dialog.UseTheme(c=>Call(owner,"ApplyColors",c));var before=All<TextBox>(dialog).Find(c=>c.Name=="gs1-data-01").BackColor;All<Button>(dialog).Find(b=>b.Name=="gs1-quick-10").PerformClick();Check(All<TextBox>(dialog).Find(c=>c.Name=="gs1-data-01").BackColor==before,"GS1 rebuilding preserves current theme");}}
 static void PanelPersistence(string dir){string path=Path.Combine(dir,"panel-layout.xml");using(var form=new MainForm(path)){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.Hide();form.Show();var body=F<TableLayoutPanel>(form,"studioBody");body.ColumnStyles[0].Width=280;body.ColumnStyles[2].Width=340;Call(form,"SetStudioPanel",0,false);Call(form,"SaveStudioLayout");form.Close();}using(var form=new MainForm(path)){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();var body=F<TableLayoutPanel>(form,"studioBody");Check(body.ColumnStyles[0].Width==0&&!body.GetControlFromPosition(0,0).Visible,"hidden panel restored hidden");Call(form,"SetStudioPanel",0,true);Check(body.ColumnStyles[0].Width==280&&body.ColumnStyles[2].Width==340,"logical widths survive restart: "+body.ColumnStyles[0].Width+" / "+body.ColumnStyles[2].Width);form.Close();}File.WriteAllLines(path+".layout",new[]{"0","1","1","300"});using(var form=new MainForm(path)){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();var body=F<TableLayoutPanel>(form,"studioBody");Check(Math.Abs(body.ColumnStyles[0].Width-240*form.DeviceDpi/96f)<1&&Math.Abs(body.ColumnStyles[2].Width-300*form.DeviceDpi/96f)<1,"legacy four-line layout remains compatible");form.Close();}}
 static void GuidedGs1Locales(string dir){foreach(string lang in Loc.Codes)foreach(float scale in new[]{1f,1.5f,2f}){Loc.Language=lang;using(var dialog=new Gs1EditorDialog(new System.Collections.Generic.List<AiValue>{new AiValue{AI="01",Data="09506000134352"},new AiValue{AI="17",Data="271200"}})){dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-20000,-20000);var controls=All<Control>(dialog);var sizes=new System.Collections.Generic.List<float>();foreach(var c in controls)sizes.Add(c.Font.Size);for(int i=0;i<controls.Count;i++)controls[i].Font=UiFonts.Get(sizes[i]*scale,controls[i].Font.Style);dialog.Size=dialog.MinimumSize;dialog.Show();Application.DoEvents();Check(F<Panel>(dialog,"viewport").ClientSize.Height>=80,"GS1 field viewport remains usable "+lang+" @ "+scale);Check(((Button)dialog.AcceptButton).Enabled,"GS1 month-end date remains valid "+lang);var date=All<TextBox>(dialog).Find(c=>c.Name=="gs1-data-17");date.Text="270231";Check(!((Button)dialog.AcceptButton).Enabled,"GS1 invalid date blocked "+lang);date.Text="271200";var code=All<TextBox>(dialog).Find(c=>c.Name=="gs1-data-01");code.Text="09506000134353";Check(!((Button)dialog.AcceptButton).Enabled,"GS1 checksum error blocked "+lang);code.Text="09506000134352";Check(((Button)dialog.AcceptButton).Enabled,"GS1 corrected fields re-enable Apply "+lang);var search=All<TextBox>(dialog).Find(c=>c.Name=="gs1-search");search.Text="3103";var catalog=All<ComboBox>(dialog).Find(c=>c.Name=="gs1-catalog");Check(catalog.Items.Count==1&&((AiDefinition)catalog.SelectedItem).Code=="3103","GS1 catalogue search "+lang);foreach(Control action in new[]{(Control)dialog.AcceptButton,(Control)dialog.CancelButton}){var rectangle=dialog.RectangleToClient(action.RectangleToScreen(action.ClientRectangle));Check(dialog.ClientRectangle.Contains(rectangle),"GS1 dialog footer inside minimum viewport "+lang+" @ "+scale);}if(lang=="hu"&&scale==2)Snapshot(dialog,Path.Combine(dir,"guided-gs1-hu-200.png"));dialog.Close();}}Loc.Language="sk";}
 static void PdfWorkspace(string dir){using(var form=new MainForm(Path.Combine(dir,"pdf-workspace.xml"))){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.Hide();form.Show();Application.DoEvents();foreach(var b in All<HeaderActionButton>(form))Check(b.AccessibleName!=Loc.T("Vybrať kód")&&b.AccessibleName!=Loc.T("Tabuľka")&&b.AccessibleName!=Loc.T("Centrovať kód"),"PDF removes redundant toolbar actions");var body=F<TableLayoutPanel>(form,"studioBody");var menu=F<ContextMenuStrip>(form,"viewMenu");for(int col=0;col<=2;col+=2){var host=body.GetControlFromPosition(col,0);body.ColumnStyles[col].Width=col==0?280:340;Application.DoEvents();int width=host.Width;for(int i=0;i<4;i++){menu.Items[col==0?0:1].PerformClick();Application.DoEvents();Check(!host.Visible,"collapsed panel host is hidden");menu.Items[col==0?0:1].PerformClick();Application.DoEvents();Check(host.Visible&&host.Width==width,"panel width retained after repeated toggling");Check(host.DisplayRectangle.Width<=host.ClientSize.Width+1,"restored panel has no stale horizontal overflow");}}var preview=F<PreviewPanel>(form,"preview");preview.SelectElement(-1);var center=F<Button>(form,"centerBarcode");Check(F<TableLayoutPanel>(form,"codeInspector").Contains(center)&&center.Visible&&center.Enabled,"centering is contextual in barcode inspector");var locked=LabelSettings.Default();locked.Metadata.Add(new ElementMeta{Index=-1,Locked=true});Call(form,"Apply",locked);preview.SelectElement(-1);Check(!center.Enabled,"locked barcode cannot be centered");Call(form,"Apply",LabelSettings.Default());preview.SelectElement(0);Check(!center.Visible,"centering absent for text selection");Call(form,"BuildFeatureMenu");var features=F<ContextMenuStrip>(form,"featureMenu");Check(features.Items.Count==3,"feature commands grouped by purpose");foreach(ToolStripMenuItem group in features.Items){Check(group.Image!=null&&group.DropDownItems.Count>0,"group has icon and children");foreach(ToolStripItem item in group.DropDownItems){Check(item.Image!=null,"feature action has matching icon");Check(item.ForeColor==features.ForeColor&&group.DropDown.Renderer==features.Renderer,"submenu text and background share the active theme");}}Call(form,"ResetStudioPanels");preview.SelectElement(-1);Snapshot(form,Path.Combine(dir,"pdf-toolbar-panels.png"));features.Size=features.GetPreferredSize(Size.Empty);Snapshot(features,Path.Combine(dir,"pdf-feature-groups.png"));Call(form,"Apply",LabelSettings.Default());form.Close();}}
 static void GuidedGs1(string dir){var type=typeof(MainForm).Assembly.GetType("EanEtikety.Gs1EditorDialog");Check(type!=null,"guided GS1 editor exists");var input=new System.Collections.Generic.List<AiValue>{new AiValue{AI="01",Data="09506000134352"},new AiValue{AI="10",Data="LOT"}};using(var dialog=(Form)Activator.CreateInstance(type,new object[]{input})){dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-20000,-20000);dialog.Show();Application.DoEvents();var data=All<TextBox>(dialog).Find(c=>c.Name=="gs1-data-10");Check(data!=null,"GS1 fields have named data inputs");data.Text="A B";Application.DoEvents();Check(!((Button)dialog.AcceptButton).Enabled,"invalid GS1 disables Apply");Check(All<Label>(dialog).Exists(l=>l.Name=="gs1-error-10"&&l.Text.Length>0),"invalid GS1 is explained at its field");data.Text="NEWLOT";Check(((Button)dialog.AcceptButton).Enabled,"valid GS1 enables Apply");All<Button>(dialog).Find(b=>b.Name=="gs1-quick-10").PerformClick();var values=(System.Collections.Generic.List<AiValue>)type.GetProperty("Values").GetValue(dialog,null);Check(values.Count==2,"duplicate shortcut does not duplicate AI");All<Button>(dialog).Find(b=>b.Name=="gs1-up-10").PerformClick();values=(System.Collections.Generic.List<AiValue>)type.GetProperty("Values").GetValue(dialog,null);Check(values[0].AI=="10"&&values[0].Data=="NEWLOT","guided fields retain order and edited data");Snapshot(dialog,Path.Combine(dir,"guided-gs1.png"));((Button)dialog.CancelButton).PerformClick();Check(input[1].Data=="LOT"&&input[0].AI=="01","GS1 cancel leaves original untouched");} }
 static void ComboRows(){using(var form=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var row=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(4),Font=UiFonts.Get(21)})using(var combo=new ModernComboBox{Width=140,DropDownStyle=ComboBoxStyle.DropDownList}){row.Controls.Add(combo);form.Controls.Add(row);form.Show();Application.DoEvents();Check(combo.Height>=combo.Font.Height+4,"large combo text has full control height");Check(combo.Bottom+combo.Margin.Bottom+row.Padding.Bottom<=row.ClientSize.Height,"flow row accommodates native combo height");row.Font=UiFonts.Get(10.5f);Application.DoEvents();int small=row.Height;row.Font=UiFonts.Get(21);Application.DoEvents();Check(row.Height>small,"combo row grows after font change");row.Font=UiFonts.Get(10.5f);Application.DoEvents();Check(row.Height==small,"combo row shrinks after font round trip");form.Close();}}
 static void SettingExplanations(){foreach(string lang in Loc.Codes){Loc.Language=lang;using(var panel=new PrintPanel(LabelSettings.Default())){foreach(string field in new[]{"offsetX","offsetY","scaleX","scaleY","ignoreDriverMargins","zebraDpi","zebraDarkness","zebraDarknessOverride"}){var c=F<Control>(panel,field);Check(!string.IsNullOrWhiteSpace(c.AccessibleDescription),"setting has accessible explanation "+field+" / "+lang);Check(F<ToolTip>(panel,"printerTip").GetToolTip(c)==c.AccessibleDescription,"explanation available on demand "+field);if(lang!="sk"){string translated=c.AccessibleDescription;Loc.Language="sk";string original=Loc.T(translated);Loc.Language=lang;Check(original!=translated,"setting explanation translated "+field+" / "+lang);}}}}Loc.Language="sk";}
 static void ComboCaptions(){using(var form=new Form{ClientSize=new Size(380,200),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var combo=new ModernComboBox{Width=160,DropDownStyle=ComboBoxStyle.DropDownList}){form.Controls.Add(combo);string text="A long printer or media profile name that must be readable";combo.Items.Add(text);combo.SelectedIndex=0;form.Show();Call(combo,"OnDropDown",EventArgs.Empty);int wanted=TextRenderer.MeasureText(text,combo.Font).Width+SystemInformation.VerticalScrollBarWidth+24;Check(combo.DropDownWidth>=Math.Min(Screen.FromControl(combo).WorkingArea.Width,wanted),"dropdown expands for complete item caption");Call(combo,"OnMouseEnter",EventArgs.Empty);combo.Items.Add("Changed media");combo.SelectedIndex=1;Check(F<ToolTip>(combo,"valueTip").GetToolTip(combo)==combo.Text,"full-value tooltip follows selection");form.Close();}}
 static System.Collections.Generic.List<T> All<T>(Control c)where T:Control{var found=new System.Collections.Generic.List<T>();if(c is T)found.Add((T)c);foreach(Control child in c.Controls)found.AddRange(All<T>(child));return found;}
 static void PrintTextLayout(string dir){foreach(string lang in Loc.Codes)foreach(float scale in new[]{1f,1.5f,2f}){Loc.Language=lang;using(var form=new Form{Size=new Size(980,680),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var panel=new PrintPanel(LabelSettings.Default())){panel.GetType().GetField("started",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(panel,true);panel.Font=UiFonts.Get(10.5f*scale);form.Controls.Add(panel);form.Show();form.Hide();form.Show();Application.DoEvents();var tabs=F<ModernTabs>(panel,"printSections");for(int page=0;page<2;page++){tabs.SelectedIndex=page;Application.DoEvents();foreach(var b in All<ModernButton>(panel)){if(!b.Visible)continue;if(b.Parent is FlowLayoutPanel&&b.Parent.Parent is TableLayoutPanel){Rectangle action=panel.RectangleToClient(b.RectangleToScreen(b.ClientRectangle));Check(panel.ClientRectangle.Contains(action),"footer action fully contained "+b.Text+" / "+lang+" @ "+scale);}if((bool)typeof(ModernButton).GetProperty("IconOnly",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(b)){Check(!string.IsNullOrWhiteSpace(b.AccessibleName)&&F<ToolTip>(panel,"printerTip").GetToolTip(b)==b.AccessibleName,"compact action has a name and hint "+b.Name);continue;}int h=TextRenderer.MeasureText(b.Text,b.Font,new Size(Math.Max(1,b.Width-16),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;Check(b.Height>=h+10,"print button caption fits "+lang+" @ "+scale+" / "+b.Text+" / "+b.Size+" wanted "+h); }Check(F<Panel>(tabs,"body").Height>=80,"print settings retain reachable viewport "+lang+" @ "+scale+" / "+F<Panel>(tabs,"body").Height);foreach(var label in All<Label>(tabs)){if(!label.Visible||!label.AutoSize||label.Text.Length==0)continue;int needed=TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,label.Width-label.Padding.Horizontal),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;Check(label.Height>=needed+label.Padding.Vertical-2,"inline text fully readable "+lang+" @ "+scale+" / "+label.Text);}foreach(var check in All<CheckBox>(tabs)){if(!check.Visible)continue;using(var g=check.CreateGraphics()){int glyph=CheckBoxRenderer.GetGlyphSize(g,System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal).Width;int h=TextRenderer.MeasureText(check.Text,check.Font,new Size(Math.Max(1,check.Width-glyph-8),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;Check(check.Height>=h,"checkbox caption fits "+lang+" @ "+scale+" / "+check.Text+" / "+check.Size+" wanted "+h+" glyph "+glyph);}}if(lang=="hu"&&scale==2)Snapshot(form,Path.Combine(dir,"print-hu-200-section-"+page+".png"));var print=F<ModernButton>(panel,"print");Rectangle r=panel.RectangleToClient(print.RectangleToScreen(print.ClientRectangle));if(r.Bottom>panel.ClientSize.Height||r.Right>panel.ClientSize.Width)Snapshot(form,Path.Combine(dir,"clipped-actions.png"));Check(r.Bottom<=panel.ClientSize.Height&&r.Right<=panel.ClientSize.Width,"print action remains inside window "+lang+" @ "+scale+" / "+r+" / "+panel.ClientSize+" / "+print.Parent.Bounds);}if(lang=="hu"&&scale==2)Snapshot(form,Path.Combine(dir,"print-hu-200.png"));form.Close();}}Loc.Language="sk";}
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 static void NativeClick(Control c,IntPtr handle){c.Focus();SendMessage(handle,0x201,new IntPtr(1),new IntPtr(3|(3<<16)));SendMessage(handle,0x202,IntPtr.Zero,new IntPtr(3|(3<<16)));Application.DoEvents();}
 static void NativeWheelHandle(Control c,IntPtr handle,int delta){var p=c.PointToScreen(new Point(3,3));SendMessage(handle,0x20a,new IntPtr(unchecked(delta<<16)),new IntPtr(unchecked((p.Y<<16)|(p.X&0xffff))));Application.DoEvents();}
 static void ComboWheels(){foreach(var style in new[]{ComboBoxStyle.DropDownList,ComboBoxStyle.DropDown})using(var form=new Form{ClientSize=new Size(400,180),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AutoScrollMinSize=new Size(0,800)})using(var combo=new ModernComboBox{Location=new Point(10,10),Width=250,DropDownStyle=style})using(var other=new TextBox{Top=70}){form.Controls.Add(panel);panel.Controls.Add(combo);panel.Controls.Add(other);for(int i=0;i<40;i++)combo.Items.Add("Value "+i);combo.SelectedIndex=20;form.Show();form.Hide();form.Show();Application.DoEvents();other.Focus();NativeWheel(combo,-120);Check(combo.SelectedIndex==20,"combo hover preserves selection "+style);combo.Focus();NativeWheel(combo,-120);Check(combo.SelectedIndex==20,"combo keyboard focus alone preserves selection "+style);Check(panel.AutoScrollPosition.Y<0,"inactive combo scrolls panel "+style);panel.AutoScrollPosition=Point.Empty;IntPtr child=style==ComboBoxStyle.DropDown?GetWindow(combo.Handle,5):combo.Handle;Check(child!=IntPtr.Zero,"native combo input exists");NativeClick(combo,child);combo.DroppedDown=false;combo.SelectedIndex=20;NativeWheelHandle(combo,child,-120);Check(combo.SelectedIndex>20,"clicked combo wheel changes selection "+style);int selected=combo.SelectedIndex;other.Focus();combo.Focus();NativeWheelHandle(combo,child,120);Check(combo.SelectedIndex==selected,"combo focus loss revokes wheel "+style);combo.Focus();SendMessage(combo.Handle,0x100,new IntPtr(0x28),IntPtr.Zero);Check(combo.SelectedIndex>selected,"combo arrow key remains usable "+style);combo.DroppedDown=true;Check(combo.DroppedDown,"keyboard-opened list remains available "+style);NativeWheel(combo,120);Check(combo.DroppedDown,"wheel preserves open list "+style);combo.DroppedDown=false;if(style==ComboBoxStyle.DropDown){combo.Text="Typed text";Check(combo.Text=="Typed text","editable combo retains text input");}form.Close();}}
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 static void NativeWheel(Control c,int delta){var point=c.PointToScreen(new Point(3,3));SendMessage(c.Handle,0x20a,new IntPtr(unchecked(delta<<16)),new IntPtr(unchecked((point.Y<<16)|(point.X&0xffff))));Application.DoEvents();}
 static void NativeWheelEditing(){using(var form=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var number=new ClickWheelNumericUpDown{Maximum=100,Value=50})using(var other=new TextBox{Top=70}){form.Controls.Add(number);form.Controls.Add(other);form.Show();form.Hide();form.Show();Application.DoEvents();Control edit=null;foreach(Control child in number.Controls)if(child is TextBoxBase)edit=child;Check(edit!=null,"native numeric edit exists");other.Focus();NativeWheel(edit,120);Check(number.Value==50,"native child hover cannot edit");number.Focus();NativeWheel(edit,120);Check(number.Value==50,"native focus alone cannot edit");SendMessage(edit.Handle,0x201,new IntPtr(1),new IntPtr(3|(3<<16)));SendMessage(edit.Handle,0x202,IntPtr.Zero,new IntPtr(3|(3<<16)));NativeWheel(edit,120);Check(number.Value>50,"native child click arms wheel");decimal value=number.Value;other.Focus();NativeWheel(edit,-120);Check(number.Value==value,"native focus loss disarms wheel");form.Close();}}
 static int count;static void Check(bool ok,string name){count++;if(!ok)throw new Exception(name);}
 static T F<T>(object target,string name){return (T)target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
 static object Call(object target,string name,params object[] args){return target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);}
 static void Sizing(){Check(LabelSettings.Default().DigitSize==12,"new caption 12pt");Check(LabelSettings.Default().Texts[0].AutoWidth,"startup text opts in");var old=ProjectXml.Decode<TextItem>("<TextItem><Text>Legacy</Text><Width>54</Width></TextItem>");Check(!old.AutoWidth&&old.Width==54,"legacy manual dimensions");var t=new TextItem{Text="Short",AutoWidth=true,X=3,Y=3};TextAutoLayout.Fit(t,60,45);double shortWidth=t.Width;Check(shortWidth<40,"short text content width");t.Text="Longer product name";TextAutoLayout.Fit(t,60,45);Check(t.Width>shortWidth&&t.Width<=54,"typing grows width");t.Text="A";TextAutoLayout.Fit(t,60,45);Check(t.Width<shortWidth,"deleting shrinks width");Check(ProjectXml.Clone(LabelSettings.Default()).Texts[0].AutoWidth,"auto width XML");}
 static void MoreSizing(){var offCenter=new TextItem{AutoWidth=true,Center=true,X=3,Y=3,Width=10,Text="Long off-center product title"};TextAutoLayout.Fit(offCenter,60,45);Check(offCenter.X>=2.999&&offCenter.Width<=10.001,"off-center text grows within available width");var s=LabelSettings.Default();double center=s.Texts[0].X+s.Texts[0].Width/2;s.Texts[0].Text="A";TextAutoLayout.Apply(s);Check(Math.Abs(center-s.Texts[0].X-s.Texts[0].Width/2)<.001,"center anchor retained");s.Texts[0].Text="Žltý čaj\r\nNový riadok";TextAutoLayout.Apply(s);Check(s.Texts[0].Height>6&&s.Texts[0].Width<54,"Unicode multiline fit");double first=s.Texts[0].Width;TextAutoLayout.Apply(s);Check(Math.Abs(first-s.Texts[0].Width)<.0001,"auto layout idempotent");s.Texts[0].Text="{serial}";s.Variables.Add(new VariableField{Name="serial",Type="Fixed",FixedValue="Long batch product name"});var row=BatchData.Record(s,new string[0],new System.Collections.Generic.List<ColumnBinding>(),-1,0,1,DateTime.Today);Check(row.Error==null&&row.Label.Texts[0].Text=="Long batch product name","batch expands automatic text");var expected=ProjectXml.Decode<TextItem>(ProjectXml.Encode(s.Texts[0]));expected.Text="Long batch product name";TextAutoLayout.Fit(expected,60,45);Check(Math.Abs(row.Label.Texts[0].Width-expected.Width)<.001,"batch geometry fits expanded content");var manual=new TextItem{Text="Fixed",X=3,Y=3,Width=40,Height=8};TextAutoLayout.Fit(manual,60,45);Check(manual.Width==40&&manual.Height==8,"manual fields remain untouched");foreach(double width in new[]{10d,20,30,40,60}){var startup=StartupLayout.Create(new StartupProfile{Width=width,Height=45});Check(startup.DigitSize>=10,"small label caption floor "+width);Engine.Validate(startup);}var old=ProjectXml.Decode<LabelSettings>("<LabelSettings><DigitSize>5.5</DigitSize></LabelSettings>");Check(old.DigitSize==5.5,"saved caption size preserved");Check(ProjectXml.Decode<LabelSettings>("<LabelSettings/>").DigitSize==8,"legacy absent caption unchanged");}
 static void NamedTextStyles(string dir){
  var template=LabelSettings.Default();
  template.HideBarcode=true;
  template.Texts.Clear();
  template.Texts.Add(new TextItem{Text="Item {lot}",X=3,Y=3,Width=35,Height=9,Size=9});
  template.Texts.Add(new TextItem{Text="Short",X=3,Y=15,Width=35,Height=7,Size=9,Bold=true});
  template.Texts.Add(new TextItem{Text="Plain",X=3,Y=25,Width=35,Height=7,Size=9});
  StyledText.Toggle(template.Texts[0],0,4,TextEmphasis.Bold);
  StyledText.Toggle(template.Texts[0],5,5,TextEmphasis.Italic);
  template.Variables.Add(new VariableField{Name="lot",Type="Fixed",FixedValue="AB123"});
  var style=new NamedTextStyle{Name="Product",FontName="Arial",Size=14,MinimumFitSize=8,Center=true};
  template.NamedTextStyles.Add(style);
  NamedTextStyle.Assign(template,new[]{0,1,-1},style.Id);
  template.QuickPrintFields.Add(1);
  var file=Path.Combine(dir,"named-style.ean.xml");
  Engine.Save(file,template);
  template=Engine.Load(file);
  Check(template.NamedTextStyles.Single().Id==style.Id&&template.Texts[0].Size==14&&template.Texts[0].Center&&
   template.Texts[0].MinimumFitSize==8&&template.Texts[1].Bold&&template.Texts[2].Size==9,
   "named styles persist and apply to multiple text fields while preserving local emphasis");
  template.NamedTextStyles[0].Size=16;
  var day=new DateTime(2026,12,3);
  var quick=QuickPrint.Prepare(template,null,day);
  var batch=BatchData.Record(template,Array.Empty<string>(),new(),-1,0,3,day);
  Check(quick.CanPrint&&batch.Error==null&&quick.Label.Texts[0].Size==16&&batch.Label.Texts[1].Size==16&&
   quick.Label.Texts[0].Text=="Item AB123"&&StyledText.At(quick.Label.Texts[0],0)==TextEmphasis.Bold&&
   StyledText.At(batch.Label.Texts[0],5)==TextEmphasis.Italic,
   "quick and batch print apply changed typography to resolved text with bold and italic spans");
  var longSample=new LabelScenario{Name="Long text",Values=new(){new(){Element=1,Value=string.Concat(Enumerable.Repeat("Very long product name ",12))}}};
  template.Scenarios.Add(longSample);
  var scenario=QuickPrint.PrepareScenario(template,longSample,day);
  Check(scenario.SourceIssues().Exists(issue=>issue.Element==1&&issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),
   "a scenario identifies the field that still overflows after applying the named style");
  using var scene=VectorArt.Build(quick.Label);
  var plan=quick.CreatePlan(1);
  var pdf=Path.Combine(dir,"named-style.pdf");
  var zpl=Path.Combine(dir,"named-style.zpl");
  JobOutput.Export(pdf,"pdf",plan,203.2);
  JobOutput.Export(zpl,"zpl",plan,203.2);
  var path=VectorArt.PathData(scene.Shapes.First(item=>item.Element==0).Path,false);
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pdf)).Contains(path),
   "PDF exports the same named-style outline as the preview");
  using var raster=JobOutput.Raster(scene,203.2);
  using var zebra=ZplImport.Render(File.ReadAllText(zpl),203.2,template.Width,template.Height,out _);
  Check(Engine.Packed(raster,true).SequenceEqual(Engine.Packed(zebra,true)),"ZPL renders the same styled artwork dots");
  NamedTextStyle.Assign(template,new[]{0},null);
  Check(template.Texts[0].Size==16&&StyledText.At(template.Texts[0],5)==TextEmphasis.Italic,
   "detaching keeps effective typography and inline emphasis");
 }

 static void ConditionalTextStyles(string dir){
  var template=LabelSettings.Default();
  template.HideBarcode=true;
  template.Texts.Clear();
  var text=new TextItem{Text="Storage notice",X=3,Y=3,Width=27,Height=6,Size=8};
  template.Texts.Add(text);
  StyledText.Toggle(text,0,7,TextEmphasis.Bold|TextEmphasis.Italic);
  var category=new TemplateInput{Name="Storage"};
  template.Inputs.Add(category);
  var basic=new NamedTextStyle{Name="Basic",Size=8};
  var marked=new NamedTextStyle{Name="Marked",Size=10,Center=true};
  var cold=new NamedTextStyle{Name="Cold storage",Size=26,MinimumFitSize=22,Center=true};
  template.NamedTextStyles.AddRange(new[]{basic,marked,cold});
  NamedTextStyle.Assign(template,new[]{0},basic.Id);
  Elements.Meta(template,0).TextStyleRules=new(){
   new TextStyleRule{StyleId=cold.Id,Condition=new VisibilityRule{InputId=category.Id,Mode=VisibilityMode.EqualsValue,Value="cold"}},
   new TextStyleRule{StyleId=marked.Id,Condition=new VisibilityRule{InputId=category.Id,Mode=VisibilityMode.Filled}}
  };
  var file=Path.Combine(dir,"conditional-style.ean.xml");
  Engine.Save(file,template);
  template=Engine.Load(file);
  var rules=Elements.Meta(template,0).TextStyleRules;
  Check(rules[0].StyleId==cold.Id&&rules[1].StyleId==marked.Id&&NamedTextStyle.ForField(template,0).Id==basic.Id,
   "XML preserves the ordered conditions and the independent base style");
  var day=new DateTime(2026,12,3);
  QuickPrintDraft Sample(string value)=>QuickPrint.PrepareScenario(template,new LabelScenario{Name="Storage",Values=new(){
   new(){InputId=category.Id,Element=-2,Value=value}
  }},day);
  var first=Sample("cold");
  Check(first.Label.Texts[0].Size==26&&first.SourceIssues().Exists(issue=>issue.Element==0&&
   issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),
   "the first matching rule applies and scenario preflight identifies the overflowing element");
  Check(Sample("").Label.Texts[0].Size==8&&Sample("ambient").Label.Texts[0].Size==10,
   "an empty source keeps the base and another filled source chooses the second style");
  rules.Reverse();
  Check(Sample("cold").Label.Texts[0].Size==10&&!Sample("cold").SourceIssues().Exists(issue=>
   issue.Message.Contains(Loc.T("Text sa nezmestí do poľa"))),"reordering changes the winning style and the fit outcome");
  rules.Reverse();
  var quick=QuickPrint.Prepare(template,null,day,null,new System.Collections.Generic.Dictionary<string,TemplateInputValue>{
   [category.Id]=new("ambient")
  });
  var batch=BatchData.Record(template,new[]{"ambient"},new(){
   new ColumnBinding{Target=TemplateInput.Target(category.Id),Column=0}
  },-1,0,4,day);
  Check(quick.CanPrint&&batch.Error==null&&quick.Label.Texts[0].Size==10&&batch.Label.Texts[0].Size==10&&
   StyledText.At(batch.Label.Texts[0],0)==(TextEmphasis.Bold|TextEmphasis.Italic)&&
   !(Elements.Meta(batch.Label,0).TextStyleRules?.Count>0)&&rules.Count==2,
   "quick and batch print freeze the matched typography and preserve emphasis and the editable rule list");
  var auto=ProjectXml.Clone(template);
  auto.Texts[0].X=10;auto.Texts[0].AutoWidth=true;
  TextAutoLayout.Apply(auto);
  var autoValues=new System.Collections.Generic.Dictionary<string,TemplateInputValue>{{category.Id,new("ambient")}};
  var autoQuick=QuickPrint.Prepare(auto,null,day,null,autoValues);
  var autoBatch=BatchData.Record(auto,new[]{"ambient"},new(){
   new ColumnBinding{Target=TemplateInput.Target(category.Id),Column=0}
  },-1,0,4,day);
  Check(autoQuick.Label.Texts[0].Width>auto.Texts[0].Width&&
   Math.Abs(autoQuick.Label.Texts[0].Width-autoBatch.Label.Texts[0].Width)<.001,
   "auto-width text uses the same style-dependent bounds in quick and batch printing");
  using var scene=VectorArt.Build(batch.Label);
  var plan=quick.CreatePlan(1);
  var pdf=Path.Combine(dir,"conditional-style.pdf");
  var zpl=Path.Combine(dir,"conditional-style.zpl");
  JobOutput.Export(pdf,"pdf",plan,203.2);
  JobOutput.Export(zpl,"zpl",plan,203.2);
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pdf)).Contains(VectorArt.PathData(scene.Shapes[0].Path,false)),
   "PDF and batch artwork use the same selected text style");
  using var raster=JobOutput.Raster(scene,203.2);
  using var zebra=ZplImport.Render(File.ReadAllText(zpl),203.2,template.Width,template.Height,out _);
  Check(Engine.Packed(raster,true).SequenceEqual(Engine.Packed(zebra,true)),"ZPL uses the same resolved style and inline emphasis");
  NamedTextStyle.Remove(template,template.NamedTextStyles.Single(item=>item.Id==cold.Id));
  Check(rules.Count==1&&Sample("cold").Label.Texts[0].Size==10,"removing a style clears its rule and retains the next match");
  Check(category.IsReferenced(template),"an input used only by a style rule remains referenced");
  var remap=ProjectXml.Clone(template);
  remap.Texts.Add(new TextItem{Text="Source"});
  remap.Texts.Add(new TextItem{Text="Target"});
  Elements.Meta(remap,2).TextStyleRules=new(){new TextStyleRule{
   StyleId=marked.Id,Condition=new VisibilityRule{Field=1,Mode=VisibilityMode.Filled}
  }};
  Elements.Remove(remap,new(){0});
  Check(Elements.Meta(remap,1).TextStyleRules[0].Condition.Field==0&&
   QuickPrint.PrepareEditor(remap,day).Label.Texts[1].Size==10,"removing a preceding field remaps the rule source and target");
  Elements.Remove(remap,new(){0});
  var broken=QuickPrint.PrepareScenario(remap,new LabelScenario{Name="Missing source"},day);
  Check(broken.SourceIssues().Exists(issue=>issue.Element==0&&issue.Blocking&&
   issue.Message==Loc.T("Zdroj pravidla textového štýlu už nie je dostupný.")),
   "removing a rule source reports the affected text in scenario review");
 }

 static void ConditionalStyleEditor(string dir){
  using var owner=new MainForm(Path.Combine(dir,"conditional-style-studio.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  var template=LabelSettings.Default();template.HideBarcode=true;template.Texts.Clear();
  template.Texts.Add(new TextItem{Text="Storage notice",X=3,Y=3,Width=27,Height=6,Size=8});
  var category=new TemplateInput{Name="Storage"};
  template.Inputs.Add(category);
  template.NamedTextStyles.Add(new NamedTextStyle{Name="Basic",Size=8});
  template.NamedTextStyles.Add(new NamedTextStyle{Name="Marked",Size=10});
  template.NamedTextStyles.Add(new NamedTextStyle{Name="Cold storage",Size=26,MinimumFitSize=22});
  template.Scenarios.Add(new LabelScenario{Name="Cold item",Values=new(){new(){Element=-2,InputId=category.Id,Value="cold"}}});
  Call(owner,"Apply",template);Call(owner,"ResetHistory",true);
  var preview=F<PreviewPanel>(owner,"preview");
  preview.SelectElement(0);
  Control Find(Form dialog,string name)=>dialog.Controls.Find(name,true)[0];
  Drive(owner,"conditionalStyleRules",manager=>{
   var basic=(ComboBox)Find(manager,"conditionalBaseStyle");
   basic.SelectedItem=basic.Items.Cast<object>().OfType<NamedTextStyle>().Single(item=>item.Name=="Basic");
   void AddRule(string style,string equals){
    Drive(owner,"conditionalRuleSource",edit=>{
     var source=(ComboBox)Find(edit,"conditionalRuleSource");
     source.SelectedItem=source.Items.Cast<object>().Single(item=>item.ToString().Contains("Storage"));
     var choice=(ComboBox)Find(edit,"conditionalRuleStyle");
     choice.SelectedItem=choice.Items.Cast<NamedTextStyle>().Single(item=>item.Name==style);
     if(equals!=null){
      ((ComboBox)Find(edit,"conditionalRuleMode")).SelectedIndex=1;
      Find(edit,"conditionalRuleValue").Text=equals;
     }
     edit.AcceptButton.PerformClick();
    },()=>{((Button)Find(manager,"addConditionalStyleRule")).PerformClick();return null;});
   }
   AddRule("Marked",null);
   AddRule("Cold storage","cold");
   ((Button)Find(manager,"moveConditionalStyleUp")).PerformClick();
   Drive(owner,"scenarioFindings",report=>{
    var findings=(ListBox)Find(report,"scenarioFindings");
    int warning=Enumerable.Range(0,findings.Items.Count).First(position=>
     findings.Items[position].ToString().Contains(Loc.T("Text sa nezmestí do poľa")));
    Check(findings.Items[warning].ToString().Contains("Cold storage"),"scenario review names the matched style beside the overflow");
    findings.SelectedIndex=warning;
    report.AcceptButton.PerformClick();
   },()=>{((Button)Find(manager,"checkConditionalStyles")).PerformClick();return null;});
  },()=>{((Button)Find(owner,"textRules")).PerformClick();((Button)Find(owner,"editConditionalTextStyles")).PerformClick();return null;});
  var current=(LabelSettings)Call(owner,"Read");
  var rules=Elements.Meta(current,0).TextStyleRules;
  Check(rules.Count==2&&rules[0].Condition.Mode==VisibilityMode.EqualsValue&&
   NamedTextStyle.ForField(current,0).Name=="Basic"&&preview.SelectedIndex==0&&preview.ProblemElements.Contains(0)&&
   Find(owner,"projectedTextStyle").Text.Contains("Cold storage"),
   "the editor saves the reordered rules, projects the active style and focuses the overflowing field");
  ((ComboBox)Find(owner,"canvasScenario")).SelectedIndex=0;
  Check(Find(owner,"projectedTextStyle").Text.Contains("Basic")&&!preview.ProblemElements.Contains(0),
   "returning to ordinary data shows the base style and clears the scenario warning");
  Call(owner,"StepHistory",false);
  Check(!TextStyleRule.HasRules((LabelSettings)Call(owner,"Read"),0),"undo restores the original field without rules");

  var auto=ProjectXml.Clone(current);
  auto.Texts[0].AutoWidth=true;
  auto.Texts[0].X=12;
  var larger=auto.NamedTextStyles.Single(item=>item.Name=="Cold storage");
  larger.Size=17;
  larger.MinimumFitSize=0;
  larger.Center=true;
  Call(owner,"Apply",auto);
  ((ComboBox)Find(owner,"canvasScenario")).SelectedIndex=1;
  preview.SelectElement(0);
  Call(owner,"ResetHistory",true);
  var authored=(LabelSettings)Call(owner,"Read");
  Check(preview.Element(0).Width>authored.Texts[0].Width,"scenario projects the auto-width field with the selected style");
  var handle=Point.Round(preview.Handles()[4]);
  Call(preview,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,handle.X,handle.Y,0));
  Check(preview.IsDragging,"the projected frame can be resized");
  Call(preview,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,1,handle.X+18,handle.Y+18,0));
  Call(preview,"FlushDragMove");
  Check(!((LabelSettings)Call(owner,"Read")).Texts[0].AutoWidth,"resizing temporarily opts out of automatic width");
  Key(preview,Keys.Escape);
  Check(ProjectXml.Encode((LabelSettings)Call(owner,"Read"))==ProjectXml.Encode(authored)&&!F<bool>(owner,"dirty"),
   "Escape restores the authored frame, base style and automatic width from the start of the drag");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }

 static void NamedStyleEditor(string dir){
  using var owner=new MainForm(Path.Combine(dir,"named-style-studio.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  var template=LabelSettings.Default();template.HideBarcode=true;template.Texts.Clear();
  template.Texts.Add(new TextItem{Text="Heading",X=3,Y=3,Width=36,Height=9,Size=10,AutoWidth=true});
  template.Texts.Add(new TextItem{Text="Description",X=3,Y=15,Width=27,Height=7,Size=10});
  template.Texts.Add(new TextItem{Text="Locked",X=3,Y=27,Width=25,Height=8,Size=10});
  Elements.Meta(template,2).Locked=true;
  StyledText.Toggle(template.Texts[0],0,4,TextEmphasis.Bold|TextEmphasis.Italic);
  template.QuickPrintFields.Add(1);
  template.Scenarios.Add(new LabelScenario{Name="Long input",Values=new(){new(){Element=1,
   Value=string.Concat(Enumerable.Repeat("Long description ",15))}}});
  Call(owner,"Apply",template);Call(owner,"ResetHistory",true);
  var preview=F<PreviewPanel>(owner,"preview");
  preview.SelectMany(new[]{0,1,2},true);
  Control Find(Form dialog,string name)=>dialog.Controls.Find(name,true)[0];
  Drive(owner,"namedTextStyles",manager=>{
   Drive(owner,"namedTextStyleName",edit=>{
    Find(edit,"namedTextStyleName").Text="Product style";
    var alignment=Find(edit,"namedTextStyleAlignment");
    var directions=All<RadioButton>(alignment).OrderBy(choice=>choice.TabIndex).ToArray();
    Check(directions.Length==2&&directions[0].Checked,"both alignments are visible and left is initially selected");
    edit.Font=UiFonts.Get(21);
    edit.PerformLayout();Application.DoEvents();
    Check(directions.All(choice=>choice.Visible&&alignment.ClientRectangle.Contains(choice.Bounds)&&choice.Height>=choice.Font.Height),
     "both alignment choices fit with 200% text");
    directions[0].Focus();
    Check((bool)Call(directions[0],"ProcessDialogKey",Keys.Right)&&directions[1].Checked&&!directions[0].Checked,
     "arrow keys choose center alignment without opening a dropdown");
    ((NumericUpDown)Find(edit,"namedTextStyleSize")).Value=18;
    ((CheckBox)Find(edit,"namedTextStyleFit")).Checked=true;
    ((NumericUpDown)Find(edit,"namedTextStyleMinimum")).Value=9;
    edit.AcceptButton.PerformClick();
   },()=>{((Button)Find(manager,"addNamedTextStyle")).PerformClick();return null;});
   ((Button)Find(manager,"assignNamedTextStyle")).PerformClick();
   manager.AcceptButton.PerformClick();
  },()=>{((Button)Find(owner,"multiTextStyles")).PerformClick();return null;});
  var current=(LabelSettings)Call(owner,"Read");
  Check(current.NamedTextStyles.Count==1&&current.NamedTextStyles[0].Center&&current.Texts[0].Center&&current.Texts[1].Center&&
   current.Texts[0].Size==18&&current.Texts[1].Size==18&&current.Texts[2].Size==10&&
   NamedTextStyle.ForField(current,2)==null&&preview.Selection.Count==3&&current.Texts[0].AutoWidth&&
   StyledText.At(current.Texts[0],0)==(TextEmphasis.Bold|TextEmphasis.Italic),
   "actual editor assigns a created style to selected unlocked texts and keeps mixed formatting");
  preview.SelectElement(0);
  Check(!F<Control>(owner,"inspectFont").Enabled&&!F<CheckBox>(owner,"inspectFixedFit").Enabled,
   "the inspector prevents accidental local overrides of inherited typography");
  var transformFields=BindingFlags.Instance|BindingFlags.NonPublic;
  var original=typeof(PreviewPanel).GetField("original",transformFields);
  var handle=typeof(PreviewPanel).GetField("handle",transformFields);
  var corner=preview.Element(0);
  original.SetValue(preview,corner);
  handle.SetValue(preview,4);
  var resized=(ElementEdit)Call(preview,"Transform",10d,10d);
  original.SetValue(preview,null);
  handle.SetValue(preview,-1);
  Check(resized.Width>corner.Width&&resized.Font==corner.Font,"corner sizing changes the linked field frame independently of font size");
  Drive(owner,"namedTextStyles",manager=>{
   Drive(owner,"namedTextStyleName",edit=>{
    ((NumericUpDown)Find(edit,"namedTextStyleSize")).Value=20;
    edit.AcceptButton.PerformClick();
   },()=>{((Button)Find(manager,"editNamedTextStyle")).PerformClick();return null;});
   Drive(owner,"scenarioFindings",report=>{
    var findings=(ListBox)Find(report,"scenarioFindings");
    int warning=Enumerable.Range(0,findings.Items.Count).First(index=>
     findings.Items[index].ToString().Contains(Loc.T("Text sa nezmestí do poľa")));
    findings.SelectedIndex=warning;
    report.AcceptButton.PerformClick();
   },()=>{((Button)Find(manager,"checkNamedStyleScenarios")).PerformClick();return null;});
  },()=>{((Button)Find(owner,"textRules")).PerformClick();((Button)Find(owner,"editTextStyles")).PerformClick();return null;});
  current=(LabelSettings)Call(owner,"Read");
  Check(current.NamedTextStyles[0].Size==20&&current.Texts[0].Size==20&&current.Texts[1].Size==20&&
   ((ComboBox)Find(owner,"canvasScenario")).SelectedIndex==1&&preview.SelectedIndex==1&&preview.ProblemElements.Contains(1),
   "checking the draft style on scenarios applies on confirmation and navigates to the original overflowing text");
  Call(owner,"StepHistory",false);
  Check(((LabelSettings)Call(owner,"Read")).NamedTextStyles[0].Size==18,"undo restores the definition and both linked fields");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }

 static void StyledField(string dir){
  var label=LabelSettings.Default();label.HideBarcode=true;label.Texts.Clear();
  var field=new TextItem{Text="Šarža: {lot} / {lot}",X=3,Y=5,Width=24,Height=9,Size=16,MinimumFitSize=6};
  label.Texts.Add(field);
  StyledText.Toggle(field,0,6,TextEmphasis.Bold);
  StyledText.Toggle(field,7,5,TextEmphasis.Italic);
  StyledText.Toggle(field,15,5,TextEmphasis.Bold|TextEmphasis.Italic);
  label.Variables.Add(new VariableField{Name="lot",Type="Fixed",FixedValue="ABC 29041"});
  var file=Path.Combine(dir,"styled.ean.xml");Engine.Save(file,label);label=Engine.Load(file);
  label.QuickPrintFields.Add(0);
  var record=BatchData.Record(label,Array.Empty<string>(),new System.Collections.Generic.List<ColumnBinding>(),-1,0,17,DateTime.Today);
  Check(record.Error==null,"styled variables prepare a batch record");
  var resolved=record.Label.Texts[0];
  Check(resolved.Text=="Šarža: ABC 29041 / ABC 29041","styled placeholders expand");
  Check(StyledText.At(resolved,0)==TextEmphasis.Bold&&StyledText.At(resolved,7)==TextEmphasis.Italic&&
   StyledText.At(resolved,resolved.Text.Length-1)==(TextEmphasis.Bold|TextEmphasis.Italic),"each replacement keeps its token style");
  var quick=QuickPrint.Prepare(label,null,DateTime.Today);
  Check(quick.CanPrint&&ProjectXml.Encode(quick.Label.Texts[0])==ProjectXml.Encode(resolved),"quick template uses the same styled variable expansion");
  var mapped=BatchData.Record(label,new[]{"Mapped"},new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Column=0,Target="text:0"}},-1,0,18,DateTime.Today);
  Check(mapped.Error==null&&StyledText.At(mapped.Label.Texts[0],5)==TextEmphasis.Bold,"whole-field mapping extends the first character's style");
  double actual=FixedTextLayout.Resolve(resolved,out bool fits);
  Check(actual>=6&&actual<16&&fits,"mixed styles wrap and shrink within fixed limits");
  var plan=OutputPlan.Create(record.Label);
  using var scene=plan.Scene(0);
  string path=VectorArt.PathData(scene.Shapes[0].Path,true);
  var bare=ProjectXml.Clone(record.Label);bare.Texts[0].Styles.Clear();
  using(var plain=VectorArt.Build(bare))
   Check(path!=VectorArt.PathData(plain.Shapes[0].Path,true),"style changes rendered geometry");
  using(var doc=new LabelPrintDocument(record.Label,plan)){
   using(var preview=doc.CreatePreview(0,new SizeF(60,45)))
    Check(preview.Width>0&&preview.Height>0,"formatted field renders in the print preview");
   using var pixels=new Bitmap(480,360);
   pixels.SetResolution(203.2f,203.2f);
   using(var g=Graphics.FromImage(pixels)){
    g.Clear(Color.White);
    doc.RenderPrinterPage(g,0,new RectangleF(0,0,240,180),0,0,false);
   }
   Check(Array.Exists(Engine.Packed(pixels,true),dot=>dot!=0),"formatted field produces ink through Windows print rendering");
  }
  foreach(string format in new[]{"svg","pdf","docx","zpl"})JobOutput.Export(Path.Combine(dir,"styled."+format),format,plan,203.2);
  Check(File.ReadAllText(Path.Combine(dir,"styled.svg")).Contains(path),"SVG contains the fitted mixed style path");
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(dir,"styled.pdf"))).Contains(VectorArt.PathData(scene.Shapes[0].Path,false)),"PDF contains the fitted mixed style path");
  using(var word=System.IO.Compression.ZipFile.OpenRead(Path.Combine(dir,"styled.docx")))
  using(var reader=new StreamReader(word.GetEntry("word/media/part1.svg").Open()))
   Check(reader.ReadToEnd().Contains(path),"Word contains the fitted mixed style path");
  using(var raster=JobOutput.Raster(scene,203.2))
  using(var zpl=ZplImport.Render(File.ReadAllText(Path.Combine(dir,"styled.zpl")),203.2,60,45,out _))
   Check(Convert.ToBase64String(Engine.Packed(raster,true))==Convert.ToBase64String(Engine.Packed(zpl,true)),"ZPL retains the fitted mixed style dots");
  StyledText.Edit(resolved,"Nové "+resolved.Text);
  Check(StyledText.At(resolved,5)==TextEmphasis.Bold&&StyledText.At(resolved,12)==TextEmphasis.Italic,"ordinary text edits rebase spans");
 }
 static void StyledEditor(string dir){
  using var main=new MainForm(Path.Combine(dir,"styled-editor.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);
  main.Show();Application.DoEvents();
  var source=LabelSettings.Default();
  source.Texts[0].Bold=false;
  source.Texts[0].Text="Šarža:\r\n{lot}";
  int token=source.Texts[0].Text.IndexOf('{');
  StyledText.Toggle(source.Texts[0],token,5,TextEmphasis.Italic);
  Call(main,"Apply",source);Call(main,"ResetHistory",true);
  F<PreviewPanel>(main,"preview").SelectElement(0);
  Exception error=null;bool opened=false;
  using(var timer=new Timer{Interval=35}){
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==main||dialog.Text!=Loc.T("Formátovať časti textu…"))continue;
     timer.Stop();opened=true;
     try{
      var edit=(RichTextBox)dialog.Controls.Find("styledTextEditor",true)[0];
      edit.Select(edit.Text.IndexOf('{'),5);
      using(var font=edit.SelectionFont)Check(font!=null&&font.Italic,"styles restored after CRLF in the editor");
      edit.Select(0,6);Key(edit,Keys.Control|Keys.B);
      using(var font=edit.SelectionFont)Check(font!=null&&font.Bold&&!font.Italic,"keyboard bold applies to the selected text");
      ((Button)dialog.AcceptButton).PerformClick();
     }catch(Exception ex){error=ex;dialog.Close();}
     break;
    }
   };
   timer.Start();F<Button>(main,"styleTextButton").PerformClick();
  }
  if(error!=null)throw error;
  Check(opened,"formatting editor opened from inspector");
  var current=((LabelSettings)Call(main,"Read")).Texts[0];
  Check(StyledText.At(current,0)==TextEmphasis.Bold&&StyledText.At(current,current.Text.IndexOf('{'))==TextEmphasis.Italic,
   "formatting editor saves both selected styles");
  Call(main,"StepHistory",false);
  var restored=((LabelSettings)Call(main,"Read")).Texts[0];
  Check(StyledText.At(restored,0)==TextEmphasis.Regular,"one undo restores the original formatting");
  Call(main,"Apply",LabelSettings.Default());main.Close();
 }
 static void FixedText(string dir){
  const string content="Žltý čaj z horskej záhrady";
  var label=LabelSettings.Default();label.HideBarcode=true;label.Texts.Clear();
  var field=new TextItem{Text=content,X=3,Y=6,Width=24,Height=9,Size=16,MinimumFitSize=6,Center=true};
  label.Texts.Add(field);label.QuickPrintFields.Add(0);
  bool fits;
  double effective=FixedTextLayout.Resolve(field,out fits);
  Check(fits&&effective>=6&&effective<16,"wrapped text shrinks to fit a fixed field");
  using(var scene=VectorArt.Build(label)){
   var shape=scene.Shapes[0];var bounds=shape.Path.GetBounds();
   Check(bounds.Height>3&&bounds.Bottom<=15.01&&bounds.Right<=27.01&&shape.Clip==new RectangleF(3,6,24,9),"vector scene keeps the fixed field and all fitted lines");
  }
  Check(field.Size==16&&field.Width==24&&field.Height==9,"layout never rewrites requested geometry or font");
  var saved=Path.Combine(dir,"fixed-fit.ean.xml");Engine.Save(saved,label);
  var template=Engine.Load(saved);
  Check(template.Texts[0].MinimumFitSize==6&&template.Texts[0].Size==16,"saved template retains both font sizes");
  var quick=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,content}},DateTime.Today);
  var batch=BatchData.Record(template,new[]{content},new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Column=0,Target="text:0"}},-1,0,17,DateTime.Today);
  Check(quick.CanPrint&&batch.Error==null,"fitted template and batch can print");
  var plan=quick.CreatePlan(1);
  using var printScene=plan.Scene(0);
  var fittedPath=printScene.Shapes[0].Path;
  string svgPath=VectorArt.PathData(fittedPath,true);
  using(var batchScene=VectorArt.Build(batch.Label))
   Check(VectorArt.PathData(batchScene.Shapes[0].Path,true)==svgPath,"batch and quick print use identical vector layout");
  using(var doc=new LabelPrintDocument(quick.Label,plan)){
   using(var image=doc.CreatePreview(0,new SizeF(60,45)))
    Check(image.Width>0&&image.Height>0,"fit renders in the print preview");
   using var printed=new Bitmap(480,360);
   printed.SetResolution(203.2f,203.2f);
   using(var graphics=Graphics.FromImage(printed)){
    graphics.Clear(Color.White);
    doc.RenderPrinterPage(graphics,0,new RectangleF(0,0,240,180),0,0,false);
   }
   var ink=Rectangle.Empty;
   for(int y=0;y<printed.Height;y++)for(int x=0;x<printed.Width;x++){
    if(printed.GetPixel(x,y).R>=128)continue;
    var dot=new Rectangle(x,y,1,1);
    ink=ink.IsEmpty?dot:Rectangle.Union(ink,dot);
   }
   var geometry=fittedPath.GetBounds();
   Check(!ink.IsEmpty&&Math.Abs(ink.Left-geometry.Left*8)<=2&&Math.Abs(ink.Bottom-geometry.Bottom*8)<=2,
    "Windows print drawing uses the fitted bounds in physical units");
  }
  string svg=Path.Combine(dir,"fixed-fit.svg");
  foreach(string format in new[]{"svg","pdf","docx","zpl"})JobOutput.Export(Path.Combine(dir,"fixed-fit."+format),format,plan,203.2);
  Check(File.ReadAllText(svg).Contains(" d=\""+svgPath+"\""),"SVG export uses exactly the fitted artwork");
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(dir,"fixed-fit.pdf"))).Contains(VectorArt.PathData(fittedPath,false)),"PDF contains the fitted path");
  using(var word=System.IO.Compression.ZipFile.OpenRead(Path.Combine(dir,"fixed-fit.docx")))
  using(var reader=new StreamReader(word.GetEntry("word/media/part1.svg").Open()))
   Check(reader.ReadToEnd().Contains(" d=\""+svgPath+"\""),"Word contains the fitted path");
  using(var raster=JobOutput.Raster(printScene,203.2))
  using(var zpl=ZplImport.Render(File.ReadAllText(Path.Combine(dir,"fixed-fit.zpl")),203.2,60,45,out _))
   Check(Convert.ToBase64String(Engine.Packed(zpl,true))==Convert.ToBase64String(Engine.Packed(raster,true)),"ZPL encodes exactly the fitted raster");
  string tooLong=new string('W',250);
  var overflow=QuickPrint.Prepare(template,new System.Collections.Generic.Dictionary<int,string>{{0,tooLong}},DateTime.Today);
  Check(overflow.CanPrint&&overflow.Issues.Exists(i=>!i.Blocking&&i.Element==0),"quick print displays an opt-in overflow warning");
  Check(FixedTextLayout.Resolve(overflow.Label.Texts[0],out fits)==6&&!fits,"unfitted text stops at the minimum");
  batch=BatchData.Record(template,new[]{tooLong},new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Column=0,Target="text:0"}},-1,0,17,DateTime.Today);
  Check(batch.Error==null&&batch.Issues.Exists(i=>!i.Blocking&&i.Column==0&&i.Row==17&&i.Message.StartsWith(string.Format(Loc.T("Text {0}"),1)+" — ")),"batch warning identifies mapped row, column and text field");
  var report=PreflightReport.Inspect(overflow.CreatePlan(1));
  Check(report.HasWarnings&&!report.CanProceed(false)&&report.CanProceed(true),"overflow requires explicit output review");
  var narrow=new TextItem{Text="W",Width=1,Height=40,Size=14,MinimumFitSize=14};
  Check(FixedTextLayout.Resolve(narrow,out fits)==14&&!fits,"single glyph wider than the field is reported");
  var shortText=new TextItem{Text="Čaj",Width=25,Height=12,Size=12,MinimumFitSize=6};
  Check(FixedTextLayout.Resolve(shortText,out fits)==12&&fits,"short text keeps nominal size");
  shortText.Width=40;shortText.Height=20;shortText.Size=16;
  foreach(string value in new[]{"jablko","Ária"}){
   shortText.Text=value;
   Check(FixedTextLayout.Resolve(shortText,out fits)==16&&fits,"normal left glyph bearing does not shrink "+value);
  }
 }
 static void FixedTextEditor(string dir){
  using var main=new MainForm(Path.Combine(dir,"fixed-fit-prefs.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);
  main.Show();Application.DoEvents();
  var preview=F<PreviewPanel>(main,"preview");
  preview.SelectElement(0);
  var fixedFit=F<CheckBox>(main,"inspectFixedFit");var minimum=F<NumericUpDown>(main,"inspectFitMinimum");
  var autoWidth=F<CheckBox>(main,"inspectAutoWidth");
  var before=((LabelSettings)Call(main,"Read")).Texts[0];
  Check(!fixedFit.Checked&&autoWidth.Checked&&!minimum.Visible,"existing automatic width is preserved until fixed fit is selected");
  F<Button>(main,"textFit").PerformClick();fixedFit.Checked=true;minimum.Value=7;
  var saved=((LabelSettings)Call(main,"Read")).Texts[0];
  Check(fixedFit.Checked&&!autoWidth.Checked&&minimum.Visible&&saved.MinimumFitSize==7&&saved.Width==before.Width,"inspector sets fixed fit without resizing");
  F<TextBox>(main,"inspectText").Text=new string('W',250);
  Call(main,"UpdatePreview");
  Check(preview.ProblemElements.Contains(0)&&preview.Settings.Texts[0].Size==before.Size,"editor flags overflow without permanently reducing font size");
  Call(main,"Apply",LabelSettings.Default());main.Close();
 }
 static void Key(Control control,Keys key){var message=new Message();object[] args={message,key};bool handled=(bool)control.GetType().GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(control,args);Check(handled,"actual Enter/Escape command handled");Application.DoEvents();}
 static bool HasButton(Control parent,string text){foreach(Control child in parent.Controls){if(child is Button&&child.Text==text)return true;if(HasButton(child,text))return true;}return false;}
 static void Snapshot(Control control,string path){using(var bitmap=new Bitmap(control.Width,control.Height)){control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(path);}}
 static void Editor(string dir){using(var main=new MainForm(Path.Combine(dir,"editor-prefs.xml"))){main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();main.Hide();main.Show();Application.DoEvents();var preview=F<PreviewPanel>(main,"preview");preview.SelectElement(0);Check(!HasButton(F<TableLayoutPanel>(main,"codeInspector"),Loc.T("Vybrať typ…")),"no duplicate code chooser");var input=F<TextBox>(main,"inspectText");Check(input.Focus(),"initial inspector focus visible="+input.Visible+" enabled="+input.Enabled+" selected="+preview.SelectedIndex+" count="+preview.Selection.Count+" inspector="+F<TableLayoutPanel>(main,"textInspector").Visible);var before=(LabelSettings)Call(main,"Read");input.Text="Short";Application.DoEvents();Check(((LabelSettings)Call(main,"Read")).Texts[0].Text=="Short"&&preview.Settings.Texts[0].Text=="Short","inspector updates while focused");Check(input.ContainsFocus,"typing retains focus: "+(main.ActiveControl==null?"null":main.ActiveControl.GetType().Name)+" selected="+preview.SelectedIndex);input.SelectionStart=3;input.SelectedText="x";Check(input.SelectionStart==4,"caret retained");Key(input,Keys.Enter);Check(preview.Focused,"Enter confirms inspector");Call(main,"StepHistory",false);Check(((LabelSettings)Call(main,"Read")).Texts[0].Text==before.Texts[0].Text,"one-step undo of typing");Call(main,"StepHistory",true);Check(((LabelSettings)Call(main,"Read")).Texts[0].Text=="Shoxrt","redo typing");preview.SelectElement(0);input.Focus();input.Text="Cancelled inspector";Key(input,Keys.Escape);Check(((LabelSettings)Call(main,"Read")).Texts[0].Text=="Shoxrt","inspector Escape restores after focus transition");
  preview.SelectElement(0);string original=ProjectXml.Encode((LabelSettings)Call(main,"Read"));int forms=Application.OpenForms.Count;var rectangle=preview.ElementRectangle(0);typeof(PreviewPanel).GetMethod("OnMouseDoubleClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preview,new object[]{new MouseEventArgs(MouseButtons.Left,2,(int)(rectangle.X+rectangle.Width/2),(int)(rectangle.Y+rectangle.Height/2),0)});var inline=F<RichTextBox>(main,"inlineText");Check(inline!=null&&inline.Focused&&Application.OpenForms.Count==forms,"double-click edits on canvas without modal");inline.Text="Live on canvas";Call(main,"AutoSave");Check(F<RichTextBox>(main,"inlineText")==inline&&inline.ContainsFocus,"autosave does not terminate inline edit");Check(preview.Settings.Texts[0].Text==inline.Text,"inline live preview");Key(inline,Keys.Escape);Check(ProjectXml.Encode((LabelSettings)Call(main,"Read"))==original,"Escape restores entire text field");
  Call(main,"BeginInlineText",0);inline=F<RichTextBox>(main,"inlineText");inline.Text="Žltý\r\nštítok";Key(inline,Keys.Enter);Check(F<RichTextBox>(main,"inlineText")==null&&((LabelSettings)Call(main,"Read")).Texts[0].Text.Contains("štítok"),"inline Unicode multiline commit");
  Call(main,"Apply",LabelSettings.Default());Call(main,"ResetHistory",true);preview.SelectElement(0);input.Focus();input.Text="Cancel clean";Key(input,Keys.Escape);Check(!F<bool>(main,"dirty"),"Escape keeps a clean document clean");input.Focus();Key(input,Keys.Enter);Check(!F<bool>(main,"dirty"),"no-op Enter keeps clean document clean");var initialEdit=ElementTransform.Get((LabelSettings)Call(main,"Read"),0);var resized=initialEdit.Copy();resized.Width+=5;Call(main,"EditElement",resized);Check(!((LabelSettings)Call(main,"Read")).Texts[0].AutoWidth,"resize opts out");preview.Restoring=true;try{Call(main,"EditElement",initialEdit);}finally{preview.Restoring=false;}Check(((LabelSettings)Call(main,"Read")).Texts[0].AutoWidth,"cancel resize restores auto width");Call(main,"EditElement",resized);Call(main,"EditElement",initialEdit);preview.Restoring=true;try{Call(main,"EditElement",initialEdit);}finally{preview.Restoring=false;}Check(((LabelSettings)Call(main,"Read")).Texts[0].AutoWidth,"cancel resize after returning to original bounds restores auto width");var taller=initialEdit.Copy();taller.Height+=2;Call(main,"EditElement",taller);Check(!((LabelSettings)Call(main,"Read")).Texts[0].AutoWidth,"height-only resize opts out");
  var grid=F<DataGridView>(main,"grid");grid.Rows[0].Cells[3].Value=25d;var manual=(LabelSettings)Call(main,"Read");Check(!manual.Texts[0].AutoWidth&&manual.Texts[0].Width==25,"manual table width opts out");manual.Metadata.Add(new ElementMeta{Index=0,Locked=true});Call(main,"Apply",manual);Call(main,"BeginInlineText",0);Check(F<RichTextBox>(main,"inlineText")==null,"locked text cannot edit");
  Call(main,"Apply",LabelSettings.Default());Call(main,"AddText");var added=(LabelSettings)Call(main,"Read");Check(added.Texts[added.Texts.Count-1].AutoWidth&&added.Texts[added.Texts.Count-1].Width<40,"new field uses natural width");Snapshot(main,Path.Combine(dir,"editor-auto-width.png"));
  var variableLabel=LabelSettings.Default();variableLabel.Width=120;variableLabel.Texts[0].X=40;variableLabel.Texts[0].Width=40;variableLabel.Texts[0].Text="{serial}";variableLabel.Variables.Add(new VariableField{Name="serial",Type="Fixed",FixedValue="Long variable product name"});Call(main,"Apply",variableLabel);preview.SelectElement(0);var variableMove=preview.Element(0).Copy();variableMove.X+=2.5;Call(main,"EditElement",variableMove);Call(main,"UpdatePreview");Check(Math.Abs(preview.Element(0).X-variableMove.X)<.000001,"moving expanded auto-width text preserves final position");Call(main,"Apply",LabelSettings.Default());
  foreach(string lang in Loc.Codes){F<ComboBox>(main,"language").SelectedIndex=Array.IndexOf(Loc.Codes,lang);preview.SelectElement(0);Call(main,"BeginInlineText",0);inline=F<RichTextBox>(main,"inlineText");Check(inline.AccessibleName==Loc.T("Text na etikete"),"inline accessibility "+lang);Key(inline,Keys.Enter);}
  Call(main,"Apply",LabelSettings.Default());main.Close();}}
 static void PrintSections(string dir){Loc.Language="sk";using(var owner=new MainForm(Path.Combine(dir,"print-owner.xml")))using(var form=(Form)Call(owner,"CreatePrintWindow",LabelSettings.Default())){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);var panel=(PrintPanel)form.Controls[0];typeof(PrintPanel).GetField("initialPrinterName",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(panel,"Microsoft Print to PDF");form.Show();form.Hide();form.Show();var watch=System.Diagnostics.Stopwatch.StartNew();while(panel.PreviewBuilds==0){Application.DoEvents();System.Threading.Thread.Sleep(2);if(watch.ElapsedMilliseconds>30000)throw new Exception("Preview timeout");}Check(panel.Ready,"organized print preview ready");Check(!HasButton(panel,Loc.T("Kontrola výstupu")),"no redundant output review button");var sections=F<ModernTabs>(panel,"printSections");Check(sections!=null,"named print sections");foreach(string name in new[]{"printers","copies","papers","offsetX","offsetY","scaleX","scaleY","ignoreDriverMargins","zebraZpl","zebraDpi","zebraDarkness","diagnosticsButton","driverProperties","calibrationLaunch"}){var control=F<Control>(panel,name);Check(control!=null&&control.Parent!=null,"retained control "+name);}for(int i=0;i<2;i++){sections.SelectedIndex=i;Application.DoEvents();Check(F<Control>(panel,"printers").Visible&&F<Control>(panel,"copies").Visible&&F<Control>(panel,"print").Visible,"primary settings always visible "+i);Snapshot(form,Path.Combine(dir,"print-section-"+i+".png"));}sections.SelectedIndex=0;Check(F<Control>(panel,"papers").Visible&&!F<Control>(panel,"offsetX").Visible,"media first, corrections separate");sections.SelectedIndex=1;Check(F<Control>(panel,"offsetX").Visible&&!F<Control>(panel,"zebraZpl").Visible,"calibration isolated");sections.SelectedIndex=0;Check(F<Control>(panel,"zebraZpl").Visible&&!F<Control>(panel,"zebraDarkness").Visible,"Zebra switch remains visible while inactive options are hidden");form.Size=form.MinimumSize;Application.DoEvents();var print=F<Control>(panel,"print");Rectangle bounds=form.RectangleToClient(print.RectangleToScreen(print.ClientRectangle));Check(form.ClientRectangle.Contains(bounds),"print action visible at minimum size");var summary=F<Label>(panel,"jobSummary");int needed=TextRenderer.MeasureText(summary.Text,summary.Font,new Size(summary.Width,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;Check(summary.Height>=needed,"summary wraps without clipping: "+summary.Height+" / "+needed);Check(summary.Bottom<=summary.Parent.ClientSize.Height,"summary parent shows all lines: "+summary.Bottom+" / "+summary.Parent.ClientSize.Height+" row="+((TableLayoutPanel)summary.Parent.Parent).RowStyles[1].Height+" actual="+string.Join(",",((TableLayoutPanel)summary.Parent.Parent).GetRowHeights())+" dock="+summary.Parent.Dock+" bounds="+summary.Parent.Bounds);Snapshot(form,Path.Combine(dir,"print-minimum.png"));form.Close();}}
 static void Wheel(Control control,int delta){control.GetType().GetMethod("OnMouseWheel",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(control,new object[]{new HandledMouseEventArgs(MouseButtons.None,0,5,5,delta)});}
 static void ClickValue(NumericUpDown number){number.Focus();foreach(Control child in number.Controls)if(child is TextBoxBase){typeof(Control).GetMethod("OnMouseDown",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(child,new object[]{new MouseEventArgs(MouseButtons.Left,1,3,3,0)});return;}throw new Exception("numeric input missing");}
 static void WheelEditing(string dir){using(var main=new MainForm(Path.Combine(dir,"wheel-prefs.xml"))){main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();main.Hide();main.Show();Application.DoEvents();var values=F<System.Collections.Generic.Dictionary<string,NumericUpDown>>(main,"nums");var number=values["BarX"];var other=values["BarY"];other.Focus();decimal original=number.Value;Wheel(number,120);Check(number.Value==original,"hover wheel does not change numeric value");number.Focus();Wheel(number,120);Check(number.Value==original,"focus without click does not arm wheel");ClickValue(number);Wheel(number,120);Check(number.Value>original,"clicked numeric field retains wheel editing");other.Focus();number.Focus();decimal previous=number.Value;Wheel(number,-120);Check(number.Value==previous,"leaving numeric field revokes wheel editing");ClickValue(number);Wheel(number,-120);Check(number.Value<previous,"negative wheel edits activated field");foreach(var value in values.Values)Check(value.GetType().Name=="ClickWheelNumericUpDown","all editor numeric fields use wheel guard");Call(main,"Apply",LabelSettings.Default());main.Close();}}
 static void TabCaptions(){foreach(string lang in Loc.Codes)foreach(float size in new[]{10.5f,15.75f,21f}){Loc.Language=lang;using(var form=new Form{ClientSize=new Size(360,550),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var tabs=new ModernTabs{Dock=DockStyle.Fill,Font=UiFonts.Get(size)}){form.Controls.Add(tabs);foreach(string title in new[]{"Médium","Kalibrácia","Zebra","Detaily"})tabs.AddPage(Loc.T(title));form.Show();Application.DoEvents();var header=F<FlowLayoutPanel>(tabs,"header");foreach(Control button in header.Controls){int needed=TextRenderer.MeasureText(button.Text,button.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+12;Check(button.Width>=needed,"complete tab caption "+lang+" / "+button.Text+" @ "+size);Check(button.Right<=header.ClientSize.Width&&button.Bottom<=header.ClientSize.Height,"tab header stays within viewport");}form.Close();}}Loc.Language="sk";}
 static void WheelViewport(){using(var form=new Form{ClientSize=new Size(400,180),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)})using(var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AutoScrollMinSize=new Size(0,800)})using(var number=new ClickWheelNumericUpDown{Location=new Point(10,10),Minimum=0,Maximum=10,Value=5}){form.Controls.Add(panel);panel.Controls.Add(number);form.Show();form.Hide();form.Show();Application.DoEvents();Wheel(number,-120);Check(number.Value==5,"unarmed scroll preserves value");Check(panel.AutoScrollPosition.Y<0,"unarmed wheel scrolls enclosing viewport");panel.AutoScrollPosition=Point.Empty;ClickValue(number);Wheel(number,120);Check(number.Value>5,"clicked wheel increments value");decimal edited=number.Value;Check(panel.AutoScrollPosition.Y==0,"armed wheel does not scroll viewport");number.ReadOnly=true;Wheel(number,-120);Check(number.Value==edited,"read-only wheel preserves value");number.ReadOnly=false;number.Value=10;Wheel(number,120);Check(number.Value==10,"wheel respects numeric maximum");number.DownButton();Check(number.Value==9,"spinner remains usable");number.UpButton();Check(number.Value==10,"spinner increment remains usable");form.Close();}}
 static void InspectorLayout(string dir){
  using var form=new MainForm(Path.Combine(dir,"inspector-layout.xml"));
  form.StartPosition=FormStartPosition.Manual;
  form.Location=new Point(-20000,-20000);
  form.Show();form.Hide();form.Show();
  var host=F<Panel>(form,"inspectorHost");
  var preview=F<PreviewPanel>(form,"preview");
  var kind=F<ComboBox>(form,"kind");
  var font=F<Control>(form,"inspectFont");
  var text=F<NumericUpDown[]>(form,"inspectNumbers");
  var code=F<System.Collections.Generic.Dictionary<string,NumericUpDown>>(form,"nums");
  var report=Path.Combine(dir,"inspector-scroll.csv");
  File.WriteAllText(report,"Window,FontPercent,TextFont,TextDimensions,CodeDimensions,TextRange,CodeRange,KindHeight,FontHeight,LineHeight"+Environment.NewLine);
  int ScrollTo(Control field){
   Check(field.Visible,"measured field is visible: "+field.AccessibleName);
   var bottom=host.PointToClient(field.PointToScreen(new Point(0,field.Height))).Y;
   return Math.Max(0,bottom-host.ClientSize.Height);
  }
  void Select(int index){
   preview.SelectElement(index);
   host.AutoScrollPosition=Point.Empty;
   form.PerformLayout();Application.DoEvents();
  }
  void CheckLayout(){
   Check(!host.HorizontalScroll.Visible,"no horizontal scrolling in the properties panel");
   foreach(var panel in All<TableLayoutPanel>(host).Where(p=>p.Visible)){
    var children=panel.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
    for(int i=0;i<children.Length;i++){
     var a=children[i];
     Check(a.Left>=0&&a.Right<=panel.ClientSize.Width,"property fits panel: "+a.Text+" "+a.Bounds+" in "+panel.ClientSize);
     for(int j=0;j<i;j++){
      var b=children[j];
      Check(!a.Bounds.IntersectsWith(b.Bounds),"properties overlap: "+a.Text+" "+a.Bounds+" and "+b.Text+" "+b.Bounds);
     }
    }
   }
  }
  foreach(var size in new[]{new Size(1920,1080),new Size(1366,768),new Size(1024,640)}){
   form.Size=size;
   foreach(int scale in new[]{100,150,200}){
    var face=UiFonts.Get(10.5f*scale/100);
    foreach(var control in All<Control>(form))control.Font=face;
    Select(0);
    int textFont=Math.Max(ScrollTo(font),ScrollTo(text[4]));
    int dimensions=Math.Max(ScrollTo(text[2]),ScrollTo(text[3]));
    int textRange=host.DisplayRectangle.Height-host.ClientSize.Height;
    if(scale==100)Check(dimensions==0&&textFont==0,"basic text properties require no scrolling at "+size);
    if(scale==200&&size.Width==1024)Check(text[0].Top<text[1].Top&&text[2].Top<text[3].Top,
     "enlarged numbers stack vertically instead of clipping the value");
    if(size.Width==1024)Snapshot(form,Path.Combine(dir,"inspector-text-"+scale+".png"));
    CheckLayout();
    Select(-1);
    int codeDimensions=Math.Max(ScrollTo(code["BarWidth"]),ScrollTo(code["BarHeight"]));
    int codeRange=host.DisplayRectangle.Height-host.ClientSize.Height;
    File.AppendAllText(report,$"{size.Width}x{size.Height},{scale},{textFont},{dimensions},{codeDimensions},{textRange},{codeRange},{kind.Height},{font.Height},{face.Height}"+Environment.NewLine);
    if(size.Width==1024)Snapshot(form,Path.Combine(dir,"inspector-code-"+scale+".png"));
    CheckLayout();
   }
  }
  Check(kind.Height>=kind.Font.Height+4&&font.Height>=font.Font.Height+4,"code type and font fields fit enlarged text");
  var caption=F<Button>(form,"codeCaption");
  var digits=F<CheckBox>(form,"digits");
  Check(!digits.Visible&&caption.Focus(),"code caption starts folded and is focusable");
  Key(caption,Keys.Right);
  Check(digits.Visible,"Right opens code caption");
  digits.Checked=false;Check(!code["DigitSize"].Visible,"hidden captions have no size control");
  digits.Checked=true;Check(code["DigitSize"].Visible,"caption size returns with captions");
  CheckLayout();
  Key(caption,Keys.Left);
  kind.SelectedIndex=Array.IndexOf(MoreBarcodes.Kinds,128);
  var gs1=F<CheckBox>(form,"gs1Mode");
  var manual=F<TextBox>(form,"ean");
  Check(gs1.Visible&&manual.Visible,"Code 128 shows identifier options and manual input");
  gs1.Checked=true;
  Key(form,Keys.F4);
  var manualLabel=manual.Parent.Controls.OfType<Label>().Single(label=>label.Text==Loc.T("Obsah kódu"));
  Check(!manual.Visible&&!manualLabel.Visible&&F<Button>(form,"gs1Button").Focused,"F4 skips inactive manual input for GS1");
  CheckLayout();
  gs1.Checked=false;
  Check(manual.Visible&&manualLabel.Visible,"manual input restored after GS1");
  Call(form,"Apply",LabelSettings.Default());
  Select(0);
  var position=F<Button>(form,"textPosition");
  var fit=F<Button>(form,"textFit");
  var data=F<Button>(form,"textData");
  var rules=F<Button>(form,"textRules");
  var auto=F<CheckBox>(form,"inspectAutoWidth");
  var original=ProjectXml.Encode((LabelSettings)Call(form,"Read"));
  void Focused(Control field){
   Application.DoEvents();
   var bounds=host.RectangleToClient(field.Parent.RectangleToScreen(field.Bounds));
   if(!field.ContainsFocus||!host.ClientRectangle.Contains(bounds)){
    Snapshot(form,Path.Combine(dir,"inspector-focus-error.png"));
    var actual=All<Control>(form).FirstOrDefault(c=>c.Focused);
    throw new Exception($"focused property in view: {field.Text} {bounds} in {host.ClientRectangle}, actual {actual?.GetType().Name} {actual?.Text} {actual?.Name} offset {host.AutoScrollPosition}");
   }
  }
  void Tab(bool backwards=false){
   var current=All<Control>(form).First(c=>c.Focused);
   Check((bool)Call(current,"ProcessDialogKey",backwards?Keys.Shift|Keys.Tab:Keys.Tab),"Tab moves between properties");
   Application.DoEvents();
  }
  Key(form,Keys.F4);Focused(F<TextBox>(form,"inspectText"));
  Check(position.Focus(),"position heading is reachable");
  Focused(position);
  Key(position,Keys.Left);
  Focused(position);
  Check(!text[0].Visible&&position.AccessibilityObject.State.HasFlag(AccessibleStates.Collapsed),"Left collapses and reports state");
  Tab();Focused(fit);
  Tab(true);Focused(position);
  Key(position,Keys.Enter);
  Check(text[0].Visible&&position.AccessibilityObject.State.HasFlag(AccessibleStates.Expanded),"Enter reopens and reports state");
  Tab();Focused(text[0]);Tab();Focused(text[1]);Tab();Focused(text[2]);Tab();Focused(text[3]);
  Snapshot(form,Path.Combine(dir,"inspector-dimensions-200.png"));
  fit.Focus();
  SendMessage(fit.Handle,0x100,new IntPtr((int)Keys.Space),IntPtr.Zero);
  SendMessage(fit.Handle,0x101,new IntPtr((int)Keys.Space),IntPtr.Zero);
  Check(auto.Visible,"Space opens text fitting");
  Tab();Focused(auto);
  Tab();Focused(F<CheckBox>(form,"inspectFixedFit"));
  Snapshot(form,Path.Combine(dir,"inspector-fit-200.png"));
  data.PerformClick();rules.PerformClick();
  CheckLayout();
  Check(ProjectXml.Encode((LabelSettings)Call(form,"Read"))==original,"navigation and expanding properties do not change the document");
  var language=Loc.Language;
  try{
   foreach(string lang in Loc.Codes){
    Loc.Language=lang;Call(form,"Localize");Application.DoEvents();
    CheckLayout();
    var fixedFit=F<CheckBox>(form,"inspectFixedFit");
    Check(fixedFit.Height>=TextRenderer.MeasureText(fixedFit.Text,fixedFit.Font,new Size(fixedFit.Width-20,0),
     TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height,"complete wrapped fitting choice at 200% in "+lang);
    Check(!string.IsNullOrWhiteSpace(fit.AccessibilityObject.Name),"accessible title for text fitting in "+lang);
    F<Button>(form,"textCalculation").Focus();
    Snapshot(form,Path.Combine(dir,"inspector-actions-200-"+lang+".png"));
    Select(-1);CheckLayout();
    Select(0);
   }
  }finally{Loc.Language=language;Call(form,"Localize");}
  Key(position,Keys.Left);
  Select(-1);Check(code["BarX"].Visible,"barcode geometry independent of text");
  Select(0);Check(!text[0].Visible&&auto.Visible,"text sections remembered across selections");
  var template=LabelSettings.Default();
  var input=new TemplateInput{Name="Item",Kind=TemplateInputKind.Text,DefaultValue="00123"};
  template.Inputs.Add(input);
  Elements.Meta(template,0).InputBinding=new(){InputId=input.Id};
  template.Symbols.Add(new SymbolItem{X=2,Y=2,Width=10,Height=9,Shape=new ShapeContent()});
  Call(form,"Apply",template);
  Select(-3);
  Check(text[0].Visible&&!fit.Visible&&!data.Visible,"shape has its own layout without text properties");
  Key(position,Keys.Left);Key(form,Keys.F4);Focused(text[0]);
  Select(0);
  Check(!string.IsNullOrEmpty(data.AccessibleDescription),"collapsed heading can describe an active binding");
  Key(data,Keys.Left);Key(form,Keys.F4);Focused(F<Button>(form,"elementInputBinding"));
  Call(form,"Apply",LabelSettings.Default());form.Close();
 }
 static void AdaptiveWorkspace(string dir){
  using var form=new MainForm(Path.Combine(dir,"adaptive-workspace.xml"));
  form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
  form.Size=form.MinimumSize;form.Show();form.Hide();form.Show();Application.DoEvents();
  var picker=F<ComboBox>(form,"scenarioPicker");
  var tools=F<FlowLayoutPanel>(form,"canvasTools");
  var body=F<TableLayoutPanel>(form,"studioBody");
  var preview=F<PreviewPanel>(form,"preview");
  var template=LabelSettings.Default();
  template.Scenarios.Add(new LabelScenario{Name="Kontrolný scenár"});
  void SetFont(float points){
   var face=UiFonts.Get(points);
   foreach(var child in All<Control>(form))child.Font=face;
   form.PerformLayout();Application.DoEvents();
  }
  void CheckTools(){
   foreach(Control child in tools.Controls)if(child.Visible)
    Check(tools.ClientRectangle.Contains(child.Bounds),"canvas command "+child.Name+" "+child.Bounds+" outside "+tools.ClientRectangle+" at "+child.Font.Height+" px");
   Check(picker.Visible&&picker.Height>=picker.Font.Height+4,"scenario picker has room for enlarged text");
  }
  // The hosted Windows runner has a 38 pixel line height at 200%.
  float runnerSize=21f*38/UiFonts.Get(21f).Height;
  SetFont(runnerSize);
  Call(form,"Apply",template);Application.DoEvents();
  Snapshot(form,Path.Combine(dir,"scenario-runner.png"));
  CheckTools();
  preview.SelectElement(0);Application.DoEvents();
  // Showing the previously hidden text panel for the first time applies its DPI.
  SetFont(runnerSize);
  var properties=F<NumericUpDown[]>(form,"inspectNumbers");
  Check(properties[0].Top<properties[1].Top&&properties[2].Top<properties[3].Top,
   "position and dimensions both stack at the runner's 200% font height "+properties[0].Font.Height+
   " px, fields "+string.Join(", ",properties.Select(p=>p.Bounds)));
  preview.SelectElement(-1);Application.DoEvents();
  var tabs=F<ModernTabs>(form,"workspaceTabs");
  var paper=F<ComboBox>(form,"paperPreset");
  var numbers=F<System.Collections.Generic.Dictionary<string,NumericUpDown>>(form,"nums");
  var pages=F<System.Collections.Generic.List<Panel>>(tabs,"pages");
  foreach(var size in new[]{10.5f,15.75f,21f}){
   SetFont(size);
   foreach(int width in new[]{1024,1136,1260,1440,1024}){
    form.Width=width;Application.DoEvents();
    CheckTools();
   }
   tabs.SelectedIndex=2;Application.DoEvents();
   Check(numbers["Width"].Visible&&numbers["Height"].Visible&&!pages[2].HorizontalScroll.Visible,
    "label fields fit at "+size);
   if(size==10.5f)Check(!pages[2].VerticalScroll.Visible&&numbers["Width"].Top==numbers["Height"].Top,"label dimensions share a row");
   Snapshot(form,Path.Combine(dir,"label-panel-"+(int)size+".png"));
   tabs.SelectedIndex=3;paper.SelectedIndex=0;Application.DoEvents();
   Check(!numbers["PageWidth"].Visible&&!numbers["MarginX"].Visible&&!pages[3].VerticalScroll.Visible,
    "label-size paper hides inactive dimensions and margins");
   paper.SelectedIndex=2;Application.DoEvents();
   Check(!numbers["PageWidth"].Visible&&numbers["MarginRight"].Visible&&numbers["PageHeight"].Value==297,
    "A4 retains preset height and shows editable margins");
   paper.SelectedIndex=7;Application.DoEvents();
   Check(numbers["PageWidth"].Visible&&numbers["PageHeight"].Visible&&!pages[3].HorizontalScroll.Visible,"custom paper shows both dimensions");
   numbers["MarginBottom"].Focus();Application.DoEvents();
   var margin=numbers["MarginBottom"];
   Check(pages[3].ClientRectangle.Contains(pages[3].RectangleToClient(margin.Parent.RectangleToScreen(margin.Bounds))),
    "bottom margin scrolls into view at "+size);
   Snapshot(form,Path.Combine(dir,"paper-panel-"+(int)size+".png"));
  }
  tabs.SelectedIndex=2;Application.DoEvents();
  var cm=(RadioButton)form.Controls.Find("unitCm",true).Single();
  var mm=(RadioButton)form.Controls.Find("unitMm",true).Single();
  var physical=(LabelSettings)Call(form,"Read");
  mm.Focus();Check((bool)Call(mm,"ProcessDialogKey",Keys.Right)&&cm.Checked,"arrow selects centimetres");
  var converted=(LabelSettings)Call(form,"Read");
  Check(converted.Unit=="cm"&&converted.Width==physical.Width&&converted.PageHeight==physical.PageHeight&&
   numbers["MarginBottom"].AccessibleName.Contains("(cm)"),"unit choices convert display and keep physical dimensions");
  mm.Checked=true;
  var left=form.Controls.Find("leftDivider",true).Single();
  var right=form.Controls.Find("rightDivider",true).Single();
  float WidthOf(int column)=>body.ColumnStyles[column].Width;
  var before=ProjectXml.Encode((LabelSettings)Call(form,"Read"));
  float initialLeft=WidthOf(0),initialRight=WidthOf(2);
  Check(left.Focus(),"left divider is focusable");Key(left,Keys.Right);
  Check(WidthOf(0)>initialLeft&&left.Focused,"Right widens left panel");
  Check(right.Focus(),"right divider is focusable");Key(right,Keys.Left);
  Check(WidthOf(2)>initialRight&&right.Focused,"Left widens right panel");
  float wide=WidthOf(2);
  Key(right,Keys.Shift|Keys.Right);
  Check(WidthOf(2)==wide-1,"Shift and Right fine-tune by one pixel");
  Key(right,Keys.Shift|Keys.F6);
  Check(preview.Focused,"reverse section navigation from the right divider returns to the canvas");
  void Drag(Control divider,int dx){
   void Mouse(string method,int x)=>typeof(Control).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)
    .Invoke(divider,new object[]{new MouseEventArgs(MouseButtons.Left,1,x,12,0)});
   Mouse("OnMouseDown",3);Mouse("OnMouseMove",3+dx);Mouse("OnMouseUp",3);Application.DoEvents();
  }
  float leftKey=WidthOf(0),rightKey=WidthOf(2);
  Drag(left,25);Drag(right,-30);
  Check(WidthOf(0)>leftKey&&WidthOf(2)>rightKey,"both dividers support mouse dragging");
  CheckTools();
  Drag(right,-1000);
  Check(preview.Width>=300,"panel resize leaves a usable canvas");
  CheckTools();
  Call(form,"ResetStudioPanels");Application.DoEvents();
  Check(WidthOf(0)==initialLeft&&WidthOf(2)==initialRight,"reset default panel widths");
  form.Width=1440;
  Drag(left,160);Drag(right,-160);
  float largeLeft=WidthOf(0),largeRight=WidthOf(2);
  form.Width=1024;Application.DoEvents();
  Check(WidthOf(0)<largeLeft&&WidthOf(2)<largeRight&&preview.Width>=300,"both panes yield to the canvas at minimum width");
  form.Width=1440;Application.DoEvents();
  Check(WidthOf(0)==largeLeft&&WidthOf(2)==largeRight,"widening the window restores preferred widths");
  form.Width=1024;Application.DoEvents();
  float narrowLeft=WidthOf(0),narrowRight=WidthOf(2);
  Drag(left,-12);
  Check(WidthOf(0)==narrowLeft-12&&WidthOf(2)==narrowRight,"resize under constraint does not move the opposite divider");
  Call(form,"ResetStudioPanels");
  Drag(left,32);Drag(right,-16);
  float savedLeft=WidthOf(0),savedRight=WidthOf(2);
  var split=F<SplitContainer>(form,"tableSplit");
  split.Panel2Collapsed=false;
  split.SplitterDistance=split.Height-135;
  int tablePosition=split.SplitterDistance;
  Key(form,Keys.F11);
  Check(WidthOf(0)==0&&WidthOf(2)==0&&split.Panel2Collapsed&&preview.Focused,"focus mode frees the canvas");
  CheckTools();
  Snapshot(form,Path.Combine(dir,"focused-editor.png"));
  Call(form,"SaveStudioLayout");
  var saved=File.ReadAllLines(Path.Combine(dir,"adaptive-workspace.xml.layout"));
  Check(saved[0]=="1"&&saved[1]=="1"&&saved[2]=="1"&&int.Parse(saved[3])==tablePosition,
   "focus mode does not persist hidden panels or change table height");
  Key(form,Keys.F11);
  Check(WidthOf(0)==savedLeft&&WidthOf(2)==savedRight&&tabs.SelectedIndex==2,"F11 restores both widths and selected page");
  Check(!split.Panel2Collapsed&&split.SplitterDistance==tablePosition,"F11 restores the table and divider");
  split.Panel2Collapsed=true;
  left.Focus();Key(left,Keys.Enter);
  Check(!left.Visible&&preview.Focused,"Enter folds the focused panel");
  Key(form,Keys.F11);Key(form,Keys.F11);
  Check(WidthOf(0)==0&&WidthOf(2)==savedRight,"focus mode preserves a previously hidden panel");
  var view=F<ContextMenuStrip>(form,"viewMenu");
  view.Items["focusMode"].PerformClick();
  Check(!right.Visible,"focus mode is also available on the View menu");
  Key(form,Keys.F8);
  Check(WidthOf(0)>0&&WidthOf(2)==savedRight&&tabs.SelectedIndex==1,"F8 exits focus mode into checks");
  Key(form,Keys.F11);Key(form,Keys.F4);
  Check(WidthOf(0)==savedLeft&&WidthOf(2)==savedRight&&F<Panel>(form,"inspectorHost").ContainsFocus,"F4 restores properties");
  Check(ProjectXml.Encode((LabelSettings)Call(form,"Read"))==before,"workspace adjustments do not edit the project");
  Call(form,"Apply",LabelSettings.Default());form.Close();
 }
 static void EditorShell(string dir){
  AdaptiveWorkspace(dir);
  InspectorLayout(dir);
  using var form=new MainForm(Path.Combine(dir,"studio-shell.xml"));
  form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Size=form.MinimumSize;form.Show();form.Hide();form.Show();Application.DoEvents();
  var row=F<FlowLayoutPanel>(form,"headerCommands");
  foreach(string name in new[]{"projectCommand","insertCommand","templateCommand","dataCommand","viewCommand","exportCommand","printCommand"})
   Check(row.Controls.ContainsKey(name)&&row.Controls[name].Text.Length>0,"visible named command: "+name);
  var preview=F<PreviewPanel>(form,"preview");var zoom=F<Button>(form,"canvasZoomMode");
  var template=(LabelSettings)Call(form,"Read");
  const string longName="Názov produktu a dlhý text pre zoradenie vrstiev";
  template.Texts[0].Text=longName;
  Call(form,"Apply",template);
  Check(zoom.Parent.Parent==preview.Parent,"zoom belongs to the canvas area");
  preview.Focus();Key(form,Keys.Control|Keys.Oemplus);Check(preview.ViewZoom>0,"keyboard zoom changes only canvas scale");
  Key(form,Keys.Control|Keys.D0);Check(preview.ViewZoom==0,"keyboard resets fit");
  preview.SelectElement(-1);Key(form,Keys.F4);Check(F<TextBox>(form,"ean").Focused,"F4 focuses current content");
  Key(form,Keys.F8);Check(F<ModernTabs>(form,"workspaceTabs").SelectedIndex==1,"F8 opens checks");
  preview.SelectElement(0);var number=F<NumericUpDown[]>(form,"inspectNumbers");
  Check(number[0].PointToScreen(Point.Empty).Y==number[1].PointToScreen(Point.Empty).Y,"X and Y share a row at standard text size");
  var list=F<ListBox>(form,"elementList");Check(list.ContextMenuStrip!=null,"layer operations are available in context");
  Check(!list.HorizontalScrollbar,"long element names cannot add a horizontal scrollbar");
  var picker=(ComboBox)form.Controls.Find("canvasScenario",true).Single();
  Check(!picker.Visible,"empty scenario picker does not take canvas space");
  Call(form,"BuildInsertMenu");
  var insert=F<ContextMenuStrip>(form,"insertMenu");
  Check(insert.Items.Count==10&&insert.Items[1].Text==Loc.T("Knižnica blokov…")&&
   insert.Items[3].Text==Loc.T("Obrázok podľa údajov…")&&insert.Items[4].Text==Loc.T("Pridať kód…"),
   "block library and mapped image appear next to the general code chooser");
  Check(insert.Items[7].Text==Loc.T("Pridať tabuľku…"),"the insert menu offers a table next to line and rectangle");
  var input=F<TextBox>(form,"inspectText");
  input.Focus();input.Select(0,2);Key(input,Keys.Control|Keys.I);
  var styled=((LabelSettings)Call(form,"Read")).Texts[0];
  Check(StyledText.At(styled,0).HasFlag(TextEmphasis.Italic)&&!StyledText.At(styled,2).HasFlag(TextEmphasis.Italic),"keyboard styles only the selected text");
  var italic=form.Controls.Find("formatItalic",true)[0];
  Check((italic.AccessibilityObject.State&AccessibleStates.Pressed)!=0,"formatting reports the selected style");
  var tabs=F<ModernTabs>(form,"workspaceTabs");tabs.SelectedIndex=0;list.Focus();
  SendMessage(list.Handle,0x100,new IntPtr((int)Keys.Up),IntPtr.Zero);
  Check(preview.SelectedIndex==-1,"the layer list changes canvas selection with the Up key");
  SendMessage(list.Handle,0x100,new IntPtr((int)Keys.Down),IntPtr.Zero);
  Check(preview.SelectedIndex==0,"the layer list changes canvas selection with the Down key");
  Key(form,Keys.Shift|Keys.F10);
  Check(list.ContextMenuStrip.Visible,"keyboard opens the contextual layer commands");
  list.ContextMenuStrip.Close();
  list.Focus();Key(form,Keys.Enter);
  Check(F<RichTextBox>(form,"inlineText")!=null,"Enter edits the selected layer");
  Key(F<RichTextBox>(form,"inlineText"),Keys.Escape);
  foreach(int size in new[]{100,150,200}){
   var font=UiFonts.Get(10.5f*size/100);
   form.Font=font;foreach(var control in All<Control>(form))control.Font=font;
   form.PerformLayout();Application.DoEvents();Call(form,"UpdateToolbarLayout");Application.DoEvents();
   foreach(Control button in row.Controls)Check(row.ClientRectangle.Contains(button.Bounds)&&button.Top==row.Controls[0].Top,
    "toolbar command fits on one row at "+size+"%: "+button.AccessibleName);
   foreach(string action in new[]{"newProjectTab","closeProjectTab"}){
    var button=form.Controls.Find(action,true).Single();
    Check(button.Visible&&button.Height>=24&&button.Width>=24&&!string.IsNullOrEmpty(button.AccessibleName),
     "project tab action remains visible and named at "+size+"%: "+action);
    using var icon=new Bitmap(button.Width,button.Height);
    button.DrawToBitmap(icon,button.ClientRectangle);
    var center=icon.GetPixel(icon.Width/2,icon.Height/2);
    var surface=icon.GetPixel(icon.Width/2,icon.Height/2-icon.Height/3);
    Check(center.ToArgb()!=surface.ToArgb(),"project tab glyph remains visible at "+size+"%: "+action);
   }
   Check(zoom.Visible&&zoom.Height>=font.Height,"zoom stays reachable at "+size+"%");
   Check(preview.ClientSize.Width>200&&preview.ClientSize.Height>240,"canvas retains room at "+size+"%: "+preview.ClientSize);
   var variants=F<Button>(form,"canvasLayoutVariant");
   Check(variants.Visible&&variants.Parent.ClientRectangle.Contains(variants.Bounds),"layout menu fits beside the canvas at "+size+"%");
   var canvasButtons=zoom.Parent.Controls.OfType<Button>().ToArray();
   Snapshot(form,Path.Combine(dir,"editor-shell-"+size+".png"));
   Check(canvasButtons.All(button=>button.Visible&&button.Top==zoom.Top&&button.CanSelect&&
    zoom.Parent.ClientRectangle.Contains(button.Bounds)),"canvas tools fit on one keyboard-accessible row at "+size+"%: "+
    zoom.Parent.ClientRectangle+" "+string.Join(", ",canvasButtons.Select(button=>button.Name+" "+button.Bounds)));
   var formatting=F<FlowLayoutPanel>(form,"formattingBar");
   foreach(Control button in formatting.Controls)
    Check(formatting.ClientRectangle.Contains(button.Bounds),"formatting command is visible at "+size+"%");
   foreach(var tab in All<Button>(tabs).Where(button=>button.AccessibleRole==AccessibleRole.PageTab)){
    Check(tab.Parent.ClientRectangle.Contains(tab.Bounds)&&!string.IsNullOrEmpty(tab.AccessibleName),
     "editor tab is visible and named at "+size+"%: "+tab.Text);
    if((bool)tab.GetType().GetProperty("IconOnly",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tab))
     Check(F<UiToolTip>(form,"headerTips").GetToolTip(tab)==tab.Text,"compact tab preserves its tooltip");
   }
   Check(list.Height>100&&list.ItemHeight>=font.Height,"element list retains usable space and readable rows at "+size+"%");
   int nameIndex=Enumerable.Range(0,list.Items.Count).Single(index=>list.GetItemText(list.Items[index])==longName);
   var hit=list.GetItemRectangle(nameIndex);
   Call(list,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,6,hit.Top+2,0));
   Check(F<UiToolTip>(form,"headerTips").GetToolTip(list)==longName,"the full layer name is available at "+size+"%");
  }
  var canvasTabs=All<Button>(tabs).Where(button=>button.AccessibleRole==AccessibleRole.PageTab).ToArray();
  Key(canvasTabs[0],Keys.Right);Check(tabs.SelectedIndex==1,"Right navigates the compact workspace tabs");
  Key(canvasTabs[1],Keys.Left);Check(tabs.SelectedIndex==0,"Left returns to elements");
  var alignment=form.Controls.Find("inspectAlignment",true).Single();
  var directions=All<RadioButton>(alignment).OrderBy(choice=>choice.TabIndex).ToArray();
  Check(directions.All(choice=>choice.Visible&&alignment.ClientRectangle.Contains(choice.Bounds)),
   "the inspector displays both alignment choices with 200% text");
  directions[0].Focus();
  Check((bool)Call(directions[0],"ProcessDialogKey",Keys.Right)&&((LabelSettings)Call(form,"Read")).Texts[0].Center,
   "Right centers the selected text through the inspector");
  Check((bool)Call(directions[1],"ProcessDialogKey",Keys.Left)&&!((LabelSettings)Call(form,"Read")).Texts[0].Center,
   "Left restores left alignment through the inspector");
  template.Scenarios.Add(new LabelScenario{Name="Kontrolný scenár"});
  Call(form,"Apply",template);Application.DoEvents();
  Snapshot(form,Path.Combine(dir,"editor-shell-scenario-200.png"));
  Check(picker.Visible&&picker.Height>=picker.Font.Height&&picker.Parent.ClientRectangle.Contains(picker.Bounds),
   "saved scenario stays reachable and readable at 200%: visible="+picker.Visible+" "+picker.Bounds+
   " font height="+picker.Font.Height+" toolbar="+picker.Parent.ClientRectangle);
  picker.Focus();
  SendMessage(picker.Handle,0x100,new IntPtr((int)Keys.Down),IntPtr.Zero);
  Check(picker.SelectedIndex==1,"saved scenario is selected using the keyboard");
  Call(form,"Apply",LabelSettings.Default());form.Close();
 }
 [STAThread]static void Main(string[] args){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);EditablePdfImport(args[0]);EditableZplImport(args[0]);EditorCommandSearch(args[0]);CanvasImages(args[0]);ProductCatalogQuickPrint(args[0]);NamedInputArtworkBindings(args[0]);NamedTemplateInputs(args[0]);CalculatedFields(args[0]);VerticalStacks(args[0]);TemplateScenarios(args[0]);SafetyZones(args[0]);ReferenceUnderlay(args[0]);LayoutVariants(args[0]);LayoutVariantWindows(args[0]);ResizeLabel(args[0]);ReusableBlocks(args[0]);TextLanguages(args[0]);MappedArtwork(args[0]);ConditionalOutput(args[0]);EditorShell(args[0]);PdfWorkspace(args[0]);PanelPersistence(args[0]);GuidedGs1(args[0]);Gs1Theme(args[0]);GuidedGs1Locales(args[0]);WheelEditing(args[0]);WheelViewport();NativeWheelEditing();ComboWheels();SettingExplanations();ComboCaptions();ComboRows();PrintTextLayout(args[0]);TabCaptions();Sizing();MoreSizing();FixedText(args[0]);NamedTextStyles(args[0]);ConditionalTextStyles(args[0]);ConditionalStyleEditor(args[0]);NamedStyleEditor(args[0]);StyledField(args[0]);FixedTextEditor(args[0]);Editor(args[0]);PrintSections(args[0]);File.WriteAllText(Path.Combine(args[0],"passed.txt"),"PASS "+count+" editor refinement checks");}catch(Exception ex){File.WriteAllText(Path.Combine(args[0],"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
}
