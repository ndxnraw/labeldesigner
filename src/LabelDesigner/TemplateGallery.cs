using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EanEtikety {
 sealed class LibrarySearchBox : TextBox {
  internal Func<Keys,bool> Command;
  protected override bool ProcessCmdKey(ref Message msg,Keys key)=>
   Command(key)||base.ProcessCmdKey(ref msg,key);
 }

 // Keep the native selection, keyboard navigation and accessibility of ListView.
 sealed class TemplateGallery : ListView {
  sealed class Card(string file) : ListViewItem(Path.GetFileName(file)[..^8]){
   internal readonly string Caption=Path.GetFileName(file)[..^8];
   internal string Dimensions,Error;
   internal bool Pinned;
   internal Bitmap Preview;
  }
  readonly bool dark;
  readonly Queue<Card> pending=new();
  readonly HashSet<Card> queued=new();
  readonly List<Card> cached=new();
  Card[] cards=[];
  bool reading,compact;
  internal Func<Keys,bool> Command;
  internal string SelectedPath=>SelectedItems.Count==1?(string)SelectedItems[0].Tag:null;
  internal bool Broken=>SelectedItems.Count==1&&((Card)SelectedItems[0]).Error!=null;
  internal event Action PreviewChanged;

  internal TemplateGallery(bool dark){
   this.dark=dark;
   Name="templateLibraryList";
   AccessibleName=Loc.T("Šablóny");
   Dock=DockStyle.Fill;
   Margin=new Padding(0,6,0,6);
   View=View.Tile;
   MultiSelect=false;
   HideSelection=false;
   ShowItemToolTips=true;
   OwnerDraw=true;
   DoubleBuffered=true;
   BorderStyle=BorderStyle.None;
   SizeChanged+=delegate{FitCards();};
   VisibleChanged+=delegate{if(Visible)QueueViewport();};
   FontChanged+=delegate{FitCards();};
  }

  internal void Reload(string directory){
   var files=Directory.GetFiles(directory,"*.ean.xml");
   Array.Sort(files,StringComparer.CurrentCultureIgnoreCase);
   ClearImages();
   cards=files.Select(file=>new Card(file){Tag=file}).ToArray();
  }

  internal void Filter(string query,List<string> pins){
   var selected=SelectedPath;
   var favorites=new HashSet<string>(pins,StringComparer.OrdinalIgnoreCase);
   var compare=CultureInfo.InvariantCulture.CompareInfo;
   string needle=query.Trim();
   var matches=cards.Where(card=>compare.IndexOf(card.Caption,needle,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0).ToArray();
   pending.Clear();queued.Clear();
   BeginUpdate();
   try{
    Items.Clear();
    foreach(var card in matches){
     card.Pinned=favorites.Contains(card.Caption);
     card.Text=Title(card);
    }
    Items.AddRange(matches.OrderByDescending(c=>c.Pinned).ToArray());
   }finally{EndUpdate();}
   var keep=matches.FirstOrDefault(c=>(string)c.Tag==selected);
   if(keep!=null){keep.Selected=keep.Focused=true;keep.EnsureVisible();}
   else if(Items.Count>0)Items[0].EnsureVisible();
   FitCards();
   QueueViewport();
  }

  static string Title(Card card)=>(card.Pinned?Loc.T("Pripnuté")+" · ":"")+card.Caption+
   (card.Error!=null?" · "+Loc.T("Chyba"):card.Dimensions==null?"":" · "+card.Dimensions);

  internal void SetCompact(bool value){
   compact=value;
   FitCards();
   if(SelectedItems.Count>0)SelectedItems[0].EnsureVisible();
  }
  bool fitting;
  void FitCards(){
   if(fitting||Width<80)return;
   fitting=true;
   try{
    int available=Math.Max(60,Width-SystemInformation.VerticalScrollBarWidth-4);
    int columns=compact?1:Math.Max(1,available/Math.Max(LogicalToDeviceUnits(216),Font.Height*7));
    int text=Font.Height*2+LogicalToDeviceUnits(24);
    int height=compact?text:Math.Min(text+LogicalToDeviceUnits(136),Math.Max(text+44,Height-6));
    var size=new Size(available/columns,height);
    if(TileSize!=size){
     TileSize=size;
     if(Visible&&Items.Count>0)(FocusedItem??Items[0]).EnsureVisible();
    }
   }finally{fitting=false;}
  }

  protected override bool ProcessCmdKey(ref Message msg,Keys key)=>
   Command(key)||base.ProcessCmdKey(ref msg,key);

  protected override void OnDrawItem(DrawListViewItemEventArgs e){
   if(e.Item is not Card card||!ClientRectangle.IntersectsWith(e.Bounds))return;
   var area=Rectangle.Inflate(e.Bounds,-4,-3);
   if(area.Width<=20||area.Height<=20)return;
   var g=e.Graphics;
   bool selected=card.Selected;
   bool hc=StudioTheme.HighContrast;
   Color surface=selected?(hc?SystemColors.Highlight:Color.FromArgb(25,80,131)):StudioTheme.Panel(dark);
   Color ink=selected?(hc?SystemColors.HighlightText:Color.White):ForeColor;
   Color muted=hc||selected?ink:dark?Color.FromArgb(176,197,220):Color.FromArgb(75,90,108);
   using(var fill=new SolidBrush(surface))g.FillRectangle(fill,area);
   using(var edge=new Pen(selected&&!hc?StudioTheme.Accent:StudioTheme.Edge(dark),selected?2:1))
    g.DrawRectangle(edge,area);
   Rectangle content=Rectangle.Inflate(area,-10,-6);
   var flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
   // Keep the label legible beside the text when a short window leaves
   // too little height for the normal stacked gallery card.
   bool beside=compact||content.Height-Font.Height*2-4<LogicalToDeviceUnits(85);
   int imageWidth=beside?Math.Min(content.Width/(compact?4:3),content.Height*3/2):content.Width;
   int imageHeight=beside?content.Height:content.Height-Font.Height*2-4;
   var box=new Rectangle(content.X,content.Y,imageWidth,imageHeight);
   if(card.Preview!=null){
    float scale=Math.Min((float)box.Width/card.Preview.Width,(float)box.Height/card.Preview.Height);
    int w=Math.Max(1,(int)(scale*card.Preview.Width)),h=Math.Max(1,(int)(scale*card.Preview.Height));
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(card.Preview,box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2,w,h);
   }else if(card.Error==null){
    Request(card);
    TextRenderer.DrawText(g,"…",Font,box,muted,flags|TextFormatFlags.HorizontalCenter);
   }
   int x=beside?box.Right+12:content.Left;
   int y=beside?content.Top+(content.Height-Font.Height*2)/2:box.Bottom+4;
   var caption=new Rectangle(x,y,Math.Max(1,content.Right-x),Font.Height);
   if(card.Pinned){
    int side=Math.Min(Font.Height,24);
    using var star=HeaderActionButton.CreateIcon(HeaderIcon.Favorite);
    using var transform=new Matrix(side/20f,0,0,side/20f,x,y+(Font.Height-side)/2);
    star.Transform(transform);
    using var brush=new SolidBrush(hc?ink:dark||selected?Color.Gold:Color.DarkGoldenrod);
    g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(brush,star);
    caption.X+=side+4;caption.Width=Math.Max(1,content.Right-caption.X);
   }
   TextRenderer.DrawText(g,card.Caption,Font,caption,ink,flags);
   var details=new Rectangle(x,y+Font.Height,content.Right-x,Font.Height);
   TextRenderer.DrawText(g,card.Error!=null?Loc.T("Chyba"):card.Dimensions??"",Font,details,muted,flags);
   if(Focused&&card.Focused)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(area,-3,-3),ink,surface);
  }

  void QueueViewport(){
   if(!IsHandleCreated||!Visible)return;
   foreach(Card card in Items){
    if(card.Bounds.Top>=ClientSize.Height)break;
    if(OnScreen(card))Request(card);
   }
  }
  void Request(Card card){
   if(card.Error!=null||card.Preview!=null||!queued.Add(card))return;
   pending.Enqueue(card);
   if(!reading){reading=true;BeginInvoke((Action)ReadVisible);}
  }

  // Only visible tiles enter the queue. One worker builds a private bitmap at a time.
  async void ReadVisible(){
   try{
    while(!IsDisposed&&pending.TryDequeue(out var card)){
     if(card.Preview!=null||card.Error!=null||!OnScreen(card)){queued.Remove(card);continue;}
     string path=(string)card.Tag;
     try{
      var result=await Task.Run(()=>Render(path));
      if(IsDisposed||card.ListView!=this){result.Image.Dispose();continue;}
      card.Preview=result.Image;
      card.Dimensions=result.Size;
      cached.Add(card);
      while(cached.Count>48){
       var old=cached.Find(c=>!OnScreen(c));
       if(old==null)break;
       old.Preview.Dispose();old.Preview=null;
       cached.Remove(old);
      }
     }catch(Exception ex){
      if(IsDisposed||card.ListView!=this)continue;
      card.Error=ex.Message;
     }finally{queued.Remove(card);}
     card.Text=Title(card);
     card.ToolTipText=card.Error==null?card.Text:card.Caption+Environment.NewLine+card.Error;
     Invalidate(card.Bounds);
     if(card.Selected)PreviewChanged?.Invoke();
    }
   }finally{reading=false;}
  }
  bool OnScreen(Card card)=>Visible&&card.ListView==this&&ClientRectangle.IntersectsWith(card.Bounds);

  static (Bitmap Image,string Size) Render(string path){
   var settings=Engine.Load(path);
   using var scene=VectorArt.Build(settings);
   double scale=Math.Min(420/settings.Width,260/settings.Height);
   var image=new Bitmap(Math.Max(1,(int)Math.Round(settings.Width*scale)),Math.Max(1,(int)Math.Round(settings.Height*scale)));
   try{
    using var graphics=Graphics.FromImage(image);
    graphics.Clear(Color.White);
    scene.Draw(graphics,new RectangleF(0,0,image.Width,image.Height),false);
    return (image,$"{settings.Width:0.###} × {settings.Height:0.###} mm");
   }catch{image.Dispose();throw;}
  }
  void ClearImages(){
   pending.Clear();queued.Clear();
   foreach(var card in cached){card.Preview.Dispose();card.Preview=null;}
   cached.Clear();
  }
  protected override void Dispose(bool disposing){
   if(disposing)ClearImages();
   base.Dispose(disposing);
  }
 }
}
