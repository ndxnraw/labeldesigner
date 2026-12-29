using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
namespace EanEtikety {
// Read-only selection explanations remain reachable when all edit actions are disabled.
public class FocusText:Label {
 public FocusText(){SetStyle(ControlStyles.Selectable,true);TabStop=true;AccessibleRole=AccessibleRole.StaticText;}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Focused&&Width>4&&Height>4)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,1,Width-3,Height-3),ForeColor,BackColor);}
}
public class ModernComboBox:ComboBox {
 readonly ToolTip valueTip=new UiToolTip();
 protected override void OnDropDown(EventArgs e){int width=Width;foreach(var item in Items)width=Math.Max(width,TextRenderer.MeasureText(GetItemText(item),Font).Width+SystemInformation.VerticalScrollBarWidth+24);DropDownWidth=Math.Min(Screen.FromControl(this).WorkingArea.Width,width);base.OnDropDown(e);}
 protected override void OnMouseEnter(EventArgs e){valueTip.SetToolTip(this,Text);base.OnMouseEnter(e);}
 protected override void Dispose(bool disposing){if(disposing)valueTip.Dispose();base.Dispose(disposing);}
 bool wheelArmed;
 bool WheelAllowed{get{return Enabled&&ContainsFocus&&(wheelArmed||DroppedDown);}}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&Enabled)wheelArmed=true;}
 protected override void OnLeave(EventArgs e){wheelArmed=false;base.OnLeave(e);}
 protected override void OnMouseWheel(MouseEventArgs e){if(WheelAllowed)base.OnMouseWheel(e);else WheelInput.ScrollParent(this,e);}
 protected override void WndProc(ref Message m){if(m.Msg==0x20a&&!WheelAllowed){WheelInput.ScrollParent(this,new HandledMouseEventArgs(MouseButtons.None,0,0,0,unchecked((short)((long)m.WParam>>16))));m.Result=IntPtr.Zero;return;}base.WndProc(ref m);}
 IntPtr nativeFont;
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int message,IntPtr w,IntPtr l);
 [System.Runtime.InteropServices.DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
 // UserPaint bypasses WinForms' automatic WM_SETFONT. The native dropdown list
 // still needs the inherited family; its HFONT lives as long as the HWND.
 void SyncNativeFont(){if(!IsHandleCreated)return;var next=Font.ToHfont();SendMessage(Handle,0x30,next,new IntPtr(1));var old=nativeFont;nativeFont=next;if(old!=IntPtr.Zero)DeleteObject(old);}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);SyncNativeFont();}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SyncNativeFont();}
 protected override void OnHandleDestroyed(EventArgs e){base.OnHandleDestroyed(e);if(nativeFont!=IntPtr.Zero){DeleteObject(nativeFont);nativeFont=IntPtr.Zero;}}

 public ModernComboBox(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;AutoSize=true;}
 protected override void OnPaint(PaintEventArgs e){bool hc=StudioTheme.HighContrast;Color back=hc?SystemColors.Window:BackColor,ink=!Enabled?SystemColors.GrayText:hc?SystemColors.WindowText:ForeColor;e.Graphics.Clear(back);if(Width<4||Height<4)return;using(var pen=new Pen(hc?SystemColors.WindowText:Color.FromArgb(85,107,128)))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);if(Width>32)TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(9,1,Width-32,Height-2),ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);if(Width>24)using(var pen=new Pen(ink,1.5f)){int x=Width-17,y=Height/2;e.Graphics.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});}if(Focused&&Width>32&&Height>6)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(3,3,Width-27,Height-6),ink,back);}
 protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);if(valueTip!=null)valueTip.SetToolTip(this,Text);Invalidate();}
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);if(valueTip!=null)valueTip.SetToolTip(this,Text);}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void OnSystemColorsChanged(EventArgs e){base.OnSystemColorsChanged(e);Invalidate();}
}
// The menu can give focus back to its opener after the mouse has been
// released. Remember the input method across that round trip, per UI thread.
public abstract class StudioButton : Button {
 sealed class FocusInput : IMessageFilter {
  internal bool Keyboard;
  public bool PreFilterMessage(ref Message message) {
   bool next;
   switch(message.Msg) {
    case 0x100: case 0x104: next=true;break; // WM_KEYDOWN, WM_SYSKEYDOWN
    case 0x201: case 0x204: case 0x207: case 0x246: next=false;break; // mouse or pointer down
    default:return false;
   }
   if(next!=Keyboard){
    Keyboard=next;
    if(FromHandle(message.HWnd) is StudioButton button)button.Invalidate();
   }
   return false;
  }
 }
 [ThreadStatic] static FocusInput input;
 protected StudioButton() {
  if(input==null)Application.AddMessageFilter(input=new FocusInput());
 }
 protected void PaintKeyboardFocus(Graphics g,Color ink) {
  if(!Focused||!input.Keyboard||Width<10||Height<10)return;
  using var pen=new Pen(ink,Math.Max(1.5f,DeviceDpi/64f));
  g.DrawRectangle(pen,3,3,Width-7,Height-7);
 }
}

public class ModernButton:StudioButton {
 HeaderIcon? glyph;
 GraphicsPath glyphPath;
 bool iconOnly;
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
 internal bool IconOnly {
  get=>iconOnly;
  set{
   if(iconOnly==value)return;
   iconOnly=value;
   if(AutoSize)Parent?.PerformLayout(this,nameof(IconOnly));
   Invalidate();
  }
 }
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
 internal HeaderIcon? Glyph {
  get=>glyph;
  set{
   if(glyph==value)return;
   glyph=value;
   glyphPath?.Dispose();
   glyphPath=value.HasValue?HeaderActionButton.CreateIcon(value.Value):null;
   Parent?.PerformLayout(this,nameof(Glyph));
   Invalidate();
  }
 }
 int GlyphSize=>Math.Max(16,Font.Height-3);
 int GlyphSpace=>glyph.HasValue?GlyphSize+8:0;
 internal int CaptionPadding=>16+Padding.Horizontal+GlyphSpace;
 internal bool WrapLongWords;
 // DrawText can wrap at spaces but clips an individual long word. Keep the
 // original caption intact for accessibility, shortcuts and translation.
 internal static string WrapCaption(string caption,Font font,int width){
  if(width<16||string.IsNullOrEmpty(caption))return caption;
  const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak;
  if(TextRenderer.MeasureText(caption,font,new Size(width,0),flags).Width<=width)return caption;
  var words=caption.Split(' ');
  for(int i=0;i<words.Length;i++){
   string rest=words[i],wrapped="";
   while(rest.Length>1){
    int needed=TextRenderer.MeasureText(rest,font).Width;
    if(needed<=width)break;
    int lines=(needed+width-1)/width;
    int take=(rest.Length+lines-1)/lines;
    while(take>1&&TextRenderer.MeasureText(rest.Substring(0,take),font).Width>width)take--;
    wrapped+=rest.Substring(0,take)+Environment.NewLine;
    rest=rest.Substring(take);
   }
   words[i]=wrapped+rest;
  }
  return string.Join(" ",words);
 }
 internal Size IconPreferredSize=>new Size(Math.Max(MinimumSize.Width,GlyphSize+16),Math.Max(MinimumSize.Height,GlyphSize+12));
 internal int CaptionWidth=>TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+CaptionPadding;
 public override Size GetPreferredSize(Size proposedSize){
  if(!AutoSize)return base.GetPreferredSize(proposedSize);
  if(IconOnly&&glyph.HasValue)return IconPreferredSize;
  int width=CaptionWidth;
  if((Dock==DockStyle.Top||Dock==DockStyle.Bottom)&&Parent!=null)width=Parent.ClientSize.Width-Parent.Padding.Horizontal-Margin.Horizontal;
  if(width<=0||width>100000)width=CaptionWidth;
  int available=Math.Max(1,width-CaptionPadding);
  var caption=WrapLongWords?WrapCaption(Text,Font,available):Text;
  int height=TextRenderer.MeasureText(caption,Font,new Size(available,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
  height=Math.Max(height,glyph.HasValue?GlyphSize:0)+12+Padding.Vertical;
  return new Size(Math.Max(MinimumSize.Width,width),Math.Max(MinimumSize.Height,height));
 }
 protected virtual bool SelectedVisual{get{return false;}}
 public ModernButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;bool hc=StudioTheme.HighContrast,hot=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
  Color back=hc?(hot||SelectedVisual?SystemColors.Highlight:SystemColors.Control):hot?FlatAppearance.MouseOverBackColor:BackColor;
  Color ink=!Enabled?SystemColors.GrayText:hc?(hot||SelectedVisual?SystemColors.HighlightText:SystemColors.ControlText):ForeColor;
  g.Clear(hc?SystemColors.Control:Parent==null?BackColor:Parent.BackColor);if(Width<4||Height<4)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;var r=new Rectangle(1,1,Width-3,Height-3);int d=Math.Min(10,Math.Min(r.Width,r.Height));
  using(var path=new GraphicsPath()){path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();using(var b=new SolidBrush(back))g.FillPath(b,path);using(var p=new Pen(hc?SystemColors.WindowText:FlatAppearance.BorderColor))g.DrawPath(p,path);}
  var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.PreserveGraphicsClipping;
  flags|=!UseMnemonic?TextFormatFlags.NoPrefix:ShowKeyboardCues?0:TextFormatFlags.HidePrefix;
  var textArea=Rectangle.Inflate(r,-4,-3);
  bool icon=IconOnly&&glyphPath!=null;
  if(glyphPath!=null&&textArea.Width>=GlyphSize&&textArea.Height>=GlyphSize&&(icon||textArea.Width>GlyphSpace+8)){
   var state=g.Save();
   try{
    g.TranslateTransform(textArea.Left+(icon?(textArea.Width-GlyphSize)/2f:4),textArea.Top+(textArea.Height-GlyphSize)/2f);
    g.ScaleTransform(GlyphSize/20f,GlyphSize/20f);
    using(var pen=new Pen(ink,1.6f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawPath(pen,glyphPath);
   }finally{g.Restore(state);}
   textArea.X+=GlyphSpace+4;
   textArea.Width-=GlyphSpace+4;
   flags&=~TextFormatFlags.HorizontalCenter;
  }
  if(!icon)TextRenderer.DrawText(g,WrapLongWords?WrapCaption(Text,Font,Width-CaptionPadding):Text,Font,textArea,ink,flags);
  PaintKeyboardFocus(g,ink);
 }
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnSystemColorsChanged(EventArgs e){base.OnSystemColorsChanged(e);Invalidate();}
 protected override void Dispose(bool disposing){if(disposing)glyphPath?.Dispose();base.Dispose(disposing);}
}
internal sealed class TextAlignmentChoices:FlowLayoutPanel {
 readonly RadioButton left=new RadioButton{Text=Loc.T("Vľavo"),AutoSize=true,UseMnemonic=false,TabIndex=0,Margin=new Padding(0,0,12,0)};
 readonly RadioButton center=new RadioButton{Text=Loc.T("Na stred"),AutoSize=true,UseMnemonic=false,TabIndex=1,Margin=Padding.Empty};
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
 internal bool Centered {
  get=>center.Checked;
  set{if(value)center.Checked=true;else left.Checked=true;}
 }
 internal event EventHandler AlignmentChanged {
  add=>center.CheckedChanged+=value;
  remove=>center.CheckedChanged-=value;
 }
 internal TextAlignmentChoices(){
  AutoSize=true;
  AccessibleName=Loc.T("Zarovnanie");
  AccessibleRole=AccessibleRole.Grouping;
  Controls.AddRange(new Control[]{left,center});
  left.Checked=true;
 }
}
public class ModernTabs:TableLayoutPanel {
 public bool Dark=true;FlowLayoutPanel header;Panel body;List<Button> buttons=new List<Button>();List<Panel> pages=new List<Panel>();int selected;bool refreshing;
 internal int CompactColumns;
 internal UiToolTip CompactTabTips;
 internal bool SingleTabStop;
 sealed class TabButton:ModernButton {
  readonly ModernTabs owner;readonly int index;
  public TabButton(ModernTabs owner,int index){this.owner=owner;this.index=index;AccessibleRole=AccessibleRole.PageTab;UseMnemonic=false;}
  protected override bool SelectedVisual{get{return owner!=null&&owner.selected==index;}}
  protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);if(owner!=null)owner.RefreshTabs();}
  protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(owner!=null)owner.RefreshTabs();}
  protected override AccessibleObject CreateAccessibilityInstance(){return new TabAccess(this);}
  sealed class TabAccess:Control.ControlAccessibleObject {
   readonly TabButton button;public TabAccess(TabButton value):base(value){button=value;}
   public override AccessibleStates State{get{return base.State|(button.owner.selected==button.index?AccessibleStates.Selected:AccessibleStates.None);}}
   public override string DefaultAction{get{return Loc.T("Vybrať");}}
   public override void DoDefaultAction(){button.PerformClick();}
  }
  public void NotifySelection(){AccessibilityNotifyClients(AccessibleEvents.Selection,-1);AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);}
  protected override bool ProcessCmdKey(ref Message msg,Keys key){int count=owner.pages.Count;if(count>0&&(key==Keys.Left||key==Keys.Right||key==Keys.Home||key==Keys.End)){owner.SelectedIndex=key==Keys.Home?0:key==Keys.End?count-1:(index+(key==Keys.Right?1:count-1))%count;owner.buttons[owner.selected].Focus();return true;}return base.ProcessCmdKey(ref msg,key);}
 }
 public ModernTabs(){ColumnCount=1;ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));RowCount=2;RowStyles.Add(new RowStyle(SizeType.Absolute,47));RowStyles.Add(new RowStyle(SizeType.Percent,100));header=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0),AccessibleRole=AccessibleRole.PageTabList};body=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};Controls.Add(header,0,0);Controls.Add(body,0,1);}
 public Panel AddPage(string title){int i=pages.Count;var page=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AccessibleName=title,AccessibleRole=AccessibleRole.PropertyPage};var button=new TabButton(this,i){Text=title,AccessibleName=title,Width=203,Height=43,FlatStyle=FlatStyle.Flat,Margin=new Padding(0,0,5,0),TabIndex=i};button.Click+=delegate{SelectedIndex=i;};buttons.Add(button);pages.Add(page);header.Controls.Add(button);body.Controls.Add(page);RefreshTabs();return page;}
 internal Panel AddEditorPage(string title,HeaderIcon icon){
  var page=AddPage(title);
  var button=(TabButton)buttons[^1];
  button.Glyph=icon;
  button.TextChanged+=delegate{CompactTabTips.SetToolTip(button,button.Text);};
  CompactTabTips.SetToolTip(button,title);
  RefreshTabs();
  return page;
 }
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]public int SelectedIndex{get{return selected;}set{if(value<0||value>=pages.Count)throw new ArgumentOutOfRangeException("value");int old=selected;selected=value;RefreshTabs();if(old!=selected){((TabButton)buttons[old]).NotifySelection();((TabButton)buttons[selected]).NotifySelection();}}}
 public void SetTitle(int index,string title){buttons[index].Text=title;buttons[index].AccessibleName=title;pages[index].AccessibleName=title;RefreshTabs();}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){if(pages.Count>0&&(key==(Keys.Control|Keys.PageDown)||key==(Keys.Control|Keys.PageUp))){SelectedIndex=(selected+(key==(Keys.Control|Keys.PageDown)?1:pages.Count-1))%pages.Count;buttons[selected].Focus();return true;}return base.ProcessCmdKey(ref msg,key);}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(header!=null&&buttons.Count>0)RefreshTabs();}
 protected override void OnLayout(LayoutEventArgs e){RefreshTabs();base.OnLayout(e);}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);RefreshTabs();}
 protected override void OnSystemColorsChanged(EventArgs e){base.OnSystemColorsChanged(e);RefreshTabs();}
 public void RefreshTabs(){if(refreshing||header==null||buttons==null||buttons.Count==0)return;refreshing=true;try{
  int available=Math.Max(1,ClientSize.Width-Padding.Horizontal-header.Padding.Horizontal);
  int minimumHeight=CompactColumns>0?36:Math.Max(43,(int)Math.Ceiling(43*Font.Height/(double)UiFonts.Default.Height));
  var widths=new int[buttons.Count];int total=0;bool oversized=false;
  for(int i=0;i<buttons.Count;i++){
   var button=(TabButton)buttons[i];
   if(CompactColumns>0) {
    int minimum=1;
    foreach(string word in button.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
     minimum=Math.Max(minimum,TextRenderer.MeasureText(word,button.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+button.CaptionPadding);
    int equalWidth=buttons.Count>CompactColumns?available/CompactColumns-5:1;
    widths[i]=Math.Max(equalWidth,Math.Min(Math.Max(1,available-5),minimum));
   } else widths[i]=TextRenderer.MeasureText(button.Text,button.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+16;
   total+=widths[i]+5;oversized|=widths[i]>available;
  }
  bool compactIcons=false;
  if(CompactTabTips!=null){
   for(int i=1;i<widths.Length;i+=2)compactIcons|=widths[i-1]+widths[i]+10>available;
  }
  if(compactIcons){
   total=0;oversized=false;
   for(int i=0;i<buttons.Count;i++){
    widths[i]=((ModernButton)buttons[i]).IconPreferredSize.Width;
    total+=widths[i]+5;oversized|=widths[i]>available;
   }
   if(total>available)
    for(int i=0;i<widths.Length;i++)widths[i]=Math.Max(widths[i],available/2-5);
  }
  int extra=total<=available?(available-total)/buttons.Count:0,rowWidth=0,rowStart=0,rowHeight=0,headerHeight=0;
  header.WrapContents=!oversized;header.AutoScroll=oversized;
  void FinishRow(int end){
   for(int i=rowStart;i<end;i++)buttons[i].Height=rowHeight;
   headerHeight+=rowHeight+4;
   rowStart=end;rowHeight=0;rowWidth=0;
  }
  for(int i=0;i<buttons.Count;i++){
   var b=buttons[i];b.Width=widths[i]+extra;b.Margin=new Padding(0,0,5,4);
   if(!oversized&&rowWidth>0&&rowWidth+b.Width+5>available)FinishRow(i);
   rowWidth+=b.Width+5;
   var tab=(TabButton)b;
   tab.IconOnly=compactIcons;
   int height=compactIcons?tab.IconPreferredSize.Height:
    TextRenderer.MeasureText(b.Text,b.Font,new Size(Math.Max(1,b.Width-tab.CaptionPadding),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+12;
   rowHeight=Math.Max(rowHeight,Math.Max(minimumHeight,height));
  }
  FinishRow(buttons.Count);
  RowStyles[0].Height=headerHeight+(oversized?SystemInformation.HorizontalScrollBarHeight:0);bool hc=StudioTheme.HighContrast;
  for(int i=0;i<pages.Count;i++){var b=buttons[i];b.TabStop=!SingleTabStop||i==selected;pages[i].Visible=i==selected;b.BackColor=i==selected?(hc?SystemColors.Highlight:Color.FromArgb(25,80,131)):BackColor;b.ForeColor=i==selected?(hc?SystemColors.HighlightText:Color.White):ForeColor;b.FlatAppearance.BorderColor=hc?SystemColors.WindowText:i==selected?Color.FromArgb(0,143,255):Dark?Color.FromArgb(56,75,92):Color.FromArgb(190,204,219);}
  Invalidate(true);
 }finally{refreshing=false;}}
}
}
