using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  Control typographyFields;
  InspectorSection textPosition,textFit,textData,textRules,codePosition,codeCaption,codeRules;

  InspectorSection AddInspectorSection(TableLayoutPanel panel,string name,string caption,bool open=false){
   var body=Stack();
   body.Padding=Padding.Empty;
   var header=new InspectorSection(name,caption,body,open);
   StackAdd(panel,header);
   StackAdd(panel,body);
   header.Margin=new Padding(0,4,0,2);
   body.Margin=Padding.Empty;
   return header;
  }

  void BuildCodeInspector(TableLayoutPanel basic){
   codeInspector=Stack();
   inspectorHost.Controls.Add(codeInspector);
   InspectorHeading(codeInspector,"Čiarový kód");
   kind.AccessibleName=Loc.T("Typ kódu");
   StackAdd(codeInspector,kind);
   FitInspectorCombo(kind);
   StackField(codeInspector,Loc.T("Obsah kódu"),ean);
   codeInputBinding=Btn(Loc.T(InputBindingTitle),EditNamedInputBinding,HeaderIcon.Data);
   codeInputBinding.Name="mainCodeInputBinding";
   StackAdd(codeInspector,codeInputBinding);
   StackAdd(codeInspector,formatHint);
   StackAdd(codeInspector,gs1Mode);
   StackAdd(codeInspector,gs1Button);
   codePosition=AddInspectorSection(codeInspector,"codePosition","Poloha a rozmery",true);
   var position=codePosition.Body;
   InspectorPair(position,"X (mm)",nums["BarX"],"Y (mm)",nums["BarY"]);
   InspectorPair(position,Loc.T("Šírka s okrajmi (mm)"),nums["BarWidth"],Loc.T("Výška čiar (mm)"),nums["BarHeight"]);
   codeRotation=AddRotationField(position);
   centerBarcode=Btn(Loc.T("Centrovať kód"),CenterBarcode,HeaderIcon.CenterCode);
   StackAdd(position,centerBarcode);
   codeCaption=AddInspectorSection(codeInspector,"codeCaption","Popis kódu");
   StackAdd(codeCaption.Body,digits);
   MoveField(basic,nums["DigitSize"],codeCaption.Body);
   digits.CheckedChanged+=delegate{InspectorVisible(nums["DigitSize"],digits.Checked);};
   InspectorVisible(nums["DigitSize"],digits.Checked);
   codeRules=AddInspectorSection(codeInspector,"codeRules","Rozšírené nastavenia");
   StackAdd(codeRules.Body,VisibilityAction());
   codeStack=StackAction();
   StackAdd(codeRules.Body,codeStack);
  }

  void SyncInspectorSections(int index,bool text){
   var meta=elementMetadata.Find(item=>item.Index==index);
   var rules=new List<string>();
   if(meta?.Visibility!=null||meta?.GroupVisibility!=null)rules.Add(Loc.T(VisibilityTitle));
   if(preview.InVerticalStack(index))rules.Add(Loc.T(StackTitle));
   if(index==-1){
    codePosition.Bind("code");
    codeCaption.Bind("code");
    BindSummary(codeRules,"code",rules);
    return;
   }
   string scope=text?"text":InspectorSymbolType(symbols[-3-index]);
   textPosition.Bind(scope);
   BindSummary(textFit,text?scope:null,text&&inspectFixedFit.Checked?inspectFixedFit.Text:null);
   textData.Text=Loc.T(text?"Údaje a preklady":"Prepojenie na vstup");
   textRules.Text=Loc.T(text?"Štýly a pravidlá":"Rozšírené nastavenia");
   var data=new List<string>();
   if(meta?.InputBinding!=null)data.Add(Loc.T(InputBindingTitle));
   if(meta?.DataFormat!=null)data.Add(Loc.T("Formát údajov…"));
   if(meta?.Calculation!=null)data.Add(Loc.T(CalculationTitle));
   if(HasTextTranslations(index))data.Add(Loc.T("Preklady textu…"));
   BindSummary(textData,text||OffersInputBinding(index)?scope:null,data);
   if(!string.IsNullOrEmpty(meta?.TextStyleId))rules.Add(Loc.T(TextStylesTitle));
   if(HasConditionalTextStyle(index))rules.Add(Loc.T(ConditionalTextStylesTitle));
   BindSummary(textRules,scope,rules);
  }

  static string InspectorSymbolType(SymbolItem item){
   if(item.Image!=null||item.ImageMapping!=null)return "image";
   if(item.Shape!=null)return item.Shape.IsLine?"line":"rectangle";
   if(item.Matrix!=null)return "matrix";
   if(item.Table!=null)return "table";
   return item.Code!=null?"barcode":"symbol";
  }

  void BindSummary(InspectorSection section,string context,List<string> settings)=>
   BindSummary(section,context,settings.Count>0?string.Join(Environment.NewLine,settings):null);

  void BindSummary(InspectorSection section,string context,string summary){
   if(headerTips.GetToolTip(section)!=(summary??""))headerTips.SetToolTip(section,summary);
   section.Bind(context,summary);
  }

  static void FitInspectorCombo(ComboBox combo){
   void ResizeField(){
    combo.AutoSize=true;
    if(combo.DrawMode==DrawMode.OwnerDrawFixed)combo.ItemHeight=combo.Font.Height+4;
    combo.MinimumSize=new Size(0,combo.Font.Height+8);
   }
   combo.FontChanged+=delegate{ResizeField();};
   ResizeField();
  }

  static void CompactInspector(TableLayoutPanel panel){
   panel.Padding=new Padding(8,4,8,6);
   foreach(Control child in panel.Controls){
    if(child is InspectorSection section){
     CompactRows(section.Body);
    }
   }
   CompactRows(panel);
   FollowFocus(panel);
   static void FollowFocus(Control parent){
    foreach(Control child in parent.Controls){
     if(child is TableLayoutPanel||child is FlowLayoutPanel)FollowFocus(child);
     else if(child.TabStop||child is RadioButton)ManagementLayout.ScrollIntoViewOnFocus(child);
    }
   }
   static void CompactRows(TableLayoutPanel stack){
    foreach(Control child in stack.Controls){
     if(child is InspectorSection||child is TableLayoutPanel)continue;
     child.Margin=child is Label?new Padding(0,3,0,1):new Padding(0,1,0,3);
     if(child is ModernButton button){
      button.Padding=Padding.Empty;
      button.WrapLongWords=true;
     }
     if(child is Label||child is CheckBox){
      var check=child as CheckBox;
      if(check!=null)check.AutoSize=false;
      void FitLabel(object sender,EventArgs args){
       int width=Math.Max(1,stack.ClientSize.Width-stack.Padding.Horizontal-child.Margin.Horizontal);
       if(child.MaximumSize.Width!=width)child.MaximumSize=new Size(width,0);
       if(check==null||width<40)return;
       using var graphics=check.CreateGraphics();
       int glyph=CheckBoxRenderer.GetGlyphSize(graphics,System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal).Width;
       var size=new Size(Math.Max(1,width-glyph-8-check.Padding.Horizontal),0);
       var height=TextRenderer.MeasureText(check.Text,check.Font,size,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
       check.Height=Math.Max(glyph,height)+6+check.Padding.Vertical;
      }
      stack.SizeChanged+=FitLabel;
      child.FontChanged+=FitLabel;
      child.TextChanged+=FitLabel;
      FitLabel(null,EventArgs.Empty);
     }
    }
   }
  }

  Label InspectorHeading(TableLayoutPanel panel,string title) {
   var heading=new Label {
    Text=Loc.T(title),AutoSize=true,UseMnemonic=false,Font=UiFonts.Get(Font.Size,FontStyle.Bold)
   };
   StackAdd(panel,heading);
   heading.Margin=new Padding(0,9,0,2);
   return heading;
  }

  Control InspectorPair(TableLayoutPanel target,string firstTitle,Control first,string secondTitle,Control second,bool responsive=false) {
   var row=new TableLayoutPanel {AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=2};
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   StackAdd(target,row);
   row.Margin=new Padding(0,0,0,2);
   var firstLabel=AddCell(firstTitle,first,0);
   var secondLabel=AddCell(secondTitle,second,1);
   FitInspectorPair(row,firstLabel,first,secondLabel,second,responsive||inspectorHost.Contains(target));
   return row;

   Label AddCell(string title,Control field,int column) {
    int left=column==0?0:5,right=column==0?5:0;
    var label=new Label {
     Text=title,AutoSize=true,UseMnemonic=false,Anchor=AnchorStyles.Left|AnchorStyles.Bottom,
     Margin=new Padding(left,2,right,1)
    };
    field.AccessibleName=title;
    label.TextChanged+=delegate{field.AccessibleName=label.Text;};
    field.Dock=DockStyle.Top;
    field.Margin=new Padding(left,0,right,3);
    field.TabIndex=column;
    row.Controls.Add(label,column,0);
    row.Controls.Add(field,column,1);
    return label;
   }
  }

  static void FitInspectorPair(TableLayoutPanel row,Label firstLabel,Control first,Label secondLabel,Control second,bool responsive){
   bool arranging=false;
   void Fit(){
    if(arranging||row.ClientSize.Width<=0)return;
    arranging=true;
    row.SuspendLayout();
    try{
     int width=row.ClientSize.Width;
     string sample=first is NumericUpDown{Minimum:>=0}?"500,00":"-500,000";
     int minimum=TextRenderer.MeasureText(sample,first.Font).Width+SystemInformation.VerticalScrollBarWidth+10;
     bool stack=responsive&&width<2*minimum+10;
     if(stack!=(row.ColumnCount==1)){
      row.ColumnStyles.Clear();
      row.RowStyles.Clear();
      row.ColumnCount=stack?1:2;
      row.RowCount=stack?4:2;
      for(int i=0;i<row.ColumnCount;i++)row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/row.ColumnCount));
      for(int i=0;i<row.RowCount;i++)row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      row.SetCellPosition(secondLabel,stack?new TableLayoutPanelCellPosition(0,2):new TableLayoutPanelCellPosition(1,0));
      row.SetCellPosition(second,stack?new TableLayoutPanelCellPosition(0,3):new TableLayoutPanelCellPosition(1,1));
      firstLabel.Margin=new Padding(0,2,stack?0:5,1);
      first.Margin=new Padding(0,0,stack?0:5,3);
      secondLabel.Margin=new Padding(stack?0:5,2,0,1);
      second.Margin=new Padding(stack?0:5,0,0,3);
     }
     foreach(var label in new[]{firstLabel,secondLabel})
      label.MaximumSize=new Size(Math.Max(1,width/row.ColumnCount-label.Margin.Horizontal),0);
    }finally{row.ResumeLayout(true);arranging=false;}
   }
   row.SizeChanged+=delegate{Fit();};
   first.FontChanged+=delegate{Fit();};
   Fit();
  }
 }
}
