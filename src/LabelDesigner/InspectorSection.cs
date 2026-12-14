using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety {
 // The header stays in the tab order while the body can be removed from layout.
 sealed class InspectorSection : Button {
  readonly Dictionary<string,bool> choices=new();
  readonly bool initiallyOpen;
  string scope="";
  bool expanded,hasSettings;
  internal readonly TableLayoutPanel Body;

  internal InspectorSection(string name,string title,TableLayoutPanel body,bool open) {
   Name=name;
   Body=body;
   initiallyOpen=expanded=open;
   Body.Visible=open;
   FlatStyle=FlatStyle.Flat;
   UseMnemonic=false;
   DoubleBuffered=true;
   Text=Loc.T(title);
   AccessibleRole=AccessibleRole.PushButton;
   SizeChanged+=delegate{FitCaption();};
   FontChanged+=delegate{FitCaption();};
   TextChanged+=delegate{FitCaption();};
  }

  internal void Bind(string context,string summary=null) {
   if(scope!=context){
    scope=context;
    Visible=context!=null;
    SetExpanded(context!=null&&choices.GetValueOrDefault(context,initiallyOpen));
   }
   if(AccessibleDescription==summary)return;
   AccessibleDescription=summary;
   hasSettings=!string.IsNullOrEmpty(summary);
   Invalidate();
  }

  internal void Expand(){if(!expanded)Toggle();}

  void SetExpanded(bool value) {
   expanded=value;
   Body.Visible=value;
   Invalidate();
   AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
  }

  void Toggle(){
   if(scope==null)return;
   choices[scope]=!expanded;
   SetExpanded(!expanded);
  }

  protected override void OnClick(EventArgs e){Toggle();base.OnClick(e);}
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(key==Keys.Left||key==Keys.Right){
    if(expanded!=(key==Keys.Right))Toggle();
    return true;
   }
   if(key==Keys.Enter){PerformClick();return true;}
   return base.ProcessCmdKey(ref msg,key);
  }

  protected override AccessibleObject CreateAccessibilityInstance()=>new SectionAccess(this);
  sealed class SectionAccess(InspectorSection section) : ControlAccessibleObject(section) {
   public override AccessibleStates State=>base.State|(section.expanded?AccessibleStates.Expanded:AccessibleStates.Collapsed);
   public override string DefaultAction=>Loc.T(section.expanded?"Zbaliť":"Rozbaliť");
   public override void DoDefaultAction()=>section.PerformClick();
  }

  const TextFormatFlags CaptionFlags=TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.VerticalCenter;
  int Inset=>Math.Max(22,Font.Height*2/3);
  string caption;
  void FitCaption(){
   if(ClientSize.Width<=Inset+18)return;
   int width=ClientSize.Width-Inset-18;
   caption=ModernButton.WrapCaption(Text,Font,width);
   int height=TextRenderer.MeasureText(caption,Font,new Size(width,0),CaptionFlags).Height;
   Height=Math.Max(LogicalToDeviceUnits(30),height+8);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   bool hot=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
   Color background=hot?(StudioTheme.HighContrast?SystemColors.Highlight:FlatAppearance.MouseOverBackColor):BackColor;
   Color ink=!Enabled?SystemColors.GrayText:hot&&StudioTheme.HighContrast?SystemColors.HighlightText:ForeColor;
   g.Clear(background);
   if(Width<=Inset+18)return;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float x=Inset*.5f,y=Height*.5f,r=Inset*.16f;
   using var pen=new Pen(ink,Math.Max(1.6f,r*.4f)){LineJoin=LineJoin.Round};
   if(expanded)g.DrawLines(pen,new[]{new PointF(x-r,y-r/2),new PointF(x,y+r/2),new PointF(x+r,y-r/2)});
   else g.DrawLines(pen,new[]{new PointF(x-r/2,y-r),new PointF(x+r/2,y),new PointF(x-r/2,y+r)});
   TextRenderer.DrawText(g,caption,Font,new Rectangle(Inset,0,Width-Inset-18,Height),ink,CaptionFlags);
   if(hasSettings){
    using var dot=new SolidBrush(ink);
    g.FillEllipse(dot,Width-14,y-3,6,6);
   }
   if(Focused)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-2,-2),ink,background);
  }
 }
}
