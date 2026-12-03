using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  SharedCatalog ReadSharedCatalogPatch(Form owner,SharedCatalog previous,List<DataTableSource> tables,bool csv){
   if(tables.Count==0)throw new InvalidDataException(Loc.T("Tabuľka nemá požadované záznamy."));
   using var dialog=FeatureForm("Čiastková aktualizácia katalógu",720,525);
   var root=Rows();
   dialog.Controls.Add(root);
   var options=Stack();
   options.Padding=Padding.Empty;
   int sheetIndex=tables.FindIndex(table=>table.Name==previous.SheetName);
   var sheet=csv?null:Choice(options,"Hárok",tables.ConvertAll(table=>table.Name).ToArray(),Math.Max(0,sheetIndex));
   DataTableSource CurrentTable()=>tables[sheet?.SelectedIndex??0];
   var header=Check(options,"Prvý riadok obsahuje názvy stĺpcov",previous.Header);
   var code=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="sharedCatalogPatchCode"};
   StackField(options,Loc.T("Kód položky"),code);
   ManagementLayout.AddRow(root,options);
   var status=Description("");
   ManagementLayout.AddRow(root,status);
   var grid=new DataGridView{AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,
    MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,Name="sharedCatalogPatchMapping",
    AccessibleName=Loc.T("Mapovanie katalógu")};
   grid.Columns.Add(new DataGridViewTextBoxColumn{Name="target",HeaderText=Loc.T("Stĺpec katalógu"),ReadOnly=true,
    SortMode=DataGridViewColumnSortMode.NotSortable});
   var sources=new DataGridViewComboBoxColumn{Name="source",HeaderText=Loc.T("Stĺpec v súbore"),
    SortMode=DataGridViewColumnSortMode.NotSortable};
   grid.Columns.Add(sources);
   for(int index=0;index<previous.Columns.Count;index++)
    if(index!=previous.CodeColumn)
     grid.Rows[grid.Rows.Add(SharedCatalog.ColumnCaption(previous.Columns[index]))].Tag=index;
   ManagementLayout.AddRow(root,grid,SizeType.Percent);

   SharedCatalog selected=null;
   int SourceColumn(DataGridViewRow row)=>row.Cells[1].Value is string entry?sources.Items.IndexOf(entry)-1:-1;
   var next=Btn(Loc.T("Zobraziť náhľad zmien…"),delegate{
    if(!grid.EndEdit())return;
    try{
     var table=CurrentTable();
     bool hasHeader=header.Checked;
     int key=code.SelectedIndex-1;
     var mapping=new Dictionary<int,int>();
     foreach(DataGridViewRow row in grid.Rows){
      int source=SourceColumn(row);
      if(source>=0)mapping.Add((int)row.Tag,source);
     }
     if(!RunWork(dialog,"patch-shared-catalog","Kontrolujem položky katalógu…",()=>
        previous.Patch(table,hasHeader,key,mapping),out var result))return;
     if(result.Issues.Count>0){ShowCatalogIssues(dialog,result.Issues,csv);return;}
     selected=result.Catalog;
     dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   });
   next.Name="previewSharedCatalogPatch";
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(next);actions.AddAction(cancel);
   ManagementLayout.AddRow(root,actions);
   dialog.AcceptButton=next;dialog.CancelButton=cancel;

   bool loading=false;
   void UpdateState(){
    if(loading)return;
    bool mapped=false;
    foreach(DataGridViewRow row in grid.Rows)mapped|=SourceColumn(row)>=0;
    next.Enabled=code.SelectedIndex>0&&mapped;
   }
   void Reload(){
    loading=true;
    try{
     grid.CancelEdit();
     foreach(DataGridViewRow row in grid.Rows)row.Cells[1].Value=null;
     code.Items.Clear();
     sources.Items.Clear();
     code.Items.Add(Loc.T("Vyberte stĺpec"));
     sources.Items.Add(Loc.T("Bez mapovania"));
     var columns=SharedCatalog.PatchSourceColumns(CurrentTable(),header.Checked);
     for(int index=0;index<columns.Count;index++){
      var caption=(index+1)+" · "+(columns[index].Length==0?Loc.T("Stĺpec"):columns[index].ReplaceLineEndings(" "));
      code.Items.Add(caption);sources.Items.Add(caption);
     }
     int match=-1;
     if(header.Checked&&previous.Columns[previous.CodeColumn].StartsWith("name:",StringComparison.Ordinal)){
      var heading=SharedCatalog.ColumnCaption(previous.Columns[previous.CodeColumn]);
      bool Matches(string column)=>string.Equals(heading,column,StringComparison.OrdinalIgnoreCase);
      match=columns.FindIndex(Matches);
      if(match!=columns.FindLastIndex(Matches))match=-1;
     }
     code.SelectedIndex=match+1;
     foreach(DataGridViewRow row in grid.Rows)row.Cells[1].Value=sources.Items[0];
     grid.Enabled=columns.Count>0;
     status.Text=Loc.T("Prázdne bunky sa preskočia.");
    }catch(InvalidDataException ex){
     code.SelectedIndex=0;
     grid.Enabled=false;
     status.Text=ex.Message;
    }finally{loading=false;}
    UpdateState();
   }
   if(sheet!=null)sheet.SelectedIndexChanged+=delegate{Reload();};
   header.CheckedChanged+=delegate{Reload();};
   code.SelectedIndexChanged+=delegate{UpdateState();};
   grid.CurrentCellDirtyStateChanged+=delegate{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
   grid.CellValueChanged+=delegate{UpdateState();};
   Reload();
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK?selected:null;
  }
 }
}
