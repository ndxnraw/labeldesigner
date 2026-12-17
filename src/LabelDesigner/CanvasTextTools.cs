using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  sealed class AlignTextButton:ModernButton {
   internal bool Centered;
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);
    int w=Math.Min(Width-12,Font.Height),gap=Math.Max(4,w/4);
    using var pen=new Pen(Enabled?ForeColor:SystemColors.GrayText,Math.Max(2,w/12));
    for(int i=-1;i<=1;i++){
     int length=i==0?w*2/3:w,x=(Width-(Centered?length:w))/2;
     int y=Height/2+i*gap;
     e.Graphics.DrawLine(pen,x,y,x+length,y);
    }
   }
  }

  sealed class CanvasTextTools:Panel {
   readonly MainForm owner;
   readonly FontChoiceButton face=new();
   readonly ClickWheelNumericUpDown size=new(){Minimum=4,Maximum=144,Increment=.5m,DecimalPlaces=1};
   readonly SelectionFormatButton bold=new(),italic=new();
   readonly TextColorButton color=new();
   readonly AlignTextButton align=new();
   readonly ModernButton more=new(),done=new(),fit=new(),grow=new();
   readonly Label metrics=new(){UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
   readonly UiToolTip tips=new();
   readonly Timer inspect=new(){Interval=200};
   readonly UiContextMenuStrip menu=new();
   TextItem field;
   bool syncing,overflow,custom;
   string summary;
   int Index=>owner.textEditIndex;
   CanvasTextBox Edit=>owner.inlineText;
   internal bool InPopup {get;private set;}
   internal Control ActiveField=>Controls.Cast<Control>().FirstOrDefault(c=>c.ContainsFocus);

   internal CanvasTextTools(MainForm owner){
    this.owner=owner;
    Name="canvasTextTools";
    AccessibleName=Loc.T("Formátovanie textu");
    AccessibleRole=AccessibleRole.ToolBar;
    Font=owner.Font;
    BorderStyle=BorderStyle.FixedSingle;
    TabStop=false;
    face.Click+=delegate{ChooseFont();};
    Add(face,"Font","Vybrať písmo");
    Add(size,"Size","Veľkosť (pt)");
    size.ValueChanged+=delegate{if(!syncing&&custom)ResizeText((double)size.Value);};
    AddButton(bold,"Bold","Tučné","B",()=>Emphasize(TextEmphasis.Bold));
    AddButton(italic,"Italic","Kurzíva","I",()=>Emphasize(TextEmphasis.Italic));
    bold.Font=UiFonts.Get(Font.Size,FontStyle.Bold);
    tips.SetToolTip(bold,bold.AccessibleName+" (Ctrl+B)");
    tips.SetToolTip(italic,italic.AccessibleName+" (Ctrl+I)");
    AddButton(align,"Align","Zarovnanie","",ToggleAlignment);
    AddButton(color,"Color","Farba textu","A",ChooseColor);
    AddButton(more,"More","Ďalšie možnosti","…",ShowMenu);
    AddButton(done,"Done","Použiť","",()=>owner.InlineToolbarKey(Keys.Control|Keys.Enter));
    done.Glyph=HeaderIcon.Check;
    done.IconOnly=true;
    Add(metrics,"Status","Text v poli");
    AddButton(fit,"Fit","Prispôsobiť text pevnému poľu",Loc.T("Prispôsobiť"),FitField);
    AddButton(grow,"Grow","Zväčšiť rám",Loc.T("Zväčšiť rám"),GrowField);
    owner.ApplyColors(this);
    done.BackColor=StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent;
    done.ForeColor=StudioTheme.HighContrast?SystemColors.HighlightText:Color.White;
    inspect.Tick+=delegate{
     inspect.Stop();
     if(field==null||Edit==null||Index<0)return;
     var warning=FontPortability.CharacterWarning(field);
     if(warning!=null)Status(warning+"  ·  "+summary,true);
    };
   }
   void Add(Control control,string name,string title){
    control.Name="inline"+name;
    control.TabIndex=Controls.Count;
    control.AccessibleName=Loc.T(title);
    tips.SetToolTip(control,control.AccessibleName);
    Controls.Add(control);
   }
   void AddButton(ModernButton button,string name,string title,string caption,Action action){
    button.Text=caption;
    button.FlatStyle=FlatStyle.Flat;
    button.Padding=Padding.Empty;
    button.Click+=delegate{action();};
    Add(button,name,title);
   }

   internal void UpdateFields(TextItem item,double points,bool fits){
    field=item;
    syncing=true;
    try{
     custom=owner.TextStyleId(Index)==null&&!owner.HasConditionalTextStyle(Index);
     face.Enabled=size.Enabled=align.Enabled=custom;
     face.Text=item.FontName;
     tips.SetToolTip(face,item.FontName+" · Ctrl+Shift+F");
     size.Value=Math.Clamp((decimal)item.Size,4,144);
     align.Centered=item.Center;
     align.AccessibleName=Loc.T("Zarovnanie")+" · "+Loc.T(item.Center?"Na stred":"Vľavo");
     tips.SetToolTip(align,align.AccessibleName);
     align.Invalidate();
     color.AccessibleDescription=item.ColorHex??"#000000";
     tips.SetToolTip(color,color.AccessibleName+" · "+color.AccessibleDescription);
     color.Invalidate();
     overflow=!fits;
     fit.Enabled=custom&&item.MinimumFitSize<=0;
     grow.Enabled=!owner.LayoutVariantPreviewActive&&!owner.preview.InVerticalStack(Index)&&
      item.Rotation==0&&item.Y+item.Height+.01<owner.preview.Settings.Height;
     summary=FieldMetrics(item,points,fits);
     Status(summary,overflow);
     Arrange();
     inspect.Stop();
     inspect.Start();
    }finally{syncing=false;}
   }
   void Status(string title,bool warning){
    metrics.Text=metrics.AccessibleName=title;
    tips.SetToolTip(metrics,title);
    metrics.ForeColor=StudioTheme.HighContrast?SystemColors.WindowText:
     warning?(owner.dark?Color.Gold:Color.Firebrick):StudioTheme.Text(owner.dark);
   }
   void Arrange(){
    var area=owner.preview.ClientSize;
    int side=Math.Max(34,Font.Height+12);
    int number=Math.Max(size.PreferredHeight+40,TextRenderer.MeasureText("144,0",Font).Width+34);
    int preferred=Math.Max(164,Font.Height*7)+number+6*(side+3)+12;
    int w=Math.Min(area.Width,preferred);
    int available=w-10;
    bool full=available>=number+6*(side+3)+64;
    bool pair=full||available>=4*(side+3)+48;
    bool showSize=full||available>=number+(pair?4:2)*(side+3)+60;
    bool showDone=available>=2*(side+3)+42;
    bool showFace=available>=side+44;
    bool actions=overflow&&available>=fit.CaptionWidth+grow.CaptionWidth+Font.Height*7+18;
    bool showMore=!full||(overflow&&!actions);
    int buttons=(pair?2:0)+(full?2:0)+(showDone?1:0)+(showMore?1:0);
    int faceWidth=available-buttons*(side+3)-(showSize?number+3:0);
    int x=4;
    void Place(Control c,int width,bool show){
     c.Visible=show;
     if(!show)return;
     c.SetBounds(x,3,Math.Max(1,width),side);
     x+=width+3;
    }
    SuspendLayout();
    try{
     Place(face,faceWidth,showFace);
     Place(size,number,showSize);
     if(showSize)size.Top=3+Math.Max(0,(side-size.Height)/2);
     Place(bold,side,pair);
     Place(italic,side,pair);
     Place(align,side,full);
     Place(color,side,full);
     Place(more,Math.Min(side,available),showMore);
     Place(done,side,showDone);
     int bottom=side+6;
     int details=actions?side:Font.Height+6;
     int right=w-6;
     foreach(var b in new[]{grow,fit}){
      b.Visible=actions&&b.Enabled;
      if(actions&&b.Enabled){
       right-=b.CaptionWidth+4;
       b.SetBounds(right,bottom,b.CaptionWidth,details);
      }
     }
     metrics.SetBounds(6,bottom,Math.Max(1,right-10),details);
     Size=new Size(w,Math.Min(bottom+details+5,Math.Max(1,area.Height-40)));
    }finally{ResumeLayout(false);}
   }

   internal void RefreshSelection(){
    if(Edit==null||Index<0||syncing)return;
    var source=StyledGridText(owner.grid.Rows[Index]);
    int start=CanvasTextBox.DocumentOffset(source.Text,Edit.SelectionStart);
    int end=CanvasTextBox.DocumentOffset(source.Text,Edit.SelectionStart+Edit.SelectionLength);
    var (present,absent)=SelectionEffects(source,start,end);
    void Update(SelectionFormatButton button,TextEmphasis effect){
     button.Enabled=end>start;
     var state=(present&effect)==0?CheckState.Unchecked:
      (absent&effect)!=0?CheckState.Indeterminate:CheckState.Checked;
     button.SetSelectionState(state);
     bool active=state!=CheckState.Unchecked;
     button.BackColor=active?(StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent):face.BackColor;
     button.ForeColor=active?(StudioTheme.HighContrast?SystemColors.HighlightText:Color.White):face.ForeColor;
    }
    Update(bold,TextEmphasis.Bold);
    Update(italic,TextEmphasis.Italic);
   }

   // RichEdit's native undo also records our repainting of font runs. Store
   // semantic changes to this field only, separate from the document history.
   sealed record EditStep(object[] Values,int Start,int Length);
   readonly List<EditStep> undo=new(),redo=new();
   EditStep Snapshot(){
    var cells=owner.grid.Rows[Index].Cells;
    return new EditStep(cells.Cast<DataGridViewCell>().Select(c=>c.Value).ToArray(),
     Edit.SelectionStart,Edit.SelectionLength);
   }
   internal void BeforeChange(){
    if(undo.Count>=64)undo.RemoveAt(0);
    undo.Add(Snapshot());
    redo.Clear();
   }
   internal void Step(bool forward){
    var source=forward?redo:undo;
    if(source.Count==0)return;
    (forward?undo:redo).Add(Snapshot());
    var step=source[^1];
    source.RemoveAt(source.Count-1);
    var row=owner.grid.Rows[Index];
    owner.loading=owner.stylingInline=true;
    try{
     for(int i=0;i<step.Values.Length;i++)row.Cells[i].Value=step.Values[i];
     Edit.Text=Convert.ToString(step.Values[0]);
     Edit.Select(Math.Min(step.Start,Edit.TextLength),step.Length);
    }finally{owner.loading=owner.stylingInline=false;}
    owner.RefreshTextEdit();
   }
   void Change(Action<DataGridViewRow> apply){
    if(Edit==null||Index<0||syncing||owner.endingTextEdit)return;
    BeforeChange();
    bool prior=owner.loading;
    owner.loading=true;
    try{apply(owner.grid.Rows[Index]);}
    finally{owner.loading=prior;}
    owner.StoreAutoGeometry(Index);
    owner.RefreshTextEdit();
   }
   void ResizeText(double points){
    Change(row=>{
     row.Cells[5].Value=points;
     row.Cells[MinimumFitColumn].Value=Math.Min(points,Convert.ToDouble(row.Cells[MinimumFitColumn].Value??0d));
    });
   }
   void Emphasize(TextEmphasis emphasis){
    owner.ApplySelectionStyle(Edit,emphasis);
    Edit?.Focus();
   }
   void ToggleAlignment(){
    if(custom)Change(row=>row.Cells[7].Value=!field.Center);
    Edit?.Focus();
   }
   void FitField(){
    if(fit.Enabled)Change(row=>{
     row.Cells[9].Value=false;
     row.Cells[MinimumFitColumn].Value=Math.Min(6,field.Size);
    });
    Edit?.Focus();
   }
   void GrowField(){
    if(grow.Enabled){
     var label=owner.preview.Settings;
     double needed=FixedTextLayout.RequiredHeight(field,field.Width,label.Dpi);
     double newHeight=Math.Min(500,Math.Min(label.Height-field.Y,Math.Ceiling(needed*100)/100));
     if(newHeight>field.Height)Change(row=>row.Cells[4].Value=owner.Display(newHeight));
    }
    Edit?.Focus();
   }
   void Popup(Action action){
    if(Edit==null||InPopup)return;
    InPopup=true;
    try{action();}
    finally{
     InPopup=false;
     Edit?.Focus();
    }
   }
   internal void ChooseFont(){
    if(!custom)return;
    Popup(()=>{
     string family=owner.PickFont(field);
     if(family==null||family==field.FontName)return;
     var fonts=(DataGridViewComboBoxColumn)owner.grid.Columns[8];
     if(!fonts.Items.Contains(family))fonts.Items.Add(family);
     Change(row=>row.Cells[8].Value=family);
    });
   }
   void ChooseColor(){
    Popup(()=>{
     using var dialog=owner.FeatureForm("Farba textu",500,370);
     var fields=owner.FeatureStack(dialog);
     var input=owner.ArtworkColorField(fields,"Farba textu","textColorHex",field.ColorHex??"#000000");
     owner.AddAccept(dialog,fields,()=>{var chosen=ArtworkColorValue(input);Change(row=>row.Cells[TextColorColumn].Value=chosen);});
     dialog.ShowDialog(owner);
    });
   }
   void ShowMenu(){
    if(menu.Visible)return;
    while(menu.Items.Count>0)menu.Items[0].Dispose();
    void ActionFor(Control button,Action action,string title=null){
     var item=menu.Items.Add(title??button.AccessibleName);
     item.Enabled=button.Enabled;
     item.Click+=delegate{action();};
    }
    if(!face.Visible)ActionFor(face,ChooseFont);
    if(!size.Visible){
     ActionFor(size,()=>ChangeSize(1),Loc.T("Zväčšiť písmo"));
     ActionFor(size,()=>ChangeSize(-1),Loc.T("Zmenšiť písmo"));
    }
    if(!bold.Visible){
     ActionFor(bold,()=>Emphasize(TextEmphasis.Bold));
     ActionFor(italic,()=>Emphasize(TextEmphasis.Italic));
    }
    if(!align.Visible)ActionFor(align,ToggleAlignment,Loc.T(field.Center?"Vľavo":"Na stred"));
    if(!color.Visible)ActionFor(color,ChooseColor);
    if(overflow&&!fit.Visible&&!grow.Visible){
     ActionFor(fit,FitField);
     ActionFor(grow,GrowField);
    }
    ActionFor(metrics,()=>Popup(()=>UiMessageBox.Show(owner,metrics.Text,Loc.T("Text v poli"))),Loc.T("Podrobnosti"));
    menu.Font=Font;
    menu.Show(more,new Point(0,more.Height));
   }
   void ChangeSize(int delta){
    if(custom)ResizeText(Math.Clamp(field.Size+delta,4,144));
    Edit?.Focus();
   }
   protected override void Dispose(bool disposing){
    if(disposing){inspect.Dispose();menu.Dispose();tips.Dispose();}
    base.Dispose(disposing);
   }
  }
 }
}
