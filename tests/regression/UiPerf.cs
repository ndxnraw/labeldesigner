using System;using System.IO;using System.Drawing;using System.Reflection;using System.Diagnostics;using System.Collections.Generic;using System.Windows.Forms;using EanEtikety;
class UiPerf{static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;static T F<T>(object o,string n){return (T)o.GetType().GetField(n,flags).GetValue(o);}static object C(object o,string n,params object[] a){return o.GetType().GetMethod(n,flags).Invoke(o,a);}static string dir;static void Wait(PrintPanel p){bool done=false;EventHandler ev=delegate{done=true;};p.PreviewReady+=ev;var sw=Stopwatch.StartNew();while(!done){Application.DoEvents();System.Threading.Thread.Sleep(1);if(sw.ElapsedMilliseconds>60000)throw new Exception("timeout");}p.PreviewReady-=ev;if(!p.Ready)throw new Exception(F<Label>(p,"info").Text);}static string Num(double value){return value.ToString(System.Globalization.CultureInfo.InvariantCulture);}static void Snap(Form f,string n){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(dir,n+".png"));}}
// Exercise the real pointer, snapping and paint paths without printer or window
// startup time. Build the 100-item stress scene in two valid 50-text batches.
sealed class CanvasProbe:PreviewPanel {
 readonly Action flush;
 public CanvasProbe(){
  flush=typeof(PreviewPanel).GetMethod("FlushDragMove",flags).CreateDelegate<Action>(this);
 }
 public void PointAt(Point p)=>OnMouseMove(new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0));
 public void Start(Point p)=>OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
 public void MoveTo(Point p){
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
  flush();
 }
 public void Stop(Point p)=>OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
 public void PaintFrame(Graphics g){using var e=new PaintEventArgs(g,ClientRectangle);OnPaint(e);}
}
static void CanvasTimings(){
 var results=new List<string>{"elements,hover_ms_median,drag_paint_ms_median,drag_paint_ms_p95"};
 string Time(double[] a,double percentile){
  Array.Sort(a);
  return a[(int)(percentile*(a.Length-1))].ToString("F4",System.Globalization.CultureInfo.InvariantCulture);
 }
 foreach(int count in new[]{10,50,100}){
  var label=new LabelSettings{Width=150,Height=100,HideBarcode=true};
  using var window=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000),ClientSize=new Size(960,680)};
  using var panel=new CanvasProbe{Compact=true,Dock=DockStyle.Fill,Settings=label,Scene=new VectorScene{Width=150,Height=100},Image=new Bitmap(1,1)};
  for(int offset=0;offset<count;offset+=50){
   var batch=new LabelSettings{Width=150,Height=100,HideBarcode=true};
   for(int i=offset;i<Math.Min(offset+50,count);i++){
    var field=new TextItem{X=2+(i%10)*15,Y=2+(i/10)*10,Width=11,Height=6,Size=8,Text="A"+i,Rotation=i%7==6?15:0};
    batch.Texts.Add(field);
    label.Texts.Add(field);
    Elements.Meta(label,i).Layer=i;
   }
   using var part=VectorArt.Build(batch);
   foreach(var shape in part.Shapes){var copy=shape.Copy();copy.Element+=offset;panel.Scene.Shapes.Add(copy);}
  }
  window.Controls.Add(panel);
  window.Show();
  panel.SelectElement(0);
  panel.ElementEdited+=edit=>{
   var item=label.Texts[0];
   panel.Scene.TranslateElement(0,(float)(edit.X-item.X),(float)(edit.Y-item.Y));
   Elements.Set(label,edit);
  };
  using var target=new Bitmap(panel.Width,panel.Height);
  using var graphics=Graphics.FromImage(target);
  var hover=new double[120];
  var drag=new double[120];
  var watch=new Stopwatch();
  for(int k=-24;k<hover.Length;k++){
   var point=Point.Round(panel.ScreenPoint(new PointF(7+Math.Abs(k%10)*15,5+Math.Abs((k/10)%(count/10))*10)));
   watch.Restart();panel.PointAt(point);watch.Stop();
   if(k>=0)hover[k]=watch.Elapsed.TotalMilliseconds;
  }
  var origin=Point.Round(panel.ScreenPoint(new PointF(7,5)));
  panel.Start(origin);
  if(!panel.IsDragging)throw new Exception("Canvas measurement failed to start.");
  var at=origin;
  for(int k=-24;k<drag.Length;k++){
   at=new Point(origin.X+16+(k+24)*5,origin.Y+12+Math.Abs(k%60)*3);
   watch.Restart();panel.MoveTo(at);panel.PaintFrame(graphics);watch.Stop();
   if(k>=0)drag[k]=watch.Elapsed.TotalMilliseconds;
  }
  panel.Stop(at);
  if(panel.IsDragging||label.Texts[0].X<50)throw new Exception("Drag did not move the measured object.");
  results.Add(string.Join(",",count,Time(hover,.50),Time(drag,.50),Time(drag,.95)));
 }
 File.WriteAllLines(Path.Combine(dir,"canvas-timings.csv"),results);
}
[STAThread]static void Main(string[] a){dir=a[0];Directory.CreateDirectory(dir);try{Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Control.CheckForIllegalCrossThreadCalls=true;CanvasTimings();using(var editor=new MainForm(Path.Combine(dir,"prefs.xml"))){editor.StartPosition=FormStartPosition.Manual;editor.Location=new Point(-20000,-20000);editor.Show();editor.Size=new Size(1280,720);Snap(editor,"editor-dark");C(editor,"ToggleTheme");Snap(editor,"editor-light");C(editor,"ToggleTheme");var split=F<SplitContainer>(editor,"tableSplit");split.Panel2Collapsed=false;split.SplitterDistance=split.Height-150;Snap(editor,"editor-table");split.Panel2Collapsed=true;editor.Size=editor.MinimumSize;Snap(editor,"editor-minimum");C(editor,"Apply",LabelSettings.Default());
 var paint=new List<string>();for(int i=0;i<35;i++){var sw=Stopwatch.StartNew();using(var win=(Form)C(editor,"CreatePrintWindow",LabelSettings.Default())){win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-20000,-20000);win.Show();using(var b=new Bitmap(win.Width,win.Height))win.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));paint.Add(Num(sw.Elapsed.TotalMilliseconds));Application.DoEvents();win.Close();}}File.WriteAllLines(Path.Combine(dir,"paint-ms.txt"),paint);
 using(var win=(Form)C(editor,"CreatePrintWindow",LabelSettings.Default())){win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-20000,-20000);win.Show();var panel=(PrintPanel)win.Controls[0];Wait(panel);panel.SelectPrinter("Microsoft Print to PDF");Wait(panel);var elapsed=new List<string>();var uiGaps=new List<string>();var beat=Stopwatch.StartNew();var timer=new Timer{Interval=15};timer.Tick+=delegate{uiGaps.Add(Num(beat.Elapsed.TotalMilliseconds));beat.Restart();};timer.Start();for(int i=0;i<35;i++){var sw=Stopwatch.StartNew();var orientation=F<CheckBox>(panel,"landscape");orientation.Checked=!orientation.Checked;Wait(panel);elapsed.Add(Num(sw.Elapsed.TotalMilliseconds));}timer.Stop();timer.Dispose();File.WriteAllLines(Path.Combine(dir,"edit-including-debounce-ms.txt"),elapsed);File.WriteAllLines(Path.Combine(dir,"ui-tick-gaps-ms.txt"),uiGaps);long before=Process.GetCurrentProcess().PrivateMemorySize64;int renders=panel.PreviewBuilds;F<NumericUpDown>(panel,"copies").Value=1000;Application.DoEvents();long after=Process.GetCurrentProcess().PrivateMemorySize64;if(renders!=panel.PreviewBuilds)throw new Exception("Copies rendered");File.WriteAllText(Path.Combine(dir,"copies-memory.txt"),before+" -> "+after+"; previews "+renders+" -> "+panel.PreviewBuilds);win.Size=win.MinimumSize;Snap(win,"print-minimum");win.Close();}C(editor,"Apply",LabelSettings.Default());editor.Close();}File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS paint timing; 35 orientation changes; UI heartbeat; 1000 copies memory; minimum size; table.");}catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}}
