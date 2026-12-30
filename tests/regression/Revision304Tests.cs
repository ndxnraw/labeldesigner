using System.Linq;
using System;using System.IO;using System.Drawing;using System.Reflection;using System.Text;using System.Runtime.InteropServices;using System.Collections.Generic;using System.Windows.Forms;using EanEtikety;
class Revision304Tests {
 static string dir;static int count;static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static T F<T>(object o,string n){return (T)o.GetType().GetField(n,flags).GetValue(o);}static object Call(object o,string n,params object[] a){return o.GetType().GetMethod(n,flags).Invoke(o,a);}static void Check(bool b,string n){count++;if(!b)throw new Exception(n);}
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);[DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);[DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);[DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr h);[DllImport("gdi32.dll",CharSet=CharSet.Unicode)]static extern int GetTextFace(IntPtr dc,int n,StringBuilder text);
 static void Fonts(Control c){Check(c.Font.Name=="Source Sans 3","managed font "+c.GetType());if(c is TextBoxBase||c is ComboBox||c is Label||c is Button){var dc=GetDC(c.Handle);var hf=SendMessage(c.Handle,0x31,IntPtr.Zero,IntPtr.Zero);if(hf!=IntPtr.Zero){var old=SelectObject(dc,hf);var face=new StringBuilder(128);GetTextFace(dc,128,face);SelectObject(dc,old);File.AppendAllText(Path.Combine(dir,"font-audit.txt"),c.GetType().Name+": "+face+"\r\n");Check(face.ToString()=="Source Sans 3","native font "+c.GetType()+": "+face);}ReleaseDC(c.Handle,dc);}if(c is ComboBox||c is DataGridView)return;foreach(Control child in c.Controls)Fonts(child);}
 static void Snap(MainForm f,string n){Application.DoEvents();var p=F<PreviewPanel>(f,"preview");using(var b=new Bitmap(p.Width,p.Height))p.DrawToBitmap(b,p.ClientRectangle);using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(dir,n+".png"));}}
 static void Key(Control c,Keys key){
  Check((bool)Call(c,"ProcessCmdKey",new Message(),key),"handled "+key);
  Application.DoEvents();
 }

 static void Dialog(MainForm owner,bool customize,Action<Form,TextBox,ListView> inspect){
  Exception error=null;
  bool seen=false;
  using var timer=new Timer{Interval=80};
  var deadline=DateTime.UtcNow.AddSeconds(25);
  timer.Tick+=delegate{
   if(DateTime.UtcNow>deadline){
    timer.Stop();
    foreach(var popup in Application.OpenForms.Cast<Form>().Where(f=>f!=owner).ToArray())popup.DialogResult=DialogResult.Cancel;
    return;
   }
   var window=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Controls.Find("commandSearchQuery",true).Length>0);
   if(window==null)return;
   timer.Stop();seen=true;
   try{inspect(window,(TextBox)window.Controls.Find("commandSearchQuery",true).Single(),
    (ListView)window.Controls.Find("commandSearchResults",true).Single());}
   catch(Exception ex){error=ex;}
   if(window.DialogResult==DialogResult.None)window.DialogResult=DialogResult.Cancel;
  };
  timer.Start();
  if(customize)Call(owner,"ShowQuickTools");else Key(owner,Keys.Control|Keys.K);
  if(error!=null)throw error;
  Check(seen,"command window opened");
 }

 static T FormatControl<T>(Form dialog,string name) where T:Control=>(T)dialog.Controls.Find("format"+name,true).Single();
 static void FormatDialog(MainForm owner,Action<Form> inspect,Action launch=null){
  launch??=((Button)owner.Controls.Find("newLabelFormat",true).Single()).PerformClick;
  Respond(owner,launch,d=>{
   Check(d.Name=="newLabelFormatDialog","format dialog opened "+d.Text);
   inspect(d);
  });
 }

 static void FormatShot(Form d,string name){
  Application.DoEvents();
  using var shot=new Bitmap(d.Width,d.Height);
  d.DrawToBitmap(shot,new Rectangle(Point.Empty,d.Size));shot.Save(Path.Combine(dir,"format-"+name+".png"));
 }
 static void Formats(){
  Loc.Language="sk";
  string path=Path.Combine(dir,"formats.xml");
  using var main=new MainForm(path);
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);
  main.Size=new Size(1024,640);main.Show();Application.DoEvents();
  var tabs=F<System.Collections.IList>(main,"openProjects");
  int initial=tabs.Count;
  Key(main,Keys.Control|Keys.N);
  Check(tabs.Count==initial+1,"Ctrl+N opens immediately");
  Key(main,Keys.Control|Keys.W);
  FormatDialog(main,d=>{
   var list=FormatControl<ListBox>(d,"Library");
   Check(list.Focused&&list.SelectedIndex==0,"size library initially focused on the first standard label");
   FormatShot(d,"normal");
   var create=FormatControl<Button>(d,"Create");
   var summary=FormatControl<Label>(d,"Summary");
   var width=FormatControl<NumericUpDown>(d,"Width");
   var height=FormatControl<NumericUpDown>(d,"Height");
   var inset=FormatControl<NumericUpDown>(d,"Inset");
   var shape=FormatControl<ComboBox>(d,"Shape");
   var sizes=new[]{"50 × 30 mm","80 × 40 mm","100 × 40 mm","100 × 50 mm","100 × 150 mm"};
   Check(list.Items.Cast<object>().Select(item=>item.ToString()).SequenceEqual(sizes),"only the five standard label sizes");
   for(int i=0;i<sizes.Length;i++){
    list.SelectedIndex=i;
    Check(summary.Text==sizes[i]&&create.Enabled&&!FormatControl<Control>(d,"Columns").Visible,"single label "+sizes[i]);
   }
   list.SelectedIndex=1;
   Check(width.Value==80&&height.Value==40,"80 × 40 roll preset");
   FormatControl<Button>(d,"Swap").PerformClick();
   Check(summary.Text=="40 × 80 mm","swap dimensions");
   width.Value=height.Value=500;
   FormatControl<ComboBox>(d,"Dpi").SelectedIndex=5;
   Check(!create.Enabled,"excessive dot count blocked");
   width.Value=30;height.Value=40;
   FormatControl<ComboBox>(d,"Dpi").SelectedIndex=2;
   Check(width.Focus(),"keyboard enters numeric field");
   var editor=width.Controls.OfType<TextBox>().Single();
   editor.Text="44";
   Check(width.ContainsFocus&&summary.Text=="44 × 40 mm","live width while typing before focus leaves");
   editor.Text="9";
   Check(!create.Enabled,"incomplete width blocked");
   editor.Text="38";
   Check(create.Enabled,"valid width restored");
   shape.Focus();
   shape.SelectedIndex=1;width.Value=38;
   Check(height.Value==38&&!height.Enabled,"circle diameter linked");
   inset.Value=19;
   Check(!create.Enabled&&FormatControl<Label>(d,"Warning").Visible,"invalid safe area");
   inset.Value=2;
   shape.SelectedIndex=2;height.Value=32;
   Check(create.Enabled&&!FormatControl<Control>(d,"Radius").Visible,"oval");
   shape.SelectedIndex=3;
   FormatControl<NumericUpDown>(d,"Radius").Value=20;
   Check(!create.Enabled,"bad radius");
   FormatControl<NumericUpDown>(d,"Radius").Value=4;
   using var saveTimer=new Timer{Interval=80};
   saveTimer.Tick+=delegate{
    var prompt=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Name=="formatNameDialog");
    if(prompt==null)return;
    saveTimer.Stop();
    FormatControl<TextBox>(prompt,"Name").Text="Box";
    ((Button)prompt.AcceptButton).PerformClick();
   };
   saveTimer.Start();
   Key(d,Keys.Control|Keys.S);
   Key(d,Keys.Control|Keys.Space);
   Check(list.Items.Count==sizes.Length+1,"named format saved");
   FormatShot(d,"rounded");
   list.SelectedIndex=1;
   width.Value=60;height.Value=45;
   FormatControl<ComboBox>(d,"Mode").SelectedIndex=1;
   var columns=FormatControl<NumericUpDown>(d,"Columns");
   Check(columns.Visible&&columns.Value==3&&create.Enabled,"A4 available as paper for custom label sizes");
   columns.Value=4;
   Check(!create.Enabled&&FormatControl<Label>(d,"Warning").Visible,"sheet overflow");
   FormatShot(d,"overflow");
   FormatControl<Button>(d,"Fit").PerformClick();
   Check(create.Enabled&&columns.Value==3&&FormatControl<NumericUpDown>(d,"Rows").Value==5,"fit A4");
   d.Size=new Size(1024,720);
   FormatShot(d,"sheet");
   create.PerformClick();
  });
  var page=(LabelSettings)Call(main,"Read");
  Check(tabs.Count==initial+1&&page.HideBarcode&&page.Texts.Count==0&&page.Symbols.Count==0,"empty project on a new tab");
  Check(page.Layout.Enabled&&page.Layout.Count==1&&page.UsePaper&&page.PageWidth==210&&page.PageHeight==297&&
   OutputPlan.ProjectSheetCells(page).Count==15,"sheet capacity distinct from quantity");
  page.Texts.Add(new TextItem{Text="Item",X=3,Y=3,Width=25,Height=8});
  using(var document=new LabelPrintDocument(page,OutputPlan.Create(page))){
   Check(Math.Abs(document.WidthMm-210)<.01,"A4 print plan");
   using var image=new Bitmap(840,1188);
   image.SetResolution(101.6f,101.6f);
   using(var graphics=Graphics.FromImage(image)){
    graphics.Clear(Color.White);
    document.RenderPrinterPage(graphics,0,new RectangleF(0,0,840,1188),0,0,false);
   }
   bool ink=false;
   for(int y=0;y<image.Height;y+=2)for(int x=0;x<image.Width;x+=2)
    if(image.GetPixel(x,y).R<128){ink=true;Check(x>=40&&x<280&&y>=40&&y<220,"ink only in first cell");}
   Check(ink,"printed first cell");
   image.Save(Path.Combine(dir,"format-print.png"));
  }
  string pdf=Path.Combine(dir,"format.pdf");
  Engine.Pdf(pdf,page);
  Check(Encoding.ASCII.GetString(File.ReadAllBytes(pdf)).Contains("/MediaBox [0 0 595.27559 841.88976]"),"A4 PDF");
  Key(main,Keys.Control|Keys.W);
  main.Font=UiFonts.Get(UiFonts.Default.Size*2);
  FormatDialog(main,d=>{
   d.Size=d.MinimumSize;
   var filter=FormatControl<ComboBox>(d,"Filter");
   var list=FormatControl<ListBox>(d,"Library");
   filter.SelectedIndex=2;
   Check(list.Items.Count==1,"recent format recorded on create");
   list.SelectedIndex=0;
   FormatShot(d,"small-200");
   Check(list.Visible&&list.ClientSize.Height>=list.ItemHeight,"one complete format row at minimum window size");
   var viewport=FormatControl<Panel>(d,"Fields");
   Check(!viewport.HorizontalScroll.Visible&&FormatControl<Control>(d,"Preview").Height>=60,"compact preview and no horizontal scroll");
   var last=FormatControl<Button>(d,"Fit");
   Check(last.Focus(),"focus fit");
   Application.DoEvents();
   Check(viewport.RectangleToScreen(viewport.ClientRectangle).Contains(last.RectangleToScreen(last.ClientRectangle)),"keyboard scrolls fields into view");
   FormatShot(d,"sheet-200");
   filter.SelectedIndex=1;
   Check(list.Items.Count==1,"favorite reopened");
   list.SelectedIndex=0;
   Check(FormatControl<Label>(d,"Summary").Text=="38 × 32 mm","custom dimensions restored");
   Check(!last.Visible&&FormatControl<Button>(d,"Create").Visible,"inactive sheet settings hidden");
   FormatShot(d,"favorite-200");
   Check(list.Focus(),"keyboard can return to library");
   Key(d,Keys.Enter);
  });
  var roll=(LabelSettings)Call(main,"Read");
  Check(!roll.UsePaper&&!roll.Layout.Enabled&&roll.Width==38&&roll.Height==32&&roll.CutContour?.SafeInset==2&&
   roll.CutContour.CornerRadius==4,"custom roll restored with die-cut geometry");
  roll.Texts.Add(new TextItem{Text="Test",X=4,Y=4,Width=25,Height=8});
  string zpl=Path.Combine(dir,"format.zpl");
  Engine.Zpl(zpl,roll);
  Check(File.ReadAllText(zpl).Contains("^PW449\n^LL378\n"),"roll ZPL geometry");
  Key(main,Keys.Control|Keys.W);
  string store=Path.Combine(path+".workspace","label-formats.json");
  string before=File.ReadAllText(store);
  var printers=new PrinterProfileStore(Path.Combine(path+".workspace","printers.xml"));
  printers.Save(new PrinterProfile{Printer="Offline",Name="Roll",Width=200,Height=400,Landscape=true,ZebraZpl=true,ZplDpi=203});
  foreach(string language in Loc.Codes){
   Loc.Language=language;
   FormatDialog(main,d=>{
    d.Size=d.MinimumSize;
    var list=FormatControl<ListBox>(d,"Library");
    var filter=FormatControl<ComboBox>(d,"Filter");
    filter.SelectedIndex=3;
    Check(list.Items.Count==1,"media profile available without printer access");
    var current=(LabelSettings)d.GetType().GetProperty("Document",flags).GetValue(d);
    Check(current.Width==101.6&&current.Height==50.8&&current.Dpi==203,"landscape profile interpreted in mm");
    Check(list.Focus()&&(bool)Call(d,"ProcessDialogKey",Keys.Tab)&&FormatControl<Button>(d,"Save").Focused,"Tab from list to save");
    Check((bool)Call(d,"ProcessDialogKey",Keys.Shift|Keys.Tab)&&list.Focused,"Shift+Tab to library");
    var mode=FormatControl<ComboBox>(d,"Mode");
    mode.SelectedIndex=1;
    Application.DoEvents();
    if(language=="sk")FormatShot(d,"media-200");
    Check(TextRenderer.MeasureText(mode.Text,mode.Font).Width<=mode.Width-32,"sheet mode text fits "+language+" "+mode.Width);
    foreach(ModernButton button in FormatControl<Button>(d,"Create").Parent.Controls){
     int w=(int)typeof(ModernButton).GetProperty("CaptionWidth",flags).GetValue(button);
     Check(button.Visible&&button.ClientSize.Width>=w,"complete footer caption "+language+" "+button.Text);
    }
    Check((bool)Call(d,"ProcessDialogKey",Keys.Escape)&&d.DialogResult==DialogResult.Cancel,"Escape closes without creating a tab");
   });
  }
  Check(tabs.Count==initial&&File.ReadAllText(store)==before,"cancel preserves current tab and recent formats");
  Loc.Language="sk";
  File.WriteAllText(store,"{broken");
  FormatDialog(main,d=>{
   Check(FormatControl<Button>(d,"Create").Enabled&&!FormatControl<Button>(d,"Save").Enabled&&
    FormatControl<Label>(d,"Warning").Visible,"built-in formats available if local file is damaged");
   Key(d,Keys.Enter);
  });
  Check(tabs.Count==initial+1&&File.ReadAllText(store)=="{broken","new document cannot overwrite a damaged library");
  main.Close();
 }

 static bool NoQuickTools(Control.ControlCollection buttons)=>
  !buttons.Cast<Control>().Any(b=>b.Name.StartsWith("quick-",StringComparison.Ordinal));

 static void Capture(Control view,string name){
  using var picture=new Bitmap(view.Width,view.Height);
  view.DrawToBitmap(picture,new Rectangle(Point.Empty,picture.Size));
  picture.Save(Path.Combine(dir,name+".png"));
 }
 static void Respond(Form owner,Action run,Action<Form> act){
  Exception error=null;
  bool seen=false;
  using var timer=new Timer{Interval=80};
  timer.Tick+=delegate{
   var d=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f!=owner&&f.Modal);
   if(d==null)return;
   timer.Stop();seen=true;
   try{act(d);}catch(Exception ex){error=ex;}
   if(d.DialogResult==DialogResult.None)d.DialogResult=DialogResult.Cancel;
  };
  timer.Start();run();
  if(error!=null)throw error;
  Check(seen,"expected modal window");
 }
 static void Welcome(){
  var fit=typeof(MainForm).GetMethod("FitWindow",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(var work in new[]{new Rectangle(0,0,1920,1020),new Rectangle(-1280,52,1280,668),new Rectangle(80,-100,944,568)}){
   foreach(bool center in new[]{true,false}){
    var rect=(Rectangle)fit.Invoke(null,new object[]{new Rectangle(70,0,1800,1125),work,center});
    Check(work.Contains(rect)&&rect.Width==Math.Min(work.Width,1800)&&rect.Height==work.Height,"fit taskbar "+work);
   }
  }
  var clock=System.Diagnostics.Stopwatch.StartNew();
  var splashType=typeof(MainForm).Assembly.GetType("EanEtikety.LaunchSplash");
  using var splash=(Form)Activator.CreateInstance(splashType,true);
  splash.StartPosition=FormStartPosition.Manual;splash.Location=new Point(-20000,-20000);
  splash.Show();splash.Update();
  long feedback=clock.ElapsedMilliseconds;
  clock.Stop();
  Capture(splash,"launch");
  string path=Path.Combine(dir,"welcome.xml");
  clock.Start();
  using(var owner=new MainForm(path)){
   Call(owner,"ShowWelcome");
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
   owner.Load+=delegate{splash.Close();};
   owner.Show();Application.DoEvents();
   if(!owner.ContainsFocus){owner.Hide();owner.Show();Application.DoEvents();}
   File.WriteAllText(Path.Combine(dir,"launch.txt"),"Splash "+feedback+" ms, home "+clock.ElapsedMilliseconds+" ms");
   var page=F<Control>(owner,"welcome");
   var studio=F<Control>(owner,"studio");
   var create=(Button)page.Controls["welcomeNew"];
   Capture(page,"welcome-empty");
   Check(splash.IsDisposed&&page.Visible&&!studio.Visible&&create.Focused,"home before studio");
   Check(page.Controls["welcomeEmpty"].Visible&&page.Controls["welcomeOpen"].Visible,"empty and open");
   var tabs=F<System.Collections.IList>(owner,"openProjects");
   Check(page.Controls["welcomeSettings"] is Button&&page.Controls["welcomeUpdates"] is Button,"home settings and updates");
   var settings=(Button)page.Controls["welcomeSettings"];
   Respond(owner,settings.PerformClick,d=>{
    var language=F<ComboBox>(owner,"language");
    Check(d.Text==Loc.T("Nastavenia")&&language.FindForm()==d,"home opens program settings");
    language.SelectedIndex=1;
    Check(settings.Text=="Settings"&&settings.AccessibleName==settings.Text&&
     page.Controls["welcomeUpdates"].Text=="Check for updates"&&d.Text=="Settings","live language on home and settings");
    var stack=language.Parent;
    stack.Controls.OfType<Button>().Single(b=>b.Text==Loc.T("Zmeniť tému")).PerformClick();
    Check(page.BackColor==StudioTheme.Bg(false)&&page.Controls["recentProjects"].BackColor==page.BackColor,"live home theme");
    stack.Controls.OfType<Button>().Single(b=>b.Text==Loc.T("Uložiť nastavenia spustenia")).PerformClick();
    var profile=StartupStore.Load(path);
    Check(profile.Language=="en"&&!profile.DarkMode,"home saves preferences");
   });
   Check(page.Visible&&!studio.Visible&&tabs.Count==0&&!F<bool>(owner,"dirty"),"home preferences leave workspace empty");
   Respond(owner,settings.PerformClick,d=>F<ComboBox>(owner,"language").SelectedIndex=0);
   Respond(owner,((Button)page.Controls["welcomeTemplates"]).PerformClick,d=>{
    Check(d.Controls.Find("templateLibraryTabs",true).Length==1,"template library from home");
   });
   Check(page.Visible&&!studio.Visible,"template cancellation");
   FormatDialog(owner,d=>{},()=>Key(owner,Keys.Control|Keys.N));
   Check(page.Visible&&tabs.Count==0&&!studio.Visible,"cancel leaves start intact");
   FormatDialog(owner,d=>FormatControl<Button>(d,"Create").PerformClick(),create.PerformClick);
   Check(page.IsDisposed&&studio.Visible&&tabs.Count==1&&owner.Text.EndsWith("Nová etiketa"),"create opens the only tab");
   Check(!F<bool>(owner,"dirty")&&!F<Button>(owner,"undoButton").Enabled,"clean history");
   Key(owner,Keys.Control|Keys.N);
   Check(tabs.Count==2,"editor keeps original Ctrl+N");
   var close=(Button)studio.Controls.Find("closeProjectTab",true).Single();
   close.PerformClick();Application.DoEvents();
   Check(tabs.Count==1&&studio.Visible&&owner.Text.EndsWith("Nová etiketa"),"X activates remaining label");
   var problems=F<List<LabelIssue>>(owner,"labelIssues");
   var status=F<Label>(owner,"status");
   Check(problems.Count==0&&status.Text.Contains(Loc.T("Prázdna etiketa"))&&status.ForeColor!=Color.Firebrick,
    "blank editor is neutral: "+status.Text+" "+string.Join(", ",problems));
   Check(LabelChecks.Inspect((LabelSettings)Call(owner,"Read")).Any(i=>i.Blocking),"output still rejects empty document");
   Key(owner,Keys.F8);
   Capture(owner,"blank-editor");
   Key(owner,Keys.Control|Keys.P);
   Check(status.Text.Contains(Loc.T("Dokument neobsahuje nič na tlač."))&&problems.Count==0,"Ctrl+P gives a hint without changing the draft");
   Call(owner,"Export","pdf");
   Check(status.Text.Contains(Loc.T("Dokument neobsahuje nič na tlač.")),"empty export stays in editor");
   Call(owner,"AddText");Call(owner,"UpdatePreview");
   Check(!status.Text.Contains(Loc.T("Prázdna etiketa"))&&F<Button>(owner,"pdf").Enabled,"added text enables output");
   Key(owner,Keys.Control|Keys.Z);
   Check(F<List<LabelIssue>>(owner,"labelIssues").Count==0&&status.Text.Contains(Loc.T("Prázdna etiketa")),"undo back to empty");
   close=(Button)studio.Controls.Find("closeProjectTab",true).Single();
   close.PerformClick();Application.DoEvents();
   var start=F<Control>(owner,"welcome");
   Check(tabs.Count==0&&start!=null&&start.Visible&&!studio.Visible&&start.Controls["welcomeNew"].Focused,"X on last tab returns home");
   Check(close.IsDisposed&&!owner.Text.Contains("Nová etiketa"),"no phantom tab or title");
   StartupStore.Save(path,new StartupProfile{Width=83,Height=41,Unit="cm"});
   Respond(owner,((Button)start.Controls["welcomeSettings"]).PerformClick,d=>{
    var language=F<ComboBox>(owner,"language");
    language.Parent.Controls.OfType<Button>().Single(b=>b.Text==Loc.T("Uložiť nastavenia spustenia")).PerformClick();
   });
   var saved=StartupStore.Load(path);
   Check(saved.Width==83&&saved.Height==41&&saved.Unit=="cm"&&tabs.Count==0,"home ignores last closed label size and units");
   FormatDialog(owner,d=>{},()=>Key(owner,Keys.Control|Keys.N));
   Check(start.Visible&&tabs.Count==0,"cancel does not reopen a closed tab");
   FormatDialog(owner,d=>FormatControl<Button>(d,"Create").PerformClick(),()=>Key(owner,Keys.Control|Keys.N));
   Check(start.IsDisposed&&tabs.Count==1&&owner.Text.EndsWith("Nová etiketa")&&!F<Button>(owner,"redoButton").Enabled,"fresh tab after return home");
   Call(owner,"AddText");Call(owner,"UpdatePreview");
   Respond(owner,()=>Key(owner,Keys.Control|Keys.W),d=>d.DialogResult=DialogResult.Cancel);
   Check(tabs.Count==1&&studio.Visible&&F<bool>(owner,"dirty"),"cancel close keeps changes");
   Respond(owner,()=>Key(owner,Keys.Control|Keys.W),d=>d.DialogResult=DialogResult.No);
   Check(tabs.Count==0&&F<Control>(owner,"welcome").Visible&&!F<bool>(owner,"dirty"),"discard last via Ctrl+W");
   owner.Close();
  }
  var file=Path.Combine(dir,"Káva 250 g.ean.xml");
  Engine.Save(file,LabelSettings.Default());
  using(var workspace=new WorkspaceStore(path)){
   workspace.Remember(Path.Combine(dir,"Etikety","A4 – hárok.ean.xml"));
   workspace.Remember(Path.Combine(dir,"Balenie","Darčeková súprava.ean.xml"));
   workspace.Remember(Path.Combine(dir,"Etikety","Zelený čaj 100 g.ean.xml"));
   workspace.Remember(file);
  }
  using(var owner=new MainForm(path)){
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
   Call(owner,"ShowWelcome");
   owner.Show();owner.Hide();owner.Show();Application.DoEvents();
   var page=F<Control>(owner,"welcome");
   var recent=(ListBox)page.Controls["recentProjects"];
   Check(recent.Visible&&recent.Items.Count==4&&(string)recent.Items[0]==file&&!page.Controls["welcomeEmpty"].Visible,"stored recents in MRU order");
   Capture(page,"welcome");
   owner.Size=owner.MinimumSize;
   owner.Font=UiFonts.Get(20);
   Application.DoEvents();
   var updates=page.Controls["welcomeUpdates"];
   var lang=F<ComboBox>(owner,"language");
   foreach(string code in Loc.Codes){
    lang.SelectedIndex=Array.IndexOf(Loc.Codes,code);
    int caption=TextRenderer.MeasureText(updates.Text,UiFonts.Get(20,FontStyle.Bold)).Width;
    Check(updates.Text==Loc.T("Skontrolovať aktualizácie")&&updates.AccessibleName==updates.Text&&
     caption+updates.LogicalToDeviceUnits(60)+updates.Height/2<=updates.Width,"full update caption at 200% "+code);
   }
   lang.SelectedIndex=0;
   Capture(page,"welcome-200");
   foreach(string action in new[]{"welcomeNew","welcomeOpen","welcomeTemplates","welcomeSettings","welcomeUpdates","recentProjects"}){
    Control c=page.Controls[action];
    Check(c.Visible&&c.CanSelect&&page.ClientRectangle.Contains(c.Bounds)&&c.Height>c.Font.Height,"accessible "+action);
   }
   Check(!recent.HorizontalScrollbar&&recent.Height>=recent.ItemHeight&&recent.Height%recent.ItemHeight==0,"whole recent rows");
   foreach(string action in new[]{"welcomeOpen","welcomeTemplates","welcomeSettings","welcomeUpdates","recentProjects"}){
    Check((bool)Call(owner,"ProcessDialogKey",Keys.Tab)&&page.Controls[action].Focused,"Tab to "+action);
   }
   Check(recent.SelectedIndex==0,"keyboard default recent");
   recent.SelectedIndex=1;
   Respond(owner,()=>Call(recent,"OnKeyDown",new KeyEventArgs(Keys.Enter)),d=>{
    Check(d.Text==Loc.T("Nedávne projekty"),"unavailable path warning");
    d.DialogResult=DialogResult.OK;
   });
   Check(page.Visible&&recent.Items.Count==4,"missing recent keeps page and paths");
   recent.SelectedIndex=0;
   Call(recent,"OnKeyDown",new KeyEventArgs(Keys.Enter));Application.DoEvents();
   Check(page.IsDisposed&&F<string>(owner,"settingsPath")==file&&F<System.Collections.IList>(owner,"openProjects").Count==1,"recent Enter opens sole tab");
   owner.Close();
  }
 }
 static void RecentMouse(){
  string path=Path.Combine(dir,"welcome.xml");
  using var owner=new MainForm(path);
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
  Call(owner,"ShowWelcome");
  owner.Show();Application.DoEvents();
  var home=F<Control>(owner,"welcome");
  var recent=(ListBox)home.Controls["recentProjects"];
  int redraws=0,entire=0;
  recent.Invalidated+=(_,e)=>{
   redraws++;
   if(e.InvalidRect.Height>recent.ItemHeight)entire++;
  };
  for(int n=0;n<100;n++){
   int y=(n%2)*recent.ItemHeight+5;
   Call(recent,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,8,y,0));
   Call(recent,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,10,y+1,0));
   recent.Update();
  }
  Call(recent,"OnMouseLeave",EventArgs.Empty);
  Check(redraws>0&&redraws<=200&&entire==0,"hover invalidations "+redraws+" oversized "+entire);
  File.WriteAllText(Path.Combine(dir,"hover.txt"),$"100 row changes, {redraws} row repaints, {entire} oversized");
  Call(recent,"OnMouseClick",new MouseEventArgs(MouseButtons.Left,1,5,5,0));
  Check(home.IsDisposed&&F<string>(owner,"settingsPath")==Path.Combine(dir,"Káva 250 g.ean.xml"),"single click on recent");
  Key(owner,Keys.Control|Keys.W);
  var returned=F<Control>(owner,"welcome");
  Check(returned.Visible&&F<string>(owner,"settingsPath")==null,"closing saved project returns home");
  var reopened=(ListBox)returned.Controls["recentProjects"];
  Call(reopened,"OnMouseClick",new MouseEventArgs(MouseButtons.Left,1,5,5,0));
  Check(returned.IsDisposed&&F<string>(owner,"settingsPath")==Path.Combine(dir,"Káva 250 g.ean.xml")&&
   F<System.Collections.IList>(owner,"openProjects").Count==1,"reopen recent without duplicate");
  Call(owner,"AddText");
  Respond(owner,()=>Key(owner,Keys.Control|Keys.W),d=>d.DialogResult=DialogResult.Yes);
  Check(F<Control>(owner,"welcome").Visible&&Engine.Load(Path.Combine(dir,"Káva 250 g.ean.xml")).Texts.Count==2,
   "save last tab before returning home");
  owner.Close();
 }
 static void EmptyVersusHidden(){
  using var owner=new MainForm(Path.Combine(dir,"hidden-output.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
  owner.Show();Application.DoEvents();
  var label=LabelSettings.Default();
  label.HideBarcode=true;
  var show=new TemplateInput{Name="Show",DefaultValue="no"};
  label.Inputs.Add(show);
  Elements.Meta(label,0).Visibility=new VisibilityRule{InputId=show.Id,Mode=VisibilityMode.EqualsValue,Value="yes"};
  Call(owner,"Apply",label);
  Check(F<List<LabelIssue>>(owner,"labelIssues").Any(i=>i.Blocking&&i.EmptyOutput),"rules hiding all artwork still warn");
  label.Texts.Clear();label.Metadata.Clear();
  Call(owner,"Apply",label);
  Check(!F<List<LabelIssue>>(owner,"labelIssues").Any(i=>i.EmptyOutput)&&
   F<Label>(owner,"status").Text.Contains(Loc.T("Prázdna etiketa")),"inputs alone do not turn an empty canvas into an error");
  Check(!QuickPrint.PrepareEditor(label,DateTime.Today).CanPrint,"quick print keeps empty-output validation");
  owner.Close();
 }
 static void RecoverFromWelcome(){
  string path=Path.Combine(dir,"recover-home.xml");
  StartupStore.Save(path,new StartupProfile{Language="en",DarkMode=false});
  using(var workspace=new WorkspaceStore(path)){
   workspace.Remember(Path.Combine(dir,"Coffee.ean.xml"));
   workspace.SaveRecovery(LabelSettings.Default(),null);
  }
  using var owner=new MainForm(path);
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
  Call(owner,"ShowWelcome");
  var home=F<Control>(owner,"welcome");
  Respond(owner,()=>{owner.Show();Application.DoEvents();},d=>{
   Check(home.Visible&&home.BackColor==StudioTheme.Bg(false)&&home.Controls["welcomeNew"].Text=="New label","light localized home");
   Capture(home,"welcome-light");
   Check(d.Text==Loc.T("Obnova práce"),"recovery prompt");
   d.DialogResult=DialogResult.Yes;
  });
  Check(home.IsDisposed&&F<Control>(owner,"studio").Visible&&F<bool>(owner,"dirty")&&
   F<System.Collections.IList>(owner,"openProjects").Count==1,"recovery replaces welcome and scratch");
  Respond(owner,owner.Close,d=>d.DialogResult=DialogResult.No);
 }
 static void ButtonFocus(Button button){
  using var keyboard=new Bitmap(button.Width,button.Height);
  using var mouse=new Bitmap(button.Width,button.Height);
  var key=Message.Create(button.Handle,0x100,(IntPtr)Keys.Tab,IntPtr.Zero);
  Application.FilterMessage(ref key);
  button.DrawToBitmap(keyboard,button.ClientRectangle);
  var click=Message.Create(button.Handle,0x201,IntPtr.Zero,IntPtr.Zero);
  Application.FilterMessage(ref click);
  button.DrawToBitmap(mouse,button.ClientRectangle);
  int different=0;
  for(int x=5;x<button.Width-5;x++)
   if(keyboard.GetPixel(x,3)!=mouse.GetPixel(x,3))different++;
  Check(different>=button.Width-12,"continuous keyboard-only focus "+button.Name);
 }

 static void Navigation(){
  string path=Path.Combine(dir,"quick.xml");
  Loc.Language="sk";
  using(var owner=new MainForm(path)){
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
   owner.Size=new Size(1024,640);owner.Show();owner.Hide();owner.Show();Application.DoEvents();
   var row=F<FlowLayoutPanel>(owner,"headerCommands");
   var canvas=F<PreviewPanel>(owner,"preview");
   var buttons=row.Controls;
   foreach(var command in new Button[]{F<Button>(owner,"undoButton"),F<Button>(owner,"redoButton"),(Button)buttons["searchCommand"]})
    Check(command.BackColor==row.BackColor&&command.FlatAppearance.BorderColor==row.BackColor,"flat command "+command.AccessibleName);
   Check(NoQuickTools(buttons),"new workspace starts without pinned tools");
   Check(owner.Controls.Find("newLabelFormat",true).SingleOrDefault() is Button {Visible:true},"format picker beside new tab");
   var project=(Button)buttons["projectCommand"];
   Check(project.Focus(),"keyboard can enter menus");
   ButtonFocus(project);
   Key(owner,Keys.Right);
   Check(buttons["insertCommand"].Focused,"right selects next command");
   Key(owner,Keys.Left);Key(owner,Keys.Down);
   var menu=F<ContextMenuStrip>(owner,"projectMenu");
   Check(menu.Visible&&menu.Items[0].Selected,"Down opens first project action");
   menu.Close();project.Focus();Key(owner,Keys.Escape);
   Check(canvas.Focused,"Escape returns to canvas");
   Call(owner,"BuildTemplateMenu");Call(owner,"BuildDataMenu");Call(owner,"BuildInsertMenu");Call(owner,"BuildFeatureMenu");
   var titles=new HashSet<string>();
   foreach(var field in new[]{"projectMenu","insertMenu","templateMenu","dataMenu","viewMenu","featureMenu","exportMenu"}){
    foreach(ToolStripMenuItem item in F<ContextMenuStrip>(owner,field).Items.OfType<ToolStripMenuItem>()){
     var items=item.HasDropDownItems?item.DropDownItems.OfType<ToolStripMenuItem>():new[]{item};
     foreach(var child in items)Check(child.Image!=null&&child.Tag!=null&&titles.Add(child.Text),"unique menu command with icon "+child.Text);
    }
   }
   Dialog(owner,false,(d,q,list)=>{
    using var shot=new Bitmap(d.Width,d.Height);
    d.DrawToBitmap(shot,new Rectangle(Point.Empty,d.Size));shot.Save(Path.Combine(dir,"search.png"));
    Check(titles.All(name=>list.Items.Cast<ListViewItem>().Any(item=>item.Text==name)),"every menu command searchable");
    Check(!list.Items.Cast<ListViewItem>().Any(item=>item.SubItems[3].Text==Loc.T("Obľúbené")),"no default favorites in Ctrl+K");
    foreach(var pair in new[]{("excel","batch"),("logo","add-image"),("qr","add-code"),("pravitka","rulers"),("rolka","new-format")}){
     q.Text=pair.Item1;
     Check(list.SelectedItems.Count==1&&list.SelectedItems[0].Name==pair.Item2,"query "+pair.Item1);
    }
    q.Clear();
    // Populate the narrow header explicitly so the overflow and reordering tests still exercise a full toolbar.
    foreach(string id in new[]{"open","save","add-text","add-code","add-image","new-project","batch"}){
     list.Items[id].Selected=true;
     Key(d,Keys.Control|Keys.Space);
     Check(buttons.ContainsKey("quick-"+id),"pin "+id);
    }
    q.Text="pravitka";
    Key(d,Keys.Control|Keys.Space);
    Check(buttons.ContainsKey("quick-rulers"),"pin from search");
    Key(d,Keys.Control|Keys.Up);
    q.Clear();
    Check(list.Items[6].Name=="rulers","keyboard reorder");
    q.Text="pravitka";
    Key(d,Keys.Enter);
   });
   Check(!canvas.ShowRulers,"toggle command through search");
   Dialog(owner,false,(d,q,list)=>{
    q.Text="pravitka";
    Key(d,Keys.Control|Keys.Space);
    q.Clear();
    Check(list.Items[7].Name=="rulers"&&list.Items[7].SubItems[3].Text==Loc.T("Nedávne"),"recent action once after unpin");
    q.Text="GS1";Key(d,Keys.Control|Keys.Space);
    Check(!buttons.ContainsKey("quick-add-code"),"unpin removes quick command");
    Key(d,Keys.Control|Keys.Space);Key(d,Keys.Control|Keys.Up);Key(d,Keys.Escape);
   });
   Dialog(owner,true,(d,q,list)=>{
    Check(list.Items[5].Name=="add-code","custom order visible");
    ((Button)d.Controls.Find("resetQuickTools",true).Single()).PerformClick();
    Check(!list.Items.Cast<ListViewItem>().Any(item=>item.SubItems[3].Text==Loc.T("Obľúbené")),"restore empty defaults in draft");
    Key(d,Keys.Escape);
   });
   Check(buttons.GetChildIndex(buttons["quick-add-code"])>buttons.GetChildIndex(buttons["quick-add-image"]),"cancel retains custom order");
   foreach(string lang in Loc.Codes){
    Loc.Language=lang;Call(owner,"Localize");
    foreach(int scale in new[]{100,150,200}){
     var font=UiFonts.Get(UiFonts.Default.Size*scale/100f);
     foreach(Control button in row.Controls)button.Font=font;
     Call(owner,"UpdateToolbarLayout");Application.DoEvents();
     foreach(Control b in buttons)if(b.Visible)
      Check(b.Top<6&&b.Right<=row.ClientSize.Width&&b.Bottom<=row.Height&&!string.IsNullOrEmpty(b.AccessibleName),
       $"one header row {lang} {scale}% {b.Name} {b.Bounds} {row.ClientSize}");
     if(lang=="sk"&&scale==200)Snap(owner,"navigation-200");
    }
   }
   Loc.Language="sk";Call(owner,"Localize");
   ((Button)buttons["quickMore"]).PerformClick();Application.DoEvents();
   var overflow=F<ContextMenuStrip>(owner,"quickMenu");
   foreach(Control b in buttons)if(b.Name.StartsWith("quick-"))
    Check(b.Visible!=overflow.Items.Cast<ToolStripItem>().Any(i=>i.Tag==b.Tag),"exactly one place for "+b.Name);
   overflow.Close();
   owner.Font=UiFonts.Get(UiFonts.Default.Size*2);
   Dialog(owner,false,(d,q,list)=>{
    Check(list.Height>=d.Font.Height*2&&list.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)<=list.ClientSize.Width,
     "200% search list fits without horizontal scrolling");
    var run=d.Controls.Find("commandSearchRun",true)[0];
    Check(run.Visible,"run visible");
    foreach(ModernButton b in run.Parent.Controls){
     int width=(int)typeof(ModernButton).GetProperty("CaptionWidth",flags).GetValue(b);
     Check(width<=b.ClientSize.Width||F<bool>(b,"iconOnly"),"200% footer caption fits "+b.Text);
    }
    using var image=new Bitmap(d.Width,d.Height);
    d.DrawToBitmap(image,new Rectangle(Point.Empty,d.Size));image.Save(Path.Combine(dir,"search-200.png"));
    Key(d,Keys.Escape);
   });
   owner.Close();
  }
  using(var reopened=new MainForm(path)){
   reopened.StartPosition=FormStartPosition.Manual;reopened.Location=new Point(-20000,-20000);reopened.Show();Application.DoEvents();
   var buttons=F<FlowLayoutPanel>(reopened,"headerCommands").Controls;
   Check(buttons.ContainsKey("quick-add-code")&&buttons.GetChildIndex(buttons["quick-add-code"])>buttons.GetChildIndex(buttons["quick-add-image"]),"ordered pins survive restart");
   Dialog(reopened,true,(d,q,list)=>{
    ((Button)d.Controls.Find("resetQuickTools",true).Single()).PerformClick();
    ((Button)d.AcceptButton).PerformClick();
   });
   Check(NoQuickTools(buttons),"reset clears pinned commands");
   Check(((List<string>)Call(reopened,"ReadQuickTools")).Count==0,"empty toolbar saved");
   reopened.Close();
  }
 }
 [STAThread]static void Main(string[] a){dir=a[0];Directory.CreateDirectory(dir);try{Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Welcome();RecentMouse();EmptyVersusHidden();RecoverFromWelcome();Formats();Navigation();using(var f=new MainForm(Path.Combine(dir,"prefs.xml"))){f.Icon=new Icon(Path.Combine(TestPaths.RepositoryRoot,"assets","app.ico"));f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);f.Show();var studio=F<TableLayoutPanel>(f,"studio");var commands=F<FlowLayoutPanel>(f,"headerCommands");Check(object.ReferenceEquals(commands,F<FlowLayoutPanel>(f,"editorTools")),"one shared toolbar");var projects=f.Controls.Find("projectTabs",true)[0];Check(studio.GetControlFromPosition(0,1)==projects&&projects.Visible,"open-project tabs occupy their own row");Fonts(f);var tips=F<UiToolTip>(f,"headerTips");int icons=0;foreach(Control c in commands.Controls)if(c is HeaderActionButton){icons++;Check(!string.IsNullOrEmpty(c.AccessibleName),"accessible name");Check(!string.IsNullOrEmpty(tips.GetToolTip(c)),"localized tooltip");Check(!tips.GetToolTip(c).Contains("()"),"no invented shortcut");}Check(icons==2,"history buttons retained");
 foreach(var id in new[]{"projectCommand","insertCommand","templateCommand","dataCommand","viewCommand","moreCommand","exportCommand","printCommand","quickMore","searchCommand"})
  Check(commands.Controls.ContainsKey(id)&&commands.Controls[id].Visible,"header command "+id);
 Call(f,"BuildProjectMenu");
 Check(F<ContextMenuStrip>(f,"projectMenu").Items.Count<=9,"short project menu");
 Check(NoQuickTools(commands.Controls),"no preselected quick tools");
 foreach(var width in new[]{1440,1024,1440,1100}){f.Size=new Size(width,850);Call(f,"UpdateToolbarLayout");Check(studio.RowStyles[0].Height<=90,"compact toolbar height");Check(studio.RowStyles[1].Height>0&&studio.RowStyles[1].Height<110,"project tab row stays compact");foreach(Control c in commands.Controls)if(c.Visible)Check(c.Right<=commands.ClientSize.Width+1&&c.Bottom<=commands.ClientSize.Height+1,"no clipped control: "+c.AccessibleName);}
 f.Size=new Size(1440,900);Snap(f,"dark");Call(f,"ToggleTheme");Snap(f,"light");Call(f,"ToggleTheme");f.Size=f.MinimumSize;Snap(f,"minimum");f.WindowState=FormWindowState.Minimized;Application.DoEvents();f.WindowState=FormWindowState.Normal;Application.DoEvents();Check(studio.RowStyles[0].Height<=90&&projects.Visible&&studio.RowStyles[1].Height<110,"restore compact toolbar and project tabs");foreach(string language in Loc.Codes){F<ComboBox>(f,"language").SelectedIndex=Array.IndexOf(Loc.Codes,language);foreach(Control c in commands.Controls)if(c is HeaderActionButton)Check(c.AccessibleName==Loc.T(c.AccessibleName),"localized action");}F<ComboBox>(f,"language").SelectedIndex=0;Call(f,"Apply",LabelSettings.Default());f.Close();}File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" assertions: splash, welcome page, fitting the working area, mouse and keyboard focus, new format dialog, library, live dimensions, sheets, A4 print rendering and PDF, ZPL, one toolbar, menu coverage, favorites, search, 200% keyboard navigation and accessible history tooltips, no clipping at 1024/1100/1440, minimize/restore, both themes, four languages, Source Sans 3 managed and native GDI font audit. Real monitor DPI and Windows caption rendering remain manual checks.");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"failed.txt"),e.ToString());Environment.ExitCode=1;}}
}
