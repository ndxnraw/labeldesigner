using System;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  static void SizeQuickText(TextBox editor){
   if(!editor.Multiline)return;
   void Fit(){
    editor.Height=Math.Max(54,editor.Font.Height*2+10);
   }
   editor.FontChanged+=delegate{Fit();};
   Fit();
  }

  // Keep the quantity and actions outside the scrolling fields. Reserve the
  // same line for progress and validation so that typing never moves a button.
  static Panel QuickPrintFooter(TextBox quantity,Label quantityError,Label status,ModernButton proceed,ModernButton close,string shortAction){
   var footer=new Panel{Dock=DockStyle.Top,Margin=Padding.Empty,TabIndex=1};
   var caption=new Label{AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
   quantity.AccessibleName=Loc.T("Počet etikiet");
   quantity.TabIndex=0;
   proceed.TabIndex=1;
   close.TabIndex=2;
   proceed.AutoSize=close.AutoSize=false;
   proceed.Padding=close.Padding=Padding.Empty;
   proceed.AccessibleName=proceed.Text;
   close.AccessibleName=close.Text;
   string full=proceed.Text;
   var tips=new UiToolTip();
   tips.SetToolTip(proceed,full);
   footer.Disposed+=delegate{tips.Dispose();};
   foreach(var message in new[]{status,quantityError}){
    message.AutoSize=false;
    message.AutoEllipsis=true;
    message.UseMnemonic=false;
    message.TextAlign=ContentAlignment.MiddleLeft;
    message.TextChanged+=delegate{tips.SetToolTip(message,message.Text);};
   }
   quantityError.VisibleChanged+=delegate{status.Visible=!quantityError.Visible;};
   footer.Controls.AddRange(new Control[]{caption,quantity,proceed,close,status,quantityError});
   bool fitting=false;
   void Fit(){
    if(fitting||footer.Width<100)return;
    fitting=true;
    try{
     int width=footer.ClientSize.Width;
     int h=Math.Max(38,Math.Max(quantity.PreferredHeight,Math.Max(proceed.Font.Height,close.Font.Height)+14));
     int gap=8;
     int qty=TextRenderer.MeasureText("10000",quantity.Font).Width+22;
     int cancelWidth=close.CaptionWidth+6;
     int CaptionWidth(string title)=>TextRenderer.MeasureText(title,caption.Font).Width+6;
     int space=width-qty-cancelWidth-4*gap;
     proceed.Text=full;
     caption.Text=Loc.T("Počet etikiet");
     if(CaptionWidth(caption.Text)+proceed.CaptionWidth>space)caption.Text=Loc.T("Počet");
     int label=CaptionWidth(caption.Text);
     int available=space-label;
     if(available<proceed.CaptionWidth)proceed.Text=shortAction;
     proceed.IconOnly=available<proceed.CaptionWidth;
     int advance=proceed.IconOnly?proceed.IconPreferredSize.Width:proceed.CaptionWidth;
     int y=Math.Max(status.Font.Height,quantityError.Font.Height)+10;
     status.SetBounds(0,0,width,y);
     quantityError.Bounds=status.Bounds;
     caption.SetBounds(0,y,label,h);
     quantity.SetBounds(label+gap,y+(h-quantity.PreferredHeight)/2,qty,quantity.PreferredHeight);
     close.SetBounds(width-cancelWidth,y,cancelWidth,h);
     proceed.SetBounds(close.Left-gap-advance,y,advance,h);
     footer.Height=y+h+2;
    }finally{fitting=false;}
   }
   foreach(Control child in footer.Controls)child.FontChanged+=delegate{Fit();};
   footer.SizeChanged+=delegate{Fit();};
   footer.VisibleChanged+=delegate{Fit();};
   Fit();
   return footer;
  }
 }
}
