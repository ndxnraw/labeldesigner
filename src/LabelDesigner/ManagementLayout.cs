using System;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 internal static class ManagementLayout {
  internal static TableLayoutPanel Rows() {
   var rows=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,Margin=Padding.Empty,Padding=new Padding(12)};
   rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   return rows;
  }

  internal static TableLayoutPanel ScrollRows(Panel viewport) {
   viewport.AutoScroll=true;
   var rows=Rows();
   rows.AutoSize=true;
   rows.Dock=DockStyle.Top;
   // Reserve the scrollbar width so wrapping cannot cause a horizontal scrollbar.
   void WrapLabels() {
    int width=Math.Max(1,viewport.ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
    rows.MaximumSize=new Size(width,0);
    rows.Width=width;
    foreach(Control item in rows.Controls)
     if(item is Label || item is CheckBox)item.MaximumSize=new Size(Math.Max(1,width-rows.Padding.Horizontal),0);
   }
   viewport.SizeChanged+=delegate{WrapLabels();};
   rows.ControlAdded+=delegate{WrapLabels();};
   viewport.Controls.Add(rows);
   return rows;
  }

  internal static void AddRow(TableLayoutPanel rows,Control control,SizeType height=SizeType.AutoSize) {
   control.Dock=height==SizeType.Percent?DockStyle.Fill:DockStyle.Top;
   control.Margin=new Padding(0,4,0,6);
   control.TabIndex=rows.RowCount;
   rows.RowStyles.Add(new RowStyle(height,100));
   rows.Controls.Add(control,0,rows.RowCount++);
  }

  internal static TableLayoutPanel PairedFields(int rows) {
   var fields=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=2,RowCount=rows*2,Margin=Padding.Empty};
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   for(int row=0;row<fields.RowCount;row++)fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   return fields;
  }

  internal static void AddPairedField(TableLayoutPanel fields,int row,int column,string caption,Control input) {
   var label=Description(caption);
   label.Margin=new Padding(0,3,8,2);
   label.Dock=DockStyle.Top;
   input.AccessibleName=label.Text;
   input.Margin=new Padding(0,0,8,5);
   input.Dock=DockStyle.Top;
   input.TabIndex=row*2+column;
   void Fit(){label.MaximumSize=new Size(Math.Max(1,fields.ClientSize.Width/2-label.Margin.Horizontal),0);}
   fields.SizeChanged+=delegate{Fit();};
   fields.Controls.Add(label,column,row*2);
   fields.Controls.Add(input,column,row*2+1);
   ScrollIntoViewOnFocus(input);
   Fit();
  }

  internal static void ScrollIntoViewOnFocus(Control field) {
   field.Enter+=delegate{
    for(var parent=field.Parent;parent!=null;parent=parent.Parent){
     if(parent is Panel{AutoScroll:true} viewport){viewport.ScrollControlIntoView(field);break;}
    }
   };
  }

  internal static Label Description(string text) {
   return new Label{Text=Loc.T(text),AutoSize=true,UseMnemonic=false};
  }

  internal static ModernButton Action(string text,Action action,HeaderIcon? glyph=null) {
   var button=new ModernButton{Text=Loc.T(text),AutoSize=true,FlatStyle=FlatStyle.Flat,MinimumSize=new Size(0,38),UseMnemonic=false,Glyph=glyph};
   button.Click+=delegate{action();};
   return button;
  }
 }
}
