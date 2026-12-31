using System;using System.IO;using System.Drawing;using System.Linq;using System.Reflection;using System.Windows.Forms;using EanEtikety;
class WorkspaceUiTests {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;static string dir;static int count;
 static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,flags).Invoke(o,args);}
 static T Field<T>(object o,string name){return (T)o.GetType().GetField(name,flags).GetValue(o);}
 static void Check(bool value,string message){count++;if(!value)throw new Exception(message);}
 static Button FindButton(Control c,string text){if(c is Button&&c.Text==text)return (Button)c;foreach(Control child in c.Controls){var found=FindButton(child,text);if(found!=null)return found;}return null;}
 static void Dialog(MainForm main,string method,string name){bool seen=false;Exception error=null;using(var timer=new Timer{Interval=120}){timer.Tick+=delegate{foreach(Form form in Application.OpenForms)if(form!=main&&form.Visible){timer.Stop();seen=true;try{form.Location=new Point(-20000,-20000);Application.DoEvents();if(method=="ShowBatch"){var prepare=FindButton(form,Loc.T("Pripraviť dávku"));Check(prepare!=null,"prepare batch action");prepare.PerformClick();Application.DoEvents();}Check(form.Font.Name=="Source Sans 3",name+" font");Check(form.ShowIcon&&form.Icon!=null,name+" logo");using(var b=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(dir,name+".png"));}}catch(Exception ex){error=ex;}finally{form.Close();}break;}};timer.Start();Call(main,method);}Check(seen,name+" opened");if(error!=null)throw error;}

 static MainForm CreateEditor(string preferences){
  return new MainForm(preferences){StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)};
 }
 static LabelSettings ActiveLabel(MainForm main)=>(LabelSettings)Call(main,"Read");
 static void Key(MainForm main,Keys keys,Func<Form,DialogResult> answer=null)=>WithDialogs(main,()=>{
  Field<PreviewPanel>(main,"preview").Focus();
  Check((bool)Call(main,"ProcessCmdKey",new Message(),keys),"editor handles "+keys);
 },answer);
 static string WriteProject(string name,string content,int width,int height,int textX){
  string path=Path.Combine(dir,name+".ean.xml");
  var label=LabelSettings.Default();
  label.Width=width;label.Height=height;label.Dpi=203.2;label.HideBarcode=true;
  label.Texts.Clear();
  label.Texts.Add(new TextItem{Text=content,X=textX,Y=5,Width=25,Height=10,Size=12});
  Engine.Save(path,label);
  return path;
 }
 static void EditText(MainForm main,string value){
  Field<DataGridView>(main,"grid").Rows[0].Cells[0].Value=value;
  Call(main,"UpdatePreview");
 }
 static void CheckActive(MainForm main,string path,string content,bool dirty){
  Check(Field<string>(main,"settingsPath")==path,"active project path is "+Path.GetFileName(path));
  Check(ActiveLabel(main).Texts[0].Text==content,"active project content is "+content);
  Check(Field<bool>(main,"dirty")==dirty,"dirty state belongs to "+Path.GetFileName(path));
 }
 static void WithDialogs(MainForm owner,Action operation,Func<Form,DialogResult> answer=null){
  Exception error=null;
  using var timer=new Timer{Interval=50};
  timer.Tick+=delegate{
   foreach(Form dialog in Application.OpenForms){
    if(dialog==owner||!dialog.Visible)continue;
    if(dialog.Controls.OfType<TableLayoutPanel>().Any(layout=>layout.Controls.OfType<ProgressBar>().Any()))continue;
    try{
     dialog.Location=new Point(-20000,-20000);
     if(answer==null)throw new Exception("Unexpected dialog: "+dialog.Text+" "+dialog.Controls.OfType<TextBoxBase>().FirstOrDefault()?.Text);
     dialog.DialogResult=answer(dialog);
    }catch(Exception ex){
     error??=ex;
     dialog.DialogResult=DialogResult.Cancel;
    }finally{dialog.Close();}
    break;
   }
  };
  timer.Start();
  operation();
  if(error!=null)throw error;
 }
 static void OpenProject(MainForm main,string path){
  WithDialogs(main,()=>Check((bool)Call(main,"OpenImportedFile",path),"open "+Path.GetFileName(path)));
 }
 static void CheckPrint(MainForm main,string content,int width,int inkLeft,int inkRight){
  bool opened=false;
  Key(main,Keys.Control|Keys.P,window=>{
   opened=true;
   Check(window.Controls.Count==1&&window.Controls[0] is PrintPanel,"Print opens the real print panel");
   var panel=(PrintPanel)window.Controls[0];
   var snapshot=Field<LabelSettings>(panel,"snapshot");
   Check(snapshot.Texts[0].Text==content,"Print captures the active project's text");
   using var document=new LabelPrintDocument(snapshot,Field<OutputPlan>(panel,"outputPlan"));
   Check(Math.Abs(document.WidthMm-width)<.01,"Print uses the active project's dimensions");
   using var image=new Bitmap(340,180);
   image.SetResolution(101.6f,101.6f);
   using(var graphics=Graphics.FromImage(image)){
    graphics.Clear(Color.White);
    document.RenderPrinterPage(graphics,0,new RectangleF(0,0,350,180),0,0,false);
   }
   int left=image.Width;
   for(int y=0;y<image.Height;y++)for(int x=0;x<left;x++)if(image.GetPixel(x,y).R<128)left=x;
   Check(left>=inkLeft&&left<inkRight,"print rendering places the active project's text in its own position");
   return DialogResult.Cancel;
  });
  Check(opened,"Print opened a modal window for "+content);
 }
 static void ExportProject(MainForm main,string format,string path){
  typeof(MainForm).GetField("showExportSave",flags).SetValue(main,
   (Func<SaveFileDialog,IWin32Window,DialogResult>)((dialog,owner)=>{
    dialog.FileName=path;
    return DialogResult.OK;
   }));
  WithDialogs(main,()=>Call(main,"Export",format));
  Check(File.Exists(path),format+" export was saved");
 }
 static void TwoColumnTable(){
  using var main=CreateEditor(Path.Combine(dir,"table-prefs.xml"));
  main.Show();
  var template=new LabelSettings{Width=70,Height=45,HideBarcode=true};
  var input=new TemplateInput{Name="Batch number",DefaultValue="000123"};
  template.Inputs.Add(input);
  Call(main,"Apply",template);
  var preview=Field<PreviewPanel>(main,"preview");
  WithDialogs(main,()=>Call(main,"EditLabelTable",-2),window=>{
   var rows=(DataGridView)window.Controls.Find("labelTableRows",true).Single();
   ((NumericUpDown)window.Controls.Find("labelTableFrameWidth",true).Single()).Value=52;
   ((NumericUpDown)window.Controls.Find("labelTableFrameHeight",true).Single()).Value=20;
   ((NumericUpDown)window.Controls.Find("labelTableLeftPercent",true).Single()).Value=35;
   rows.Rows[0].Cells["leftText"].Value="Lot";
   rows.Rows[0].Cells["rightSource"].Value=input.Id;
   ((Button)window.Controls.Find("addLabelTableRow",true).Single()).PerformClick();
   rows.Rows[1].Cells["leftText"].Value="Weight";
   rows.Rows[1].Cells["rightText"].Value="150 g";
   ((Button)window.Controls.Find("moveLabelTableRowUp",true).Single()).PerformClick();
   Check(Convert.ToString(rows.Rows[0].Cells["leftText"].Value)=="Weight","table rows can change order");
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  var saved=ActiveLabel(main);
  Check(saved.Symbols.Count==1&&saved.Texts.Count==0&&preview.SelectedIndex==-3,"table is selected as one editor element");
  var symbol=saved.Symbols[0];
  Check(symbol.Width==52&&symbol.Height==20&&symbol.Table.LeftColumnPercent==35&&
   symbol.Table.Rows[1].Right.InputId==input.Id,"frame, split and named cell source are saved");
  Check(preview.Scene.Shapes.Count>0&&preview.Scene.Shapes.All(shape=>shape.Element==-3),
   "resolved table artwork renders in the editor under the same element");
  Check(QuickPrint.PrepareEditor(saved,DateTime.Today).Label.Symbols[0].Table.Rows[1].Right.Text=="000123",
   "the canvas uses the named input default with leading zeros");
  string project=Path.Combine(dir,"table.ean.xml");
  Engine.Save(project,saved);
  var reopened=Engine.Load(project);
  Check(reopened.Symbols[0].Table.Rows[0].Right.Text=="150 g"&&reopened.Symbols[0].Table.Rows[1].Right.InputId==input.Id,
   "project reload preserves literal cells and bindings");
  WithDialogs(main,()=>Call(main,"EditSymbol",-3),window=>{
   var rows=(DataGridView)window.Controls.Find("labelTableRows",true).Single();
   rows.CurrentCell=rows.Rows[0].Cells["leftText"];
   ((Button)window.Controls.Find("removeLabelTableRow",true).Single()).PerformClick();
   Check(rows.Rows.Count==1,"removing a table row updates the dialog");
   return DialogResult.Cancel;
  });
  Check(ActiveLabel(main).Symbols[0].Table.Rows.Count==2,"cancel restores the original table");
  Call(main,"StepHistory",false);
  Check(ActiveLabel(main).Symbols.Count==0,"undo removes the whole inserted table");
  Call(main,"StepHistory",true);
  Check(ActiveLabel(main).Symbols.Single().Table.Rows.Count==2,"redo restores all table rows");
  Call(main,"Apply",reopened);
  main.Close();
 }
 static void ArtworkColors(){
  using var main=CreateEditor(Path.Combine(dir,"colors-prefs.xml"));
  main.Show();
  var template=new LabelSettings{Width=68,Height=46,HideBarcode=true};
  template.Texts.Add(new TextItem{Text="Label",X=3,Y=6,Width=40,Height=10,Size=14});
  Call(main,"Apply",template);
  var canvas=Field<PreviewPanel>(main,"preview");
  canvas.SelectElement(0);
  var edit=(Button)main.Controls.Find("editTextArtworkColor",true).Single();
  Check(edit.Visible&&edit.Enabled,"text color is offered in the inspector");
  WithDialogs(main,()=>Call(main,"ManageArtworkPalette"),window=>{
   var input=(TextBox)window.Controls.Find("paletteColorHex",true).Single();
   var add=(Button)window.Controls.Find("addPaletteSwatch",true).Single();
   input.Text="#FFAA2200";
   Check((input.MaxLength==0||input.MaxLength>=input.Text.Length)&&!add.Enabled,
    "alpha-form HEX can be entered whole and is rejected without becoming a different RGB color");
   input.Text="#aa2200";
   add.PerformClick();
   input.Text="#AA2200";
   add.PerformClick();
   var swatches=(ListBox)window.Controls.Find("paletteSwatches",true).Single();
   Check(swatches.Items.Count==1&&Convert.ToString(swatches.Items[0])=="#AA2200","palette normalizes hex and deduplicates entries");
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  Check(ActiveLabel(main).Palette.SequenceEqual(new[]{"#AA2200"}),"accepted palette belongs to the project");
  WithDialogs(main,()=>edit.PerformClick(),window=>{
   var palette=(ComboBox)window.Controls.Find("textColorHexPalette",true).Single();
   palette.SelectedIndex=0;
   Check(window.Controls.Find("textColorHex",true).Single().Text=="#AA2200","text color picks a stored swatch");
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  Check(ActiveLabel(main).Texts[0].ColorHex=="#AA2200","text color is stored");
  Call(main,"StepHistory",false);
  Check(ActiveLabel(main).Texts[0].ColorHex==null&&ActiveLabel(main).Palette.Count==1,"undo restores original text color");
  Call(main,"StepHistory",true);
  Check(ActiveLabel(main).Texts[0].ColorHex=="#AA2200","redo restores text color");
  WithDialogs(main,()=>Call(main,"EditShape",-2,false),window=>{
   var fill=(ComboBox)window.Controls.Find("shapeFill",true).Single();
   fill.SelectedIndex=3;
   window.Controls.Find("shapeFillColorHex",true).Single().Text="#ffe066";
   window.Controls.Find("shapeStrokeColorHex",true).Single().Text="#2255AA";
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  var settings=ActiveLabel(main);
  Check(settings.Symbols.Count==1&&settings.Symbols[0].Shape.StrokeColorHex=="#2255AA"&&
   settings.Symbols[0].Shape.FillColorHex=="#FFE066","rectangle stores separate border and fill");
  Check(new[]{"#AA2200","#2255AA","#FFE066"}.All(color=>canvas.Scene.Shapes.Any(shape=>LabelColors.Hex(shape.Fill)==color)),
   "the editor canvas receives all three resolved native colors");
  string project=Path.Combine(dir,"colors.ean.xml");
  Engine.Save(project,settings);
  using var reopened=CreateEditor(Path.Combine(dir,"colors-reopened.xml"));
  Call(reopened,"Apply",Engine.Load(project));
  var read=ActiveLabel(reopened);
  Check(read.Palette.SequenceEqual(settings.Palette)&&read.Texts[0].ColorHex=="#AA2200"&&
   read.Symbols[0].Shape.FillColorHex=="#FFE066","opening a saved label retains the palette and artwork colors");
  WithDialogs(main,()=>Check((bool)Call(main,"SaveLibraryTemplate",main,(Action)(()=>{}),settings),"store colored template"),window=>{
   window.Controls.Find("libraryTemplateName",true).Single().Text="Color template";
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  var stored=Engine.Load(Path.Combine(Field<WorkspaceStore>(main,"workspace").TemplatesPath,"Color template.ean.xml"));
  Check(stored.Palette.SequenceEqual(settings.Palette)&&stored.Symbols[0].Shape.StrokeColorHex=="#2255AA",
   "saving into the template library retains the palette and colors");
  WithDialogs(main,()=>Call(main,"ManageArtworkPalette"),window=>{
   ((ListBox)window.Controls.Find("paletteSwatches",true).Single()).SelectedIndex=0;
   ((Button)window.Controls.Find("removePaletteSwatch",true).Single()).PerformClick();
   ((Button)window.AcceptButton).PerformClick();
   return window.DialogResult;
  });
  Check(ActiveLabel(main).Palette.Count==0&&ActiveLabel(main).Texts[0].ColorHex=="#AA2200",
   "removing a swatch preserves the artwork that uses its color");
  Call(main,"Apply",settings);
  main.Close();
 }
 static void PrintStation(){
  string preferences=Path.Combine(dir,"station-prefs.xml");
  using var store=new WorkspaceStore(preferences);
  string path=Path.Combine(store.TemplatesPath,"Packing.ean.xml");
  var template=new LabelSettings{Width=60,Height=40,HideBarcode=true};
  template.Texts.Add(new TextItem{Text="Item",X=2,Y=3,Width=40,Height=10,Size=12});
  var sku=new TemplateInput{Name="sku",Required=true};
  template.Inputs.Add(sku);
  Elements.Meta(template,0).InputBinding=new NamedInputBinding{InputId=sku.Id,Prefix="Item "};
  template.Catalog=new ProductCatalog{SourceName="station.csv",CodeColumn=new ColumnBinding{Column=0},NameColumn=new ColumnBinding{Column=1},
   Bindings=new System.Collections.Generic.List<ColumnBinding>{new ColumnBinding{Target=sku.Id,Column=0}},
   Entries=new System.Collections.Generic.List<ProductCatalogEntry>{new ProductCatalogEntry{Row=2,Code="000123",Name="Packed apples",Values=new[]{"000123"}}}};
  Engine.Save(path,template);
  Engine.Save(Path.Combine(store.TemplatesPath,"Unpinned.ean.xml"),template);
  string original=File.ReadAllText(path);
  var profiles=new PrinterProfileStore(Path.Combine(store.DirectoryPath,"printers.xml"));
  profiles.Save(new PrinterProfile{
   Printer="Microsoft Print to PDF",Name="Packing 60x40",Paper="Packing",Width=236,Height=157});
  var stationSettings=typeof(MainForm).Assembly.GetType("EanEtikety.PrintStationSettings",true);
  stationSettings.GetMethod("Save",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{
   store.DirectoryPath,new[]{new PrintStationPin{Template="Packing",Printer="Microsoft Print to PDF",MediaProfile="Packing 60x40"}}});
  using var host=(MainForm)Activator.CreateInstance(typeof(MainForm),flags,null,new object[]{preferences,true},null);
  using var station=(Form)Call(host,"CreatePrintStationWindow");
  station.StartPosition=FormStartPosition.Manual;
  station.Location=new Point(-20000,-20000);
  var launch=(Button)station.Controls.Find("openPrintStationJob",true).Single();
  station.Show();
  Check(host.Controls.Count==0&&!host.Visible&&station.ShowInTaskbar,"station runs as the only window without editor controls");
  Check(((ListBox)station.Controls.Find("printStationTemplates",true).Single()).Items.Count==1,"station lists only the configured template");
  Check(launch.Enabled,"pinned template can open a print job");
  Exception failure=null;
  int stage=0,ticks=0;
  using var driver=new Timer{Interval=45};
  driver.Tick+=delegate{
   var dialogs=Application.OpenForms.Cast<Form>().Where(form=>form!=station&&form.Visible).ToList();
   try{
    if(++ticks>300)throw new TimeoutException("Timed out exercising the workstation.");
    var quick=dialogs.Find(form=>form.Controls.Find("quickPrintQuantity",true).Length!=0);
    if(stage==0&&quick!=null){
     Check(quick.Controls.Find("quickPrintStationMedia",true).Single().Text.Contains("Packing 60x40"),"quick station displays pinned media");
     var qty=(TextBox)quick.Controls.Find("quickPrintQuantity",true).Single();
     qty.Text="0";
     Check(!quick.Controls.Find("quickPrintContinue",true).Single().Enabled,"zero labels disables station printing");
     qty.Text="3";
     stage=1;
     ((Button)quick.Controls.Find("quickPrintCatalog",true).Single()).PerformClick();
    }else if(stage==1&&dialogs.Find(form=>form.Controls.Find("catalogSearch",true).Length!=0) is Form catalog){
     var search=(TextBox)catalog.Controls.Find("catalogSearch",true).Single();
     var results=(ListBox)catalog.Controls.Find("catalogSearchResults",true).Single();
     search.Text="000123";
     Check(results.Items.Count==1,"catalog lookup preserves leading zeros");
     search.Text="apples";
     Check(results.Items.Count==1,"catalog lookup includes names");
     stage=2;
     ((Button)catalog.Controls.Find("useCatalogItem",true).Single()).PerformClick();
    }else if(stage==2&&quick!=null){
     var proceed=(Button)quick.Controls.Find("quickPrintContinue",true).Single();
     if(!proceed.Enabled)return;
     Check(quick.Controls.Find("quickPrintInput"+sku.Id,true).Single().Text=="000123","catalog value reaches the print form unchanged");
     Check(((PictureBox)quick.Controls.Find("quickPrintPreview",true).Single()).Image!=null,"workstation renders the actual label preview");
     stage=3;
     proceed.PerformClick();
    }else if(stage==3&&dialogs.Find(form=>form.Controls.OfType<PrintPanel>().Any()) is Form output){
     var panel=output.Controls.OfType<PrintPanel>().Single();
     if(panel.PreviewBuilds==0)return;
     Check(Field<OutputPlan>(panel,"outputPlan").Placements.Count==3,"print job contains the requested label count");
     Check(Field<PrinterProfile>(panel,"routedProfile").DisplayName=="Packing 60x40","print job retains pinned media");
     Check(output.Controls.Find("printStationOutputMedia",true).Single().Text.Contains("Packing 60x40"),
      "printable page shows the exact media profile");
     Check(panel.Ready,"pinned media produces a printable preview");
     Check(!Field<ComboBox>(panel,"printers").Enabled,"operator cannot substitute the pinned printer");
     stage=4;
     output.Close();
     quick?.Close();
     driver.Stop();
    }
   }catch(Exception ex){
    failure=ex;
    driver.Stop();
    foreach(var form in dialogs.AsEnumerable().Reverse())form.Close();
   }
  };
  driver.Start();
  launch.PerformClick();
  driver.Stop();
  if(failure!=null)throw failure;
  Check(stage==4,"station reached the standard print output");
  Check(File.ReadAllText(path)==original,"station never saves changes into a pinned template");
  var shared=SharedCatalog.FromEmbedded(template,"Shared stock");
  new SharedCatalogLibrary(store.DirectoryPath).Add(shared);
  var linked=template.WithoutCatalog();
  linked.CatalogLink=new SharedCatalogLink{CatalogId=shared.Id,Bindings=new(){new SharedCatalogBinding{
   InputId=sku.Id,Column="name:sku"
  }}};
  Engine.Save(path,linked);
  var pin=(PrintStationPin)((ListBox)station.Controls.Find("printStationTemplates",true).Single()).SelectedItem;
  var sharedJob=((LabelSettings Template,PrinterProfile Media))Call(host,"LoadPrintStationJob",pin);
  Check(sharedJob.Template.Catalog.Find("000123").Single().Name=="Packed apples",
   "a pinned shared catalog resolves to the same searchable products");
  profiles.Delete(pin.Printer,pin.MediaProfile);
  launch.PerformClick();
  Check(station.Controls.Find("printStationStatus",true).Single().Text.Contains(pin.MediaProfile),
   "missing pinned media is reported without substituting a default printer");
  Check(!Application.OpenForms.Cast<Form>().Any(form=>form.Controls.OfType<PrintPanel>().Any()),
   "missing media never opens a print job");
  stationSettings.GetMethod("Save",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{
   store.DirectoryPath,Array.Empty<PrintStationPin>()});
  launch.PerformClick();
  Check(!launch.Enabled&&((ListBox)station.Controls.Find("printStationTemplates",true).Single()).Items.Count==0,
   "a pin removed in the editor cannot start a job from an already open station");
  station.Close();
 }
 static void CutContourEditor(){
  using var main=CreateEditor(Path.Combine(dir,"cut-contour-prefs.xml"));
  main.Show();
  var label=new LabelSettings{Width=60,Height=40,HideBarcode=true};
  label.Texts.Add(new TextItem{Text="Corner",X=2,Y=3,Width=16,Height=8,Size=10});
  Call(main,"Apply",label);
  var preview=Field<PreviewPanel>(main,"preview");
  preview.SelectElement(-2);
  Application.DoEvents();
  using var plain=new Bitmap(preview.Width,preview.Height);
  preview.DrawToBitmap(plain,new Rectangle(Point.Empty,plain.Size));
  bool opened=false;
  WithDialogs(main,()=>{
   var command=Call(main,"FindEditorCommand","cut-contour");
   Call(main,"RunEditorCommand",command);
  },dialog=>{
   Check(dialog.Name=="cutContourDialog","the editor command opens the cut contour settings");
   opened=true;
   var options=(ComboBox)dialog.Controls.Find("cutContourShape",true).Single();
   options.SelectedIndex=2;
   var safe=(NumericUpDown)dialog.Controls.Find("cutContourSafeInset",true).Single();
   safe.Value=2;
   var apply=(Button)dialog.Controls.Find("cutContourApply",true).Single();
   Check(apply.Enabled&&safe.AccessibleName.Length>0,"the oval inset is editable and keyboard-accessible");
   apply.PerformClick();
   return dialog.DialogResult;
  });
  Check(opened&&ActiveLabel(main).CutContour is {Shape:LabelCutShape.Oval,SafeInset:2},"cut shape and inset enter the active document");
  var contourIssue=Field<System.Collections.Generic.List<LabelIssue>>(main,"labelIssues").Single(issue=>issue.Element==0);
  Check(!contourIssue.Blocking,"outline spill is a warning in the editor");
  Field<IssueView>(main,"problemView").SelectFirst(issue=>issue.Message==contourIssue.Message);
  Check(preview.SelectedIndex==0&&preview.ProblemElements.Contains(0),"the contour warning selects the affected element");
  preview.SelectElement(-2);
  Application.DoEvents();
  using var guided=new Bitmap(preview.Width,preview.Height);
  preview.DrawToBitmap(guided,new Rectangle(Point.Empty,guided.Size));
  guided.Save(Path.Combine(dir,"cut-contour-editor.png"));
  var sheet=Rectangle.Intersect(preview.LabelRectangle(),new Rectangle(Point.Empty,plain.Size));
  int changed=0;
  for(int x=sheet.Left+sheet.Width/2;x<sheet.Right-2&&changed<16;x++)
   for(int y=sheet.Top+2;y<sheet.Bottom-2&&changed<16;y++)
    if(plain.GetPixel(x,y).ToArgb()!=guided.GetPixel(x,y).ToArgb())changed++;
  Check(changed==16,"the empty right half of the editor canvas shows the cut and safe guides");
  Call(main,"StepHistory",false);
  Check(ActiveLabel(main).CutContour==null,"undo removes the cut contour");
  Call(main,"StepHistory",true);
  Check(ActiveLabel(main).CutContour is {Shape:LabelCutShape.Oval,SafeInset:2},"redo restores the cut contour");
  label.Width=24;label.Height=14;
  label.CutContour=new LabelCutContour{Shape=LabelCutShape.RoundedRectangle,CornerRadius=12,SafeInset=1};
  Call(main,"Apply",label);
  WithDialogs(main,()=>Call(main,"EditCutContour"),dialog=>{
   var radius=(NumericUpDown)dialog.Controls.Find("cutContourRadius",true).Single();
   Check(radius.Value==12,"editing a smaller label keeps the stored corner radius");
   ((NumericUpDown)dialog.Controls.Find("cutContourSafeInset",true).Single()).Value=2;
   ((Button)dialog.Controls.Find("cutContourApply",true).Single()).PerformClick();
   return dialog.DialogResult;
  });
  Check(ActiveLabel(main).CutContour is {CornerRadius:12,SafeInset:2},"applying a new inset preserves the configured radius for a larger format");
  WithDialogs(main,main.Close,_=>DialogResult.No);
 }
 static void SharedProjectSheet(){
  var first=WriteProject("sheet-first","First",50,30,10);
  var second=WriteProject("sheet-second","Second",50,30,15);
  var oval=Engine.Load(first);
  oval.CutContour=new LabelCutContour{Shape=LabelCutShape.Oval,SafeInset=1};
  Engine.Save(first,oval);
  var stock=Engine.Load(second);
  stock.CutContour=new LabelCutContour{Shape=LabelCutShape.RoundedRectangle,CornerRadius=5,SafeInset=2};
  stock.PageWidth=180;stock.PageHeight=90;stock.UsePaper=false;stock.PaperPreset="Label";
  stock.Layout.Enabled=true;stock.Layout.Columns=3;stock.Layout.Rows=2;stock.Layout.FirstSlot=1;
  Engine.Save(second,stock);
  using var main=CreateEditor(Path.Combine(dir,"sheet-prefs.xml"));
  main.Show();
  OpenProject(main,first);
  EditText(main,"Unsaved first");
  OpenProject(main,second);
  string output=Path.Combine(dir,"opened-projects.pdf");
  typeof(MainForm).GetField("showExportSave",flags).SetValue(main,
   (Func<SaveFileDialog,IWin32Window,DialogResult>)((dialog,owner)=>{
    Check(dialog.Filter=="PDF|*.pdf","shared sheet offers PDF at its sheet size");
    dialog.FileName=output;
    return DialogResult.OK;
   }));
  Exception error=null;
  bool opened=false;
  using(var timer=new Timer{Interval=100}){
   timer.Tick+=delegate{
    var window=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="projectSheetDialog");
    if(window==null)return;
    timer.Stop();opened=true;
    T Find<T>(string name) where T:Control=>(T)window.Controls.Find(name,true).Single();
    try{
     var sourceRows=Find<DataGridView>("projectSheetSources");
     Check(sourceRows.Rows.Count==2,"both open tabs offered");
     Check(sourceRows.Columns.Cast<DataGridViewColumn>().All(c=>c.SortMode==DataGridViewColumnSortMode.NotSortable),"source rows retain tab order");
     sourceRows.Rows[0].Cells["selected"].Value=true;
     sourceRows.Rows[0].Cells["quantity"].Value=1;
     sourceRows.Rows[1].Cells["quantity"].Value=2;
     var slots=Find<CheckedListBox>("projectSheetSlots");
     Check(slots.Items.Count==6&&!slots.GetItemChecked(0),"stock and first used slot come from active project");
     slots.SetItemChecked(2,false);
     slots.SetItemChecked(3,false);
     var prepare=Find<Button>("projectSheetPreview");
     var pdf=Find<Button>("projectSheetPdf");
     var print=Find<Button>("projectSheetPrint");
     Check(prepare.Enabled&&!pdf.Enabled&&!print.Enabled,"output requires a current preview");
     slots.SetItemChecked(4,false);
     Check(!prepare.Enabled,"insufficient free slots block planning");
     slots.SetItemChecked(4,true);
     prepare.PerformClick();
     Check(pdf.Enabled&&print.Enabled,"valid partial sheet can be printed and exported");
     slots.SelectedIndex=4;
     Check(Find<Label>("projectSheetSlotDetails").Text.Contains("sheet-second.ean.xml"),"preview identifies the tab assigned to a selected slot");
     pdf.PerformClick();
     Check(File.Exists(output),"real PDF export saved");
     string content=File.ReadAllText(output);
     Check(content.Contains("/MediaBox [0 0 "+SceneOutput.F(180*72/25.4)+" "+SceneOutput.F(90*72/25.4)+"]")&&content.Contains("/Count 1 "),"PDF is one physical 180 × 90 mm sheet");
     Check(content.Contains("62 10 50 30 re W n")&&content.Contains("62 42 50 30 re W n")&&content.Contains("114 42 50 30 re W n")&&!content.Contains("10 10 50 30 re W n"),"PDF clips original artwork to selected positions only");
     bool printOpened=false;
     using(var printTimer=new Timer{Interval=100}){
      printTimer.Tick+=delegate{
       var printWindow=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Controls.OfType<PrintPanel>().Any());
       if(printWindow==null)return;
       printTimer.Stop();printOpened=true;
       try{
        var panel=printWindow.Controls.OfType<PrintPanel>().Single();
        var copies=Field<NumericUpDown>(panel,"copies");
        Check(Field<bool>(panel,"actualSizeSheet")&&!copies.Enabled&&copies.Maximum==1,"sheet print locks actual scale and single sheet copy");
        Check(!Field<NumericUpDown>(panel,"scaleX").Enabled&&!Field<Button>(panel,"calibrationLaunch").Enabled&&typeof(PrintPanel).GetField("saveMediaProfile",flags)==null,"sheet keeps its scale and protects saved media calibration settings");
        var plan=Field<OutputPlan>(panel,"outputPlan");
        Check(plan.Placements.Select(p=>p.Slot).SequenceEqual(new[]{2,5,6})&&plan.Placements[0].Label.Texts[0].Text=="Unsaved first"&&plan.Placements[1].Label.Texts[0].Text=="Second","printing uses the same slots and captures unsaved content");
        Check(plan.Placements[0].Label.CutContour.Shape==LabelCutShape.Oval&&plan.Placements[1].Label.CutContour.Shape==LabelCutShape.RoundedRectangle,
         "each selected tab retains its own cut contour for preflight");
        var plainPlan=new OutputPlan{Width=plan.Width,Height=plan.Height};
        foreach(var p in plan.Placements){
         var artwork=ProjectXml.Clone(p.Label);
         artwork.CutContour=null;
         plainPlan.Placements.Add(new OutputPlacement{Page=p.Page,Record=p.Record,Slot=p.Slot,Bounds=p.Bounds,Label=artwork});
        }
        string plainPdf=Path.Combine(dir,"shared-sheet-without-editor-guides.pdf");
        SceneOutput.Pdf(plainPdf,plainPlan);
        Check(File.ReadAllBytes(output).SequenceEqual(File.ReadAllBytes(plainPdf)),"shared PDF is identical without the editor cut guides");
        using var doc=new LabelPrintDocument(Field<LabelSettings>(panel,"snapshot"),plan);
        using var bitmap=new Bitmap(720,360);
        bitmap.SetResolution(101.6f,101.6f);
        using(var g=Graphics.FromImage(bitmap)){
         g.Clear(Color.White);
         doc.RenderPrinterPage(g,0,new RectangleF(0,0,710,355),0,0,false);
        }
        bool Ink(int x,int y){
         for(int py=y*4;py<(y+30)*4;py++)for(int px=x*4;px<(x+50)*4;px++)
          if(bitmap.GetPixel(px,py).R<128)return true;
         return false;
        }
        Check(Ink(62,10)&&Ink(62,42)&&Ink(114,42)&&!Ink(10,10)&&!Ink(114,10)&&!Ink(10,42),"Windows print renderer keeps all three used positions empty at original mm coordinates");
       }catch(Exception ex){error=ex;}
       finally{printWindow.Close();}
      };
      printTimer.Start();
      print.PerformClick();
     }
     Check(printOpened,"opens real Windows print panel");
     slots.SetItemChecked(0,true);
     Check(!pdf.Enabled&&!print.Enabled,"slot changes invalidate both output actions");
    }catch(Exception ex){error??=ex;}
    finally{window.Close();}
   };
   timer.Start();
   var command=Call(main,"FindEditorCommand","project-sheet");
   Call(main,"RunEditorCommand",command);
  }
  if(error!=null)throw error;
  Check(opened,"shared sheet command opens the composer");
  CheckActive(main,second,"Second",false);
  Key(main,Keys.Control|Keys.Shift|Keys.Tab);
  CheckActive(main,first,"Unsaved first",true);
  WithDialogs(main,main.Close,_=>DialogResult.No);
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr TabMessage(IntPtr window,int message,IntPtr keys,IntPtr position);
 static void ManageProjectTabs(){
  using var main=CreateEditor(Path.Combine(dir,"tab-tools.xml"));
  main.Size=new Size(1024,640);
  main.Show();main.Hide();main.Show();Application.DoEvents();
  var strip=Field<Control>(main,"projectTabs");
  var tabs=Field<System.Collections.IList>(main,"openProjects");
  Button Action(string name)=>(Button)strip.Controls.Find(name,true).Single();
  Button Selected()=>(Button)Action("closeProjectTab").Parent;
  Button[] VisibleTabs()=>Selected().Parent.Controls.OfType<Button>().Where(b=>b.Visible).OrderBy(b=>b.Left).ToArray();
  void Capture(Control view,string name){
   using var image=new Bitmap(view.Width,view.Height);
   view.DrawToBitmap(image,new Rectangle(Point.Empty,view.Size));
   image.Save(Path.Combine(dir,name+".png"));
  }
  void TabKey(Button button,Keys key){
   button.Focus();
   Check((bool)Call(button,"ProcessCmdKey",new Message(),key),"tab shortcut "+key);
   Application.DoEvents();
  }
  void Mouse(Button tab,int msg,int key,int x=8){
   TabMessage(tab.Handle,msg,(IntPtr)key,(IntPtr)((tab.Height/2<<16)|x));
  }
  var files=Enumerable.Range(1,20).Select(n=>WriteProject("Fruit "+n,"Label "+n,50,30,4)).ToArray();
  foreach(string file in files)OpenProject(main,file);
  Check(tabs.Count==20,"20 open projects without starter");
  var overflow=Action("projectTabOverflow");
  Check(overflow.Visible&&Selected().Visible,"overflow keeps the active tab visible");
  overflow.PerformClick();
  var overflowList=Field<ContextMenuStrip>(strip,"menu");
  Check(overflowList.Items.Count==20&&((ToolStripMenuItem)overflowList.Items[19]).Checked,"overflow menu lists 20 tabs");
  overflowList.Close();
  Capture(strip,"twenty-tabs");
  TabKey(Selected(),Keys.Home);
  CheckActive(main,files[0],"Label 1",false);
  EditText(main,"First draft");
  var preview=Field<PreviewPanel>(main,"preview");
  preview.ViewZoom=1.5;
  var home=Action("projectHome");
  home.PerformClick();Application.DoEvents();
  var welcome=Field<Control>(main,"welcome");
  Check(welcome.Visible&&tabs.Count==20&&welcome.Controls["welcomeReturn"].Focused,"visit home without losing projects");
  Check((bool)Call(main,"ProcessCmdKey",new Message(),Keys.Escape),"Escape back to editor");
  CheckActive(main,files[0],"First draft",true);
  Check(preview.ViewZoom==1.5,"home preserves zoom");
  Key(main,Keys.Control|Keys.Z);CheckActive(main,files[0],"Label 1",false);
  Key(main,Keys.Control|Keys.Y);CheckActive(main,files[0],"First draft",true);
  home.PerformClick();
  OpenProject(main,files[0]);
  Check(Field<Control>(main,"welcome")==null&&tabs.Count==20,"reopening active file from home returns to live editor");
  CheckActive(main,files[0],"First draft",true);
  var first=Selected();
  int drop=VisibleTabs()[1].Left+8;
  Mouse(first,0x201,1);
  Mouse(first,0x200,1,drop);
  Mouse(first,0x202,0,drop);
  Application.DoEvents();
  Check(Selected().TabIndex==1,"mouse drag changes project order");
  CheckActive(main,files[0],"First draft",true);
  TabKey(Selected(),Keys.Control|Keys.Shift|Keys.Left);
  Check(Selected().TabIndex==0,"keyboard changes project order");
  TabKey(Selected(),Keys.End);
  CheckActive(main,files[19],"Label 20",false);
  EditText(main,"Last draft");
  main.Font=UiFonts.Get(20);
  Call(main,"UpdateToolbarLayout");Application.DoEvents();
  Check(main.Width<=1024&&strip.Height>=main.Font.Height&&VisibleTabs().Length>=2,"small window with 200% font");
  foreach(var button in VisibleTabs()){
   var close=(Button)button.Controls[0];
   Check(button.ClientRectangle.Contains(close.Bounds)&&close.Visible&&close.Width>=24,"inline close fits at 200%");
  }
  Capture(main,"twenty-200");
  var zoom=(Button)main.Controls.Find("canvasZoomMode",true).Single();
  Check(zoom.Parent.ClientRectangle.Contains(zoom.Bounds),
   $"bottom toolbar remains visible {zoom.Bounds} in {zoom.Parent.ClientRectangle}, parent {zoom.Parent.Bounds} in {zoom.Parent.Parent.ClientRectangle}");
  home.PerformClick();Application.DoEvents();
  welcome=Field<Control>(main,"welcome");
  Check(welcome.ClientRectangle.Contains(welcome.Controls["welcomeReturn"].Bounds),"return action fits at 200%");
  Capture(welcome,"home-with-tabs-200");
  ((Button)welcome.Controls["welcomeReturn"]).PerformClick();
  CheckActive(main,files[19],"Last draft",true);
  var menu=Field<ContextMenuStrip>(main,"tabMenu");
  TabKey(Selected(),Keys.Shift|Keys.F10);
  Check(menu.Visible&&menu.Items["copy-path"].Enabled&&menu.Items["location"].Enabled,"keyboard project context menu");
  menu.Close();
  var other=VisibleTabs()[^2];
  Mouse(other,0x204,2);Mouse(other,0x205,0);
  Check(menu.Visible&&menu.Items["save-as"].Enabled,"right-click another project");
  menu.Items["duplicate"].PerformClick();menu.Close();
  Check(tabs.Count==21,"duplicate as separate project");
  CheckActive(main,null,"Label 19",true);
  EditText(main,"Independent");
  TabKey(Selected(),Keys.Shift|Keys.F10);
  Check(!menu.Items["location"].Enabled&&!menu.Items["copy-path"].Enabled,"new project does not point to source");
  menu.Close();
  Key(main,Keys.Control|Keys.W,d=>DialogResult.No);
  CheckActive(main,files[19],"Last draft",true);
  other=VisibleTabs()[^2];
  Mouse(other,0x207,16);Mouse(other,0x208,0);
  Check(tabs.Count==19,"middle click closes inactive project");
  CheckActive(main,files[19],"Last draft",true);
  ((Button)VisibleTabs()[^2].Controls[0]).PerformClick();
  Check(tabs.Count==18,"close inactive project by its own button");
  CheckActive(main,files[19],"Last draft",true);
  var cancelPrompts=0;
  WithDialogs(main,main.Close,dialog=>{
   Check(dialog.Name=="projectSaveDialog","one common close prompt");
   var list=(DataGridView)dialog.Controls.Find("saveProjects",true).Single();
   Check(list.Rows.Count==2&&list.Rows.Cast<DataGridViewRow>().All(row=>row.Cells[0].Value is true),"select changed files only, safe defaults");
   var confirm=dialog.Controls.Find("confirmSaves",true).Single();
   Check(dialog.ClientRectangle.Contains(dialog.RectangleToClient(confirm.RectangleToScreen(confirm.ClientRectangle))),
    "save selection fits at 200%");
   Capture(dialog,"close-200");
   foreach(DataGridViewRow row in list.Rows){
    list.CurrentCell=row.Cells[0];
    TabMessage(list.Handle,0x100,(IntPtr)(int)Keys.Space,(IntPtr)1);
    TabMessage(list.Handle,0x101,(IntPtr)(int)Keys.Space,(IntPtr)1);
    Check(row.Cells[0].Value is false&&row.Cells[0].EditedFormattedValue is false,"Space clears the visible and saved checkbox state");
   }
   Check(dialog.AcceptButton==null&&confirm.Text==Loc.T("Zahodiť všetky zmeny"),"no accidental discard via Enter");
   dialog.Size=dialog.MinimumSize;
   dialog.PerformLayout();
   Capture(dialog,"close-minimum-200");
   Check(list.Height>=list.ColumnHeadersHeight+list.Rows[0].Height*2&&
    dialog.ClientRectangle.Contains(dialog.RectangleToClient(confirm.RectangleToScreen(confirm.ClientRectangle))),
    "unchecked projects and longer discard action fit at minimum size and 200% font");
   cancelPrompts++;
   return DialogResult.Cancel;
  });
  Check(cancelPrompts==1&&tabs.Count==18&&Engine.Load(files[0]).Texts[0].Text=="Label 1","cancel preserves all tabs and files");
  WithDialogs(main,()=>Call(main,"SaveAllProjects"));
  Check(Engine.Load(files[0]).Texts[0].Text=="First draft"&&Engine.Load(files[19]).Texts[0].Text=="Last draft","Save all writes active and inactive edits");
  CheckActive(main,files[19],"Last draft",false);
  Check(Field<Label>(main,"status").Text.Contains(Loc.T("Uložené etikety")),"short save confirmation");
  EditText(main,"Discard this");
  TabKey(Selected(),Keys.Home);EditText(main,"Keep this");
  Call(main,"AutoSave");
  using(var locked=new FileStream(files[0],FileMode.Open,FileAccess.Read,FileShare.None)){
   int failed=0;
   WithDialogs(main,()=>Call(main,"SaveAllProjects"),d=>{failed++;return DialogResult.OK;});
   Check(failed==1&&tabs.Count==18,"save error keeps drafts open");
   CheckActive(main,files[0],"Keep this",true);
  }
  int prompts=0;
  WithDialogs(main,()=>Call(main,"CloseAllTabs"),dialog=>{
   prompts++;
   var list=(DataGridView)dialog.Controls.Find("saveProjects",true).Single();
   Check(list.Rows.Count==2,"failed save retained changed tabs");
   list.Rows[1].Cells[0].Value=false;
   return DialogResult.OK;
  });
  Check(prompts==1&&tabs.Count==0&&Field<Control>(main,"welcome").Visible,"one selective save prompt returns home");
  Check(Engine.Load(files[0]).Texts[0].Text=="Keep this"&&Engine.Load(files[19]).Texts[0].Text=="Last draft","only selected project saved");
  OpenProject(main,files[0]);OpenProject(main,files[1]);OpenProject(main,files[2]);
  EditText(main,"Pending");
  var keep=VisibleTabs()[0];
  Mouse(keep,0x204,2);Mouse(keep,0x205,0);
  WithDialogs(main,()=>menu.Items["close-others"].PerformClick(),d=>DialogResult.Cancel);
  menu.Close();
  Check(tabs.Count==3,"cancel close others retains every tab");
  CheckActive(main,files[2],"Pending",true);
  Mouse(keep,0x204,2);Mouse(keep,0x205,0);
  WithDialogs(main,()=>menu.Items["close-others"].PerformClick(),d=>DialogResult.No);
  menu.Close();
  Check(tabs.Count==1,"close others keeps exact context target");
  CheckActive(main,files[0],"Keep this",false);
  main.Close();
 }
 static void ProjectTabs(){
  string first=WriteProject("first","First",50,30,5);
  string second=WriteProject("second","Second",80,40,50);
  using var main=CreateEditor(Path.Combine(dir,"tabs-prefs.xml"));
  main.Show();
  OpenProject(main,first);
  OpenProject(main,second);
  Key(main,Keys.Control|Keys.Tab);
  CheckActive(main,first,"First",false);

  var preview=Field<PreviewPanel>(main,"preview");
  EditText(main,"First edit");
  preview.SelectElement(0);
  preview.ViewZoom=1.5;
  Key(main,Keys.Control|Keys.Shift|Keys.Tab);
  CheckActive(main,second,"Second",false);
  EditText(main,"Second edit");
  Key(main,Keys.Control|Keys.Z);
  CheckActive(main,second,"Second",false);
  Key(main,Keys.Control|Keys.Y);
  CheckActive(main,second,"Second edit",true);

  Key(main,Keys.Control|Keys.Tab);
  CheckActive(main,first,"First edit",true);
  Check(preview.SelectedIndex==0&&preview.ViewZoom==1.5,"switch restores the first tab's canvas selection and zoom");
  Key(main,Keys.Control|Keys.Z);
  CheckActive(main,first,"First",false);
  Key(main,Keys.Control|Keys.Y);
  CheckActive(main,first,"First edit",true);
  CheckPrint(main,"First edit",50,19,45);
  string pdf=Path.Combine(dir,"first.pdf");
  ExportProject(main,"pdf",pdf);
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pdf)).Contains("/MediaBox [0 0 141.73228 85.03937]"),
   "PDF uses the first project's page dimensions");

  preview.SelectElement(0);
  var clipboard=new DataObject();
  clipboard.SetData("ND.LabelDesigner.Element.v1",false,(string)Call(main,"CopyElementData"));
  OpenProject(main,second);
  CheckActive(main,second,"Second edit",true);
  CheckPrint(main,"Second edit",80,199,225);
  Call(main,"PasteClipboardData",clipboard,false);
  var pasted=ActiveLabel(main);
  Check(pasted.Texts.Count==2&&pasted.Texts[1].Text=="First edit","copy and paste transfers text between project tabs");
  string zpl=Path.Combine(dir,"second.zpl");
  ExportProject(main,"zpl",zpl);
  string zplSource=File.ReadAllText(zpl);
  Check(zplSource.Contains("^PW640\n^LL320\n"),"ZPL uses the second project's label dimensions");
  var exported=ZplImport.Project(zplSource);
  Check(exported?.Texts.Count==2&&exported.Texts[0].Text=="Second edit"&&exported.Texts[1].Text=="First edit",
   "ZPL preserves the second project's edited and pasted content");

  Key(main,Keys.Control|Keys.Tab);
  CheckActive(main,first,"First edit",true);
  Check(ActiveLabel(main).Texts.Count==1,"pasting leaves the source project intact and reopening does not duplicate a tab");
  Key(main,Keys.Control|Keys.Tab);
  CheckActive(main,second,"Second edit",true);
  Key(main,Keys.Control|Keys.N);
  Check(Field<string>(main,"settingsPath")==null&&!Field<bool>(main,"dirty"),"Ctrl+N opens a clean unnamed tab beside dirty projects");
  Key(main,Keys.Control|Keys.W);
  CheckActive(main,second,"Second edit",true);

  int prompts=0;
  Key(main,Keys.Control|Keys.W,dialog=>{
   prompts++;
   return DialogResult.Cancel;
  });
  Check(prompts==1,"closing a dirty tab offers a save decision");
  CheckActive(main,second,"Second edit",true);
  Key(main,Keys.Control|Keys.W,dialog=>DialogResult.No);
  CheckActive(main,first,"First edit",true);
  Key(main,Keys.Control|Keys.S);
  Check(Engine.Load(first).Texts[0].Text=="First edit"&&Engine.Load(second).Texts[0].Text=="Second",
   "saving the active project and discarding the other writes only the intended file");
  OpenProject(main,second);
  main.Hide();main.Show();Application.DoEvents();
  preview.SelectElement(0);
  var x=Field<NumericUpDown[]>(main,"inspectNumbers")[0];
  var value=x.Controls.OfType<TextBoxBase>().First();
  Check(x.Focus()&&x.ContainsFocus,"numeric inspector can receive an edit before a tab switch: visible="+
   x.Visible+", enabled="+x.Enabled+", active="+(Form.ActiveForm==main));
  value.Text="7";
  Check((bool)Call(main,"ProcessCmdKey",new Message(),Keys.Control|Keys.Tab),
   "Ctrl+Tab works while the numeric editor retains focus");
  CheckActive(main,first,"First edit",false);
  Key(main,Keys.Control|Keys.Tab);
  Check(Math.Abs(ActiveLabel(main).Texts[0].X-7)<.001,"tab switching commits typed numbers to their source project");
  var table=Field<DataGridView>(main,"grid");
  table.Rows[0].Cells[1].Value="Invalid X coordinate";
  Key(main,Keys.Control|Keys.W,dialog=>DialogResult.No);
  CheckActive(main,first,"First edit",false);
  // The invalid draft of the closed tab never overwrites the original.
  Check(Engine.Load(second).Texts[0].Text=="Second","invalid geometry can be discarded");
  WithDialogs(main,main.Close);
 }
 static void ProjectTabRecovery(){
  string preferences=Path.Combine(dir,"tabs-recovery-prefs.xml");
  string first=WriteProject("recover-first","First",50,30,5);
  string second=WriteProject("recover-second","Second",80,40,50);
  using(var main=CreateEditor(preferences)){
   main.Show();
   OpenProject(main,first);
   OpenProject(main,second);
   EditText(main,"Recovered second");
   Key(main,Keys.Control|Keys.Tab);
   EditText(main,"Recovered first");
   Call(main,"AutoSave");
   // Disposing without closing releases the lease while leaving crash recovery on disk.
  }
  using var recovered=CreateEditor(preferences);
  int prompts=0;
  WithDialogs(recovered,()=>{recovered.Show();Application.DoEvents();},dialog=>{
   Check(dialog.Text==Loc.T("Obnova práce"),"restart offers project recovery");
   prompts++;
   return DialogResult.Yes;
  });
  Check(prompts==2,"restart offers both dirty tabs");
  string active=Field<string>(recovered,"settingsPath");
  if(active==second)Key(recovered,Keys.Control|Keys.Tab);
  CheckActive(recovered,first,"Recovered first",true);
  Key(recovered,Keys.Control|Keys.S);
  Key(recovered,Keys.Control|Keys.Tab);
  CheckActive(recovered,second,"Recovered second",true);
  Key(recovered,Keys.Control|Keys.S);
  Check(Engine.Load(first).Texts[0].Text=="Recovered first"&&Engine.Load(second).Texts[0].Text=="Recovered second",
   "each recovered project saves its own edits back to its original location");
  WithDialogs(recovered,recovered.Close);
 }

 static void FontPortabilityEditor(){
  using var main=CreateEditor(Path.Combine(dir,"font-editor-prefs.xml"));main.Show();
  const string missing="Missing custom label typeface 24";
  var template=LabelSettings.Default();template.HideBarcode=true;template.Texts.Clear();
  template.Texts.Add(new TextItem{X=4,Y=4,Width=36,Height=11,Size=14,FontName=missing,Text="iiii iiiii"});
  var scenario=new LabelScenario{Name="Long label sample",Values=new(){new LabelScenarioValue{
   Element=0,Value="iiii iiiii iiiii iiiii iiiii iiiii iiiii iiiii"}}};
  template.Scenarios.Add(scenario);
  Call(main,"Apply",template);Call(main,"ResetHistory",true);
  Check(Field<System.Collections.Generic.List<LabelIssue>>(main,"labelIssues").Any(issue=>issue.Message.Contains(missing)),
   "editing an imported project immediately lists its missing typeface");
  Call(main,"BuildTemplateMenu");
  var menu=Field<ContextMenuStrip>(main,"templateMenu");
  var command=menu.Items.OfType<ToolStripMenuItem>().Single(item=>item.Text==Loc.T("Kontrola písiem…"));
  Review(false);
  Check(ActiveLabel(main).Texts[0].FontName==missing,"closing the preview leaves the document typeface untouched");
  Review(true);
  Check(ActiveLabel(main).Texts[0].FontName=="Courier New","applying the preview changes the actual document");
  Check(!Field<System.Collections.Generic.List<LabelIssue>>(main,"labelIssues").Any(issue=>issue.Message.Contains(missing)),
   "editor clears the warning after replacing the missing typeface");
  Call(main,"StepHistory",false);
  Check(ActiveLabel(main).Texts[0].FontName==missing,"bulk replacement is one undoable edit");
  main.Hide();

  void Review(bool accept){
   int step=0;
   Exception failure=null;
   var clock=System.Diagnostics.Stopwatch.StartNew();
   using var timer=new Timer{Interval=45};
   timer.Tick+=delegate{
    foreach(Form form in Application.OpenForms.Cast<Form>().ToArray()){
     if(form==main||!form.Visible)continue;
     try{
      if(clock.ElapsedMilliseconds>20000)throw new TimeoutException("Font replacement preview timed out.");
      if(form.Name=="labelFontPortability"&&step==0){
       var grid=(DataGridView)form.Controls.Find("labelFontMappings",true)[0];
       var elements=(ListBox)form.Controls.Find("labelFontUses",true)[0];
       Check(grid.Rows.Count==1&&Convert.ToString(grid.Rows[0].Cells[0].Value)==missing&&elements.Items.Count==1,
        "font list gives the missing name and its exact element");
       grid.Rows[0].Cells["replacement"].Value="Courier New";
       step=1;
       ((Button)form.Controls.Find("reviewFontMappings",true)[0]).PerformClick();
       break;
      }
      if(form.Name=="fontReplacementReview"&&step==1&&form.Controls.Find("applyFontMappings",true)[0] is Button apply&&apply.Enabled){
       var list=(ListBox)form.Controls.Find("fontReviewIssues",true)[0];
       int issue=list.Items.Cast<object>().ToList().FindIndex(item=>item.ToString().Contains("Long label sample")&&
        item.ToString().Contains(Loc.T("Po náhrade písma sa zmenilo zalomenie textu.")));
       Check(issue>=0,"review lists changed wrapping under the source scenario");
       step=2;
       list.SelectedIndex=issue;
       var sample=(ComboBox)form.Controls.Find("fontReviewScenario",true)[0];
       var left=form.Controls.Find("fontReviewBefore",true)[0];var right=form.Controls.Find("fontReviewAfter",true)[0];
       Check(sample.SelectedItem is LabelScenario selected&&selected.Id==scenario.Id&&left.Visible&&right.Visible&&apply.Enabled,
        "selecting a finding switches to its scenario and draws both versions");
       step=3;
       if(accept)apply.PerformClick();else form.DialogResult=DialogResult.Cancel;
       break;
      }
      if(form.Name=="labelFontPortability"&&step==3&&!accept){form.DialogResult=DialogResult.Cancel;break;}
      if(form.Name=="labelFontPortability"&&failure!=null){form.DialogResult=DialogResult.Cancel;break;}
     }catch(Exception ex){if(failure==null)failure=ex;form.DialogResult=DialogResult.Cancel;break;}
    }
   };
   timer.Start();command.PerformClick();timer.Stop();
   if(failure!=null)throw failure;
   Check(step==3,"font preview and its confirmation were exercised");
  }
 }
 static void CompactSheetSettings(){
  using var main=CreateEditor(Path.Combine(dir,"compact-sheet-prefs.xml"));main.Show();
  var template=LabelSettings.Default();template.PageWidth=210;template.PageHeight=297;template.UsePaper=true;
  template.Layout.Columns=3;template.Layout.Rows=4;template.Layout.Count=6;template.Layout.FirstSlot=2;
  Call(main,"Apply",template);Call(main,"ResetHistory",true);
  Examine(10.5f,false);
  Examine(21,true);
  var saved=ActiveLabel(main);
  Check(saved.Layout.Enabled&&saved.Layout.Count==6&&saved.Layout.FirstSlot==2&&saved.Layout.Right==13&&
   saved.PageWidth==210&&saved.PageHeight==297,"Enter applies the same sheet fields and geometry");
  main.Hide();

  void Examine(float fontSize,bool apply){
   main.Font=UiFonts.Get(fontSize);
   bool seen=false;Exception error=null;
   using var timer=new Timer{Interval=45};
   timer.Tick+=delegate{
    var window=Application.OpenForms.Cast<Form>().FirstOrDefault(item=>item!=main&&item.Text==Loc.T("Samolepiace hárky"));
    if(window==null)return;
    timer.Stop();seen=true;
    try{
     window.Location=new Point(-20000,-20000);
     if(apply)window.Size=window.MinimumSize;
     else window.ClientSize=new Size(580,495);
     window.Font=UiFonts.Get(fontSize);
     Application.DoEvents();
     T ControlNamed<T>(string name) where T:Control =>window.Controls.Find(name,true).SingleOrDefault() as T;
     var viewport=ControlNamed<Panel>("sheetSettingsViewport");
     Check(viewport!=null,"sheet settings has one scrollable content area");
     var enabled=ControlNamed<CheckBox>("enableSheetGrid");
     var width=ControlNamed<NumericUpDown>("sheetWidth");var height=ControlNamed<NumericUpDown>("sheetHeight");
     var grid=ControlNamed<TableLayoutPanel>("sheetGridSettings");
     var right=ControlNamed<NumericUpDown>("sheetRight");
     if(apply){
      using var image=new Bitmap(window.Width,window.Height);
      window.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(dir,"sheet-compact-collapsed-200.png"));
     }
     Check(width.Visible&&height.Visible&&!grid.Visible&&!right.CanSelect&&!viewport.VerticalScroll.Visible,
      "single-label mode keeps paper dimensions and removes grid scrolling and hidden tab stops: "+
      "font="+fontSize+", fields="+width.Visible+"/"+height.Visible+", grid="+grid.Visible+", hidden select="+right.CanSelect+
      ", viewport="+viewport.ClientSize+"/"+viewport.DisplayRectangle+", scroll="+viewport.VerticalScroll.Visible);
     Check(width.Top==height.Top&&width.Left<height.Left,"paper width and height are side by side");
     Check(Math.Abs(window.Font.SizeInPoints-fontSize)<.1f,"sheet fixture uses the requested text size: "+
      window.Font.SizeInPoints+" expected "+fontSize+" (editor "+main.Font.SizeInPoints+")");
     width.Select();
     Check(window.ActiveControl==width&&(bool)Call(width,"ProcessDialogKey",Keys.Tab)&&window.ActiveControl==height,
      "Tab follows the paired paper fields");
     enabled.Checked=true;Application.DoEvents();
     Check(grid.Visible&&!viewport.HorizontalScroll.Visible,"active grid wraps inside the viewport");
     if(!apply)Check(!viewport.VerticalScroll.Visible,"normal complete layout fits at its default size: "+
      viewport.ClientSize+" / "+viewport.DisplayRectangle+" / "+grid.Bounds);
     else Check(viewport.VerticalScroll.Visible,"minimal window scrolls only when the expanded fields overflow");
     var commit=(Control)window.AcceptButton;var cancel=(Control)window.CancelButton;
     bool InWindow(Control control)=>window.RectangleToScreen(window.ClientRectangle).Contains(control.RectangleToScreen(control.ClientRectangle));
     Check(InWindow(commit)&&InWindow(cancel)&&!viewport.Contains(commit)&&!viewport.Contains(cancel),"sheet actions stay visible outside the content scroll area");
     right.Value=13;
     enabled.Checked=false;Application.DoEvents();
     enabled.Checked=true;Application.DoEvents();
     Check(right.Value==13,"hidden multi-label fields retain values after toggling the grid");
     if(apply){
      using var image=new Bitmap(window.Width,window.Height);
      window.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(dir,"sheet-compact-200.png"));
     }
     Check((bool)Call(window,"ProcessDialogKey",apply?Keys.Enter:Keys.Escape),"default sheet action is available from the keyboard");
    }catch(Exception ex){error=ex;window.DialogResult=DialogResult.Cancel;}
   };
   timer.Start();Call(main,"EditSheet");timer.Stop();
   if(error!=null)throw error;
   Check(seen,"sheet dialog opened for the layout test");
   if(!apply)Check(!ActiveLabel(main).Layout.Enabled&&ActiveLabel(main).Layout.Right==10,"Escape discards the edited sheet values");
  }
 }
 static void VisitLibraryDialog(MainForm owner,Action open,Action<Form> inspect,Form parent=null){
  Exception error=null;
  bool seen=false;
  using var timer=new Timer{Interval=45};
  timer.Tick+=delegate{
   var window=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f!=owner&&f!=parent&&f.Visible);
   if(window==null)return;
   timer.Stop();seen=true;
   try{window.Location=new Point(-20000,-20000);inspect(window);}
   catch(Exception ex){error=ex;}
   finally{window.Close();}
  };
  timer.Start();open();
  if(error!=null)throw error;
  Check(seen,"dialog opened");
 }
 static void WaitForView(Func<bool> ready,string message){
  var until=DateTime.UtcNow.AddSeconds(12);
  while(!ready()&&DateTime.UtcNow<until){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  Check(ready(),message);
 }
 static void LibraryWorkspace(){
  string path=Path.Combine(dir,"gallery.xml");
  T Find<T>(Control parent,string name) where T:Control=>(T)parent.Controls.Find(name,true).Single();
  bool Press(Control control,Keys key)=>(bool)Call(control,"ProcessCmdKey",new Message(),key);
  void Scale(Form dialog,float points){
   void Apply(Control c){
    c.Font=UiFonts.Get(points);
    foreach(Control child in c.Controls)Apply(child);
   }
   Apply(dialog);dialog.PerformLayout();Application.DoEvents();
  }
  void Fits(Form dialog,Control c){
   Check(c.Visible&&dialog.ClientRectangle.Contains(dialog.RectangleToClient(c.Parent.RectangleToScreen(c.Bounds)))&&
    c.Parent.ClientRectangle.Contains(c.Bounds),c.Name+" visible: "+c.Bounds+" in "+c.Parent.ClientRectangle);
  }
  void Snap(Form window,string name){
   using var image=new Bitmap(window.Width,window.Height);
   window.DrawToBitmap(image,new Rectangle(Point.Empty,window.Size));
   image.Save(Path.Combine(dir,name+".png"));
  }
  using(var owner=CreateEditor(path)){
   owner.Show();
   var store=Field<WorkspaceStore>(owner,"workspace");
   string folder=store.TemplatesPath;
   string target=Path.Combine(folder,"Žltá etiketa.ean.xml");
   Engine.Save(target,LabelSettings.Default());
   for(int i=1;i<=16;i++)Engine.Save(Path.Combine(folder,"Etiketa "+i.ToString("00")+".ean.xml"),LabelSettings.Default());
   File.WriteAllText(Path.Combine(folder,"Broken.ean.xml"),"invalid");
   store.Remember(WriteProject("long-name-project","Project",80,40,5));
   VisitLibraryDialog(owner,()=>Call(owner,"ShowLibrary"),dialog=>{
    var search=Find<TextBox>(dialog,"templateSearch");
    var list=Find<ListView>(dialog,"templateLibraryList");
    var tabs=Find<ModernTabs>(dialog,"templateLibraryTabs");
    var quick=Find<Button>(dialog,"openTemplateQuickPrint");
    Check(search.Focused&&!quick.Enabled,"starts at search without an implicit selection");
    WaitForView(()=>list.Items[0].ToolTipText.Length>0&&list.Items[1].ToolTipText.Contains(" mm"),"bad template does not block the next preview");
    Check(!list.Items[^1].ToolTipText.Contains(" mm"),"offscreen thumbnail is deferred");
    Snap(dialog,"library-gallery");
    search.Text="zlta";
    Check(list.Items.Count==1&&(string)list.Items[0].Tag==target,"case and diacritics are ignored");
    WaitForView(()=>list.Items[0].ToolTipText.Contains("60 × 45 mm"),"dimensions appear after loading the filtered result");
    Check(Press(search,Keys.Down)&&list.Focused&&quick.Enabled,"Down selects a template");
    Check(Press(list,Keys.Control|Keys.D),"keyboard pins selected template");
    Check(Press(list,Keys.Control|Keys.F)&&search.Focused,"Ctrl+F focuses search");
    Check(Press(search,Keys.Escape)&&search.Text==""&&(string)list.Items[0].Tag==target,"Escape resets filtering with favorites first");
    Check(Press(search,Keys.Control|Keys.L),"Ctrl+L switches to compact list");
    foreach(var size in new[]{new Size(1024,640),dialog.MinimumSize})
    foreach(float font in new[]{10.5f,15.75f,21f}){
     dialog.Size=size;
     Scale(dialog,font);Fits(dialog,search);Fits(dialog,quick);Fits(dialog,list);
     Fits(dialog,Find<Button>(dialog,"libraryView"));Fits(dialog,Find<Button>(dialog,"pinTemplate"));
     foreach(Control action in quick.Parent.Controls)Fits(dialog,action);
     Check(list.ClientRectangle.Contains(list.Items[0].Bounds)&&
      list.Items[1].Bounds.Top>list.Items[0].Bounds.Top,"single column compact view at "+font);
    }
    Snap(dialog,"library-list-200");
    search.Text="not-a-template";
    Check(list.Items.Count==0&&!quick.Enabled&&Find<Label>(dialog,"libraryEmpty").Visible,"filtered empty state clears selection");
    search.Text="";
    Check(Press(tabs,Keys.Control|Keys.PageDown)&&tabs.SelectedIndex==1,"keyboard opens recent projects");
    var recent=Find<ListBox>(dialog,"recentProjects");
    Check(!recent.HorizontalScrollbar&&recent.Items.Count==1&&recent.ItemHeight>=recent.Font.Height*2,"recent rows fit two lines without horizontal scrolling");
    WaitForView(()=>Field<System.Collections.Generic.Dictionary<string,string>>(recent,"modified")
     .Values.Any(date=>!string.IsNullOrEmpty(date)),"recent date appears without blocking the dialog");
    Fits(dialog,Find<Button>(dialog,"openRecent"));
    Snap(dialog,"recent-200");
   });
   owner.Close();
  }
  using var next=CreateEditor(path);
  next.Show();
  VisitLibraryDialog(next,()=>Call(next,"ShowLibrary"),dialog=>{
   var list=Find<ListView>(dialog,"templateLibraryList");
   Check(Path.GetFileName((string)list.Items[0].Tag)=="Žltá etiketa.ean.xml","pin survives restart");
   Check(list.Items[1].Bounds.Top>list.Items[0].Bounds.Top,"compact view survives restart");
   var search=Find<TextBox>(dialog,"templateSearch");
   Press(search,Keys.Down);
   Press(list,Keys.Control|Keys.D);
   Check(Path.GetFileName((string)list.Items[0].Tag)=="Broken.ean.xml","unpin restores name order");
   Find<Button>(dialog,"libraryView").PerformClick();
   dialog.Size=dialog.MinimumSize;Scale(dialog,21f);
   Check(list.Items[^1].Selected&&list.ClientRectangle.Contains(list.Items[^1].Bounds),"selected card stays visible after unpin and resize");
   list.Items[0].EnsureVisible();
   list.Refresh();
   Check(list.ClientRectangle.Contains(list.Items[0].Bounds),"whole gallery row "+list.Items[0].Bounds+" in "+list.ClientRectangle);
   list.Items[^1].EnsureVisible();
   list.Refresh();
   WaitForView(()=>list.Items[^1].ToolTipText.Contains(" mm"),"last template loads after scrolling");
   Check(list.ClientRectangle.Contains(list.Items[^1].Bounds),"whole last card "+list.Items[^1].Bounds+" in "+list.ClientRectangle);
   Snap(dialog,"library-gallery-200");
   Press(list,Keys.Control|Keys.F);
   search.Text="zlta";
   VisitLibraryDialog(next,()=>Press(search,Keys.Enter),quick=>{
    Check(Find<TextBox>(quick,"quickPrintQuantity").Enabled,"Enter opens quick fill without starting a print job");
   },dialog);
  });
  var template=LabelSettings.Default();
  var required=new TemplateInput{Name="Kód zákazníka",Required=true};
  var optional=new TemplateInput{Name="Poznámka",DefaultValue="000123"};
  template.Inputs.Add(required);template.Inputs.Add(optional);
  template.QuickPrintFields.Add(0);
  VisitLibraryDialog(next,()=>Call(next,"ShowQuickPrint",next,template),dialog=>{
   var qty=Find<TextBox>(dialog,"quickPrintQuantity");
   var first=Find<TextBox>(dialog,"quickPrintInput"+required.Id);
   var extra=Find<TextBox>(dialog,"quickPrintInput"+optional.Id);
   var more=Find<Button>(dialog,"quickPrintOptional");
   var proceed=Find<Button>(dialog,"quickPrintContinue");
   var viewport=Find<Panel>(dialog,"quickPrintFields");
   var picture=Find<PictureBox>(dialog,"quickPrintPreview");
   Check(!viewport.Contains(qty)&&first.Visible&&first.AccessibleName.Contains(Loc.T("Povinné"))&&!extra.Visible,
    "only optional inputs collapse and count is always outside the scroller");
   WaitForView(()=>Find<Label>(dialog,"quickPrintInputError"+required.Id).Visible,"inline required validation");
   Check(!proceed.Enabled,"invalid data prevents printing");
   first.Text="00042";
   WaitForView(()=>proceed.Enabled&&picture.Image!=null,"required value enables preview");
   Snap(dialog,"quick-fill");
   foreach(var windowSize in new[]{new Size(1024,640),dialog.MinimumSize})
   foreach(float size in new[]{10.5f,15.75f,21f}){
    dialog.Size=windowSize;
    Scale(dialog,size);Fits(dialog,qty);Fits(dialog,proceed);Fits(dialog,picture);
    Fits(dialog,(Control)dialog.CancelButton);
    Check(!viewport.HorizontalScroll.Visible&&picture.Width>150&&picture.Height>100,"usable preview at "+size);
   }
   more.Focus();Check(Press(more,Keys.Right)&&extra.Visible&&extra.Text=="000123","keyboard expands optional inputs without losing zeros");
   extra.Text="000456";extra.Focus();Application.DoEvents();
   Fits(dialog,qty);Fits(dialog,proceed);
   more.Focus();Press(more,Keys.Left);Press(more,Keys.Right);
   Check(extra.Text=="000456","optional values survive collapse");
   qty.Text="0";Application.DoEvents();
   Check(!proceed.Enabled,"invalid quantity blocks output");
   var message=Find<Label>(dialog,"quickPrintQuantityError");
   Fits(dialog,message);Fits(dialog,qty);Fits(dialog,proceed);
   Check(TextRenderer.MeasureText(message.Text,message.Font).Width<=message.Width,"quantity error fits at 200 percent");
   Check(!qty.Bounds.IntersectsWith(proceed.Bounds),"count and primary action stay separate");
   Snap(dialog,"quick-fill-200");
   qty.Text="23";WaitForView(()=>proceed.Enabled,"valid count restores output");
   qty.Focus();
   Check(dialog.SelectNextControl(qty,true,true,true,true)&&proceed.Focused,"Tab reaches the primary action from the count");
   Check(first.Text=="00042","unchanged input including leading zeros");
  });
  next.Close();
 }
 static void LibraryOpenTime(){
  string report=Path.Combine(dir,"library-open.csv");
  File.WriteAllText(report,"Templates,Run,FirstPaintMs,FirstPreviewMs"+Environment.NewLine);
  using var main=CreateEditor(Path.Combine(dir,"library-timing.xml"));
  main.Show();
  var store=Field<WorkspaceStore>(main,"workspace");
  var sample=LabelSettings.Default();
  int created=0;
  foreach(int size in new[]{1,100,500}){
   while(created<size){
    string name="Etiketa "+(++created).ToString("000");
    sample.Texts[0].Text=name;
    Engine.Save(Path.Combine(store.TemplatesPath,name+".ean.xml"),sample);
   }
   for(int run=1;run<=(size==1?1:3);run++){
    var watch=new System.Diagnostics.Stopwatch();
    long painted=-1,ready=-1;
    using var timer=new Timer{Interval=10};
    timer.Tick+=delegate{
     var window=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f!=main&&f.Visible);
     if(window==null)return;
     var list=window.Controls.Find("templateLibraryList",true).FirstOrDefault() as ListView;
     if(list==null||watch.ElapsedMilliseconds>45000){window.Close();return;}
     if(list.Items.Count!=size)return;
     if(painted<0){
      window.Refresh();
      painted=watch.ElapsedMilliseconds;
     }
     if(list.Items[0].ImageIndex<0&&!list.Items[0].ToolTipText.Contains(" mm"))return;
     window.Refresh();
     ready=watch.ElapsedMilliseconds;
     timer.Stop();
     window.Close();
    };
    timer.Start();
    watch.Start();
    Call(main,"ShowLibrary");
    timer.Stop();
    Check(painted>=0&&ready>=painted,"library displays all "+size+" names and renders the first preview");
    File.AppendAllText(report,$"{size},{run},{painted},{ready}"+Environment.NewLine);
   }
  }
  main.Close();
 }
 static void CanvasTypography(){
  using var main=CreateEditor(Path.Combine(dir,"canvas-text.xml"));
  main.Size=new Size(1024,640);
  main.Show();
  main.Hide();
  main.Show();
  Application.DoEvents();
  var preview=Field<PreviewPanel>(main,"preview");
  T Get<T>(Control parent,string name) where T:Control=>(T)parent.Controls.Find(name,true).Single();
  RichTextBox Edit()=>Field<RichTextBox>(main,"inlineText");
  Control Bar()=>Field<Control>(main,"inlineTools");
  void Press(Control control,Keys key){
   Check((bool)Call(control,"ProcessCmdKey",new Message(),key),"keyboard "+key);
   Application.DoEvents();
  }
  void Start(){
   Call(main,"BeginInlineText",0);
   string before=$"focus={Edit()?.Focused} canFocus={Edit()?.CanFocus} bounds={Edit()?.Bounds} visible={Bar()?.Visible} active={main.ActiveControl?.GetType()} main={main.ContainsFocus}";
   Application.DoEvents();
   Check(Edit()?.Focused==true&&Bar()?.Visible==true,$"inline editor with context tools {before} then focus={Edit()?.Focused} visible={Bar()?.Visible} active={main.ActiveControl?.Name} area={preview.ClientSize}");
  }
  void Capture(Control view,string name){
   using var image=new Bitmap(view.Width,view.Height);
   view.DrawToBitmap(image,new Rectangle(Point.Empty,view.Size));
   image.Save(Path.Combine(dir,name+".png"));
  }
  void InCanvas(){
   Check(preview.ClientRectangle.Contains(Bar().Bounds)&&preview.ClientRectangle.Contains(Edit().Bounds),
    $"controls inside canvas {preview.ClientSize} {Bar().Bounds} {Edit().Bounds}");
   Check(!Bar().Bounds.IntersectsWith(Edit().Bounds),"toolbar stays outside the editable area");
   foreach(Control field in Bar().Controls)if(field.Visible)
    Check(Bar().ClientRectangle.Contains(field.Bounds)&&field.Width>0&&field.Height>=field.Font.Height,
     $"visible toolbar action {field.Name} {field.Bounds} on {Bar().ClientSize} at {field.Font.Height}");
  }
  var original=new LabelSettings{Width=80,Height=40,HideBarcode=true};
  original.Texts.Add(new TextItem{X=4,Y=3,Width=66,Height=20,Text="Žltý\r\nčaj 001",FontName="Arial",Size=14});
  Call(main,"Apply",original);
  Call(main,"ResetHistory",true);
  string baseline=ProjectXml.Encode(ActiveLabel(main));
  Start();
  InCanvas();
  Edit().Select(5,3);
  Press(Edit(),Keys.Control|Keys.I);
  Check(StyledText.At(ActiveLabel(main).Texts[0],6)==TextEmphasis.Italic,"CRLF emphasis maps to original character");
  Check(Edit().SelectionStart==5&&Edit().SelectionLength==3&&Edit().SelectionFont.Italic,"italic painted at selection");
  Press(Edit(),Keys.Tab);
  Check(Bar().ContainsFocus&&Edit().SelectionLength==3,"Tab enters the toolbar without losing selection");
  Press(main,Keys.Shift|Keys.Tab);
  Check(Edit().Focused,"Shift Tab returns to canvas");
  Press(Edit(),Keys.Escape);
  Check(Edit()==null&&Bar()==null&&ProjectXml.Encode(ActiveLabel(main))==baseline,"Escape restores full original");
  Start();
  Edit().SelectAll();
  Edit().SelectedText="001";
  Press(Edit(),Keys.Shift|Keys.Enter);
  Edit().SelectedText="Čaj";
  Check(Edit().Lines.Length==2&&Edit().Lines[1]=="Čaj","Shift+Enter inserts a break without closing");
  Press(Edit(),Keys.Escape);
  Start();
  Edit().Text="Čokoláda 007";
  Edit().Select(0,8);
  Press(Edit(),Keys.Control|Keys.B);
  Press(Edit(),Keys.Control|Keys.I);
  Check(Edit().SelectionFont.Bold&&Edit().SelectionFont.Italic,"bold and italic visible while writing");
  Press(Edit(),Keys.Control|Keys.Z);
  Check(Edit().SelectionFont.Bold&&!Edit().SelectionFont.Italic,"undo inline italic without reverting bold");
  Press(Edit(),Keys.Control|Keys.Y);
  Check(Edit().SelectionFont.Bold&&Edit().SelectionFont.Italic,"redo restores italic");
  Capture(preview,"inline-text");
  string family="Courier New";
  void Pick(bool apply,bool inline){
   bool seen=false;
   Exception failure=null;
   using var timer=new Timer{Interval=80};
   timer.Tick+=delegate{
    var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="fontPicker");
    if(dialog==null)return;
    timer.Stop();
    seen=true;
    try{
     dialog.Location=new Point(-20000,-20000);
     dialog.Size=dialog.MinimumSize;
     void Enlarge(Control control){
      control.Font=UiFonts.Get(21);
      foreach(Control child in control.Controls)Enlarge(child);
     }
     Enlarge(dialog);
     foreach(string name in new[]{"fontAll","fontFavorites","fontRecent","fontCancel","fontApply"}){
      var button=Get<ModernButton>(dialog,name);
      bool icon=(bool)typeof(ModernButton).GetProperty("IconOnly",flags).GetValue(button);
      int required=icon?button.Font.Height+8:(int)typeof(ModernButton).GetProperty("CaptionWidth",flags).GetValue(button);
      Check(button.Width>=required&&button.Height>=button.Font.Height+8,"200% font picker caption "+name+" "+button.Size+" needs "+required);
     }
     var search=Get<TextBox>(dialog,"fontSearch");
     var list=Get<ListBox>(dialog,"fontFamilies");
     var view=Get<PictureBox>(dialog,"fontPreview");
     search.Text="unavailable font 56387";
     Check(list.Items.Count==0&&view.Image==null&&!((Button)dialog.AcceptButton).Enabled,"no stale font preview");
     search.Text="courier new";
     Check(list.Items.Count>0&&list.SelectedItem.ToString()==family,"search installed fonts");
     if(apply){
      Get<Button>(dialog,"fontPin").PerformClick();
      Get<Button>(dialog,"fontFavorites").PerformClick();
      Check(list.Items.Count==1&&list.SelectedItem.ToString()==family,"favorite filter");
     }else{
      search.Text="";
      Get<Button>(dialog,"fontRecent").PerformClick();
      Check(list.Items.Count==1&&list.SelectedItem.ToString()==family,"recent font after commit");
     }
     var watch=System.Diagnostics.Stopwatch.StartNew();
     while(view.Image==null&&watch.ElapsedMilliseconds<8000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
     Check(view.Image!=null,"live font preview "+Get<Label>(dialog,"fontReport").Text);
     Check(ActiveLabel(main).Texts[0].FontName==(apply?"Arial":family),"font preview isolated");
     foreach(string control in new[]{"fontSearch","fontApply","fontCancel","fontPreview","fontFamilies","fontPin"}){
      var item=Get<Control>(dialog,control);
      Check(item.Visible&&dialog.ClientRectangle.Contains(dialog.RectangleToClient(item.RectangleToScreen(item.ClientRectangle))),
       "font picker 200% "+control);
     }
     Capture(dialog,"font-picker-200");
     if(!apply){Get<Button>(dialog,"fontAll").PerformClick();search.Text="Arial";}
     ((Button)(apply?dialog.AcceptButton:dialog.CancelButton)).PerformClick();
    }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
   };
   timer.Start();
   if(inline)Press(Edit(),Keys.Control|Keys.Shift|Keys.F);
   else Field<Button>(main,"inspectFont").PerformClick();
   if(failure!=null)throw failure;
   Check(seen,"font picker opened");
  }
  Pick(true,true);
  Check(Edit().Focused&&Edit().SelectionLength==8&&ActiveLabel(main).Texts[0].FontName==family,"font applied without losing edit");
  Get<NumericUpDown>(Bar(),"inlineSize").Value=13;
  Press(Edit(),Keys.Enter);
  var saved=ActiveLabel(main);
  Check(saved.Texts[0].FontName==family&&saved.Texts[0].Size==13&&saved.Texts[0].Styles.Count==1,"session commit");
  Call(main,"StepHistory",false);
  Check(ProjectXml.Encode(ActiveLabel(main))==baseline,"text and formatting undo as one change");
  Call(main,"StepHistory",true);
  Check(ActiveLabel(main).Texts[0].Text=="Čokoláda 007","redo session");
  preview.SelectElement(0);
  Pick(false,false);
  Check(ProjectXml.Encode(saved)==ProjectXml.Encode(ActiveLabel(main)),"cancel from properties keeps document");
  CheckPrint(main,"Čokoláda 007",80,10,26);
  foreach(var format in new[]{"pdf","svg","zpl","docx"})
   ExportProject(main,format,Path.Combine(dir,"inline."+format));
  string file=Path.Combine(dir,"edited.ean.xml");
  Engine.Save(file,saved);
  var reloaded=Engine.Load(file).Texts[0];
  Check(StyledText.At(reloaded,0)==(TextEmphasis.Bold|TextEmphasis.Italic)&&StyledText.At(reloaded,9)==0,
   "emphasis survives project persistence");
  var fixedText=saved.Texts[0];
  fixedText.Width=32;fixedText.Height=6;fixedText.Size=24;
  fixedText.Text="Chocolate";
  fixedText.Styles.Clear();
  fixedText.Y=32;
  Call(main,"Apply",saved);
  Start();
  InCanvas();
  Check(Get<Label>(Bar(),"inlineStatus").Text.Contains(Loc.T("Text sa nezmestí do poľa")),"live overflow");
  main.Size=new Size(1500,900);
  Application.DoEvents();
  var fitButton=Get<Button>(Bar(),"inlineFit");
  Check(fitButton.Visible,"one-click fitting on a large canvas");
  fitButton.PerformClick();
  Application.DoEvents();
  Check(Edit()!=null&&ActiveLabel(main).Texts[0].MinimumFitSize==6&&Get<Label>(Bar(),"inlineStatus").Text.Contains("→"),
   "fit shows resolved size");
  Press(Edit(),Keys.Escape);
  Check(ActiveLabel(main).Texts[0].MinimumFitSize==0,"cancel restores fitting");
  fixedText.Y=3;
  Call(main,"Apply",saved);
  Start();
  Get<Button>(Bar(),"inlineGrow").PerformClick();
  Check(ActiveLabel(main).Texts[0].Height>6,"grow frame without altering point size");
  Press(Edit(),Keys.Enter);
  main.Size=main.MinimumSize;
  main.Font=UiFonts.Get(21);
  Application.DoEvents();
  Start();
  InCanvas();
  var end=Edit().GetPositionFromCharIndex(Edit().TextLength-1);
  Check(Edit().GetPositionFromCharIndex(0).Y>=0&&end.Y<Edit().ClientSize.Height,
   "short text remains visible from the first to last line at 200%");
  Capture(preview,"inline-text-200");
  Press(Edit(),Keys.Escape);
  Check(FontPortability.CharacterWarning(new TextItem{FontName="Arial",Text="a\u0378"})?.Contains("U+0378")==true,
   "font chooser reports unavailable Unicode characters");
  main.Hide();
 }
 [STAThread]static void Main(string[] args){dir=args[0];Directory.CreateDirectory(dir);try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);CanvasTypography();ManageProjectTabs();LibraryOpenTime();LibraryWorkspace();CompactSheetSettings();FontPortabilityEditor();TwoColumnTable();ArtworkColors();PrintStation();CutContourEditor();ProjectTabs();ProjectTabRecovery();SharedProjectSheet();using(var main=new MainForm(Path.Combine(dir,"prefs.xml"))){main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();foreach(string lang in Loc.Codes){Loc.Language=lang;Call(main,"ApplyTheme");foreach(string method in new[]{"ShowBatch","EditVariables","EditSheet","ShowLibrary","RecoveryPreferences","ShowArrange","ShowApplicationManagement"})Dialog(main,method,lang+"-"+method);}
 Loc.Language="sk";Call(main,"ToggleTheme");Dialog(main,"ShowBatch","light-batch");Dialog(main,"EditSheet","light-sheet");var bad=LabelSettings.Default();bad.Ean="invalid";Call(main,"Apply",bad);var preview=Field<PreviewPanel>(main,"preview");Check(preview.Settings!=null,"invalid barcode still editable");Check(preview.Scene.Shapes.Count>0,"valid text still visible");Check(preview.ProblemElements.Contains(-1),"invalid barcode highlighted");preview.SelectElement(-1);Check(preview.Element(-1)!=null,"invalid code has editable geometry");Check(!Field<Button>(main,"pdf").Enabled,"invalid barcode blocks export");Call(main,"Apply",LabelSettings.Default());main.Close();}
 File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" project tab, recovery, output and dialog continuity checks. Real monitor DPI remains manual.");}catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
}
