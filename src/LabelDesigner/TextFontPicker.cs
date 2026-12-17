using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  sealed class FontChoiceButton:Button {
   internal FontChoiceButton(){
    FlatStyle=FlatStyle.Flat;
    UseMnemonic=false;
    AutoEllipsis=true;
    UpdateHeight();
    FontChanged+=delegate{UpdateHeight();};
   }
   void UpdateHeight()=>Height=Math.Max(30,Font.Height+12);
   protected override void OnPaint(PaintEventArgs e){
    string caption=Text;
    using var background=new SolidBrush(Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position))&&
     !FlatAppearance.MouseOverBackColor.IsEmpty?FlatAppearance.MouseOverBackColor:BackColor);
    e.Graphics.FillRectangle(background,ClientRectangle);
    using var border=new Pen(FlatAppearance.BorderColor);
    e.Graphics.DrawRectangle(border,0,0,Math.Max(0,Width-1),Math.Max(0,Height-1));
    var color=Enabled?ForeColor:SystemColors.GrayText;
    var box=new Rectangle(5,1,Math.Max(1,Width-24),Math.Max(1,Height-2));
    TextRenderer.DrawText(e.Graphics,caption,Font,box,color,TextFormatFlags.EndEllipsis|
     TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    using var pen=new Pen(color,1.6f);
    e.Graphics.DrawLines(pen,new[]{new Point(Width-16,Height/2-2),new Point(Width-11,Height/2+3),new Point(Width-6,Height/2-2)});
    if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-3,-3),color,BackColor);
   }
   protected override bool ProcessCmdKey(ref Message msg,Keys key){
    if(key==Keys.F4||key==(Keys.Alt|Keys.Down)||key==Keys.Enter){PerformClick();return true;}
    return base.ProcessCmdKey(ref msg,key);
   }
  }

  void ChooseInspectorFont(){
   int i=preview.SelectedIndex;
   if(i<0||i>=grid.Rows.Count||!inspectFont.Enabled||TextStyleId(i)!=null)return;
   CommitInspectorIfFocused();
   var source=Read().Texts[i];
   var family=PickFont(source);
   if(family==null||family==source.FontName)return;
   ChangeDocument(s=>s.Texts[i].FontName=family);
   RememberFont(family);
  }
  void RememberFont(string name){
   var recent=workspace.Options.RecentFonts;
   recent.RemoveAll(n=>string.Equals(n,name,StringComparison.OrdinalIgnoreCase));
   recent.Insert(0,name);
   if(recent.Count>6)recent.RemoveRange(6,recent.Count-6);
   SaveFontOptions();
  }
  void SaveFontOptions(){
   try{workspace.SaveOptions();}
   catch(Exception ex){DiagnosticLog.Write("font-options",ex);}
  }

  static (double Points,bool Fits) MeasureField(TextItem item,double dpi){
   if(string.IsNullOrWhiteSpace(item.Text))return (item.Size,true);
   if(item.MinimumFitSize>0||item.Styles.Count!=0){
    var points=FixedTextLayout.Resolve(item,out var fits);
    return (points,fits);
   }
   return (item.Size,LabelChecks.TextFits(item,dpi,true));
  }
  static string FieldMetrics(TextItem item,double points,bool fits){
   string size=points<item.Size-.001?$"{item.Size:0.##} → {points:0.##} pt":$"{points:0.##} pt";
   return fits?size+"   ·   "+$"{item.Width:0.##} × {item.Height:0.##} mm":
    Loc.T("Text sa nezmestí do poľa")+" · "+size;
  }
  string PickFont(TextItem source){
   var families=FontPortability.InstalledFonts();
   var options=workspace.Options;
   var favorites=options.FavoriteFonts;
   using var dialog=FeatureForm("Vybrať písmo",820,520);
   dialog.Name="fontPicker";
   dialog.MinimumSize=new Size(640,430);
   using var tips=new UiToolTip();
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(8)};
   root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
   root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));
   for(int i=0;i<4;i++)root.RowStyles.Add(i==1?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,48));
   dialog.Controls.Add(root);
   var tools=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
   tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   for(int i=0;i<3;i++)tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
   root.Controls.Add(tools,0,0);
   root.SetColumnSpan(tools,2);
   var search=new TextBox{Name="fontSearch",AccessibleName=Loc.T("Vyhľadať písmo"),Dock=DockStyle.Fill,
    PlaceholderText=Loc.T("Hľadať")+"  Ctrl+F"};
   tools.Controls.Add(search,0,0);
   ModernButton Action(string name,string title,HeaderIcon? icon=null){
    var b=new ModernButton{Text=Loc.T(title),Glyph=icon,FlatStyle=FlatStyle.Flat};
    b.Name=name;
    b.AccessibleName=b.Text;
    b.AutoSize=false;
    b.Dock=DockStyle.Fill;
    b.Margin=new Padding(3);
    b.Padding=Padding.Empty;
    tips.SetToolTip(b,b.Text);
    return b;
   }
   var filters=new[]{Action("fontAll","Všetky"),Action("fontFavorites","Obľúbené",HeaderIcon.Favorite),
    Action("fontRecent","Nedávne",HeaderIcon.Undo)};
   for(int i=0;i<3;i++)tools.Controls.Add(filters[i],i+1,0);
   var pin=Action("fontPin","Pridať medzi obľúbené",HeaderIcon.Favorite);
   pin.IconOnly=true;
   var list=new ListBox{Name="fontFamilies",Dock=DockStyle.Fill,IntegralHeight=false,
    DrawMode=DrawMode.OwnerDrawFixed,HorizontalScrollbar=false,AccessibleName=Loc.T("Font")};
   root.Controls.Add(list,0,1);
   var picture=new PictureBox{Name="fontPreview",AccessibleName=Loc.T("Náhľad"),Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
   root.Controls.Add(picture,1,1);
   var report=new Label{Name="fontReport",UseMnemonic=false,AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
   var summary=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
   summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   summary.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,44));
   summary.Controls.Add(report,0,0);
   summary.Controls.Add(pin,1,0);
   root.Controls.Add(summary,0,2);
   root.SetColumnSpan(summary,2);
   var cancel=Action("fontCancel","Zrušiť");
   var apply=Action("fontApply","Použiť",HeaderIcon.Check);
   cancel.DialogResult=DialogResult.Cancel;
   apply.DialogResult=DialogResult.OK;
   root.Controls.Add(cancel,0,3);
   root.Controls.Add(apply,1,3);
   dialog.AcceptButton=apply;
   dialog.CancelButton=cancel;
   ApplyColors(dialog);
   picture.BackColor=Color.White;
   void Report(string message,bool warning){
    report.AccessibleName=report.Text=message;
    report.ForeColor=warning&&!StudioTheme.HighContrast?(dark?Color.Gold:Color.SaddleBrown):StudioTheme.Text(dark);
    tips.SetToolTip(report,message);
   }
   using var artwork=new BatchPreview(picture,message=>Report(message,true));
   void Mark(ModernButton b,bool active){
    if(!active){ApplyColors(b);return;}
    b.BackColor=StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent;
    b.ForeColor=StudioTheme.HighContrast?SystemColors.HighlightText:Color.White;
   }
   int filter=0;
   string selected=source.FontName;
   bool filtering=false;
   double dpi=preview.Settings?.Dpi??300;
   void SelectFont(){
    if(filtering)return;
    artwork.RequestImage(null);
    string family=list.SelectedItem as string;
    apply.Enabled=pin.Enabled=family!=null;
    bool pinned=family!=null&&favorites.Contains(family);
    Mark(pin,pinned);
    pin.AccessibleName=Loc.T(pinned?"Odobrať z obľúbených":"Pridať medzi obľúbené");
    tips.SetToolTip(pin,pin.AccessibleName+"  Ctrl+D");
    if(family==null){Report(Loc.T("Žiadne písma v tomto výbere."),false);return;}
    selected=family;
    try{
     var sample=new TextItem{Text=string.IsNullOrWhiteSpace(source.Text)?"Aa 0123":source.Text,
      FontName=family,Size=source.Size,Center=source.Center,Bold=source.Bold,Styles=string.IsNullOrWhiteSpace(source.Text)?new():source.Styles,
      MinimumFitSize=source.MinimumFitSize,Width=source.Width,Height=source.Height,ColorHex=source.ColorHex};
     var label=new LabelSettings{Width=Math.Max(1,sample.Width),Height=Math.Max(1,sample.Height),HideBarcode=true,Dpi=dpi};
     label.Texts.Add(sample);
     var fit=MeasureField(sample,dpi);
     string issue=FontPortability.CharacterWarning(sample);
     Report(family+"   ·   "+FieldMetrics(sample,fit.Points,fit.Fits)+(issue==null?"":Environment.NewLine+issue),!fit.Fits||issue!=null);
     artwork.RequestImage(()=>{
      using var scene=VectorArt.Build(label);
      return JobOutput.Raster(scene,Math.Min(450,1500*25.4/Math.Max(label.Width,label.Height)));
     });
    }catch(Exception ex){Report(ex.Message,true);apply.Enabled=false;}
   }
   void Filter(){
    filtering=true;
    list.BeginUpdate();
    try{
     list.Items.Clear();
     IEnumerable<string> visible=filter switch{
      1=>families.Where(favorites.Contains),
      2=>options.RecentFonts.Where(n=>n!=null&&families.Contains(n)),_=>families
     };
     foreach(string family in visible)
      if(CultureInfo.CurrentCulture.CompareInfo.IndexOf(family,search.Text.Trim(),
       CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)list.Items.Add(family);
     if(list.Items.Count>0)list.SelectedIndex=selected!=null&&list.Items.Contains(selected)?list.Items.IndexOf(selected):0;
     for(int i=0;i<filters.Length;i++)Mark(filters[i],i==filter);
    }finally{list.EndUpdate();filtering=false;}
    SelectFont();
   }
   for(int i=0;i<filters.Length;i++){
    int choice=i;
    filters[i].Click+=delegate{filter=choice;Filter();};
   }
   pin.Click+=delegate{
    if(list.SelectedItem is not string family)return;
    if(!favorites.Remove(family))favorites.Add(family);
    SaveFontOptions();
    Filter();
   };
   list.SelectedIndexChanged+=delegate{SelectFont();};
   list.MouseDoubleClick+=(_,e)=>{if(list.IndexFromPoint(e.Location)>=0)apply.PerformClick();};
   search.TextChanged+=delegate{Filter();};
   dialog.KeyPreview=true;
   dialog.KeyDown+=(_,e)=>{
    if(e.KeyData==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();}
    else if(e.KeyData==(Keys.Control|Keys.D))pin.PerformClick();
    else if(search.Focused&&e.KeyCode==Keys.Down)list.Focus();
    else return;
    e.SuppressKeyPress=true;
   };
   list.DrawItem+=(_,e)=>{
    if(e.Index<0||e.Index>=list.Items.Count)return;
    e.DrawBackground();
    string family=(string)list.Items[e.Index];
    var bounds=Rectangle.Inflate(e.Bounds,-5,0);
    int w=Math.Min(bounds.Width/3,list.Font.Height*3);
    var flags=TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
    TextRenderer.DrawText(e.Graphics,family,list.Font,new Rectangle(bounds.X,bounds.Y,bounds.Width-w,bounds.Height),e.ForeColor,flags);
    using var face=new Font(family,list.Font.SizeInPoints,FontStyle.Regular);
    TextRenderer.DrawText(e.Graphics,"Aa",face,new Rectangle(bounds.Right-w,bounds.Y,w,bounds.Height),e.ForeColor,flags|TextFormatFlags.HorizontalCenter);
    e.DrawFocusRectangle();
   };
   void Fit(){
    int line=Math.Max(dialog.Font.Height,tools.Controls.Cast<Control>().Max(c=>c.Font.Height)),h=Math.Max(44,line+16);
    root.RowStyles[0].Height=root.RowStyles[3].Height=h;
    root.RowStyles[2].Height=line*2+12;
    list.ItemHeight=Math.Max(34,line+10);
    bool compact=filters.Sum(b=>b.CaptionWidth+12)+Math.Max(190,5*line)>root.Width-root.Padding.Horizontal;
    for(int i=0;i<3;i++){
     var b=filters[i];
     b.IconOnly=compact&&i!=0;
     tools.ColumnStyles[i+1].Width=b.IconOnly?h:b.CaptionWidth+12;
    }
    summary.ColumnStyles[1].Width=h;
    pin.Margin=new Padding(3,Math.Max(3,(line*2+12-h)/2+3),3,Math.Max(3,(line*2+12-h)/2+3));
   }
   foreach(Control c in tools.Controls)c.FontChanged+=delegate{Fit();};
   root.ClientSizeChanged+=delegate{Fit();};
   dialog.FontChanged+=delegate{Fit();};
   dialog.Shown+=delegate{dialog.MinimumSize=new Size(640,430);Fit();search.Focus();};
   Fit();
   Filter();
   return dialog.ShowDialog(this)==DialogResult.OK?list.SelectedItem as string:null;
  }
 }
}
