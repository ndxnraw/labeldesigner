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

  internal RecentProjectsList(List<string> paths){
   Name="recentProjects";
   AccessibleName=Loc.T("Nedávne projekty");
   Dock=DockStyle.Fill;
   HorizontalScrollbar=false;
   IntegralHeight=false;
   BorderStyle=BorderStyle.None;
   DrawMode=DrawMode.OwnerDrawFixed;
   ItemHeight=Font.Height*2+16;
   FontChanged+=delegate{ItemHeight=Font.Height*2+16;};
   Items.AddRange(paths.ToArray());
   VisibleChanged+=delegate{if(Visible)LoadDates();};
   MouseMove+=delegate(object sender,MouseEventArgs e){
    int index=IndexFromPoint(e.Location);
    if(index==hovered)return;
    hovered=index;
    tip.SetToolTip(this,index<0?null:(string)Items[index]);
   };
   MouseLeave+=delegate{hovered=-1;tip.SetToolTip(this,null);};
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
   if(e.Index<0||e.Index>=Items.Count)return;
   e.DrawBackground();
   var path=(string)Items[e.Index];
   var date=modified.GetValueOrDefault(path,"");
   var line=Rectangle.Inflate(e.Bounds,-8,-6);
   line.Height=Font.Height+2;
   var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
   var secondary=StudioTheme.HighContrast||e.State.HasFlag(DrawItemState.Selected)?
    e.ForeColor:BackColor.GetBrightness()<.5?Color.LightSteelBlue:Color.FromArgb(78,93,110);
   var dateArea=line;
   int dateWidth=TextRenderer.MeasureText(date,Font).Width;
   if(dateWidth>0&&dateWidth<line.Width/2){
    line.Width-=dateWidth+14;
    TextRenderer.DrawText(e.Graphics,date,Font,dateArea,secondary,flags|TextFormatFlags.Right);
   }
   string file=Path.GetFileName(path);
   string title=file.EndsWith(".ean.xml",StringComparison.OrdinalIgnoreCase)?file[..^8]:file;
   TextRenderer.DrawText(e.Graphics,title,Font,line,e.ForeColor,flags|TextFormatFlags.EndEllipsis);
   dateArea.Y+=line.Height;
   TextRenderer.DrawText(e.Graphics,Path.GetDirectoryName(path),UiFonts.Get(Font.Size*.88f),dateArea,secondary,
    flags|TextFormatFlags.PathEllipsis);
   e.DrawFocusRectangle();
  }
  protected override void Dispose(bool disposing){
   if(disposing)tip.Dispose();
   base.Dispose(disposing);
  }
 }
}
