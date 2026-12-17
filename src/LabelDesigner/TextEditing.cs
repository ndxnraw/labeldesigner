using System;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public sealed class TextEditBox:TextBox {
 public event Action<bool> EndRequested;
 public event Action<TextEmphasis> FormatRequested;
 protected override bool ProcessCmdKey(ref Message message,Keys key){if(FormatRequested!=null&&(key==(Keys.Control|Keys.B)||key==(Keys.Control|Keys.I))){FormatRequested((key&Keys.KeyCode)==Keys.B?TextEmphasis.Bold:TextEmphasis.Italic);return true;}if(key==Keys.Enter||key==Keys.Escape){if(EndRequested!=null)EndRequested(key==Keys.Enter);return true;}return base.ProcessCmdKey(ref message,key);}
}
// RichEdit reports one character per line break. The document may contain CRLF
// and its emphasis ranges use the original UTF-16 offsets.
internal sealed class CanvasTextBox:RichTextBox {
 internal Func<Keys,bool> Command;
 internal static int DocumentOffset(string value,int offset){
  int i=0;
  while(i<value.Length&&offset-->0){
   if(value[i++]=='\r'&&i<value.Length&&value[i]=='\n')i++;
  }
  return i;
 }
 internal string DocumentText(string before){
  string value=Text;
  if(!before.Contains('\r'))return value;
  string normalized=before.Replace("\r\n","\n").Replace('\r','\n');
  if(value==normalized)return before;
  int start=0,end=0;
  while(start<Math.Min(value.Length,normalized.Length)&&value[start]==normalized[start])start++;
  while(end<Math.Min(value.Length,normalized.Length)-start&&value[^(end+1)]==normalized[^(end+1)])end++;
  string updated=before[..DocumentOffset(before,start)]+value[start..(value.Length-end)].Replace("\n","\r\n")+
   before[DocumentOffset(before,normalized.Length-end)..];
  return updated.Length<=MaxLength?updated:value;
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(Command?.Invoke(key)==true)return true;
  if(key==(Keys.Shift|Keys.Enter)){SelectedText="\n";return true;}
  if(key==(Keys.Control|Keys.V)||key==(Keys.Shift|Keys.Insert)){
   if(Clipboard.ContainsText())Paste(DataFormats.GetFormat(DataFormats.UnicodeText));
   return true;
  }
  return base.ProcessCmdKey(ref msg,key);
 }
}

public partial class MainForm {
 CanvasTextBox inlineText;
 CanvasTextTools inlineTools;
 LabelSettings textEditBefore;
 int textEditIndex=-1,inspectedTextIndex=-1;
 bool textEditWasDirty,endingTextEdit,stylingInline;
 void BeginTextSession(int index){if(textEditBefore!=null&&textEditIndex==index)return;FinishTextEditing(true);TrackHistory();textEditBefore=Read();textEditIndex=index;textEditWasDirty=dirty;}
 void StoreAutoGeometry(int index){var text=Read().Texts[index];bool previous=loading;loading=true;try{var row=grid.Rows[index];row.Cells[1].Value=Display(text.X);row.Cells[2].Value=Display(text.Y);row.Cells[3].Value=Display(text.Width);row.Cells[4].Value=Display(text.Height);}finally{loading=previous;}}
 void CommitInspectorText(){if(studioSync||loading||endingTextEdit||preview.Selection.Count!=1)return;int index=preview.SelectedIndex;if(index<0||index>=grid.Rows.Count||SelectedInputBinding(index)!=null||elementMetadata.Exists(m=>m.Index==index&&m.Locked))return;SetLiveText(index,inspectText.Text);}
 void SetLiveText(int index,string value){
  if(Convert.ToString(grid.Rows[index].Cells[0].Value)==value)return;
  BeginTextSession(index);
  inlineTools?.BeforeChange();
  loading=true;
  try{WriteStyledText(grid.Rows[index],value);}
  finally{loading=false;}
  StoreAutoGeometry(index);
  RefreshTextEdit();
 }
 void RefreshTextEdit(){
  Changed(this,EventArgs.Empty);
  timer.Stop();
  UpdatePreview();
  PositionInlineText();
 }
 void InspectorTextKey(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter&&!e.Shift){e.Handled=e.SuppressKeyPress=true;CommitInspectorText();FinishTextEditing(true);preview.Focus();}else if(e.KeyCode==Keys.Escape&&textEditBefore!=null){e.Handled=e.SuppressKeyPress=true;FinishTextEditing(false);preview.Focus();}}

 void BeginInlineText(int index){
  if(index<0||index>=grid.Rows.Count||elementMetadata.Exists(m=>m.Index==index&&m.Locked))return;
  FinishTextEditing(true);
  preview.SelectElement(index);
  if(SelectedInputBinding(index)!=null){EditNamedInputBindingFor(index);return;}
  if(elementMetadata.Exists(meta=>meta.Index==index&&meta.Calculation!=null)){EditFieldCalculation();return;}
  if(HasTextTranslations(index)){EditTextTranslations();return;}
  BeginTextSession(index);
  var text=textEditBefore.Texts[index];
  var edit=inlineText=new CanvasTextBox{
   Name="inlineText",Multiline=true,WordWrap=true,DetectUrls=false,HideSelection=false,AcceptsTab=false,
   ScrollBars=RichTextBoxScrollBars.Vertical,MaxLength=4000,Text=text.Text,BorderStyle=BorderStyle.FixedSingle,
   AccessibleName=Loc.T("Text na etikete"),
   AccessibleDescription=Loc.T("Enter: potvrdiť. Shift+Enter: nový riadok. Esc: zrušiť.")+" "+Loc.T("Tab otvorí lištu. Ctrl+Shift+F vyberie písmo."),
   Command=InlineToolbarKey
  };
  inlineTools=new CanvasTextTools(this);
  preview.Controls.Add(edit);
  preview.Controls.Add(inlineTools);
  edit.TextChanged+=delegate{
   if(stylingInline||endingTextEdit||inlineText!=edit)return;
   var before=Convert.ToString(grid.Rows[textEditIndex].Cells[0].Value)??"";
   SetLiveText(textEditIndex,edit.DocumentText(before));
  };
  edit.SelectionChanged+=delegate{if(!stylingInline&&inlineText==edit)inlineTools.RefreshSelection();};
  edit.Leave+=LeaveInline;
  inlineTools.Leave+=LeaveInline;
  preview.SizeChanged+=ResizeInline;
  edit.BringToFront();
  inlineTools.BringToFront();
  UpdatePreview();
  PositionInlineText();
  edit.Focus();
  edit.Select(0,0);
  edit.ScrollToCaret();
  edit.SelectAll();
 }
 void LeaveInline(object sender,EventArgs e){
  var edit=inlineText;
  if(edit==null||endingTextEdit||inlineTools.InPopup||!IsHandleCreated||Disposing)return;
  // Wait for WinForms to finish moving focus between siblings.
  BeginInvoke(new Action(()=>{
   if(inlineText==edit&&!edit.IsDisposed&&!edit.ContainsFocus&&!inlineTools.ContainsFocus&&!inlineTools.InPopup)
    FinishTextEditing(true);
  }));
 }
 void ResizeInline(object sender,EventArgs e)=>PositionInlineText();
 bool InlineToolbarKey(Keys keys){
  if(inlineText==null||inlineTools==null||inlineTools.InPopup)return false;
  if(keys==Keys.F4){FinishTextEditing(true);FocusInspector();return true;}
  if(inlineText.Focused&&(keys==(Keys.Control|Keys.Z)||keys==(Keys.Control|Keys.Y))){
   inlineTools.Step(keys==(Keys.Control|Keys.Y));
   return true;
  }
  if(keys==Keys.Escape||keys==(Keys.Control|Keys.Enter)||(keys==Keys.Enter&&inlineText.Focused)){
   FinishTextEditing(keys!=Keys.Escape);
   preview.Focus();
   return true;
  }
  if(keys==(Keys.Control|Keys.Shift|Keys.F)){inlineTools.ChooseFont();return true;}
  if(keys==(Keys.Control|Keys.B)||keys==(Keys.Control|Keys.I)){
   ApplySelectionStyle(inlineText,keys==(Keys.Control|Keys.B)?TextEmphasis.Bold:TextEmphasis.Italic);
   return true;
  }
  if(keys==Keys.Tab||keys==(Keys.Shift|Keys.Tab)){
   bool forward=keys==Keys.Tab;
   if(!inlineTools.SelectNextControl(inlineTools.ActiveField,forward,true,true,false))inlineText.Focus();
   return true;
  }
  if(inlineTools.ContainsFocus&&keys==Keys.Enter&&inlineTools.ActiveField is NumericUpDown){
   inlineText.Focus();
   return true;
  }
  return false;
 }

 void PositionInlineText(){
  if(inlineText==null||textEditIndex<0||preview.Settings==null||stylingInline||inlineTools==null)return;
  if(preview.Element(textEditIndex)==null)return;
  var rect=preview.ElementRectangle(textEditIndex);
  var label=preview.Settings;
  var row=grid.Rows[textEditIndex];
  var text=preparedInlineText??NamedTextStyle.EffectiveText(label,textEditIndex);
  var fit=MeasureField(text,label.Dpi);
  int pixels=(int)Math.Clamp(Math.Round(fit.Points*25.4/72*preview.LabelRectangle().Width/label.Width),12,128);
  var area=preview.ClientSize;
  if(area.Width<10||area.Height<10)return;
  stylingInline=true;
  try{
   inlineTools.UpdateFields(text,fit.Points,fit.Fits);
   int available=Math.Max(1,area.Height-inlineTools.Height-5);
   int w=Math.Min(area.Width,Math.Max(84,(int)Math.Ceiling(rect.Width)+10));
   int h=Math.Min(available,Math.Max(pixels*3/2+6,(int)Math.Ceiling(rect.Height)+6));
   // RichEdit has its own paragraph leading and margins. Reserve enough space
   // for its last line without changing the saved frame or the output fit.
   inlineText.Size=new Size(w,h);
   RenderInlineStyles(StyledGridText(row),text,pixels);
   int first=inlineText.GetPositionFromCharIndex(0).Y;
   int last=inlineText.GetPositionFromCharIndex(inlineText.TextLength).Y;
   h=Math.Min(available,Math.Max(h,last-first+pixels*2+8));
   int x=Math.Clamp((int)Math.Floor(rect.Left),0,area.Width-w);
   int y=Math.Clamp((int)Math.Floor(rect.Top),0,area.Height-h);
   int gap=4;
   bool above=y>=inlineTools.Height+gap;
   if(!above&&y+h+inlineTools.Height+gap>area.Height){
    above=y>area.Height-y-h;
    y=above?inlineTools.Height+gap:Math.Max(0,area.Height-h-inlineTools.Height-gap);
   }
   inlineText.Bounds=new Rectangle(x,y,w,h);
   inlineTools.Location=new Point(Math.Clamp(x,0,Math.Max(0,area.Width-inlineTools.Width)),
    above?y-inlineTools.Height-gap:y+h+gap);
   if(inlineText.SelectionLength==0)inlineText.ScrollToCaret();
  }finally{stylingInline=false;}
  inlineTools.RefreshSelection();
 }

 void RenderInlineStyles(TextItem source,TextItem displayed,int pixels){
  var edit=inlineText;
  int start=edit.SelectionStart,length=edit.SelectionLength;
  var ink=StudioTheme.HighContrast?SystemColors.WindowText:LabelColors.Resolve(displayed.ColorHex,Color.Black);
  edit.BackColor=StudioTheme.HighContrast?SystemColors.Window:ink.GetBrightness()>.65?Color.FromArgb(32,38,47):Color.White;
  var fonts=new System.Collections.Generic.Dictionary<TextEmphasis,Font>();
  using var graphics=edit.CreateGraphics();
  float dpi=graphics.DpiY;
  Font Face(TextEmphasis emphasis){
   if(!fonts.TryGetValue(emphasis,out var face)){
    face=new Font(displayed.FontName,pixels*72f/Math.Max(1,dpi),(FontStyle)emphasis,GraphicsUnit.Point);
    fonts[emphasis]=face;
   }
   return face;
  }
  try{
   edit.SelectAll();
   edit.SelectionColor=ink;
   edit.SelectionAlignment=displayed.Center?HorizontalAlignment.Center:HorizontalAlignment.Left;
   edit.SelectionFont=Face(source.Bold?TextEmphasis.Bold:TextEmphasis.Regular);
   foreach(var span in source.Styles){
    int from=NormalizedLength(source.Text,span.Start);
    int to=NormalizedLength(source.Text,span.Start+span.Length);
    edit.Select(from,to-from);
    edit.SelectionFont=Face(span.Emphasis);
   }
   edit.Select(start,length);
  }finally{foreach(var font in fonts.Values)font.Dispose();}
 }
 void FinishTextEditing(bool commit){
  if(endingTextEdit||textEditBefore==null)return;
  endingTextEdit=true;
  var before=textEditBefore;
  int index=textEditIndex;
  bool wasDirty=textEditWasDirty;
  textEditBefore=null;
  textEditIndex=-1;
  try{
   var input=inlineText;
   inlineText=null;
   if(input!=null){
    preview.SizeChanged-=ResizeInline;
    input.Dispose();
    inlineTools.Dispose();
    inlineTools=null;
    preparedInlineText=null;
   }
   if(!commit){
    inspectedTextIndex=-1;
    Apply(before);
    dirty=wasDirty;
    preview.SelectElement(index);
    UpdateWindowTitle();
   }else{
    if(input!=null&&index<grid.Rows.Count){
     var family=Convert.ToString(grid.Rows[index].Cells[8].Value);
     if(!string.IsNullOrEmpty(family)&&family!=before.Texts[index].FontName)RememberFont(family);
     if(!Disposing&&!IsDisposed)SyncStudio();
    }
    TrackHistory();
    if(history!=null&&ProjectXml.Encode(Read())==savedDocument){dirty=false;UpdateWindowTitle();}
   }
  }finally{endingTextEdit=false;}
 }
}
}
