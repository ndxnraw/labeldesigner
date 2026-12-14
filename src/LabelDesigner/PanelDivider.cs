using System;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 sealed class PanelDivider : Control {
  readonly Action<int> move;
  readonly Action collapse;
  int? dragStart;
  internal PanelDivider(bool left,Action<int> move,Action collapse){
   this.move=move;
   this.collapse=collapse;
   Name=left?"leftDivider":"rightDivider";
   AccessibleRole=AccessibleRole.Grip;
   AccessibleName=Loc.T(left?"Šírka ľavého panela":"Šírka vlastností");
   AccessibleDescription=Loc.T("Šípky menia šírku. Dvojklik alebo Enter skryje panel.");
   Dock=left?DockStyle.Right:DockStyle.Left;
   Margin=Padding.Empty;
   Width=8;
   TabStop=true;
   Cursor=Cursors.VSplit;
   SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   bool hot=Focused||Capture||ClientRectangle.Contains(PointToClient(Cursor.Position));
   var ink=StudioTheme.HighContrast?SystemColors.ControlText:hot?StudioTheme.Accent:Color.FromArgb(120,ForeColor);
   int length=Math.Min(Height,LogicalToDeviceUnits(42));
   using var pen=new Pen(ink,Math.Max(1,Width/4));
   e.Graphics.DrawLine(pen,Width/2,(Height-length)/2,Width/2,(Height+length)/2);
   if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle,ForeColor,BackColor);
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(e.Button!=MouseButtons.Left)return;
   if(e.Clicks==2){collapse();return;}
   Focus();
   dragStart=PointToScreen(e.Location).X;
   Capture=true;
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(!Capture||!dragStart.HasValue)return;
   int x=PointToScreen(e.Location).X;
   int delta=x-dragStart.Value;
   dragStart=x;
   if(delta!=0)move(delta);
  }
  protected override void OnMouseUp(MouseEventArgs e){
   if(e.Button==MouseButtons.Left)Capture=false;
   base.OnMouseUp(e);
  }
  protected override void OnMouseCaptureChanged(EventArgs e){
   base.OnMouseCaptureChanged(e);
   if(!Capture)dragStart=null;
   Invalidate();
  }
  protected override bool ProcessCmdKey(ref Message message,Keys key){
   if(key==Keys.Enter){collapse();return true;}
   if((key&~Keys.Shift) is Keys.Left or Keys.Right){
    int step=(key&Keys.Shift)!=0?1:LogicalToDeviceUnits(8);
    move((key&Keys.KeyCode)==Keys.Left?-step:step);
    return true;
   }
   return base.ProcessCmdKey(ref message,key);
  }
 }
}
