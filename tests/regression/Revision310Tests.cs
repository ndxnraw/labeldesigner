using System;using System.IO;using System.IO.Compression;using System.Collections.Generic;using System.Drawing;using System.Drawing.Imaging;using System.Reflection;using System.Windows.Forms;using EanEtikety;
class Revision310Tests {
 static int count;static string dir;static void Check(bool ok,string message){count++;if(!ok)throw new Exception(message);}static void Reject(Action action,string message){bool rejected=false;try{action();}catch{rejected=true;}Check(rejected,message);}
 static readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,flags).Invoke(o,args);}static T Field<T>(object o,string n){return (T)o.GetType().GetField(n,flags).GetValue(o);}
 static void RecoveryError(string error){throw new Exception(error);}
 static void LegacyRecovery(LabelSettings label){
  string preferences=Path.Combine(dir,"recovery-prefs");
  string legacyPath;
  using(var writer=new WorkspaceStore(preferences)){
   writer.SaveRecovery(label,null);
   using var live=new WorkspaceStore(preferences);
   live.Recoverable((path,document)=>Check(false,"active legacy recovery is protected by its lease"),RecoveryError);
   legacyPath=Directory.GetFiles(writer.DirectoryPath,"*.recovery.xml")[0];
  }
  File.WriteAllText(legacyPath+".lock","");
  using var reader=new WorkspaceStore(preferences);
  int found=0;
  reader.Recoverable((path,document)=>{
   found++;
   Check(document.OriginalPath==null&&document.Title==null&&document.Label.Texts[0].Text==label.Texts[0].Text,
         "legacy recovery retains content and defaults the optional title");
   File.Delete(path);
  },RecoveryError);
  Check(found==1&&!File.Exists(legacyPath+".lock"),"legacy crash recovery is discovered and releases its stale lock");
 }
 static void ProjectRecoveryDrafts(){
  string preferences=Path.Combine(dir,"project-recovery-prefs");
  using var store=new WorkspaceStore(preferences);
  using var reader=new WorkspaceStore(preferences);
  using var first=store.CreateRecovery();
  using var second=store.CreateRecovery();
  var firstLabel=LabelSettings.Default();
  firstLabel.Texts[0].Text="First draft";
  var secondLabel=LabelSettings.Default();
  secondLabel.Texts[0].Text="Second draft";
  string original=Path.Combine(dir,"source.ean.xml");
  first.Save(firstLabel,original);
  second.Save(secondLabel,null,"Import – žltý");
  var invalid=ProjectXml.Clone(firstLabel);
  invalid.Width=double.NaN;
  Reject(()=>first.Save(invalid,original),"an invalid draft cannot replace the last recovery");
  using(var discarded=store.CreateRecovery()){
   discarded.Save(secondLabel,null);
   discarded.Clean();
  }
  reader.Recoverable((path,document)=>Check(false,"both live project drafts remain leased"),RecoveryError);

  first.Dispose();
  int released=0;
  reader.Recoverable((path,document)=>{
   released++;
   Check(document.OriginalPath==original&&document.Label.Texts[0].Text=="First draft","releasing one lease preserves its prior valid snapshot");
   store.Recoverable((nestedPath,nestedDocument)=>Check(false,"a recovery is leased during its callback"),RecoveryError);
  },RecoveryError);
  Check(released==1,"releasing one project leaves the other project's lease held");

  second.Dispose();
  var drafts=new Dictionary<string,RecoveryDocument>();
  reader.Recoverable((path,document)=>drafts.Add(path,document),RecoveryError);
  Check(drafts.Count==2,"both project drafts survive cleaning a third draft");
  var imported=new List<RecoveryDocument>(drafts.Values).Find(document=>document.OriginalPath==null);
  Check(imported!=null&&imported.Label.Texts[0].Text=="Second draft"&&imported.Title=="Import – žltý",
        "imported draft retains its own title, content and unnamed path");
  WorkspaceRecovery retained=null;
  reader.RecoverProjects((recovery,document)=>{
   if(document.OriginalPath!=original)return false;
   retained=recovery;
   return true;
  },RecoveryError);
  released=0;
  store.Recoverable((path,document)=>{
   released++;
   Check(document.OriginalPath==null,"the recovered tab holds the original lease");
  },RecoveryError);
  Check(retained!=null&&released==1,"only the unrestored draft is discoverable in a second store");
  retained.Save(firstLabel,original);
  Check(Directory.GetFiles(store.DirectoryPath,"*.recovery.xml").Length==2,"saving a restored tab keeps the same draft file");
  retained.Dispose();
  foreach(string path in drafts.Keys)File.Delete(path);
  reader.Dispose();
  store.Dispose();
  Check(Directory.GetFiles(store.DirectoryPath,"*.recovery.xml.lock").Length==0,"released recovery leases leave no lock files");
 }
 static void RecoveryRetriesFailedRestore(){
  using var store=new WorkspaceStore(Path.Combine(dir,"recovery-retry-prefs"));
  using(var recovery=store.CreateRecovery())recovery.Save(LabelSettings.Default(),null);
  string broken=Path.Combine(store.DirectoryPath,"broken.recovery.xml");
  File.WriteAllText(broken,"<invalid/>");
  var errors=new List<string>();
  store.Recoverable((path,document)=>{throw new IOException("Cannot save replacement draft.");},errors.Add);
  Check(errors.Exists(error=>error.StartsWith("broken.recovery.xml: ",StringComparison.Ordinal)),
        "invalid draft reported without blocking other drafts");
  Check(errors.Exists(error=>error.Contains("Cannot save replacement draft.",StringComparison.Ordinal)),
        "restore reports a failed replacement write");
  int recovered=0;
  File.Delete(broken);
  store.Recoverable((path,document)=>{recovered++;File.Delete(path);},RecoveryError);
  Check(recovered==1,"failed restore keeps its original draft available for retry");
 }
 static void PrintStationPins(){
  using var store=new WorkspaceStore(Path.Combine(dir,"station-prefs"));
  var settings=typeof(MainForm).Assembly.GetType("EanEtikety.PrintStationSettings",true);
  const BindingFlags methods=BindingFlags.Static|BindingFlags.NonPublic;
  var read=settings.GetMethod("Load",methods);
  var write=settings.GetMethod("Save",methods);
  List<PrintStationPin> Load()=>(List<PrintStationPin>)read.Invoke(null,new object[]{store.DirectoryPath});
  void Save(params PrintStationPin[] pins)=>write.Invoke(null,new object[]{store.DirectoryPath,pins});
  var first=new PrintStationPin{Template="Žltý čaj",Printer="Zebra A",MediaProfile="Úzky"};
  var second=new PrintStationPin{Template="Zelený čaj",Printer="Zebra B",MediaProfile="Úzky"};
  string template=Path.Combine(store.TemplatesPath,first.Template+".ean.xml");
  Engine.Save(template,LabelSettings.Default());
  string original=File.ReadAllText(template);
  Check(Load().Count==0,"a workspace without print-station settings has no pins");
  Save(first,second);
  var pins=Load();
  Check(pins.Count==2&&pins[0].Template==first.Template&&pins[0].Printer==first.Printer&&
        pins[1].Printer==second.Printer&&pins[1].MediaProfile==second.MediaProfile,
        "station pins preserve Unicode names, order and the full printer/profile identity");
  first.MediaProfile="Široký";
  Save(first,second);
  Check(Load()[0].MediaProfile=="Široký"&&File.ReadAllText(template)==original,
        "replacing a station pin updates the separate settings and preserves template bytes");
  Reject(()=>Save(first,new PrintStationPin{Template="ŽLTÝ ČAJ",Printer="Zebra B",MediaProfile="Úzky"}),
         "the same template cannot be pinned twice under a differently cased name");
  Reject(()=>Save(new PrintStationPin{Template="..\\cudzí",Printer="Zebra B",MediaProfile="Úzky"}),
         "a pin cannot refer to a path outside the template library");
  Reject(()=>Save(new PrintStationPin{Template=first.Template,Printer="Zebra A"}),
         "a pin requires a profile on its printer");
  Check(Load()[0].MediaProfile=="Široký","invalid pins cannot replace the last valid configuration");
  Save();
  Check(Load().Count==0&&File.ReadAllText(template)==original,
        "unpinning leaves original library templates available");
 }
 static void PrintStationSetup(MainForm editor){
  var store=Field<WorkspaceStore>(editor,"workspace");
  string template=Path.Combine(store.TemplatesPath,"Warehouse.ean.xml");
  Engine.Save(template,LabelSettings.Default());
  var profiles=new PrinterProfileStore(Path.Combine(store.DirectoryPath,"printers.xml"));
  foreach(string printer in new[]{"Zebra A","Zebra B"})
   profiles.Save(new PrinterProfile{Printer=printer,Name="Stock",Width=236,Height=177});
  string stationFile=Path.Combine(store.DirectoryPath,"print-station.xml");
  void Setup(Action<Form> configure){
   Exception failure=null;
   bool opened=false;
   using var timer=new System.Windows.Forms.Timer{Interval=120};
   timer.Tick+=delegate{
    foreach(Form window in Application.OpenForms){
     if(window==editor||!window.Visible)continue;
     timer.Stop();
     try{
      Check(window.Name=="printStationSetup","print station setup opens from the editor");
      opened=true;
      configure(window);
     }catch(Exception error){failure=error;}
     finally{window.Close();}
     break;
    }
   };
   timer.Start();
   Call(editor,"ConfigurePrintStation");
   if(failure!=null)throw failure;
   Check(opened,"print station setup was displayed");
  }
  Setup(window=>{
   var profile=(ComboBox)window.Controls.Find("printStationSetupProfile",true)[0];
   Check(profile.Items.Count==2&&profile.Items[1].ToString()=="Zebra B · Stock",
         "profiles of the same name are distinguished by printer");
   profile.SelectedIndex=1;
   ((Button)window.Controls.Find("pinStationTemplate",true)[0]).PerformClick();
   Check(!File.Exists(stationFile),"pinning a template only edits the setup draft");
   ((Button)window.Controls.Find("saveStationSetup",true)[0]).PerformClick();
  });
  string saved=File.ReadAllText(stationFile);
  var selected=ProjectXml.Decode<List<PrintStationPin>>(saved)[0];
  Check(selected.Template=="Warehouse"&&selected.Printer=="Zebra B"&&selected.MediaProfile=="Stock",
        "confirmed setup stores the exact selected template, printer and media");
  Setup(window=>{
   ((Button)window.Controls.Find("unpinStationTemplate",true)[0]).PerformClick();
   ((Button)window.Controls.Find("cancelStationSetup",true)[0]).PerformClick();
  });
  Check(File.ReadAllText(stationFile)==saved&&File.Exists(template),"cancel leaves pins and templates untouched");
  string devices=Path.Combine(store.DirectoryPath,"print-settings.xml");
  var device=new PrintDevicePreference{Printer="Zebra C",Width=500,Height=500,Zpl=true,Dpi=203,Darkness=9.5m};
  ProjectXml.Save(devices,new List<PrintDevicePreference>{device});
  Setup(window=>{
   var picker=(ComboBox)window.Controls.Find("printStationSetupProfile",true)[0];
   int index=picker.FindString("Zebra C");
   Check(index>=0,"a device without saved profiles can be pinned");
   picker.SelectedIndex=index;
   ((Button)window.Controls.Find("pinStationTemplate",true)[0]).PerformClick();
   ((Button)window.Controls.Find("saveStationSetup",true)[0]).PerformClick();
  });
  var pin=ProjectXml.Decode<List<PrintStationPin>>(File.ReadAllText(stationFile))[0];
  Check(pin.Printer==device.Printer&&pin.MediaProfile==null,"station pin does not require a media profile");
  var job=((LabelSettings,PrinterProfile))Call(editor,"LoadPrintStationJob",pin);
  Check(job.Item2.ZebraZpl&&job.Item2.Darkness==9.5m&&job.Item2.ZplDpi==203,"station loads the chosen device settings");
  ProjectXml.Save(devices,new List<PrintDevicePreference>());
  Reject(()=>Call(editor,"LoadPrintStationJob",pin),"a missing pinned device never falls back to another queue");
 }
 static void ProjectSheetPlacement(){
  var format=LabelSettings.Default();
  format.Layout=new SheetLayout{
   Enabled=true,Columns=3,Rows=3,FirstSlot=7,Left=10,Top=9,HorizontalGap=2,VerticalGap=3
  };
  var first=LabelSettings.Default();
  first.Variables.Add(new VariableField{Name="date",Type="Date",Days=3});
  first.Texts[0].Text="{date}";
  var second=LabelSettings.Default();
  second.Texts[0].Text="Second tab";
  var tabs=new[]{new ProjectSheetSource("First",first,2),new ProjectSheetSource("Second",second,1)};
  var instant=new DateTime(2026,12,7);
  int[] free={9,5,2,7};
  var cells=OutputPlan.ProjectSheetCells(format);
  Check(cells.Count==9&&cells[0]==new RectangleF(10,9,60,45)&&
    cells[6]==new RectangleF(10,105,60,45),"project sheet grid measures each cell from physical margins and gaps");
  var plan=OutputPlan.CreateProjectSheet(tabs,format,free,instant);
  second.UsePaper=true;
  second.PageWidth=60;
  Check(OutputPlan.CreateProjectSheet(tabs,format,free,instant).Placements[2].Label.Texts[0].Text=="Second tab"&&
    second.UsePaper&&second.PageWidth==60,"shared stock replaces a tab's unrelated print layout without modifying the project");
  Check(plan.PageCount==1&&plan.RecordCount==2&&plan.Placements.Count==3&&
    plan.Width==210&&plan.Height==297,"mixed labels share one physical sheet");
  Check(plan.Placements[0].Slot==2&&plan.Placements[1].Slot==5&&plan.Placements[2].Slot==7&&
    plan.Placements[0].Record==1&&plan.Placements[1].Record==1&&plan.Placements[2].Record==2,
    "copies fill arbitrary free positions in row-major order and preserve tab order");
  Check(plan.Placements[0].Bounds==cells[1]&&plan.Placements[1].Bounds==cells[4]&&
    plan.Placements[2].Bounds==cells[6],"artwork uses the same slot bounds as the page grid");
  Check(plan.PreparedAt==instant&&plan.Placements[0].Label.Texts[0].Text=="2026-12-10"&&
    plan.Placements[2].Label.Texts[0].Text=="Second tab"&&first.Texts[0].Text=="{date}",
    "the planner freezes values at one time without mutating either open project");
  second.Texts[0].Text="Edited later";
  Check(plan.Placements[2].Label.Texts[0].Text=="Second tab","changing a source after preview does not change the prepared sheet");
  using(var scene=plan.Scene(0)){
   Check(scene.Shapes.Exists(shape=>shape.CanvasClip==cells[1])&&scene.Shapes.Exists(shape=>shape.CanvasClip==cells[6])&&
     !scene.Shapes.Exists(shape=>shape.CanvasClip==cells[0]||shape.CanvasClip==cells[8]),
     "artwork excludes both used and unfilled free positions");
  }
  string path=Path.Combine(dir,"open-project-sheet.pdf");
  SceneOutput.Pdf(path,plan);
  string pdf=File.ReadAllText(path);
  string pageWidth=SceneOutput.F(210*72/25.4),pageHeight=SceneOutput.F(297*72/25.4);
  Check(pdf.Contains("/Count 1")&&pdf.Contains("/MediaBox [0 0 "+pageWidth+" "+pageHeight+"]")&&
    pdf.Contains("q "+SceneOutput.F(72/25.4)+" 0 0 -"+SceneOutput.F(72/25.4)+" 0 "+pageHeight+" cm"),
    "PDF has one A4 page and converts millimetres to points at actual size");
  Check(pdf.Contains("72 9 60 45 re W n")&&pdf.Contains("72 57 60 45 re W n")&&
    pdf.Contains("10 105 60 45 re W n")&&!pdf.Contains("10 9 60 45 re W n")&&
    !pdf.Contains("134 105 60 45 re W n"),"PDF clips artwork to the selected cells and leaves the other positions blank");
  Reject(()=>OutputPlan.CreateProjectSheet(tabs,format,new[]{2,5},instant),"too few free cells cannot spill onto another page");
  Reject(()=>OutputPlan.CreateProjectSheet(tabs,format,new[]{2,5,5,7},instant),"duplicate free positions are rejected");
  Reject(()=>OutputPlan.CreateProjectSheet(tabs,format,new[]{0,5,7},instant),"zero is not a sheet position");
  Reject(()=>OutputPlan.CreateProjectSheet(tabs,format,new[]{5,7,10},instant),"out-of-range sheet position is rejected");
  Reject(()=>OutputPlan.CreateProjectSheet(new[]{tabs[0] with {Quantity=0}},format,free,instant),"zero quantity is rejected");
  Reject(()=>OutputPlan.CreateProjectSheet(Array.Empty<ProjectSheetSource>(),format,free,instant),"at least one tab is required");
  second.Width=61;
  bool namedMismatch=false;
  try{OutputPlan.CreateProjectSheet(tabs,format,free,instant);}
  catch(InvalidDataException error){namedMismatch=error.Message.Contains("Second",StringComparison.Ordinal);}
  Check(namedMismatch,"a differently sized tab is identified before it can be printed");
  format.PageWidth=180;
  Reject(()=>OutputPlan.ProjectSheetCells(format),"a grid wider than its paper is rejected");
 }
 static void CutContours(){
  static bool Near(double a,double b)=>Math.Abs(a-b)<.01;
  static RectangleF Bounds(PointF[] points){
   using var path=new System.Drawing.Drawing2D.GraphicsPath();
   path.AddPolygon(points);
   return path.GetBounds();
  }
  static double Diagonal(PointF[] points,PointF center){
   double maximum=double.NegativeInfinity;
   foreach(var point in points)maximum=Math.Max(maximum,(point.X-center.X+point.Y-center.Y)/Math.Sqrt(2));
   return maximum;
  }
  var shape=new LabelCutContour{Shape=LabelCutShape.Circle,SafeInset=5};
  var label=new LabelSettings{Width=60,Height=40,HideBarcode=true,CutContour=shape};
  Check(Bounds(shape.Outline(label))==new RectangleF(10,0,40,40)&&
    Bounds(shape.Outline(label,true))==new RectangleF(15,5,30,30),"circle is centered on rectangular media and the inset uses millimetres");
  label.Texts.AddRange(new[]{new TextItem{Text="Fits",X=25,Y=15,Width=10,Height=10},
   new TextItem{Text="Outside",X=10,Y=2,Width=3,Height=3},new TextItem{Text="Margin",X=13,Y=18,Width=3,Height=4}});
  string outside=Loc.T("{0} presahuje obrys výseku."),margin=Loc.T("{0} zasahuje do bezpečného odstupu od výseku.");
  bool Kind(LabelIssue issue,string text)=>issue.Message.EndsWith(text[3..],StringComparison.Ordinal);
  var issues=LabelChecks.Inspect(label);
  Check(issues.Exists(issue=>issue.Element==1&&!issue.Blocking&&Kind(issue,outside))&&
    issues.Exists(issue=>issue.Element==2&&!issue.Blocking&&Kind(issue,margin))&&
    !issues.Exists(issue=>issue.Element==0&&(Kind(issue,outside)||Kind(issue,margin))),"circle reports frames outside the cut and inside its safety band separately");
  shape.SafeInset=20;
  Check(shape.Outline(label,true).Length==0&&LabelChecks.Inspect(label).Exists(issue=>!issue.Blocking&&
    issue.Message==Loc.T("Bezpečný odstup zaberá celý výsek.")),"an inset equal to the inradius leaves no safe area");

  var rotated=new LabelSettings{Width=50,Height=50,HideBarcode=true,CutContour=new LabelCutContour{Shape=LabelCutShape.Circle}};
  rotated.Texts.Add(new TextItem{Text="Rotated",X=36,Y=19,Width=12,Height=12});
  Check(!LabelChecks.Inspect(rotated).Exists(issue=>Kind(issue,outside)),"the unrotated frame stays within the circle");
  rotated.Texts[0].Rotation=45;
  Check(LabelChecks.Inspect(rotated).Exists(issue=>issue.Element==0&&Kind(issue,outside)),"rotation is applied before checking frame corners");
  rotated.Texts.Insert(0,new TextItem{Text="Hidden",X=18,Y=18,Width=12,Height=10});
  Elements.Meta(rotated,0).Visibility=new VisibilityRule{Field=1,Mode=VisibilityMode.EqualsValue,Value="Show"};
  Check(LabelChecks.Inspect(rotated).Exists(issue=>issue.Element==1&&
    issue.Message==string.Format(outside,QuickPrint.Name(rotated,1))),"a hidden preceding element does not change the warning's element name");

  var oval=new LabelSettings{Width=80,Height=20,CutContour=new LabelCutContour{Shape=LabelCutShape.Oval,SafeInset=2}};
  // Below the minimum radius of curvature, each shifted tangent touches the inset oval.
  double expected=Math.Sqrt((40*40+10*10)/2d)-2;
  Check(Near(Diagonal(oval.CutContour.Outline(oval,true),new PointF(40,10)),expected),
    "an eccentric oval is inset along physical normals, including on the diagonal");
  oval.CutContour.SafeInset=9.9;
  var narrow=Bounds(oval.CutContour.Outline(oval,true));
  Check(narrow.Width>0&&Near(narrow.Height,.2),"a deep inset retains the small central area of the eccentric oval");
  oval.Width=oval.Height=40.001;
  oval.CutContour.SafeInset=20;
  Check(oval.CutContour.Outline(oval,true).Length>=3,"a tiny valid oval inset remains drawable");
  var rounded=new LabelSettings{Width=60,Height=40,CutContour=new LabelCutContour{
   Shape=LabelCutShape.RoundedRectangle,CornerRadius=12,SafeInset=5}};
  Check(Bounds(rounded.CutContour.Outline(rounded,true))==new RectangleF(5,5,50,30)&&
    Near(Diagonal(rounded.CutContour.Outline(rounded,true),new PointF(30,20)),26/Math.Sqrt(2)+7),
    "rounded rectangle inset moves the straight edges and reduces the corner radius");
  rounded.Width=24;rounded.Height=14;
  Check(Bounds(rounded.CutContour.Outline(rounded))==new RectangleF(0,0,24,14)&&
    Near(Diagonal(rounded.CutContour.Outline(rounded),new PointF(12,7)),5/Math.Sqrt(2)+7),
    "rounded corner radius fits a smaller label");
  var bad=rounded.CutContour.Copy();bad.CornerRadius=double.NaN;
  Reject(bad.Validate,"nonfinite contour geometry is rejected");
  Check(rounded.CutContour.CornerRadius==12,"changing a copy leaves the project geometry intact");

  shape.SafeInset=5;
  var path=Path.Combine(dir,"cut-contour.ean.xml");
  Engine.Save(path,label);
  label=Engine.Load(path);
  Check(label.CutContour.Shape==LabelCutShape.Circle&&label.CutContour.SafeInset==5,"cut contour survives project save and load");
  var unmarked=ProjectXml.Clone(label);unmarked.CutContour=null;
  var stock=new LabelSettings{Width=60,Height=40,PageWidth=210,PageHeight=297,
   Layout=new SheetLayout{Enabled=true,Columns=3,Rows=2,Left=10,Top=15,HorizontalGap=2,VerticalGap=2}};
  var date=new DateTime(2026,12,8);
  var plan=OutputPlan.CreateProjectSheet(new[]{new ProjectSheetSource("Cut label",label,1)},stock,new[]{2},date);
  var plain=OutputPlan.CreateProjectSheet(new[]{new ProjectSheetSource("Cut label",unmarked,1)},stock,new[]{2},date);
  var report=PreflightReport.Inspect(plan);
  Check(plan.Placements[0].Bounds==new RectangleF(72,15,60,40)&&
    report.Issues.Exists(issue=>issue.Record==1&&issue.Page==1&&issue.Element==1&&Kind(issue,outside)),
    "shared print sheet keeps the original millimetre placement and identifies cut warnings in preflight");
  Check(!report.CanProceed(false)&&report.CanProceed(true),"shared output accepts the cut warnings after review");
  string with=Path.Combine(dir,"cut-sheet.pdf"),without=Path.Combine(dir,"uncut-sheet.pdf");
  SceneOutput.Pdf(with,plan);SceneOutput.Pdf(without,plain);
  Check(File.ReadAllText(with)==File.ReadAllText(without)&&File.ReadAllText(with).Contains("72 15 60 40 re W n"),
    "the actual-size PDF is identical whether editor cut guides are configured or absent");
 }
 [STAThread]static void Main(string[] args){dir=args[0];Directory.CreateDirectory(dir);try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var old=ProjectXml.Decode<LabelSettings>("<LabelSettings><Width>60</Width><Height>45</Height></LabelSettings>");Check(old.Layout!=null&&old.Variables.Count==0&&!old.HideBarcode,"old projects default new fields");
  var s=LabelSettings.Default();var history=new EditHistory();history.Reset(s);s.Texts[0].Text="Changed";history.Record(s);Check(history.Undo().Texts[0].Text!="Changed","undo content");Check(history.Redo().Texts[0].Text=="Changed","redo content");history.Undo();s.Width=70;history.Record(s);Check(!history.CanRedo,"new branch discards redo");
  string project=Path.Combine(dir,"unicode.ean.xml");s.Texts[0].Text="Žltý čaj – árvíztűrő";ProjectXml.Save(project,s);Check(Engine.Load(project).Texts[0].Text==s.Texts[0].Text,"atomic UTF8 XML roundtrip");
  LegacyRecovery(s);
  ProjectRecoveryDrafts();
  RecoveryRetriesFailedRestore();
  PrintStationPins();
  var csv=BatchData.CsvText("EAN;Name;Qty\r\n00123;\"Čaj; zelený\";2\r\n00045;\"two\r\nlines\";1",';');Check(csv.Rows.Count==3&&csv.Rows[1][0]=="00123"&&csv.Rows[2][1].Contains("\r\n"),"CSV zeros delimiters multiline unicode");Reject(()=>BatchData.CsvText("\"open",';'),"malformed CSV rejected");
  s=LabelSettings.Default();s.Kind=128;s.Ean="{serial}";s.Variables.Add(new VariableField{Name="serial",Start=7,Step=2,Digits=5});s.Variables.Add(new VariableField{Name="date",Type="Date",Days=3});s.Texts[0].Text="{date}";var instant=new DateTime(2026,10,7);var record=BatchData.Record(s,new string[0],new List<ColumnBinding>(),-1,1,2,instant);Check(record.Error==null&&record.Label.Ean=="00009"&&record.Label.Texts[0].Text=="2026-10-10","frozen variables");Check(BatchData.Record(s,new string[0],new List<ColumnBinding>(),-1,1,2,instant).Label.Ean==record.Label.Ean,"preview does not advance sequence");
  var invalid=BatchData.Record(s,new[]{"0"},new List<ColumnBinding>(),0,0,1,instant);Check(invalid.Error!=null,"invalid quantity explicit");Reject(()=>OutputPlan.Create(new List<BatchRecord>{invalid},s),"bad row blocks output");
  s=LabelSettings.Default();s.UsePaper=true;s.PageWidth=210;s.PageHeight=297;s.Layout=new SheetLayout{Enabled=true,Columns=3,Rows=5,FirstSlot=14,Count=3};var plan=OutputPlan.Create(s);Check(plan.PageCount==2&&plan.Placements.Count==3,"first unused slot multipage");Check(Math.Abs(plan.Placements[0].Bounds.X-134)<.001&&plan.Placements[1].Bounds.X==10,"sheet positions");using(var doc=new LabelPrintDocument(s,plan)){Check(doc.PageCount==plan.PageCount&&doc.LabelBounds(0)==plan.Placements[0].Bounds,"print shares placements");using(var bitmap=new Bitmap(1000,1500))using(var g=Graphics.FromImage(bitmap)){Check(doc.RenderPage(g,0)==1&&doc.RenderPage(g,1)==2,"print counts per page");}doc.OffsetX=-1.5;doc.OffsetY=2;var b=doc.LabelBounds(0);Check(b.Width==s.Width&&b.Height==s.Height&&Math.Abs(b.X-132.5)<.001,"calibration translates without scale");}
  var multi=new List<BatchRecord>{new BatchRecord{Label=s,Count=1},new BatchRecord{Label=ProjectXml.Clone(s),Count=2}};multi[1].Label.Texts[0].Text="Second";plan=OutputPlan.Create(multi,s);Check(plan.Placements[1].Label.Texts[0].Text=="Second","mixed products sheet");
  ProjectSheetPlacement();
  CutContours();
  foreach(string type in new[]{"QR","Data Matrix"}){var label=LabelSettings.Default();label.HideBarcode=true;label.Texts.Clear();label.Symbols.Add(new SymbolItem{X=5,Y=5,Width=30,Height=30,Matrix=new MatrixContent{Type=type,Data="Žltý čaj 000123"}});using(var scene=VectorArt.Build(label))using(var bitmap=JobOutput.Raster(scene,300)){var reader=new ZXing.BarcodeReader{AutoRotate=true};var decoded=reader.Decode(bitmap);Check(decoded!=null&&decoded.Text=="Žltý čaj 000123",type+" rendered roundtrip");bitmap.Save(Path.Combine(dir,type.Replace(" ","")+".png"));}}
  string imageFile=Path.Combine(dir,"logo.png");using(var bitmap=new Bitmap(40,20))using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.Transparent);g.FillRectangle(Brushes.Red,0,0,20,20);bitmap.Save(imageFile,ImageFormat.Png);}var content=Assets.Import(imageFile);s=LabelSettings.Default();s.Symbols.Add(new SymbolItem{X=2,Y=20,Width=20,Height=10,Rotation=45,Image=content});File.Delete(imageFile);s=ProjectXml.Clone(s);using(var scene=VectorArt.Build(s)){Check(scene.Shapes.Exists(sh=>sh.Bitmap!=null),"image embedded independent of original");string svg=SceneOutput.Svg(scene,new RectangleF(0,0,60,45));Check(svg.Contains("data:image/png;base64,")&&svg.Contains("rotate(45"),"SVG embedded rotated raster");}
  using(var svg=SafeSvg.Read("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 20 20'><path fill='#ff0000' d='M0 0 L20 0 L10 20 Z'/></svg>"))Check(svg.Shapes.Count==1&&svg.Shapes[0].Fill.R==255,"SVG vector geometry color");Reject(()=>SafeSvg.Read("<!DOCTYPE svg [<!ENTITY x SYSTEM 'file:///secret'>]><svg>&x;</svg>"),"SVG DTD rejected");Reject(()=>SafeSvg.Read("<svg><image href='https://example.com/image.png'/></svg>"),"SVG external resource rejected");
  plan=OutputPlan.Create(s);using(var scene=plan.Scene(0))using(var bitmap=JobOutput.Raster(scene,300))bitmap.Save(Path.Combine(dir,"reference.png"));foreach(string format in new[]{"pdf","docx","svg","zpl"}){string file=Path.Combine(dir,"output."+format);JobOutput.Export(file,format,plan,203);Check(new FileInfo(file).Length>100,format+" export");}using(var zip=ZipFile.OpenRead(Path.Combine(dir,"output.docx"))){int svg=0,png=0;foreach(var entry in zip.Entries){if(entry.FullName.EndsWith(".svg"))svg++;if(entry.FullName.EndsWith(".png"))png++;}Check(svg>=3&&svg==png,"Word separate SVG elements and matching fallbacks");}
  using(var form=new MainForm(Path.Combine(dir,"ui.xml"))){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();var preview=Field<PreviewPanel>(form,"preview");Call(form,"AddText");Check(Field<EditHistory>(form,"history").CanUndo,"UI add history");int n=Field<DataGridView>(form,"grid").Rows.Count;Call(form,"StepHistory",false);Check(Field<DataGridView>(form,"grid").Rows.Count==n-1,"UI undo");Call(form,"StepHistory",true);Check(Field<DataGridView>(form,"grid").Rows.Count==n,"UI redo");preview.SelectMany(new[]{0,1},true);Call(form,"Arrange","group");Check(preview.Selection.Count==2,"group retains selection");Call(form,"Arrange","lock");Check(Elements.Locked((LabelSettings)Call(form,"Read"),0),"lock persisted");Call(form,"Arrange","unlock");Call(form,"Apply",LabelSettings.Default());PrintStationSetup(form);form.Close();}
  File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" checks; physical printing not performed.");
 }catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
}
