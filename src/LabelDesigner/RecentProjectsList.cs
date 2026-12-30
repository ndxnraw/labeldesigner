using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EanEtikety {
 sealed class RecentProjectsList : ListBox {
  readonly Dictionary<string,string> modified=new();
  readonly UiToolTip tip=new();
  int hovered=-1;

  readonly bool welcome;
  internal RecentProjectsList(List<string> paths,bool welcome=false){
   this.welcome=welcome;
   Name="recentProjects";
   AccessibleName=Loc.T("Nedávne projekty");
   Dock=DockStyle.Fill;
   HorizontalScrollbar=false;
   IntegralHeight=false;
   BorderStyle=BorderStyle.None;
   DrawMode=DrawMode.OwnerDrawFixed;
   ItemHeight=Font.Height*2+16;
   if(!welcome)FontChanged+=delegate{ItemHeight=Font.Height*2+16;};
   Items.AddRange(paths.ToArray());
   // The start page must not probe files on removable or disconnected drives.
   if(!welcome)VisibleChanged+=delegate{if(Visible)LoadDates();};
   if(welcome){
    // Each card fills its entire row. Do not erase the row before repainting it.
    SetStyle(ControlStyles.Opaque,true);
    tip.ReshowDelay=tip.InitialDelay;
   }
   MouseMove+=(_,e)=>HoverRow(IndexFromPoint(e.Location));
   MouseLeave+=(_,_)=>HoverRow(-1);
  }

  void HoverRow(int index){
   if(index==hovered)return;
   int previous=hovered;
   hovered=index;
   if(welcome){
    Cursor=index<0?Cursors.Default:Cursors.Hand;
    RepaintRow(previous);
    RepaintRow(index);
   }
   tip.SetToolTip(this,index<0?null:(string)Items[index]);
  }

  void RepaintRow(int index){
   if(index<0||index>=Items.Count||index==SelectedIndex)return;
   var row=Rectangle.Intersect(ClientRectangle,GetItemRectangle(index));
   if(row.Width>0&&row.Height>0)Invalidate(row);
  }

  internal void ReplaceRecent(List<string> paths){
   HoverRow(-1);
   BeginUpdate();
   try{
    Items.Clear();
    if(paths!=null)Items.AddRange(paths.ToArray());
   }finally{EndUpdate();}
  }

  bool started;
  async void LoadDates(){
   if(started)return;
   started=true;
   // A previous project can be on a disconnected drive.
   string[] files=new string[Items.Count];
   Items.CopyTo(files,0);
   foreach(string path in files){
    string date=await Task.Run(()=>{
     try{
      var file=new FileInfo(path);
      return file.Exists?file.LastWriteTime.ToString("d"):"";
     }catch(Exception){return "";}
    });
    if(IsDisposed)return;
    modified[path]=date;
    Invalidate();
   }
  }

  protected override void OnDrawItem(DrawItemEventArgs e){
   if(e.Index<0||e.Index>=Items.Count||e.Bounds.Width<=0||e.Bounds.Height<=0)return;
   if(!welcome){
    e.DrawBackground();
    DrawRow(e);
    return;
   }
   // The native ListBox owns scrolling and selection. Paint one complete card
   // off-screen so the fill, icon and text appear in the same frame.
   using var buffer=BufferedGraphicsManager.Current.Allocate(e.Graphics,e.Bounds);
   buffer.Graphics.ResetTransform();
   var bounds=new Rectangle(Point.Empty,e.Bounds.Size);
   DrawRow(new DrawItemEventArgs(buffer.Graphics,Font,bounds,e.Index,e.State,e.ForeColor,e.BackColor));
   buffer.Render();
  }

  void DrawRow(DrawItemEventArgs e){
   var path=(string)Items[e.Index];
   var date=modified.GetValueOrDefault(path,"");
   var line=Rectangle.Inflate(e.Bounds,-8,-6);
   line.Height=Font.Height+2;
   var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
   var secondary=StudioTheme.HighContrast||e.State.HasFlag(DrawItemState.Selected)?
    e.ForeColor:BackColor.GetBrightness()<.5?Color.LightSteelBlue:Color.FromArgb(78,93,110);
   if(welcome){
    bool selected=e.State.HasFlag(DrawItemState.Selected);
    bool dark=BackColor.GetBrightness()<.5;
    var box=e.Bounds;
    box.Height-=LogicalToDeviceUnits(8);
    if(box.Width<2||box.Height<2)return;
    using var background=new SolidBrush(BackColor);
    using var surface=new SolidBrush(selected?SystemColors.Highlight:StudioTheme.Panel(dark));
    using var shape=LaunchArtwork.Rounded(box,LogicalToDeviceUnits(9));
    var g=e.Graphics;
    g.FillRectangle(background,e.Bounds);
    var mode=g.SmoothingMode;
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.FillPath(surface,shape);
    if(!selected&&hovered==e.Index&&!StudioTheme.HighContrast){
     using var highlight=new SolidBrush(Color.FromArgb(26,ForeColor));
     g.FillPath(highlight,shape);
    }
    g.SmoothingMode=mode;
    int icon=Font.Height, inset=Math.Min(icon,e.Bounds.Width/14);
    WelcomePage.DrawIcon(g,HeaderIcon.Label,selected||StudioTheme.HighContrast?e.ForeColor:
     dark?Color.LightSkyBlue:StudioTheme.Accent,
     new Rectangle(inset,box.Y+(box.Height-icon)/2,icon,icon));
    line.Y=box.Y+box.Height/2-line.Height;
    line.X+=icon+inset;
    line.Width-=icon+inset;
   }
   var dateArea=line;
   int dateWidth=TextRenderer.MeasureText(date,Font).Width;
   if(dateWidth>0&&dateWidth<line.Width/2){
    line.Width-=dateWidth+14;
    TextRenderer.DrawText(e.Graphics,date,Font,dateArea,secondary,flags|TextFormatFlags.Right);
   }
   string file=Path.GetFileName(path);
   string title=file.EndsWith(".ean.xml",StringComparison.OrdinalIgnoreCase)?file[..^8]:file;
   TextRenderer.DrawText(e.Graphics,title,welcome?UiFonts.Get(Font.Size,FontStyle.Bold):Font,line,e.ForeColor,flags|TextFormatFlags.EndEllipsis);
   dateArea.Y+=line.Height;
   TextRenderer.DrawText(e.Graphics,Path.GetDirectoryName(path),UiFonts.Get(Font.Size*.88f),dateArea,secondary,
    flags|TextFormatFlags.PathEllipsis);
   if(!welcome)e.DrawFocusRectangle();
  }
  protected override void Dispose(bool disposing){
   if(disposing)tip.Dispose();
   base.Dispose(disposing);
  }
 }
}
