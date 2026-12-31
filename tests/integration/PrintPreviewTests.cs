using System;using System.IO;using System.Drawing;using System.Drawing.Printing;using System.Reflection;using System.Diagnostics;using System.Windows.Forms;using EanEtikety;
class PrintPreviewTests {
 static int checks;static string dir;static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
 static T F<T>(object o,string n){return (T)o.GetType().GetField(n,Hidden).GetValue(o);}static void Set(object o,string n,object v){o.GetType().GetField(n,Hidden).SetValue(o,v);}static object Call(object o,string n,params object[] a){foreach(var method in o.GetType().GetMethods(Hidden))if(method.Name==n&&method.GetParameters().Length==a.Length)return method.Invoke(o,a);throw new MissingMethodException(n);}
 static void Pump(Func<bool> done){var s=Stopwatch.StartNew();while(!done()){Application.DoEvents();System.Threading.Thread.Sleep(1);if(s.ElapsedMilliseconds>30000)throw new Exception("preview timeout");}}
 static void Wait(PrintPanel p,Action action){int before=p.PreviewBuilds;action();Pump(()=>p.PreviewBuilds!=before);Check(p.Ready,"valid preview remains ready");}
 static Form Host(PrintPanel p,bool dpiHost=false){Set(p,"initialPrinterName","Microsoft Print to PDF");var f=new Form{Size=new Size(1050,760),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)};if(dpiHost)f.AutoScaleMode=AutoScaleMode.Dpi;f.Controls.Add(p);Wait(p,()=>f.Show());return f;}
 static bool ImagesEqual(Image a,Image b){using(var x=new Bitmap(512,512))using(var y=new Bitmap(512,512)){using(var g=Graphics.FromImage(x)){g.Clear(Color.White);g.DrawImage(a,new Rectangle(0,0,512,512));}using(var g=Graphics.FromImage(y)){g.Clear(Color.White);g.DrawImage(b,new Rectangle(0,0,512,512));}for(int row=0;row<512;row++)for(int col=0;col<512;col++)if(x.GetPixel(col,row)!=y.GetPixel(col,row))return false;return true;}}
 static void CompactPrintSettings(){
  using var panel=new PrintPanel(LabelSettings.Default());
  using var form=Host(panel,true);
  form.Size=new Size(980,680);
  panel.Font=UiFonts.Get(21);
  Application.DoEvents();
  Check(Math.Abs(panel.Font.SizeInPoints-21)<.1f,"print fixture keeps the requested 200 percent font at minimum size");
  var refresh=panel.Controls.Find("refreshPrinters",true);
  Check(refresh.Length==1&&refresh[0] is Button{Text:""}&&refresh[0].AccessibleName==Loc.T("Obnoviť tlačiarne"),
   "compact refresh command has an accessible name and no repeated caption");
  var printers=F<ModernComboBox>(panel,"printers");
  var copies=F<NumericUpDown>(panel,"copies");
  using(var shot=new Bitmap(form.Width,form.Height)){
   form.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
   shot.Save(Path.Combine(dir,"print-windows-200.png"));
  }
  Check(FullyVisible(printers)&&FullyVisible(copies)&&!ScrollAncestors(printers),"printer and copies fit without a second scroll pane: "+FullyVisible(printers)+" "+FullyVisible(copies)+" "+copies.Bounds+" in "+copies.Parent.Bounds+" in "+copies.Parent.Parent.Bounds);
  var status=panel.Controls.Find("printDeviceStatus",true);
  Check(status.Length==1&&FullyVisible(status[0])&&status[0].Text.StartsWith(Loc.T("Tlačiareň")+" · "),
   "Windows reports the PDF queue status in the printer header: "+status[0].Text);
  Check(panel.Controls.Find("printDpi203",true).Length==1,"DPI presets are available");
  Check(FullyVisible(F<ModernButton>(panel,"printProof")),"proof command stays visible at minimum size");
  Check(F<ModernButton>(panel,"driverProperties").Visible,"driver properties directly accessible");
  var minus=(Button)panel.Controls.Find("printFewer",true)[0];
  var plus=(Button)panel.Controls.Find("printMore",true)[0];
  Check(!minus.Enabled&&plus.CanSelect&&FullyVisible(plus),"copies buttons are accessible at the lower bound");
  plus.PerformClick();
  Check(copies.Value==2&&minus.Enabled&&F<ModernButton>(panel,"print").Text.Contains("2"),"adding a copy updates the visible total");
  minus.PerformClick();
  Check(copies.Value==1&&!minus.Enabled,"decreasing returns to one copy");
  printers.Select();
  Check(panel.ActiveControl==printers&&(bool)Call(printers,"ProcessDialogKey",Keys.Tab)&&panel.ActiveControl==refresh[0],
   "refresh remains keyboard reachable from the printer picker");
  var sections=F<ModernTabs>(panel,"printSections");
  Check((bool)Call(sections,"ProcessCmdKey",new Message(),Keys.Control|Keys.PageDown)&&sections.SelectedIndex==1,
   "keyboard switches print sections");
  sections.SelectedIndex=0;
  var direct=F<RadioButton>(panel,"zebraZpl");
  var dpi=F<NumericUpDown>(panel,"zebraDpi");
  var useDarkness=F<CheckBox>(panel,"zebraDarknessOverride");
  var darkness=F<NumericUpDown>(panel,"zebraDarkness");
  Check(direct.Visible&&!dpi.Visible&&!useDarkness.Visible&&!darkness.Visible,"Zebra page shows only the switch while ZPL is off");
  Check(!ScrollAncestors(direct,true),"inactive Zebra page needs no scrolling even at 200 percent");
  Wait(panel,()=>((RadioButton)panel.Controls.Find("printZpl",true)[0]).PerformClick());
  Check(direct.Checked,"Zebra button switches mode");
  Wait(panel,()=>((Button)panel.Controls.Find("printDpi203",true)[0]).PerformClick());
  Check(dpi.Value==203,"Zebra preset selects real output DPI");
  Wait(panel,()=>dpi.Value=203.2m);
  Check(dpi.Value==203.2m,"custom DPI remains possible");
  Check(dpi.Visible&&useDarkness.Visible&&!darkness.Visible,"ZPL reveals only relevant options");
  Wait(panel,()=>useDarkness.Checked=true);
  Check(darkness.Visible&&darkness.CanSelect,"optional darkness is reachable from the keyboard when enabled");
  var slider=(TrackBar)panel.Controls.Find("printDarknessSlider",true)[0];
  Wait(panel,()=>slider.Value=0);
  Check(darkness.Value==0&&F<CheckBox>(panel,"zebraDarknessOverride").Checked,"explicit zero remains distinct from printer default");
  Wait(panel,()=>darkness.Value=30);
  Check(slider.Maximum==slider.Value,"slider reaches 30");
  Wait(panel,()=>slider.Value=127);
  Check(darkness.Value==12.7m,"slider and decimal value agree");
  darkness.Select();Application.DoEvents();
  using(var snapshot=new Bitmap(form.Width,form.Height)){
   form.DrawToBitmap(snapshot,new Rectangle(Point.Empty,snapshot.Size));
   snapshot.Save(Path.Combine(dir,"print-compact-active-zebra-200.png"));
  }
  var print=F<ModernButton>(panel,"print");var back=F<ModernButton>(panel,"printBack");
  Check(FullyVisible(F<PrintCanvas>(panel,"preview"))&&FullyVisible(F<Label>(panel,"jobSummary")),
   "the canvas and totals fit when the font doubles after a DPI-aware window is resized");
  Check(FullyVisible(direct)&&FullyVisible(darkness)&&FullyVisible(print)&&FullyVisible(back),
   "focusing a scrolled field keeps both print actions usable: darkness="+FullyVisible(darkness)+
   ", print="+FullyVisible(print)+", back="+FullyVisible(back)+", focus="+panel.ActiveControl?.GetType().Name);
  Wait(panel,()=>useDarkness.Checked=false);
  Check(!darkness.Visible&&FullyVisible(printers),"hiding an option preserves fixed basic settings");
  using var capture=new Bitmap(form.Width,form.Height);
  form.DrawToBitmap(capture,new Rectangle(Point.Empty,capture.Size));
  capture.Save(Path.Combine(dir,"print-compact-zebra-200.png"));

  bool FullyVisible(Control control){
   if(!control.Visible)return false;
   var area=control.RectangleToScreen(control.ClientRectangle);
   for(var parent=control.Parent;parent!=null;parent=parent.Parent)
    if(!parent.RectangleToScreen(parent.ClientRectangle).Contains(area)){
     File.AppendAllText(Path.Combine(dir,"clip.txt"),control.GetType().Name+" "+control.Bounds+" "+area+" parent "+parent.GetType().Name+" "+parent.Bounds+" "+parent.RectangleToScreen(parent.ClientRectangle)+"\n");
     return false;
    }
   return true;
  }
  bool ScrollAncestors(Control control,bool whenVisible=false){
   for(var parent=control.Parent;parent!=null&&parent!=panel;parent=parent.Parent)
    if(parent is ScrollableControl scroll&&scroll.AutoScroll&&(!whenVisible||scroll.VerticalScroll.Visible||scroll.HorizontalScroll.Visible))return true;
   return false;
  }
 }
 static void Reuse(){using(var p=new PrintPanel(LabelSettings.Default()))using(var f=Host(p)){
  Wait(p,()=>p.RefreshPreview());Check(p.LastPreviewPerformance.ArtworkCacheHit,"unchanged preview reuses artwork");Check(p.LastPreviewPerformance.DriverGeometryReads==0&&p.LastPreviewPerformance.RenderedPages==0,"unchanged preview avoids repeated native geometry and rendering");
  var first=F<PreflightReport>(p,"currentReport");Wait(p,()=>F<NumericUpDown>(p,"offsetX").Value=1);Check(!p.LastPreviewPerformance.ArtworkCacheHit&&p.LastPreviewPerformance.RenderedPages==1,"new calibration renders fresh artwork");Check(first.Fingerprint!=F<PreflightReport>(p,"currentReport").Fingerprint,"reuse cannot hide changed print approval");Wait(p,()=>F<NumericUpDown>(p,"offsetX").Value=0);Check(p.LastPreviewPerformance.ArtworkCacheHit,"returning to a cached correction reuses its independent image");
  var cache=F<object>(p,"previewCache");for(int i=1;i<=7;i++)Wait(p,()=>F<NumericUpDown>(p,"offsetX").Value=i);Check((int)cache.GetType().GetProperty("ImageCount").GetValue(cache,null)<=4,"artwork cache entry count is bounded");Check((long)cache.GetType().GetProperty("ImageBytes").GetValue(cache,null)<=32L*1024*1024,"artwork cache byte count is bounded");
  Wait(p,()=>Call(p,"StartRequest",true,false,null));Check(p.LastPreviewPerformance.DriverGeometryReads==4&&p.LastPreviewPerformance.CapabilityReads>0&&!p.LastPreviewPerformance.ArtworkCacheHit,"printer refresh reloads facts and capabilities");
  Wait(p,()=>Check(p.ConfigurePrinter(dialog=>DialogResult.OK),"accept unchanged named driver setup"));Check(p.LastPreviewPerformance.DriverGeometryReads==4&&!p.LastPreviewPerformance.ArtworkCacheHit,"accepting driver properties invalidates opaque DEVMODE even when named dimensions match");
  using(var d=new LabelPrintDocument(F<LabelSettings>(p,"snapshot"),F<OutputPlan>(p,"outputPlan"))){d.OffsetX=(double)F<NumericUpDown>(p,"offsetX").Value;var canvas=F<PrintCanvas>(p,"preview");using(var uncached=d.CreatePreview(0,canvas.Paper))Check(ImagesEqual(F<Image>(canvas,"image"),uncached),"cached and uncached vector artwork rasterize identically");}
  f.Close();Check((int)cache.GetType().GetProperty("ImageCount").GetValue(cache,null)==0,"closing window disposes all cached artwork");
 }}
 static void FreshSubmit(){using(var p=new PrintPanel(LabelSettings.Default()))using(var f=Host(p)){Wait(p,()=>p.RefreshPreview());Check(p.LastPreviewPerformance.ArtworkCacheHit,"submit fixture has warmed artwork");var report=F<PreflightReport>(p,"currentReport");Set(p,"approvedFingerprint",report.Fingerprint);var original=F<Func<PageSettings,PrinterPageGeometry>>(p,"geometryReader");int reads=0;Set(p,"geometryReader",(Func<PageSettings,PrinterPageGeometry>)(page=>{reads++;var g=original(page);return new PrinterPageGeometry(g.Bounds,g.PrintableArea,g.HardMarginX+1,g.HardMarginY,g.Landscape);}));int builds=p.PreviewBuilds;Call(p,"StartRequest",false,true,null);Pump(()=>!F<bool>(p,"busy"));Check(reads==1&&p.PreviewBuilds==builds,"submit refreshes driver facts rather than trusting cached preview");Check(F<PreflightReport>(p,"currentReport").Fingerprint!=report.Fingerprint&&F<Label>(p,"info").Text.Contains("znova"),"changed hard margin invalidates approval before any print job");f.Close();}}
 static void ZebraModes(){
  using var panel=new PrintPanel(LabelSettings.Default());
  var geometry=new PrinterPageGeometry(new Rectangle(0,0,237,178),new RectangleF(10,0,227,178),4,6,false);
  Set(panel,"geometryReader",(Func<PageSettings,PrinterPageGeometry>)(_=>geometry));
  using var form=Host(panel);
  var canvas=F<PrintCanvas>(panel,"preview");
  var caption=F<Label>(panel,"zebraPreviewCaption");
  var toggle=F<RadioButton>(panel,"zebraZpl");
  var dpi=F<NumericUpDown>(panel,"zebraDpi");
  var cache=F<object>(panel,"previewCache");
  var bytes=cache.GetType().GetProperty("ImageBytes");
  long vectorBytes=(long)bytes.GetValue(cache);
  Check(!caption.Visible&&F<Image>(canvas,"image") is System.Drawing.Imaging.Metafile,"Windows uses the original vector preview");
  Wait(panel,()=>{toggle.Checked=true;dpi.Value=203.2m;});
  var image=F<Image>(canvas,"image");
  Check(caption.Visible&&caption.Text==Loc.T("Čiernobiely náhľad Zebra (ZPL)")&&
   image.PixelFormat==System.Drawing.Imaging.PixelFormat.Format1bppIndexed&&image.Width==482&&image.Height==362,
   "Zebra print mode clearly displays a binary image at its selected output resolution");
  Check(Math.Abs(canvas.Paper.Width-482*25.4/203.2)<.01&&Math.Abs(canvas.Paper.Height-362*25.4/203.2)<.01,
   "Zebra preview uses the same rounded physical page size as RAW transport");
  Check((long)bytes.GetValue(cache)-vectorBytes==64L*362,"the cache charges the aligned 1-bit row size");
  Wait(panel,panel.RefreshPreview);
  Check(panel.LastPreviewPerformance.ArtworkCacheHit&&F<Image>(canvas,"image").PixelFormat==System.Drawing.Imaging.PixelFormat.Format1bppIndexed,
   "Zebra preview cache reuses a true monochrome copy");
  Wait(panel,()=>dpi.Value=300);
  Check(!panel.LastPreviewPerformance.ArtworkCacheHit&&F<Image>(canvas,"image").Width==711,"changing Zebra DPI rerenders the output dots");
  Wait(panel,()=>F<CheckBox>(panel,"ignoreDriverMargins").Checked=true);
  Check(!panel.LastPreviewPerformance.ArtworkCacheHit,"Zebra preview cache distinguishes printed clipping");
  Wait(panel,()=>F<RadioButton>(panel,"windowsMode").PerformClick());
  Check(!caption.Visible&&F<Image>(canvas,"image") is System.Drawing.Imaging.Metafile,"switching back restores the Windows vector preview");
  form.Close();
 }
 static void OwnedPlans(){var label=LabelSettings.Default();label.Variables.Add(new VariableField{Name="serial",Start=1,Digits=3});label.Ean="{serial}";label.Kind=128;using(var p=new PrintPanel(label))using(var f=Host(p)){Wait(p,()=>p.RefreshPreview());Check(p.LastPreviewPerformance.ArtworkCacheHit,"prepared variable job can reuse frozen artwork");Set(p,"jobClock",(Func<DateTime>)(()=>new DateTime(2030,1,1)));Wait(p,()=>Call(p,"RefreshJobVariables"));Check(!p.LastPreviewPerformance.ArtworkCacheHit&&p.LastPreviewPerformance.RenderedPages==1,"recalculation invalidates previous plan artwork");f.Close();}
  var plain=LabelSettings.Default();var plan=OutputPlan.Create(plain);using(var p=new PrintPanel(plain,plan))using(var f=Host(p)){using(var previous=(Image)F<Image>(F<PrintCanvas>(p,"preview"),"image").Clone()){plan.Placements[0].Label.Texts[0].Text="B";Wait(p,()=>p.RefreshPreview());Check(!p.LastPreviewPerformance.ArtworkCacheHit&&!ImagesEqual(previous,F<Image>(F<PrintCanvas>(p,"preview"),"image")),"externally mutable plans always render current data");}f.Close();}
 }
 static void Ownership(){var type=typeof(PrintPanel).Assembly.GetType("EanEtikety.PreviewSessionCache",true);var cache=Activator.CreateInstance(type,true);using(var source=new Bitmap(20,20)){Call(cache,"StoreImage","test",source);}using(var a=(Image)Call(cache,"GetImage","test"))using(var b=(Image)Call(cache,"GetImage","test")){Check(a!=null&&b!=null&&!ReferenceEquals(a,b),"each cache result has independent native ownership");a.Dispose();Check(b.Width==20,"disposing one delivered image cannot break another");}
  var geometry=new PrinterPageGeometry(new Rectangle(0,0,827,1169),new RectangleF(0,0,827,1169),0,0,false);Call(cache,"StoreGeometry","g",geometry,10.0);Check(ReferenceEquals(Call(cache,"GetGeometry","g",5009.0),geometry)&&Call(cache,"GetGeometry","g",5010.0)==null&&Call(cache,"GetGeometry","g",9.0)==null,"geometry expires after five seconds and rejects backwards time");
  using(var large=new Bitmap(3000,3000))Call(cache,"StoreImage","over-budget",large);Check(Call(cache,"GetImage","over-budget")==null,"oversized cache entry is declined before cloning");((IDisposable)cache).Dispose();using(var b=new Bitmap(20,20))Call(cache,"StoreImage","late",b);Check(Call(cache,"GetImage","late")==null&&(int)type.GetProperty("ImageCount").GetValue(cache,null)==0,"late worker result cannot repopulate disposed cache");
 }
 static void RoutedMediaRefresh(){
  const string printer="Microsoft Print to PDF";
  var label=LabelSettings.Default();
  using var entered=new System.Threading.ManualResetEvent(false);
  using var resume=new System.Threading.ManualResetEvent(false);
  using var panel=new PrintPanel(label,OutputPlan.Create(label));
  using var form=new Form{Size=new Size(1050,760),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)};
  var profile=new PrinterProfile{Printer=printer,Name="Route roll",Paper="Route roll",Width=236,Height=177,X=.35};
  Call(panel,"UseRoutedMedia",profile);
  var original=F<Func<PageSettings,PrinterPageGeometry>>(panel,"geometryReader");
  int reads=0;
  Set(panel,"geometryReader",(Func<PageSettings,PrinterPageGeometry>)(page=>{
   if(System.Threading.Interlocked.Increment(ref reads)==1){
    entered.Set();
    if(!resume.WaitOne(8000))throw new Exception("routed preview fixture release timeout");
   }
   return original(page);
  }));
  form.Controls.Add(panel);form.Show();
  Pump(()=>entered.WaitOne(0));
  try{Call(panel,"StartRequest",true,false,null);}finally{resume.Set();}
  Pump(()=>panel.Ready);
  Check(F<PrinterSettings>(panel,"selectedPrinter").PrinterName==printer&&F<string>(panel,"assignedMediaName")=="Route roll"&&
   F<NumericUpDown>(panel,"offsetX").Value==.35m,
   "refresh before the first routed preview keeps the assigned printer, media and calibration");
  form.Close();

  using var documentMedia=new PrintPanel(label,OutputPlan.Create(label));
  var path=Path.Combine(dir,"routed-media-profiles.xml");
  new PrinterProfileStore(path).Save(new PrinterProfile{Printer=printer,Name="A4 from other job",Paper="A4",Width=827,Height=1169});
  Call(documentMedia,"LoadPrinterPreferences",Path.Combine(dir,"print-settings.xml"));
  Call(documentMedia,"UseRoutedMedia",(object)null);
  using var documentForm=Host(documentMedia);
  var paper=F<PageSettings>(documentMedia,"selectedPage").PaperSize;
  Check(paper.Width==236&&paper.Height==177,"unassigned routed jobs initially use document dimensions, independent of other saved profiles");
  Check(string.IsNullOrEmpty(F<string>(documentMedia,"assignedMediaName"))&&
    typeof(PrintPanel).GetField("mediaProfiles",Hidden)==null,"no profile management in ordinary print window");
  documentForm.Close();

  var device=new PrintDevicePreference{Printer=printer,Width=827,Height=1169,Zpl=true,Dpi=203,Darkness=9.5m,X=1};
  using var station=new PrintPanel(label,OutputPlan.Create(label));
  Call(station,"UsePrintStationMedia",(PrinterProfile)Call(device,"ForStation"));
  using var locked=Host(station);
  var selected=F<PageSettings>(station,"selectedPage");
  Check(!F<ComboBox>(station,"printers").Enabled&&F<RadioButton>(station,"zebraZpl").Checked&&
   F<NumericUpDown>(station,"zebraDpi").Value==203&&F<NumericUpDown>(station,"zebraDarkness").Value==9.5m,
   "pinned device locks the station to its printer and honors its ZPL settings");
  Check(Math.Abs(selected.Bounds.Width*.254-label.Width)<.3&&F<NumericUpDown>(station,"offsetX").Value==0,
   "a station without profiles keeps the document size and ignores another size's calibration");
 }
 static void CacheFailures(){var cache=Activator.CreateInstance(typeof(PrintPanel).Assembly.GetType("EanEtikety.PreviewSessionCache",true),true);using(var source=new Bitmap(20,20)){Call(cache,"StoreImage","valid",source);Set(cache,"cloneImage",(Func<Image,Image>)(image=>{throw new OutOfMemoryException("simulated cache allocation failure");}));Check(Call(cache,"GetImage","valid")==null,"cache clone allocation failure falls back to fresh rendering");Call(cache,"StoreImage","uncached",source);Check(source.Width==20,"failed cache storage preserves successfully rendered source");}((IDisposable)cache).Dispose();}
 static void Responsiveness(){using(var entered=new System.Threading.ManualResetEvent(false))using(var release=new System.Threading.ManualResetEvent(false))using(var p=new PrintPanel(LabelSettings.Default()))using(var f=Host(p)){
  int uiThread=System.Threading.Thread.CurrentThread.ManagedThreadId,driverThread=uiThread;var reader=F<Func<PageSettings,PrinterPageGeometry>>(p,"geometryReader");Set(p,"geometryReader",(Func<PageSettings,PrinterPageGeometry>)(page=>{driverThread=System.Threading.Thread.CurrentThread.ManagedThreadId;entered.Set();if(!release.WaitOne(5000))throw new Exception("driver fixture release timeout");return reader(page);}));Call(p,"StartRequest",true,false,null);Pump(()=>entered.WaitOne(0));Check(driverThread!=uiThread,"native geometry reader runs away from UI thread");int beats=0;using(var timer=new Timer{Interval=15}){timer.Tick+=delegate{beats++;};timer.Start();var s=Stopwatch.StartNew();F<NumericUpDown>(p,"offsetX").Value=1;while(beats<2&&s.ElapsedMilliseconds<1000){Application.DoEvents();System.Threading.Thread.Sleep(1);}Check(beats>=2,"UI heartbeat continues while driver is blocked");timer.Stop();}Set(p,"geometryReader",reader);int builds=p.PreviewBuilds;release.Set();Pump(()=>p.PreviewBuilds>builds);Check(F<NumericUpDown>(p,"offsetX").Value==1&&F<PrintDiagnostics>(p,"printDiagnostics").X==1,"obsolete result cannot overwrite newer correction");entered.Reset();release.Reset();Set(p,"geometryReader",(Func<PageSettings,PrinterPageGeometry>)(page=>{entered.Set();if(!release.WaitOne(5000))throw new Exception("close fixture timeout");return reader(page);}));Call(p,"StartRequest",true,false,null);Pump(()=>entered.WaitOne(0));var cache=F<object>(p,"previewCache");int delivered=p.PreviewBuilds;f.Close();using(var finished=new System.Threading.ManualResetEvent(false)){var worker=typeof(PrintPanel).Assembly.GetType("EanEtikety.PrintWorker",true);worker.GetMethod("Queue",BindingFlags.Public|BindingFlags.Static).Invoke(null,new object[]{new object(),(Action)(()=>finished.Set())});release.Set();Pump(()=>finished.WaitOne(0));}Check(p.PreviewBuilds==delivered&&(int)cache.GetType().GetProperty("ImageCount").GetValue(cache,null)==0,"closing during driver work rejects late delivery and frees cached resources");
 }}
 sealed class ProofRawPrinter:IRawPrinter,IRawPrintJob {
  readonly MemoryStream captured=new();
  public string Printer,Title;
  public bool Completed;
  public string Commands=>System.Text.Encoding.ASCII.GetString(captured.ToArray());
  public IRawPrintJob Open(string printer,string title){Printer=printer;Title=title;return this;}
  public int Write(byte[] bytes,int offset,int count){captured.Write(bytes,offset,count);return count;}
  public void Complete()=>Completed=true;
  public void Dispose()=>captured.Dispose();
 }
 static void ProofSlots(){
  var label=LabelSettings.Default();
  var roll=OutputPlan.Create(label);
  Check(roll.ProofSlots(label).Count==1&&roll.CreateProof(label,0,1).Placements[0].Bounds==roll.Placements[0].Bounds,
   "roll proof has one position and preserves the physical bounds");
  var stock=PrintPanel.CloneLabel(label);
  stock.UsePaper=true;stock.PageWidth=210;stock.PageHeight=297;
  stock.Layout=new SheetLayout{Enabled=true,Columns=3,Rows=3,FirstSlot=1,Left=10,Top=10,HorizontalGap=4,VerticalGap=5};
  var single=OutputPlan.CreateProjectSheet(new[]{new ProjectSheetSource("Stock",label,2)},stock,new[]{2,5,9},new DateTime(2026,12,10));
  Check(string.Join(",",single.ProofSlots(stock))=="2,5,9","partly used common sheet offers only explicitly free positions");
  var proof=single.CreateProof(stock,0,9);
  Check(proof.Placements[0].Bounds==OutputPlan.ProjectSheetCells(stock)[8]&&single.Placements[0].Slot==2&&single.Placements[1].Slot==5,
   "proof may use an available unassigned position without reallocating the run");
  bool rejected=false;
  try{single.CreateProof(stock,0,3);}catch(InvalidDataException){rejected=true;}
  Check(rejected,"a marked-off cell cannot receive a proof");
 }
 static void ProofPrint(bool zebra){
  var format=LabelSettings.Default();
  format.HideBarcode=true;format.Texts.Clear();
  format.UsePaper=true;format.PageWidth=210;format.PageHeight=297;
  format.Layout=new SheetLayout{Enabled=true,Columns=3,Rows=3,FirstSlot=1,Left=10,Top=10,HorizontalGap=4,VerticalGap=5};
  var first=PrintPanel.CloneLabel(format);
  var second=PrintPanel.CloneLabel(format);
  first.Symbols.Add(new SymbolItem{X=8,Y=8,Width=8,Height=8,Shape=new ShapeContent{Fill=ShapeFill.Black}});
  second.Symbols.Add(new SymbolItem{X=22,Y=8,Width=8,Height=8,Shape=new ShapeContent{Fill=ShapeFill.Black}});
  var plan=OutputPlan.Create(new System.Collections.Generic.List<BatchRecord>{
   new(){Row=4,Count=6,Label=first},new(){Row=9,Count=4,Label=second}
  },format);
  using var panel=new PrintPanel(format,plan);
  Call(panel,"UseRoutedMedia",new PrinterProfile{Printer="Microsoft Print to PDF",Name="Proof stock",Paper="A4",
   Width=827,Height=1169,X=2,Y=3,IgnoreDriverMargins=true,ZebraZpl=zebra,ZplDpi=300,Darkness=zebra?11.5m:null});
  var history=new PrintHistoryStore(Path.Combine(dir,zebra?"proof-zebra-history":"proof-windows-history"));
  Call(panel,"UsePrintHistory",history);
  using var form=Host(panel);
  var button=panel.Controls.Find("printProof",true);
  Check(button.Length==1&&button[0] is Button{Enabled:true},"ready print preview offers a separate proof command");
  var printer=F<PrinterSettings>(panel,"selectedPrinter");
  string output=Path.GetFullPath(Path.Combine(dir,"proof-windows.pdf"));
  printer.PrintToFile=true;printer.PrintFileName=output;
  F<NumericUpDown>(panel,"copies").Value=10;
  var scene=F<Image>(F<PrintCanvas>(panel,"preview"),"image");
  var report=F<PreflightReport>(panel,"currentReport");
  int productionSubmissions=0,sends=0;
  typeof(PrintPanel).GetEvent("PrintSubmitted",Hidden).GetAddMethod(true).Invoke(panel,new object[]{(Action<string>)(_=>productionSubmissions++)});
  string commands=null;
  if(zebra)Set(panel,"zebraSender",(Action<LabelPrintDocument,PrinterPageGeometry,ZebraSettings,int>)((doc,media,settings,count)=>{
   var transport=new ProofRawPrinter();
   ZebraPrint.Send(doc,media,settings,count,transport);
   commands=transport.Commands;
   Check(transport.Completed&&transport.Printer=="Microsoft Print to PDF"&&transport.Title.Contains(Loc.T("Skúšobný výtlačok")),
    "the RAW send finishes on the chosen printer with its proof job title");
   Check(doc.PageCount==1&&doc.PrinterSettings.Copies==1&&count==1,"one page and copy reach the Zebra transport");
   Check(doc.OffsetX==2&&doc.OffsetY==3&&doc.IgnoreDriverMargins&&settings.Darkness==11.5m,"proof uses the selected profile calibration and Zebra darkness");
   sends++;
  }));
  bool selected=false,reviewed=false;
  Exception failure=null;
  using var timer=new System.Windows.Forms.Timer{Interval=45};
  timer.Tick+=delegate{
   foreach(Form dialog in Application.OpenForms){
    try{
     if(dialog.Name=="proofPrintOptions"&&!selected){
      var records=(ComboBox)dialog.Controls.Find("proofRecord",true)[0];
      var slots=(ComboBox)dialog.Controls.Find("proofSlot",true)[0];
      Check(records.Items.Count==2&&records.Items[1].ToString().Contains("9"),"selector shows original source rows, with repeated labels grouped");
      Check(slots.Items.Count==8&&slots.Items[0].ToString().Contains("2"),"used leading cell is omitted from the sheet picker");
      records.SelectedIndex=1;slots.SelectedIndex=4;
      selected=true;
      ((Button)dialog.AcceptButton).PerformClick();
      break;
     }
     if(dialog is OutputReviewDialog review&&selected&&!reviewed){
      var scope=F<PreflightReport>(review,"report").Plan;
      Check(scope.Placements.Count==1&&scope.Placements[0].Record==9&&scope.Placements[0].Slot==6,
       "proof approval contains only the chosen source row and sheet position");
      Check(scope.Placements[0].Label.Symbols[0].X==22&&scope.PreparedAt==plan.PreparedAt,
       "proof uses the already resolved source artwork and preparation time");
      F<CheckBox>(review,"acknowledge").Checked=true;
      reviewed=true;
      ((Button)review.AcceptButton).PerformClick();
      break;
     }
    }catch(Exception ex){failure=ex;timer.Stop();if(dialog.Modal)dialog.DialogResult=DialogResult.Cancel;break;}
   }
  };
  timer.Start();((Button)button[0]).PerformClick();
  Pump(()=>failure!=null||reviewed&&!F<bool>(panel,"busy"));
  timer.Stop();if(failure!=null)throw failure;
  Check(selected&&reviewed&&panel.Ready,"proof returns to the ready production preview");
  Check(ReferenceEquals(scene,F<Image>(F<PrintCanvas>(panel,"preview"),"image"))&&ReferenceEquals(report,F<PreflightReport>(panel,"currentReport")),"proof preserves the production artwork and approval scope");
  Check(plan.Placements.Count==10&&plan.PageCount==2&&F<NumericUpDown>(panel,"copies").Value==10&&F<Label>(panel,"jobSummary").Text.Contains("100"),"the original hundred labels stay prepared");
  Check(productionSubmissions==0&&history.List().Count==0,"proof cannot mark production submitted or count toward its history");
  // Slot 6 starts at (138,60) mm and the calibration adds (2,3) mm.
  const double inkX=166,inkY=75;
  if(zebra){
   Check(sends==1&&commands.StartsWith("~SD11.5\n")&&commands.Split("^XA").Length==2&&
    commands.Contains("^PW2481\n^LL3507\n")&&commands.Contains("^PQ1,0,1,N"),"ZPL keeps the media, darkness and one-print command");
   Check(ZplInk(inkX,inkY)&&!ZplInk(152,inkY)&&!ZplInk(38,25),"ZPL ink is only at the selected row's position in slot 6");
  }else{
   var pdf=PdfLabelSource.Open(output);
   var page=pdf.PageSizeMm(0);
   using var image=pdf.RenderPreview(0);
   bool Ink(double x,double y)=>image.GetPixel((int)(x*image.Width/page.Width),(int)(y*image.Height/page.Height)).R<100;
   Check(pdf.PageCount==1&&Math.Abs(page.Width-210)<.2&&Math.Abs(page.Height-297)<.2,"Windows PDF printer receives one real-size A4 sheet");
   Check(Ink(inkX,inkY)&&!Ink(152,inkY)&&!Ink(38,25),"Windows PDF has just the chosen row artwork at slot 6 with calibration");
  }
  bool ZplInk(double x,double y){
   int column=(int)(x*300/25.4),row=(int)(y*300/25.4);
   foreach(string line in commands.Split('\n')){
    if(!line.StartsWith("^FO0,"))continue;
    var tokens=line[..^3].Split(',');
    int start=int.Parse(tokens[1].Split('^')[0]),stride=int.Parse(tokens[4]);
    int byteIndex=(row-start)*stride+column/8;
    if(row>=start&&byteIndex*2<tokens[5].Length)
     return (Convert.ToByte(tokens[5].Substring(byteIndex*2,2),16)&(128>>(column%8)))!=0;
   }
   return false;
  }
 }
 [STAThread]static void Main(string[] args){dir=args[0];Directory.CreateDirectory(dir);try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);CompactPrintSettings();ProofSlots();ProofPrint(false);ProofPrint(true);ZebraModes();RoutedMediaRefresh();Reuse();FreshSubmit();OwnedPlans();Ownership();CacheFailures();Responsiveness();File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+checks+" preview checks including compact keyboard layout at 200 percent and one-label proofs via Microsoft Print to PDF and ZPL");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"failed.txt"),e.ToString());Environment.ExitCode=1;}}
}
