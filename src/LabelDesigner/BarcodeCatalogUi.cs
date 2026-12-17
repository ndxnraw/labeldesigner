using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
public partial class MainForm {
 sealed class BarcodeEditor:Form {
  readonly MainForm owner;
  readonly LabelSettings doc;
  readonly int index;
  readonly SymbolItem original;
  readonly NamedInputBinding binding;
  readonly TemplateInput input;
  readonly WorkspaceOptions options;
  readonly UiToolTip tips=new();
  readonly TextBox search=new(){Name="barcodeSearch",Dock=DockStyle.Fill};
  readonly TextBox data=new(){Name="barcodeData",Dock=DockStyle.Fill,MaxLength=4000};
  readonly ListBox formats=new(){Name="barcodeFormats",Dock=DockStyle.Fill,
   DrawMode=DrawMode.OwnerDrawFixed,IntegralHeight=false,HorizontalScrollbar=false};
  readonly PictureBox picture=new(){Name="barcodePreview",Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
  readonly Label hint=Caption("barcodeHint"),status=Caption("barcodeStatus");
  readonly CheckBox digits=new(){Name="barcodeDigits",Dock=DockStyle.Fill,Text=Loc.T("Číslice")};
  readonly NumericUpDown width=Dimension("barcodeWidth"),height=Dimension("barcodeHeight");
  readonly NumericUpDown size=Dimension("barcodeDigitSize");
  readonly TableLayoutPanel root=Grid(36,64),content=Grid(100,0),settings=Grid(34,34,32);
  readonly List<(string Key,ModernButton Button)> filters=new();
  readonly Dictionary<BarcodeDefinition,Bitmap> icons=new();
  readonly ModernButton favorite,fields,example,accept;
  readonly BatchPreview preview;
  readonly Timer pause=new(){Interval=140};
  BarcodeDefinition initial,selected;
  List<AiValue> structured;
  string category;
  bool updating,customWidth;
  internal SymbolItem Result { get; private set; }

  static Label Caption(string name)=>new(){Name=name,Dock=DockStyle.Fill,AutoEllipsis=true,
   UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
  static NumericUpDown Dimension(string name)=>new ClickWheelNumericUpDown{Name=name,Minimum=1,
   Maximum=500,DecimalPlaces=2,Increment=.5m,Dock=DockStyle.Fill};
  static TableLayoutPanel Grid(params float[] widths){
   var grid=new TableLayoutPanel{ColumnCount=widths.Length,Dock=DockStyle.Fill,Margin=Padding.Empty};
   foreach(float w in widths)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
   return grid;
  }
  static void Rows(TableLayoutPanel grid,params int[] heights){
   grid.RowCount=heights.Length;
   foreach(int h in heights)grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
  }
  ModernButton ButtonFor(string name,string title,Action click,HeaderIcon? icon=null,bool compact=false){
   var b=(ModernButton)owner.Btn(Loc.T(title),click,icon);
   b.Name=name;
   b.AccessibleName=b.Text;
   b.IconOnly=compact;
   b.AutoSize=false;
   b.Dock=DockStyle.Fill;
   b.Padding=Padding.Empty;
   b.Margin=new Padding(3);
   tips.SetToolTip(b,b.Text);
   return b;
  }
  static string Key(BarcodeDefinition type)=>type.MatrixType??(type.Gs1?"GS1-128":type.Kind.ToString(CultureInfo.InvariantCulture));

  internal BarcodeEditor(MainForm owner,LabelSettings doc,int index,string category){
   this.owner=owner;
   this.doc=doc;
   this.index=index;
   this.category=category;
   options=owner.workspace.Options;
   if(index==-1)original=new SymbolItem{Code=BarcodeContent.From(doc),Width=doc.BarWidth,Height=Engine.BarcodeHeight(doc)};
   if(index<=-3)original=doc.Symbols[-3-index];
   binding=index==-2?null:NamedInputBinding.ForField(doc,index);
   input=binding==null?null:doc.Inputs.Find(i=>i.Id==binding.InputId);
   Text=Loc.T(index==-2?"Pridať kód":"Upraviť kód");
   Font=owner.Font;
   StartPosition=FormStartPosition.CenterParent;
   ShowInTaskbar=false;
   AutoScaleMode=AutoScaleMode.Dpi;
   MinimumSize=new Size(760,540);
   ClientSize=new Size(980,610);
   root.Padding=new Padding(8);
   Rows(root,48,0,66,48);
   Controls.Add(root);

   var tabs=Grid(18,23,10,10,13,13,13);
   foreach(string key in new[]{null,"EAN / UPC","1D","2D","GS1","favorites","recent"}){
    string title=key switch{null=>"Všetky","favorites"=>"Obľúbené","recent"=>"Nedávne","EAN / UPC"=>"EAN/UPC",_=>key};
    HeaderIcon? icon=key switch{"favorites"=>HeaderIcon.Favorite,"recent"=>HeaderIcon.Undo,_=>null};
    var tab=ButtonFor("barcodeFilter"+filters.Count,title,()=>{this.category=key;Filter();},icon,icon.HasValue);
    filters.Add((key,tab));
    tabs.Controls.Add(tab);
   }
   root.Controls.Add(tabs,0,0);
   root.SetColumnSpan(tabs,2);
   var left=Grid(100);
   Rows(left,46,0);
   var find=Grid(100,0);
   search.AccessibleName=Loc.T("Vyhľadať typ kódu");
   search.PlaceholderText=Loc.T("Hľadať")+"  Ctrl+F";
   favorite=ButtonFor("barcodeFavorite","Obľúbené",Pin,HeaderIcon.Favorite,true);
   find.Controls.Add(search,0,0);
   find.Controls.Add(favorite,1,0);
   left.Controls.Add(find,0,0);
   formats.AccessibleName=Loc.T("Typ kódu");
   formats.DrawItem+=DrawFormat;
   left.Controls.Add(formats,0,1);
   root.Controls.Add(left,0,1);

   var right=Grid(100);
   Rows(right,46,32,0,80);
   right.Padding=new Padding(8,0,0,0);
   data.AccessibleName=Loc.T("Obsah kódu");
   data.ReadOnly=binding!=null;
   fields=ButtonFor("barcodeGs1","Identifikátory…",EditFields,HeaderIcon.Data);
   content.Controls.Add(data,0,0);
   content.Controls.Add(fields,1,0);
   right.Controls.Add(content,0,0);
   right.Controls.Add(hint,0,1);
   picture.AccessibleName=Loc.T("Náhľad");
   right.Controls.Add(picture,0,2);
   Rows(settings,30,0);
   AddDimension(width,0,"Šírka");
   AddDimension(height,1,"Výška");
   digits.AccessibleName=Loc.T("Zobraziť číslice");
   tips.SetToolTip(digits,digits.AccessibleName);
   digits.AutoEllipsis=true;
   settings.Controls.Add(digits,2,0);
   size.Minimum=4;
   size.Maximum=72;
   size.AccessibleName=Loc.T("Písmo kódu")+" (pt)";
   tips.SetToolTip(size,size.AccessibleName);
   settings.Controls.Add(size,2,1);
   right.Controls.Add(settings,0,3);
   root.Controls.Add(right,1,1);
   root.Controls.Add(status,0,2);
   root.SetColumnSpan(status,2);
   var footer=Grid(38,10,26,26);
   example=ButtonFor("barcodeSample","Vložiť príklad",()=>{data.Text=selected.Sample;data.Focus();data.SelectAll();},HeaderIcon.Barcode);
   var cancel=ButtonFor("barcodeCancel","Zrušiť",()=>DialogResult=DialogResult.Cancel);
   accept=ButtonFor("barcodeAccept",index==-2?"Vložiť":"Použiť",Save,HeaderIcon.Check);
   footer.Controls.Add(example,0,0);
   footer.Controls.Add(cancel,2,0);
   footer.Controls.Add(accept,3,0);
   root.Controls.Add(footer,0,3);
   root.SetColumnSpan(footer,2);
   AcceptButton=accept;
   CancelButton=cancel;
   preview=new BatchPreview(picture,message=>{accept.Enabled=false;Message(message,true);});
   owner.ApplyColors(this);
   picture.BackColor=Color.White;
   Highlight(accept,true);
   void Fit(){
    int line=Font.Height,button=Math.Max(44,line+15);
    bool shortWindow=ClientSize.Height<4*button+4*line+150;
    root.RowStyles[0].Height=root.RowStyles[3].Height=button;
    root.RowStyles[2].Height=line*2+12;
    left.RowStyles[0].Height=button;
    find.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,button);
    formats.ItemHeight=Math.Max(42,line+14);
    right.RowStyles[0].Height=button+(data.Multiline&&!shortWindow&&Height>620?line:0);
    right.RowStyles[1].Height=shortWindow?0:line+10;
    hint.Visible=!shortWindow;
    right.RowStyles[3].Height=line+button+8;
    settings.RowStyles[0].Height=line+7;
    for(int col=0;col<2;col++){
     var label=(Label)settings.GetControlFromPosition(col,0);
     var caption=label.AccessibleName;
     label.Text=TextRenderer.MeasureText(caption,Font).Width<=settings.Width/3-10?caption:col==0?"↔ mm":"↕ mm";
    }
    digits.Text=TextRenderer.MeasureText(Loc.T("Číslice")+" (pt)",Font).Width<=settings.Width/3-32?
     Loc.T("Číslice")+" (pt)":"Aa · pt";
    if(shortWindow)tabs.ColumnStyles[0].Width=20;
    else tabs.ColumnStyles[0].Width=18;
    tabs.ColumnStyles[1].Width=shortWindow?26:23;
    tabs.ColumnStyles[5].Width=tabs.ColumnStyles[6].Width=shortWindow?10.5f:13;
    ShowStatus();
    bool compact=button+fields.CaptionWidth+Math.Max(200,line*6)>right.Width;
    fields.IconOnly=compact;
    content.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,fields.Visible?(compact?button:fields.CaptionWidth+12):0);
    foreach(var b in new[]{example,accept})b.IconOnly=b.Width<b.CaptionWidth;
    foreach(var (_,tab) in filters)if(tab.Glyph!=null)tab.IconOnly=tab.Width<tab.CaptionWidth;
   }
   FontChanged+=delegate{Fit();};
   SizeChanged+=delegate{Fit();};
   data.MultilineChanged+=delegate{Fit();};
   fields.VisibleChanged+=delegate{Fit();};
   Shown+=delegate{
    MinimumSize=new Size(760,540);
    Fit();
    if(index==-2)search.Focus();else data.Focus();
   };
   var code=original?.Code;
   bool useAi=code==null?Engine.IsGs1(doc):code.Kind==128&&code.Gs1Mode;
   initial=Array.Find(BarcodeCatalog.All,e=>original?.Matrix!=null?e.MatrixType==original.Matrix.Type:
    e.MatrixType==null&&e.Kind==(code?.Kind??doc.Kind)&&e.Gs1==useAi);
   if(code!=null&&useAi)structured=CopyAi(code.ApplicationIdentifiers);
   data.Text=structured!=null?BarcodeDraft.Human(structured):code?.Ean??original?.Matrix?.Data??"";
   if(binding!=null&&structured==null)data.Text=input?.DefaultValue??"";
   digits.Checked=code?.Digits??true;
   size.Value=Math.Clamp((decimal)(code?.DigitSize??12),4,72);
   height.Value=Math.Clamp((decimal)(code?.BarHeight??Math.Min(23.5,doc.Height*.6)),1,500);
   if(original!=null)width.Value=Math.Clamp((decimal)original.Width,1,500);
   search.TextChanged+=delegate{Filter();};
   formats.SelectedIndexChanged+=delegate{if(!updating)SelectFormat();};
   data.TextChanged+=delegate{if(!updating){structured=null;RefreshCode();}};
   width.ValueChanged+=delegate{if(!updating){customWidth=true;RefreshCode();}};
   height.ValueChanged+=delegate{RefreshCode();};
   size.ValueChanged+=delegate{RefreshCode();};
   digits.CheckedChanged+=delegate{size.Visible=digits.Checked;RefreshCode();};
   pause.Tick+=delegate{ValidateCode();};
   Filter();
   Fit();
  }

  void AddDimension(NumericUpDown control,int col,string caption){
   var label=Caption(control.Name+"Label");
   label.Text=control.AccessibleName=Loc.T(caption)+" (mm)";
   label.AccessibleName=label.Text;
   tips.SetToolTip(label,label.Text);
   settings.Controls.Add(label,col,0);
   settings.Controls.Add(control,col,1);
  }

  void Highlight(ModernButton button,bool active){
   if(!active){owner.ApplyColors(button);return;}
   button.BackColor=StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent;
   button.ForeColor=StudioTheme.HighContrast?SystemColors.HighlightText:Color.White;
  }

  bool Allowed(BarcodeDefinition e){
   if(binding!=null)return e==initial;
   return original==null||(original.Matrix!=null)==(e.MatrixType!=null);
  }
  void Filter(){
   var types=BarcodeCatalog.All.Where(Allowed).ToList();
   foreach(var (key,button) in filters){
    Highlight(button,key==category);
    button.Enabled=key==null||key=="favorites"||key=="recent"||types.Any(t=>t.Category==key);
   }
   var results=types.Where(e=>CultureInfo.CurrentCulture.CompareInfo.IndexOf(
    e.Name+" "+e+" "+e.Category,search.Text.Trim(),CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0);
   results=category switch{
    "favorites"=>results.Where(e=>options.FavoriteCodes.Contains(Key(e))),
    "recent"=>results.Where(e=>options.RecentCodes.Contains(Key(e))).OrderBy(e=>options.RecentCodes.IndexOf(Key(e))),
    null=>results,
    _=>results.Where(e=>e.Category==category)
   };
   updating=true;
   formats.BeginUpdate();
   try{
    formats.Items.Clear();
    formats.Items.AddRange(results.ToArray());
    if(formats.Items.Count>0){
     if((selected??initial)!=null&&formats.Items.Contains(selected??initial))formats.SelectedItem=selected??initial;
     else formats.SelectedIndex=0;
    }
   }finally{formats.EndUpdate();updating=false;}
   SelectFormat();
  }

  void Pin(){
   if(selected==null)return;
   string key=Key(selected);
   if(!options.FavoriteCodes.Remove(key))options.FavoriteCodes.Add(key);
   Persist();
   Filter();
  }
  void Persist(){
   try{owner.workspace.SaveOptions();}
   catch(Exception ex){DiagnosticLog.Write("barcode-options",ex);}
  }
  internal void Remember(){
   string key=Key(selected);
   options.RecentCodes.RemoveAll(value=>value==key);
   options.RecentCodes.Insert(0,key);
   options.RecentCodes=options.RecentCodes.Take(6).ToList();
   Persist();
  }

  void SelectFormat(){
   selected=formats.SelectedItem as BarcodeDefinition;
   bool matrix=selected?.MatrixType!=null;
   bool gs1=selected?.Gs1==true||selected?.MatrixType?.StartsWith("GS1 ",StringComparison.Ordinal)==true;
   updating=true;
   try{
    favorite.Enabled=selected!=null;
    bool pinned=selected!=null&&options.FavoriteCodes.Contains(Key(selected));
    Highlight(favorite,pinned);
    favorite.AccessibleName=Loc.T(pinned?"Odobrať z obľúbených":"Pridať medzi obľúbené");
    tips.SetToolTip(favorite,favorite.AccessibleName+"  Ctrl+D");
    data.Enabled=selected!=null;
    fields.Visible=gs1;
    fields.Enabled=binding==null||binding.ApplicationIdentifier!=null;
    example.Enabled=selected!=null&&binding==null;
    data.Multiline=matrix;
    data.AcceptsReturn=matrix;
    data.PlaceholderText=Loc.T("Obsah kódu");
    hint.Text=binding==null?(selected==null?"":Loc.T(selected.Hint)):
     Loc.T("Pomenovaný vstup")+" · "+input?.Name;
    hint.AccessibleName=data.AccessibleDescription=hint.Text;
    tips.SetToolTip(hint,hint.Text);
    tips.SetToolTip(data,hint.Text);
    height.Visible=digits.Visible=settings.GetControlFromPosition(1,0).Visible=!matrix;
    size.Visible=!matrix&&digits.Checked;
    if(original==null&&!customWidth){
     double w=matrix?Math.Min(40,doc.Width-6):Math.Min(doc.BarWidth,doc.Width-6);
     if(matrix&&BarcodeCatalog.Square(selected.MatrixType))w=Math.Min(w,doc.Height-6);
     width.Value=Math.Clamp((decimal)w,1,500);
    }
   }finally{updating=false;}
   RefreshCode();
  }

  void EditFields(){
   if(!fields.Enabled||selected==null)return;
   try{
    var values=selected.Gs1&&structured!=null?structured:
     data.Text.Length==0?new List<AiValue>():Gs1.ParseFields(data.Text);
    if(values.Count>20)throw new ArgumentException(Loc.T("GS1: pridajte 1 až 20 identifikátorov."));
    using var editor=new Gs1EditorDialog(values,selected.MatrixType,binding?.ApplicationIdentifier,input?.DefaultValue){Font=Font};
    editor.UseTheme(owner.ApplyColors);
    if(editor.ShowDialog(this)!=DialogResult.OK)return;
    updating=true;
    try{
     structured=selected.Gs1?editor.Values:null;
     data.Text=BarcodeDraft.Human(editor.Values);
    }finally{updating=false;}
    ValidateCode();
   }catch(Exception ex){Message(ex.Message,true);data.Focus();}
  }

  void Message(string text,bool error=false,bool warning=false){
   status.ForeColor=StudioTheme.HighContrast?SystemColors.ControlText:
    error?(owner.dark?Color.Salmon:Color.Firebrick):warning?(owner.dark?Color.Gold:Color.SaddleBrown):StudioTheme.Text(owner.dark);
   status.AccessibleName=text;
   ShowStatus();
   tips.SetToolTip(status,text);
   AccessibilityNotifyClients(AccessibleEvents.NameChange,-1);
  }

  void ShowStatus(){
   string full=status.AccessibleName??"";
   int newline=full.IndexOf(Environment.NewLine,StringComparison.Ordinal);
   status.Text=newline>=0&&TextRenderer.MeasureText(full,Font,new Size(Math.Max(1,status.Width-8),0),
    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height>status.Height?full[..newline]:full;
  }

  void RefreshCode(){
   if(updating)return;
   pause.Stop();
   if(data.TextLength<=80){ValidateCode();return;}
   accept.Enabled=false;
   preview.RequestImage(null);
   Message(Loc.T("Kontrola…"));
   pause.Start();
  }
  void ValidateCode(){
   pause.Stop();
   accept.Enabled=false;
   Result=null;
   preview.RequestImage(null);
   if(selected==null){
    Message(Loc.T(category=="favorites"&&search.TextLength==0?"Typ pridáte medzi obľúbené hviezdičkou alebo Ctrl+D.":
     category=="recent"&&search.TextLength==0?"Tu sa zobrazia naposledy použité typy kódov.":
     "Nenašiel sa žiadny typ. Zmeňte filter alebo hľadaný text."));
    return;
   }
   if(string.IsNullOrEmpty(data.Text)&&binding==null){
    Message(Loc.T("Zadajte obsah alebo vložte príklad."));
    return;
   }
   try{
    var draft=new BarcodeDraft(doc,original,selected,data.Text,structured,(double)width.Value,
     (double)height.Value,digits.Checked,(double)size.Value,binding,input,owner.currentTime());
    Result=draft.Item;
    accept.Enabled=true;
    if(draft.Artwork==null){Message(draft.Warning,false,true);return;}
    string metrics=$"{selected}  ·  {Result.Width:0.##} × {Result.Height:0.##} mm  ·  {Loc.T("Modul")} {draft.Dots} px";
    if(draft.CheckDigit!=null)metrics+="  ·  "+Loc.T("Kontrolná číslica")+" "+draft.CheckDigit;
    if(!string.IsNullOrEmpty(draft.Warning))metrics=draft.Warning+Environment.NewLine+metrics;
    Message(metrics,false,!string.IsNullOrEmpty(draft.Warning));
    preview.RequestImage(()=>BarcodeDraft.Render(draft.Artwork));
   }catch(Exception ex){Message(ex.Message,true);}
  }
  void Save(){
   ValidateCode();
   if(accept.Enabled)DialogResult=DialogResult.OK;
  }

  protected override bool ProcessCmdKey(ref Message msg,Keys keys){
   switch(keys){
    case Keys.Control|Keys.F:search.Focus();search.SelectAll();return true;
    case Keys.Control|Keys.D:Pin();return true;
    case Keys.Control|Keys.Enter:Save();return true;
    case Keys.Down when search.Focused:formats.Focus();return true;
    case Keys.Enter when formats.Focused||search.Focused:data.Focus();data.SelectAll();return true;
    case Keys.F1:UiMessageBox.Show(this,hint.Text+Environment.NewLine+status.AccessibleName,Text);return true;
   }
   return base.ProcessCmdKey(ref msg,keys);
  }

  // Cache a small example for each visible format. These use public samples only.
  Bitmap Thumbnail(BarcodeDefinition type){
   if(icons.TryGetValue(type,out var icon))return icon;
   try{
    var draft=new BarcodeDraft(new LabelSettings{Dpi=600},null,type,type.Sample,null,type.Kind==1002?165:50,24,false,12,null,null,DateTime.Today);
    using var full=BarcodeDraft.Render(draft.Artwork);
    icon=new Bitmap(full,type.MatrixType!=null&&BarcodeCatalog.Square(type.MatrixType)?32:72,32);
   }catch(Exception ex){
    DiagnosticLog.Write("barcode-thumbnail",ex);
    icon=null;
   }
   icons[type]=icon;
   return icon;
  }
  void DrawFormat(object sender,DrawItemEventArgs e){
   if(e.Index<0||e.Index>=formats.Items.Count)return;
   var entry=(BarcodeDefinition)formats.Items[e.Index];
   bool active=(e.State&DrawItemState.Selected)!=0;
   Color bg=active?(StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent):formats.BackColor;
   Color fg=active?(StudioTheme.HighContrast?SystemColors.HighlightText:Color.White):formats.ForeColor;
   using var brush=new SolidBrush(bg);
   e.Graphics.FillRectangle(brush,e.Bounds);
   var rect=Rectangle.Inflate(e.Bounds,-6,-2);
   if(rect.Width>=formats.Font.Height*7&&Thumbnail(entry) is Bitmap icon){
    e.Graphics.FillRectangle(Brushes.White,rect.Left,rect.Top+(rect.Height-36)/2,76,36);
    e.Graphics.DrawImageUnscaled(icon,rect.Left+(76-icon.Width)/2,rect.Top+(rect.Height-icon.Height)/2);
    rect.X+=84;
    rect.Width-=84;
   }
   TextRenderer.DrawText(e.Graphics,entry.ToString(),formats.Font,rect,fg,
    TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
   e.DrawFocusRectangle();
  }
  protected override void Dispose(bool disposing){
   if(disposing){
    pause.Dispose();
    preview?.Dispose();
    tips.Dispose();
    foreach(var icon in icons.Values)icon?.Dispose();
    icons.Clear();
   }
   base.Dispose(disposing);
  }
 }
}
}
