using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string SharedCatalogLibraryTitle="Knižnica katalógov…";
  const string SharedCatalogLinkTitle="Zdieľaný katalóg…";

  SharedCatalogLibrary LocalCatalogLibrary(){
   if(workspace==null)throw new InvalidOperationException(Loc.T("Zdieľaný katalóg nie je dostupný v tomto pracovnom priestore."));
   return new SharedCatalogLibrary(workspace.DirectoryPath);
  }

  LabelSettings ResolveSharedCatalog(LabelSettings template)=>LocalCatalogLibrary().Resolve(template);

  static void FormatSharedCatalog(object sender,ListControlConvertEventArgs args){
   if(args.ListItem is SharedCatalog catalog)args.Value=catalog.Name+" · "+catalog.SourceName+" · "+catalog.Id[..8];
  }

  void ShowSharedCatalogLibrary(){
   CommitInspectorIfFocused();
   var template=Read();
   var library=LocalCatalogLibrary();
   if(!RunWork(this,"list-shared-catalogs","Načítavam zdieľaný katalóg…",library.List,out var catalogs))return;
   using var dialog=FeatureForm(SharedCatalogLibraryTitle,690,475);
   var root=Rows();
   dialog.Controls.Add(root);
   var list=new ListBox{IntegralHeight=false,HorizontalScrollbar=true,Name="sharedCatalogList",AccessibleName=dialog.Text};
   list.FormattingEnabled=true;
   list.Format+=FormatSharedCatalog;
   ManagementLayout.AddRow(root,list,SizeType.Percent);
   var status=Description("");
   ManagementLayout.AddRow(root,status);
   Button refresh=null,partialUpdate=null,printRules=null;
   void AddItem(SharedCatalog catalog){
    list.Items.Add(catalog);
    list.SelectedItem=catalog;
   }
   void Import(SharedCatalog listed,bool partial=false){
    try{
     var previous=listed;
     if(listed!=null&&!RunWork(dialog,"reload-shared-catalog","Načítavam zdieľaný katalóg…",()=>library.Load(listed.Id),out previous))return;
     if(!TryReadTemplateTable(dialog,template,"shared-catalog-import",out var path,out var tables,out bool csv))return;
     var candidate=partial?ReadSharedCatalogPatch(dialog,previous,tables,csv):
      ReadSharedCatalog(dialog,tables,csv,Path.GetFileName(path),previous);
     if(candidate==null||!ConfirmSharedCatalogUpdate(dialog,previous,candidate,template,partial))return;
     if(!RunWork(dialog,"save-shared-catalog","Ukladám katalóg…",()=>{
      if(previous==null)library.Add(candidate);else library.Replace(previous,candidate);
      return candidate;
     },out var saved))return;
     if(listed==null)AddItem(saved);
     else{
      int index=list.Items.IndexOf(listed);
      list.Items[index]=saved;
      list.SelectedIndex=index;
      UpdateSelection();
     }
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   }
   var import=Btn(Loc.T("Importovať katalóg z CSV/XLSX…"),()=>Import(null),HeaderIcon.Open);
   refresh=Btn(Loc.T("Aktualizovať katalóg…"),()=>{if(list.SelectedItem is SharedCatalog selected)Import(selected);},HeaderIcon.Data);
   partialUpdate=Btn(Loc.T("Čiastková aktualizácia…"),()=>{
    if(list.SelectedItem is SharedCatalog selected)Import(selected,true);
   },HeaderIcon.Data);
   partialUpdate.Name="patchSharedCatalog";
   printRules=Btn(Loc.T(CatalogPrintRulesTitle),delegate{
    if(list.SelectedItem is not SharedCatalog listed)return;
    try{
     if(!RunWork(dialog,"reload-catalog-print-rules","Načítavam zdieľaný katalóg…",()=>library.Load(listed.Id),out var previous))return;
     if(!ChooseCatalogPrintRules(dialog,previous,out var rules))return;
     if(ProjectXml.Encode(previous.PrintRules)==ProjectXml.Encode(rules))return;
     if(!RunWork(dialog,"save-catalog-print-rules","Ukladám katalóg…",()=>library.SetPrintRules(previous,rules),out var saved))return;
     int index=list.Items.IndexOf(listed);
     list.Items[index]=saved;
     list.SelectedIndex=index;
     UpdateSelection();
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   },HeaderIcon.Print);
   printRules.Name="editCatalogPrintRules";
   var copy=Btn(Loc.T("Skopírovať vložený katalóg…"),delegate{
    try{
     using var nameDialog=FeatureForm("Názov katalógu",460,230);
     var fields=FeatureStack(nameDialog);
     var name=Input(fields,"Názov katalógu",Path.GetFileNameWithoutExtension(template.Catalog.SourceName));
     name.MaxLength=80;
     AddAccept(nameDialog,fields,()=>{if(string.IsNullOrWhiteSpace(name.Text))throw new InvalidDataException(Loc.T("Zadajte názov katalógu."));});
     if(nameDialog.ShowDialog(dialog)!=DialogResult.OK)return;
     string catalogName=name.Text;
     if(!RunWork(dialog,"copy-embedded-catalog","Kontrolujem položky katalógu…",()=>SharedCatalog.FromEmbedded(template,catalogName),out var candidate))return;
     if(!ConfirmSharedCatalogUpdate(dialog,null,candidate,template))return;
     if(RunWork(dialog,"save-shared-catalog","Ukladám katalóg…",()=>{library.Add(candidate);return candidate;},out var saved))AddItem(saved);
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   });
   copy.Enabled=template.Catalog!=null;
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   foreach(var button in new[]{import,refresh,partialUpdate,printRules,copy,close})actions.AddAction(button);
   ManagementLayout.AddRow(root,actions);
   dialog.CancelButton=close;
   void UpdateSelection(){
    var item=list.SelectedItem as SharedCatalog;
    printRules.Enabled=refresh.Enabled=item!=null;
    partialUpdate.Enabled=item?.Columns.Count>1;
    status.Text=item==null?"":string.Format(Loc.T("{0} · {1} položiek"),item.SourceName,item.Entries.Count);
    if(item?.PrintRules is CatalogPrintRules rules)status.Text+=Environment.NewLine+
     Loc.T("Predvoľba dávky")+" · "+rules.SourceTemplate+" · "+rules.PresetName;
   }
   list.SelectedIndexChanged+=delegate{UpdateSelection();};
   list.Items.AddRange(catalogs.ToArray());
   if(list.Items.Count>0)list.SelectedIndex=0;
   UpdateSelection();
   ApplyColors(dialog);
   dialog.ShowDialog(this);
  }

  SharedCatalog ReadSharedCatalog(Form owner,List<DataTableSource> tables,bool csv,string file,SharedCatalog previous){
   if(tables.Count==0)throw new InvalidDataException(Loc.T("Tabuľka nemá požadované záznamy."));
   using var dialog=FeatureForm("Zdroj zdieľaného katalógu",660,490);
   var fields=FeatureStack(dialog);
   var name=Input(fields,"Názov katalógu",previous?.Name??Path.GetFileNameWithoutExtension(file));
   name.Name="sharedCatalogName";
   name.MaxLength=80;
   int byName=tables.FindIndex(table=>table.Name==previous?.SheetName);
   var sheet=csv?null:Choice(fields,"Hárok",tables.ConvertAll(table=>table.Name).ToArray(),Math.Max(0,byName));
   DataTableSource CurrentTable()=>tables[sheet?.SelectedIndex??0];
   var header=Check(fields,"Prvý riadok obsahuje názvy stĺpcov",previous?.Header??true);
   var code=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="sharedCatalogCodeColumn"};
   var title=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="sharedCatalogNameColumn"};
   StackField(fields,Loc.T("Kód položky"),code);
   StackField(fields,Loc.T("Názov položky"),title);
   var sample=Description("");
   StackAdd(fields,sample);
   SharedCatalog selected=null;
   var next=Btn(Loc.T("Zobraziť náhľad zmien…"),delegate{
    try{
     var table=CurrentTable();
     var catalogName=name.Text.Trim();
     bool hasHeader=header.Checked;
     int key=code.SelectedIndex-1,caption=title.SelectedIndex-1;
     if(!RunWork(dialog,"read-shared-catalog","Kontrolujem položky katalógu…",()=>
        SharedCatalog.Import(table,hasHeader,key,caption,catalogName,file,previous?.Id),out var imported))return;
     if(imported.Issues.Count>0){ShowCatalogIssues(dialog,imported.Issues,csv);return;}
     selected=imported.Catalog;
     dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   });
   next.Name="previewSharedCatalogChanges";
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(next);actions.AddAction(cancel);StackAdd(fields,actions);
   dialog.AcceptButton=next;dialog.CancelButton=cancel;
   bool loadingColumns=false;
   string columnProblem=null;
   void Preview(){
    if(loadingColumns)return;
    next.Enabled=code.SelectedIndex>0&&!string.IsNullOrWhiteSpace(name.Text);
    if(columnProblem!=null){sample.Text=columnProblem;return;}
    var row=CurrentTable().Rows.Skip(header.Checked?1:0)
     .FirstOrDefault(values=>!Array.TrueForAll(values,string.IsNullOrWhiteSpace));
    var key=row==null?"":BatchData.Value(row,code.SelectedIndex-1);
    var label=row==null?"":BatchData.Value(row,title.SelectedIndex-1);
    sample.Text=key.Length==0&&label.Length==0?"":Loc.T("Ukážka položky")+" · "+key+(label.Length==0?"":" · "+label);
   }
   void LoadColumns(){
    loadingColumns=true;
    columnProblem=null;
    code.Items.Clear();title.Items.Clear();
    code.Items.Add(Loc.T("Vyberte stĺpec"));title.Items.Add(Loc.T("Bez mapovania"));
    try{
     var columns=SharedCatalog.ReadColumns(CurrentTable(),header.Checked);
     for(int index=0;index<columns.Count;index++){
      var caption=(index+1)+" · "+SharedCatalog.ColumnCaption(columns[index]);
      code.Items.Add(caption);title.Items.Add(caption);
     }
     int Restore(int column)=>column<0||previous==null?0:
      columns.FindIndex(key=>string.Equals(key,previous.Columns[column],StringComparison.OrdinalIgnoreCase))+1;
     code.SelectedIndex=Restore(previous?.CodeColumn??-1);
     title.SelectedIndex=Restore(previous?.NameColumn??-1);
     loadingColumns=false;
     Preview();
    }catch(InvalidDataException ex){
     loadingColumns=false;
     columnProblem=sample.Text=ex.Message;
     next.Enabled=false;
    }
   }
   if(sheet!=null)sheet.SelectedIndexChanged+=delegate{LoadColumns();};
   header.CheckedChanged+=delegate{LoadColumns();};
   code.SelectedIndexChanged+=delegate{Preview();};
   title.SelectedIndexChanged+=delegate{Preview();};
   name.TextChanged+=delegate{Preview();};
   LoadColumns();
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK?selected:null;
  }

  bool ConfirmSharedCatalogUpdate(Form owner,SharedCatalog previous,SharedCatalog candidate,LabelSettings active,bool partial=false){
   if(!RunWork(owner,"compare-shared-catalog","Kontrolujem položky katalógu…",
      ()=> (Changes:SharedCatalog.Compare(previous,candidate),
       Warnings:partial||previous==null?new List<string>():SharedCatalogWarnings(candidate,active)),out var preview))return false;
   using var dialog=FeatureForm("Náhľad zmien katalógu",900,585);
   var root=Rows();
   dialog.Controls.Add(root);
   var changes=preview.Changes;
   string summary=partial?string.Format(Loc.T("Zmenené položky: {0}"),changes.Changed):
    string.Format(Loc.T("Pridané {0} · Zmenené {1} · Chýbajúce {2}"),changes.Added,changes.Changed,changes.Removed);
   if(partial&&changes.Changed==0)summary=Loc.T("Vo vybraných stĺpcoch nie sú žiadne zmeny.");
   ManagementLayout.AddRow(root,Description(summary));
   var notes=new List<string>();
   if(changes.AddedColumns.Count>0)notes.Add(Loc.T("Pridané stĺpce")+" · "+string.Join(", ",changes.AddedColumns));
   if(changes.RemovedColumns.Count>0)notes.Add(Loc.T("Chýbajúce stĺpce")+" · "+string.Join(", ",changes.RemovedColumns));
   if(previous?.PrintRules is CatalogPrintRules rules&&candidate.ColumnIndex(rules.Column)<0)
    notes.Add(string.Format(Loc.T("V katalógu „{0}“ chýba stĺpec „{1}“ na výber šablóny."),candidate.Name,SharedCatalog.ColumnCaption(rules.Column)));
   if(previous!=null){
    void NoteColumn(string label,int before,int after){
     var oldKey=before<0?null:previous.Columns[before];
     var newKey=after<0?null:candidate.Columns[after];
     if(string.Equals(oldKey,newKey,StringComparison.OrdinalIgnoreCase))return;
     string Caption(string key)=>key==null?Loc.T("Bez mapovania"):SharedCatalog.ColumnCaption(key);
     notes.Add(Loc.T(label)+" · "+Caption(oldKey)+" → "+Caption(newKey));
    }
    NoteColumn("Kód položky",previous.CodeColumn,candidate.CodeColumn);
    NoteColumn("Názov položky",previous.NameColumn,candidate.NameColumn);
   }
   notes.AddRange(preview.Warnings);
   if(notes.Count>0)ManagementLayout.AddRow(root,new TextBox{Multiline=true,ReadOnly=true,Height=75,ScrollBars=ScrollBars.Vertical,
    Text=string.Join(Environment.NewLine,notes),Name="sharedCatalogSchemaChanges",AccessibleName=Loc.T("Zmeny stĺpcov")});
   var grid=new DataGridView{ReadOnly=true,VirtualMode=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
    RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,Name="sharedCatalogChanges",AccessibleName=dialog.Text};
   if(!partial)grid.Columns.Add("change",Loc.T("Stav"));
   grid.Columns.Add("code",Loc.T("Kód položky"));
   if(partial){
    grid.Columns.Add("name",Loc.T("Názov položky"));
    grid.Columns.Add("fields",Loc.T("Zmeny stĺpcov"));
   }else{
    grid.Columns.Add("before",Loc.T("Pôvodná hodnota"));
    grid.Columns.Add("after",Loc.T("Nová hodnota"));
   }
   foreach(DataGridViewColumn column in grid.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
   grid.CellValueNeeded+=delegate(object sender,DataGridViewCellValueEventArgs args){
    var item=changes.Items[args.RowIndex];
    args.Value=grid.Columns[args.ColumnIndex].Name switch{
     "change"=>Loc.T(item.Before==null?"Pridaná položka":item.After==null?"Odstránená položka":"Zmenená položka"),
     "code"=>(item.After??item.Before).Code,
     "before"=>item.Before?.Name,
     "after" or "name"=>item.After?.Name,
     "fields"=>string.Join(", ",item.Columns.Select(SharedCatalog.ColumnCaption)),
     _=>null
    };
   };
   grid.RowCount=changes.Items.Count;
   ManagementLayout.AddRow(root,grid,SizeType.Percent);
   var detail=new TextBox{ReadOnly=true,Multiline=true,Height=82,ScrollBars=ScrollBars.Vertical,
    AccessibleName=Loc.T("Zmenené hodnoty"),Name="sharedCatalogChangedValues"};
   ManagementLayout.AddRow(root,detail);
   void ShowDetail(){
    detail.Clear();
    if(grid.CurrentCell==null)return;
    var row=changes.Items[grid.CurrentCell.RowIndex];
    static string Describe(TemplateInputValue value){
     if(value.Error!=null)return value.Error;
     return value.Value+(value.Kind==TextInputKind.Text?"":" ("+Loc.T(value.Kind==TextInputKind.WorksheetDate?"Dátum":"Číslo")+")");
    }
    if(row.Before==null||row.After==null){
     var catalog=row.After==null?previous:candidate;
     var entry=row.After??row.Before;
     detail.Text=string.Join(Environment.NewLine,catalog.Columns.Select((column,index)=>
      SharedCatalog.ColumnCaption(column)+" · "+Describe(entry.ValueAt(index))));
    }else detail.Text=string.Join(Environment.NewLine,row.Columns.Select(column=>SharedCatalog.ColumnCaption(column)+" · "+
     Describe(row.Before.ValueAt(previous.ColumnIndex(column)))+" → "+Describe(row.After.ValueAt(candidate.ColumnIndex(column)))));
   }
   grid.CurrentCellChanged+=delegate{ShowDetail();};
   ShowDetail();
   var apply=Btn(Loc.T(previous==null?"Uložiť katalóg":"Potvrdiť aktualizáciu katalógu"),()=>dialog.DialogResult=DialogResult.OK,HeaderIcon.Save);
   apply.Name="confirmSharedCatalogUpdate";
   apply.Enabled=!partial||changes.Changed>0;
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(apply);actions.AddAction(cancel);ManagementLayout.AddRow(root,actions);
   dialog.CancelButton=cancel;
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK;
  }

  List<string> SharedCatalogWarnings(SharedCatalog candidate,LabelSettings active){
   var warnings=new List<string>();
   void Inspect(LabelSettings template,string name){
    if(template.CatalogLink?.CatalogId!=candidate.Id)return;
    var missing=candidate.MissingColumns(template.CatalogLink);
    if(missing.Count>0)warnings.Add(string.Format(Loc.T("„{0}“ potrebuje stĺpce {1}."),name,string.Join(", ",missing)));
   }
   Inspect(active,Loc.T("Otvorený projekt"));
   using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
   foreach(string path in Directory.EnumerateFiles(workspace.TemplatesPath,"*.ean.xml")){
    WorkContext.Check();
    try{Inspect(Engine.Load(path),Path.GetFileName(path)[..^8]);}
    catch(OperationCanceledException){throw;}
    catch(Exception){}
   }
   return warnings;
  }
 }
}
