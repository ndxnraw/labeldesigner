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

 static void Navigation(){
  string path=Path.Combine(dir,"quick.xml");
  Loc.Language="sk";
  using(var owner=new MainForm(path)){
   owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);
   owner.Size=new Size(1024,640);owner.Show();owner.Hide();owner.Show();Application.DoEvents();
   var row=F<FlowLayoutPanel>(owner,"headerCommands");
   var canvas=F<PreviewPanel>(owner,"preview");
   var buttons=row.Controls;
   var project=(Button)buttons["projectCommand"];
   Check(project.Focus(),"keyboard can enter menus");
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
    foreach(var pair in new[]{("excel","batch"),("logo","add-image"),("qr","add-code"),("pravitka","rulers")}){
     q.Text=pair.Item1;
     Check(list.SelectedItems.Count==1&&list.SelectedItems[0].Name==pair.Item2,"query "+pair.Item1);
    }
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
    Check(list.Items[3].Name=="add-code","restore defaults in draft");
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
   Check(buttons.GetChildIndex(buttons["quick-add-code"])<buttons.GetChildIndex(buttons["quick-add-image"]),"apply restores defaults");
   reopened.Close();
  }
 }
 [STAThread]static void Main(string[] a){dir=a[0];Directory.CreateDirectory(dir);try{Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Navigation();using(var f=new MainForm(Path.Combine(dir,"prefs.xml"))){f.Icon=new Icon(Path.Combine(TestPaths.RepositoryRoot,"assets","app.ico"));f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);f.Show();var studio=F<TableLayoutPanel>(f,"studio");var commands=F<FlowLayoutPanel>(f,"headerCommands");Check(object.ReferenceEquals(commands,F<FlowLayoutPanel>(f,"editorTools")),"one shared toolbar");var projects=f.Controls.Find("projectTabs",true)[0];Check(studio.GetControlFromPosition(0,1)==projects&&projects.Visible,"open-project tabs occupy their own row");Fonts(f);var tips=F<UiToolTip>(f,"headerTips");int icons=0;foreach(Control c in commands.Controls)if(c is HeaderActionButton){icons++;Check(!string.IsNullOrEmpty(c.AccessibleName),"accessible name");Check(!string.IsNullOrEmpty(tips.GetToolTip(c)),"localized tooltip");Check(!tips.GetToolTip(c).Contains("()"),"no invented shortcut");}Check(icons==2,"history buttons retained");
 foreach(var id in new[]{"projectCommand","insertCommand","templateCommand","dataCommand","viewCommand","moreCommand","exportCommand","printCommand","quickMore","searchCommand"})
  Check(commands.Controls.ContainsKey(id)&&commands.Controls[id].Visible,"header command "+id);
 Call(f,"BuildProjectMenu");
 Check(F<ContextMenuStrip>(f,"projectMenu").Items.Count<=9,"short project menu");
 Check(commands.Controls.ContainsKey("quick-save")&&commands.Controls.ContainsKey("quick-add-code"),"default quick tools");
 foreach(var width in new[]{1440,1024,1440,1100}){f.Size=new Size(width,850);Call(f,"UpdateToolbarLayout");Check(studio.RowStyles[0].Height<=90,"compact toolbar height");Check(studio.RowStyles[1].Height>0&&studio.RowStyles[1].Height<110,"project tab row stays compact");foreach(Control c in commands.Controls)if(c.Visible)Check(c.Right<=commands.ClientSize.Width+1&&c.Bottom<=commands.ClientSize.Height+1,"no clipped control: "+c.AccessibleName);}
 f.Size=new Size(1440,900);Snap(f,"dark");Call(f,"ToggleTheme");Snap(f,"light");Call(f,"ToggleTheme");f.Size=f.MinimumSize;Snap(f,"minimum");f.WindowState=FormWindowState.Minimized;Application.DoEvents();f.WindowState=FormWindowState.Normal;Application.DoEvents();Check(studio.RowStyles[0].Height<=90&&projects.Visible&&studio.RowStyles[1].Height<110,"restore compact toolbar and project tabs");foreach(string language in Loc.Codes){F<ComboBox>(f,"language").SelectedIndex=Array.IndexOf(Loc.Codes,language);foreach(Control c in commands.Controls)if(c is HeaderActionButton)Check(c.AccessibleName==Loc.T(c.AccessibleName),"localized action");}F<ComboBox>(f,"language").SelectedIndex=0;Call(f,"Apply",LabelSettings.Default());f.Close();}File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" assertions: one toolbar, menu coverage, favorites, search, 200% keyboard navigation and accessible history tooltips, no clipping at 1024/1100/1440, minimize/restore, both themes, four languages, Source Sans 3 managed and native GDI font audit. Real monitor DPI and Windows caption rendering remain manual checks.");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"failed.txt"),e.ToString());Environment.ExitCode=1;}}
}
