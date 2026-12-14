using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  const float LeftMinimum=200,RightMinimum=240,CanvasMinimum=340;
  float leftPanelWidth=240,inspectorPanelWidth=300;
  bool leftOpen=true,rightOpen=true,focusMode,tableBeforeFocus,studioPanelsReady;
  bool TableVisibleInLayout=>focusMode?tableBeforeFocus:!tableSplit.Panel2Collapsed;
  float PanelScale=>IsHandleCreated?Math.Max(1,DeviceDpi/96f):1;

  void InitializePanelDividers(Panel left,Panel right){
   void AddDivider(Panel panel,int column){
    var grip=new PanelDivider(column==0,delta=>ResizeStudioPanel(column,delta),()=>SetStudioPanel(column,false));
    panel.Controls.Add(grip);
    headerTips.SetToolTip(grip,grip.AccessibleDescription);
    grip.MouseEnter+=delegate{headerTips.SetToolTip(grip,grip.AccessibleDescription);};
   }
   AddDivider(left,0);
   AddDivider(right,2);
   studioBody.SizeChanged+=delegate{if(studioPanelsReady)LayoutStudioPanels();};
   Shown+=delegate{LayoutStudioPanels();};
   DpiChanged+=delegate{if(studioPanelsReady)LayoutStudioPanels();};
  }

  void LoadStudioPanels(string[] lines){
   leftPanelWidth=ReadPanelWidth(lines,4,240);
   inspectorPanelWidth=ReadPanelWidth(lines,5,300);
   leftOpen=lines[1]=="1";
   rightOpen=lines[2]=="1";
   LayoutStudioPanels();
  }

  // Keep the preferred logical widths when the window temporarily narrows.
  void LayoutStudioPanels(){
   float scale=PanelScale;
   float left=leftOpen&&!focusMode?Math.Max(LeftMinimum,leftPanelWidth):0;
   float right=rightOpen&&!focusMode?Math.Max(RightMinimum,inspectorPanelWidth):0;
   float minimumLeft=left>0?LeftMinimum:0,minimumRight=right>0?RightMinimum:0;
   float room=studioBody.ClientSize.Width/scale-CanvasMinimum;
   if(left+right>room){
    float extras=left+right-minimumLeft-minimumRight;
    float ratio=extras>0?Math.Clamp((room-minimumLeft-minimumRight)/extras,0,1):0;
    left=minimumLeft+(left-minimumLeft)*ratio;
    right=minimumRight+(right-minimumRight)*ratio;
   }
   studioBody.SuspendLayout();
   try{
    SetColumn(0,left);
    SetColumn(2,right);
   }finally{studioBody.ResumeLayout(true);}
   void SetColumn(int column,float width){
    var host=studioBody.GetControlFromPosition(column,0);
    studioBody.ColumnStyles[column].Width=(float)Math.Round(width*scale);
    host.Visible=width>0;
   }
  }

  void ResizeStudioPanel(int column,int delta){
   if(focusMode||!studioPanelsReady)return;
   bool left=column==0;
   float scale=PanelScale;
   float current=studioBody.ColumnStyles[column].Width;
   float opposite=studioBody.ColumnStyles[2-column].Width;
   float minimum=left?LeftMinimum:RightMinimum;
   float maximum=Math.Clamp((studioBody.ClientSize.Width-opposite)/scale-CanvasMinimum,minimum,600);
   float value=Math.Clamp((current+(left?delta:-delta))/scale,minimum,maximum);
   if(Math.Round(value*scale)==current)return;
   // A deliberate drag starts from the visible layout, even in a narrowed window.
   if(left){
    leftPanelWidth=value;
    if(opposite>0)inspectorPanelWidth=opposite/scale;
   }else{
    inspectorPanelWidth=value;
    if(opposite>0)leftPanelWidth=opposite/scale;
   }
   LayoutStudioPanels();
  }

  void ToggleFocusMode(){
   if(focusMode)LeaveFocusMode();
   else{
    RememberStudioPanelWidths();
    tableBeforeFocus=!tableSplit.Panel2Collapsed;
    preview.Focus();
    focusMode=true;
    tableSplit.Panel2Collapsed=true;
   }
   LayoutStudioPanels();
  }

  void LeaveFocusMode(){
   if(!focusMode)return;
   focusMode=false;
   tableSplit.Panel2Collapsed=!tableBeforeFocus;
  }

  void ToggleStudioTable(){
   bool show=tableSplit.Panel2Collapsed;
   if(focusMode)ToggleFocusMode();
   tableSplit.Panel2Collapsed=!show;
  }

  void SetStudioPanel(int column,bool visible){
   if(studioBody==null)return;
   RememberStudioPanelWidths();
   LeaveFocusMode();
   var host=studioBody.GetControlFromPosition(column,0);
   if(!visible&&host.ContainsFocus)preview.Focus();
   if(column==0)leftOpen=visible;else rightOpen=visible;
   LayoutStudioPanels();
   if(visible)RelayoutStudioPanel(host);
  }

  static void RelayoutStudioPanel(Control host){
   if(host is ScrollableControl scroll)scroll.AutoScrollPosition=new Point(0,-scroll.AutoScrollPosition.Y);
   foreach(Control child in host.Controls)RelayoutStudioPanel(child);
   host.PerformLayout();
   if(host is ModernTabs tabs)tabs.RefreshTabs();
  }

  void ResetStudioPanels(){
   leftPanelWidth=240;inspectorPanelWidth=300;
   leftOpen=rightOpen=true;focusMode=false;
   tableSplit.Panel2Collapsed=true;
   LayoutStudioPanels();
  }

  static float ReadPanelWidth(string[] lines,int index,float fallback){
   return lines.Length>index&&float.TryParse(lines[index],NumberStyles.Float,CultureInfo.InvariantCulture,out float value)
    &&value>=160&&value<=600?value:fallback;
  }

  void RememberStudioPanelWidths(){
   if(!studioPanelsReady||focusMode)return;
   float available=studioBody.ClientSize.Width/PanelScale-CanvasMinimum;
   if((leftOpen?leftPanelWidth:0)+(rightOpen?inspectorPanelWidth:0)>available)return;
   if(studioBody.ColumnStyles[0].Width>0)leftPanelWidth=studioBody.ColumnStyles[0].Width/PanelScale;
   if(studioBody.ColumnStyles[2].Width>0)inspectorPanelWidth=studioBody.ColumnStyles[2].Width/PanelScale;
  }
 }
}
