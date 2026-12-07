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

 [STAThread]static void Main(string[] args){dir=args[0];Directory.CreateDirectory(dir);try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);ProjectTabs();ProjectTabRecovery();using(var main=new MainForm(Path.Combine(dir,"prefs.xml"))){main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();foreach(string lang in Loc.Codes){Loc.Language=lang;Call(main,"ApplyTheme");foreach(string method in new[]{"ShowBatch","EditVariables","EditSheet","ShowLibrary","RecoveryPreferences","ShowArrange","ShowApplicationManagement"})Dialog(main,method,lang+"-"+method);}
 Loc.Language="sk";Call(main,"ToggleTheme");Dialog(main,"ShowBatch","light-batch");Dialog(main,"EditSheet","light-sheet");var bad=LabelSettings.Default();bad.Ean="invalid";Call(main,"Apply",bad);var preview=Field<PreviewPanel>(main,"preview");Check(preview.Settings!=null,"invalid barcode still editable");Check(preview.Scene.Shapes.Count>0,"valid text still visible");Check(preview.ProblemElements.Contains(-1),"invalid barcode highlighted");preview.SelectElement(-1);Check(preview.Element(-1)!=null,"invalid code has editable geometry");Check(!Field<Button>(main,"pdf").Enabled,"invalid barcode blocks export");Call(main,"Apply",LabelSettings.Default());main.Close();}
 File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" project tab, recovery, output and dialog continuity checks. Real monitor DPI remains manual.");}catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
}
