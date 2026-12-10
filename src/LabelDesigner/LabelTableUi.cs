using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using System.Xml;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string AddLabelTableTitle="Pridať tabuľku…", EditLabelTableTitle="Upraviť tabuľku…";
  Button tableInspectorAction;
  sealed record TableInputChoice(string Id,string Caption);

  void BuildTableInspector(TableLayoutPanel fields){
   tableInspectorAction=Btn(Loc.T(EditLabelTableTitle),()=>EditLabelTable(preview.SelectedIndex),HeaderIcon.Table);
   tableInspectorAction.Name="editLabelTable";
   tableInspectorAction.Visible=false;
   StackAdd(fields,tableInspectorAction);
  }

  void SyncTableInspector(int index){
   tableInspectorAction.Visible=index<=-3&&-3-index<symbols.Count&&symbols[-3-index].Table!=null;
   tableInspectorAction.Enabled=!LayoutVariantPreviewActive;
  }

  void EditLabelTable(int index){
   bool existing=index<=-3;
   if(LayoutVariantPreviewActive||existing&&
      (-3-index>=symbols.Count||symbols[-3-index].Table==null||elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked)))return;
   if(!existing&&symbols.Count>=20)throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));
   CommitInspectorIfFocused();
   var symbol=existing?symbols[-3-index].Copy():new SymbolItem{
    Width=Math.Min(52,N("Width")-6),Height=Math.Min(18,N("Height")-6),
    Table=new LabelTableContent{Rows=new(){new LabelTableRow()}}
   };
   if(!ChooseLabelTable(symbol,templateInputs))return;
   ChangeDocument(label=>{
    if(existing)label.Symbols[-3-index]=symbol;
    else label.Symbols.Add(symbol);
   });
   preview.SelectElement(existing?index:-2-symbols.Count);
  }

  bool ChooseLabelTable(SymbolItem symbol,IEnumerable<TemplateInput> inputs){
   var table=symbol.Table;
   using var window=FeatureForm("Dvojstĺpcová tabuľka",940,615);
   window.Name="labelTableEditor";
   window.MinimumSize=new Size(570,410);
   var root=Rows();
   window.Controls.Add(root);
   var options=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,
    Margin=Padding.Empty};
   options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   decimal factor=(decimal)unitFactor;
   string unit=unitFactor==10?"cm":"mm";
   var width=Option("Šírka rámu",unit,"labelTableFrameWidth",(decimal)symbol.Width/factor,1/factor,500/factor,unitFactor==10?3:2,0,0);
   var height=Option("Výška rámu",unit,"labelTableFrameHeight",(decimal)symbol.Height/factor,1/factor,500/factor,unitFactor==10?3:2,1,0);
   var share=Option("Podiel ľavého stĺpca","%","labelTableLeftPercent",(decimal)table.LeftColumnPercent,10,90,1,0,2);
   var font=Option("Veľkosť písma","pt","labelTableFontSize",(decimal)table.FontSize,4,72,1,1,2);
   ManagementLayout.AddRow(root,options);
   var lines=new CheckBox{Text=Loc.T("Zobraziť rám a oddeľovače"),Checked=table.ShowDividers,AutoSize=true,
    Name="labelTableDividers"};
   ManagementLayout.AddRow(root,lines);

   var sources=new List<TableInputChoice>{new("",Loc.T("Pevný text"))};
   foreach(var input in inputs)sources.Add(new TableInputChoice(input.Id,TemplateInputCaption(input)));
   foreach(var row in table.Rows){
    AddMissing(row.Left.InputId);AddMissing(row.Right.InputId);
   }
   var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
    AllowUserToOrderColumns=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
    MultiSelect=false,RowHeadersWidth=52,Name="labelTableRows",AccessibleName=Loc.T("Riadky tabuľky")};
   AddSide("left","Text vľavo","Zdroj vľavo");
   AddSide("right","Text vpravo","Zdroj vpravo");
   foreach(var row in table.Rows)InsertRow(grid.Rows.Count,row);
   ManagementLayout.AddRow(root,grid,SizeType.Percent);

   var actions=new UiMessageBox.ActionRow();
   var add=Btn(Loc.T("Pridať riadok"),delegate{
    if(grid.Rows.Count>=LabelTableContent.MaximumRows||!grid.EndEdit())return;
    int index=grid.Rows.Count;
    InsertRow(index,new LabelTableRow());
    SelectRow(index);
   });
   add.Name="addLabelTableRow";
   var remove=Btn(Loc.T("Odstrániť riadok"),delegate{
    int index=SelectedRow();
    if(index<0||grid.Rows.Count<=1||!grid.EndEdit())return;
    grid.Rows.RemoveAt(index);
    SelectRow(Math.Min(index,grid.Rows.Count-1));
   });
   remove.Name="removeLabelTableRow";
   var up=Btn(Loc.T("Posunúť hore"),()=>MoveRow(-1));
   up.Name="moveLabelTableRowUp";
   var down=Btn(Loc.T("Posunúť dole"),()=>MoveRow(1));
   down.Name="moveLabelTableRowDown";
   foreach(var button in new[]{add,remove,up,down})actions.AddAction(button);
   ManagementLayout.AddRow(root,actions);

   var dimensions=Description("");
   dimensions.Name="labelTableDimensions";
   ManagementLayout.AddRow(root,dimensions);
   var status=Description("");
   status.LiveSetting=AutomationLiveSetting.Polite;
   ManagementLayout.AddRow(root,status);
   var apply=Btn(Loc.T("Použiť"),delegate{
    if(!grid.EndEdit())return;
    try{
     var updated=new List<LabelTableRow>();
     foreach(DataGridViewRow row in grid.Rows)updated.Add(ReadRow(row));
     symbol.Width=(double)(width.Value*factor);
     symbol.Height=(double)(height.Value*factor);
     table.LeftColumnPercent=(double)share.Value;
     table.FontSize=(double)font.Value;
     table.ShowDividers=lines.Checked;
     table.Rows=updated;
     window.DialogResult=DialogResult.OK;
    }catch(Exception ex) when(ex is XmlException or ArgumentException){status.Text=ex.Message;}
   });
   var cancel=Btn(Loc.T("Zrušiť"),window.Close);
   cancel.DialogResult=DialogResult.Cancel;
   var footer=new UiMessageBox.ActionRow();
   footer.AddAction(apply);footer.AddAction(cancel);
   ManagementLayout.AddRow(root,footer);
   window.AcceptButton=apply;window.CancelButton=cancel;
   grid.CurrentCellChanged+=delegate{RefreshActions();};
   grid.RowsAdded+=delegate{RefreshRows();};
   grid.RowsRemoved+=delegate{RefreshRows();};
   grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs args){
    if(args.RowIndex>=0&&args.ColumnIndex is 1 or 3)SyncCellSources(grid.Rows[args.RowIndex]);
   };
   grid.CurrentCellDirtyStateChanged+=delegate{
    if(grid.IsCurrentCellDirty&&grid.CurrentCell is DataGridViewComboBoxCell)
     grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
   };
   grid.DataError+=delegate(object sender,DataGridViewDataErrorEventArgs args){
    args.ThrowException=false;
    status.Text=Loc.T("Neplatná dvojstĺpcová tabuľka.");
   };
   foreach(var number in new[]{width,height,share})number.ValueChanged+=delegate{RefreshRows();};
   RefreshRows();
   ApplyColors(window);
   window.Shown+=delegate{if(grid.Rows.Count>0){SelectRow(0);grid.Focus();}};
   return window.ShowDialog(this)==DialogResult.OK;

   NumericUpDown Option(string title,string suffix,string name,decimal value,decimal min,decimal max,int decimals,int column,int row){
    string label=Loc.T(title)+" ("+suffix+")";
    var number=new ClickWheelNumericUpDown{Minimum=min,Maximum=max,DecimalPlaces=decimals,
     Value=Math.Clamp(value,min,max),Name=name,AccessibleName=label,Dock=DockStyle.Top};
    options.Controls.Add(Description(label),column,row);
    options.Controls.Add(number,column,row+1);
    return number;
   }
   void AddMissing(string id){
    if(id!=null&&!sources.Exists(value=>value.Id==id))
     sources.Add(new TableInputChoice(id,Loc.T("Pomenovaný vstup už nie je dostupný.")+" · "+id[..8]));
   }
   void AddSide(string side,string text,string source){
    grid.Columns.Add(new DataGridViewTextBoxColumn{Name=side+"Text",HeaderText=Loc.T(text),FillWeight=115,
     MaxInputLength=4001,SortMode=DataGridViewColumnSortMode.NotSortable,MinimumWidth=80});
    grid.Columns.Add(new DataGridViewComboBoxColumn{Name=side+"Source",HeaderText=Loc.T(source),FillWeight=85,
     DataSource=sources,ValueMember=nameof(TableInputChoice.Id),DisplayMember=nameof(TableInputChoice.Caption),
     FlatStyle=FlatStyle.Flat,SortMode=DataGridViewColumnSortMode.NotSortable,MinimumWidth=75});
   }
   void InsertRow(int index,LabelTableRow row)=>
    InsertValues(index,row.Left.Text,row.Left.InputId??"",row.Right.Text,row.Right.InputId??"");
   void InsertValues(int index,params object[] values){
    if(index==grid.Rows.Count)grid.Rows.Add(values);
    else grid.Rows.Insert(index,values);
   }
   static LabelTableRow ReadRow(DataGridViewRow row)=>new(){Left=Cell(row,"left"),Right=Cell(row,"right")};
   static LabelTableCell Cell(DataGridViewRow row,string side){
    string text=Convert.ToString(row.Cells[side+"Text"].Value)??"";
    if(text.Length>4000)throw new ArgumentException(Loc.T("Text je príliš dlhý."));
    string source=row.Cells[side+"Source"].Value as string;
    return new LabelTableCell{Text=XmlConvert.VerifyXmlChars(text),InputId=string.IsNullOrEmpty(source)?null:source};
   }
   int SelectedRow()=>grid.CurrentCell?.RowIndex??-1;
   void SelectRow(int index)=>grid.CurrentCell=grid.Rows[index].Cells["leftText"];
   void MoveRow(int step){
    int from=SelectedRow(),to=from+step;
    if(from<0||to<0||to>=grid.Rows.Count||!grid.EndEdit())return;
    var row=grid.Rows[from];
    var cells=new object[grid.Columns.Count];
    for(int column=0;column<cells.Length;column++)cells[column]=row.Cells[column].Value;
    grid.Rows.RemoveAt(from);
    InsertValues(to,cells);
    SelectRow(to);
   }
   void RefreshRows(){
    foreach(DataGridViewRow row in grid.Rows){
     row.HeaderCell.Value=(row.Index+1).ToString();
     SyncCellSources(row);
    }
    decimal frame=width.Value*factor,left=frame*share.Value/100;
    dimensions.Text=string.Format(Loc.T("Ľavý stĺpec {0:0.##} mm · Pravý stĺpec {1:0.##} mm · Výška riadka {2:0.##} mm"),
     left,frame-left,height.Value*factor/Math.Max(1,grid.Rows.Count));
    RefreshActions();
   }
   static void SyncCellSources(DataGridViewRow row){
    foreach(string side in new[]{"left","right"}){
     var text=row.Cells[side+"Text"];
     text.ReadOnly=row.Cells[side+"Source"].Value is string { Length:>0 };
     text.ToolTipText=text.ReadOnly?Loc.T("Hodnota sa doplní z pomenovaného vstupu."):"";
    }
   }
   void RefreshActions(){
    int index=SelectedRow();
    add.Enabled=grid.Rows.Count<LabelTableContent.MaximumRows;
    remove.Enabled=index>=0&&grid.Rows.Count>1;
    up.Enabled=index>0;
    down.Enabled=index>=0&&index+1<grid.Rows.Count;
   }
  }
 }
}
