using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string CatalogTitle="Vložený katalóg položiek…";
  ProductCatalog productCatalog;
  SharedCatalogLink catalogLink;

  void EditProductCatalog(){
   CommitInspectorIfFocused();
   var template=Read();
   var replacement=ChooseProductCatalog(this,template);
   if(replacement!=template.Catalog)ChangeDocument(s=>s.Catalog=replacement);
  }

  void ConfigureLibraryProductCatalog(Form owner,string path){
   UpdateSavedTemplate(path,template=>{
    var replacement=ChooseProductCatalog(owner,template);
    if(replacement==template.Catalog)return false;
    template.Catalog=replacement;
    return true;
   });
  }

  ProductCatalog ChooseProductCatalog(Form owner,LabelSettings template){
   using var dialog=FeatureForm(CatalogTitle,590,310);
   var fields=FeatureStack(dialog);
   var existing=template.Catalog;
   StackAdd(fields,Description(existing==null?Loc.T("Šablóna nemá vložený katalóg položiek."):
    string.Format(Loc.T("{0} · {1} položiek"),existing.SourceName,existing.Entries.Count)));
   if(template.CatalogLink!=null)StackAdd(fields,Description("Pri tlači sa používa pripojený zdieľaný katalóg."));
   if(template.Inputs.Count==0)StackAdd(fields,Description(Loc.T("Najprv pridajte pomenovaný vstup šablóny.")));
   ProductCatalog replacement=existing;
   var import=Btn(Loc.T("Importovať katalóg z CSV/XLSX…"),delegate{
    try{
     if(!TryReadTemplateTable(dialog,template,"catalog-source",out var path,out var tables,out bool csv))return;
     var mapped=MapProductCatalog(dialog,template,tables,csv,Path.GetFileName(path));
     if(mapped==null)return;
     replacement=mapped;
     dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){Error(ex);}
   },HeaderIcon.Open);
   import.Enabled=template.Inputs.Count>0;
   StackAdd(fields,import);
   if(existing!=null){
    var detach=Btn(Loc.T("Odpojiť katalóg"),delegate{
     replacement=null;
     dialog.DialogResult=DialogResult.OK;
    });
    detach.Name="detachProductCatalog";
    StackAdd(fields,detach);
   }
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   StackAdd(fields,close);
   dialog.CancelButton=close;
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK?replacement:existing;
  }

  ProductCatalog MapProductCatalog(Form owner,LabelSettings template,List<DataTableSource> tables,bool csv,string source){
   if(tables.Count==0)throw new InvalidDataException(Loc.T("Tabuľka nemá požadované záznamy."));
   var previous=template.Catalog;
   int defaultSheet=tables.FindIndex(table=>table.Name==previous?.SheetName);
   using var window=FeatureForm("Mapovanie katalógu",830,555);
   var root=Rows();
   window.Controls.Add(root);
   var options=Stack();
   options.Padding=Padding.Empty;
   var sheet=Choice(options,"Hárok",tables.ConvertAll(table=>table.Name).ToArray(),Math.Max(0,defaultSheet));
   if(csv){sheet.Visible=false;options.GetControlFromPosition(0,0).Visible=false;}
   var header=Check(options,"Prvý riadok obsahuje názvy stĺpcov",previous?.Header??template.Batch.Header);
   ManagementLayout.AddRow(root,options);
   ManagementLayout.AddRow(root,Description(Loc.T("Vyberte stĺpec kódu a namapujte aspoň jeden vstup.")));
   var grid=new DataGridView{
    Name="catalogMapping",AccessibleName=Loc.T("Mapovanie katalógu"),Dock=DockStyle.Fill,
    AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,MultiSelect=false,
    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill
   };
   grid.Columns.Add(new DataGridViewTextBoxColumn{Name="field",HeaderText=Loc.T("Položka alebo vstup"),ReadOnly=true});
   var column=new DataGridViewComboBoxColumn{Name="column",HeaderText=Loc.T("Stĺpec")};
   grid.Columns.Add(column);
   grid.Columns.Add(new DataGridViewTextBoxColumn{Name="sample",HeaderText=Loc.T("Hodnota"),ReadOnly=true});
   grid.Rows.Add(Loc.T("Kód položky"));
   grid.Rows.Add(Loc.T("Názov položky"));
   foreach(var input in template.Inputs)grid.Rows[grid.Rows.Add(TemplateInputCaption(input))].Tag=input;
   ManagementLayout.AddRow(root,grid,SizeType.Percent);
   ProductCatalog result=null;
   bool rebuilding=false;
   DataTableSource CurrentTable()=>tables[sheet.SelectedIndex];
   int Column(int row)=>column.Items.IndexOf(grid.Rows[row].Cells[1].Value)-1;

   var save=Btn(Loc.T("Uložiť katalóg"),delegate{
    if(!grid.EndEdit())return;
    var mapping=new Dictionary<string,int>(StringComparer.Ordinal);
    for(int i=2;i<grid.Rows.Count;i++){
     int from=Column(i);
     if(from>=0)mapping.Add(((TemplateInput)grid.Rows[i].Tag).Id,from);
    }
    var table=CurrentTable();
    bool hasHeader=header.Checked;
    int code=Column(0),name=Column(1);
    if(code<0||mapping.Count==0)return;
    if(!RunWork(window,"catalog-map","Kontrolujem položky katalógu…",
       ()=>ProductCatalog.Import(table,hasHeader,code,name,mapping,template,source),out var import))return;
    if(import.Issues.Count>0){ShowCatalogIssues(window,import.Issues,csv);return;}
    result=import.Catalog;
    window.DialogResult=DialogResult.OK;
   },HeaderIcon.Save);
   save.Name="saveProductCatalog";
   var cancel=Btn(Loc.T("Zrušiť"),window.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(save);actions.AddAction(cancel);
   ManagementLayout.AddRow(root,actions);
   window.AcceptButton=save;window.CancelButton=cancel;

   void ShowSample(){
    if(rebuilding)return;
    var table=CurrentTable();
    var sample=table.Rows.Skip(header.Checked?1:0).FirstOrDefault(row=>!Array.TrueForAll(row,string.IsNullOrWhiteSpace));
    bool mapped=false;
    for(int row=0;row<grid.Rows.Count;row++){
     int index=Column(row);
     grid.Rows[row].Cells[2].Value=sample==null?"":BatchData.Value(sample,index);
     mapped|=row>=2&&index>=0;
    }
    save.Enabled=sample!=null&&Column(0)>=0&&mapped;
   }
   void ReloadColumns(){
    rebuilding=true;
    try{
     grid.CancelEdit();
     foreach(DataGridViewRow row in grid.Rows)row.Cells[1].Value=null;
     var table=CurrentTable();
     int width=0;
     foreach(var values in table.Rows)width=Math.Max(width,values.Length);
     string[] headings=new string[width];
     column.Items.Clear();
     column.Items.Add(Loc.T("Bez mapovania"));
     for(int index=0;index<width;index++){
      string heading=header.Checked?BatchData.Value(table.Rows[0],index).Trim():"";
      headings[index]=heading;
      column.Items.Add((index+1).ToString()+(heading.Length==0?"":" · "+heading));
     }
     int Match(string heading){
      if(!header.Checked||string.IsNullOrWhiteSpace(heading))return -1;
      bool Same(string h)=>string.Equals(h,heading,StringComparison.OrdinalIgnoreCase);
      int index=Array.FindIndex(headings,Same);
      return index>=0&&Array.FindLastIndex(headings,Same)==index?index:-1;
     }
     int Restore(ColumnBinding saved)=>saved==null||previous.Header!=header.Checked?-1:
      header.Checked?Match(saved.HeaderName):saved.Column<width?saved.Column:-1;
     for(int row=0;row<grid.Rows.Count;row++){
      var input=grid.Rows[row].Tag as TemplateInput;
      var old=row==0?previous?.CodeColumn:row==1?previous?.NameColumn:previous?.Bindings.Find(b=>b.Target==input.Id);
      int index=Restore(old);
      if(index<0&&input!=null)index=Match(input.Name);
      grid.Rows[row].Cells[1].Value=column.Items[index+1];
     }
    }finally{rebuilding=false;}
    ShowSample();
   }
   grid.CurrentCellDirtyStateChanged+=delegate{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
   grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs args){if(args.RowIndex>=0&&args.ColumnIndex==1)ShowSample();};
   sheet.SelectedIndexChanged+=delegate{ReloadColumns();};
   header.CheckedChanged+=delegate{ReloadColumns();};
   ReloadColumns();
   ApplyColors(window);
   return window.ShowDialog(owner)==DialogResult.OK?result:null;
  }

  void ShowCatalogIssues(Form owner,List<BatchInputIssue> findings,bool csv){
   using var dialog=FeatureForm("Chyby katalógu",760,450);
   var root=Rows();
   dialog.Controls.Add(root);
   var grid=new DataGridView{
    Name="catalogImportIssues",AccessibleName=Loc.T("Chyby katalógu"),Dock=DockStyle.Fill,ReadOnly=true,
    AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,VirtualMode=true,
    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill
   };
   grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T(csv?"Riadok CSV":"Riadok"),FillWeight=18});
   grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("Stĺpec"),FillWeight=15});
   grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("Chyba"),FillWeight=67});
   grid.CellValueNeeded+=delegate(object sender,DataGridViewCellValueEventArgs args){
    var issue=findings[args.RowIndex];
    args.Value=args.ColumnIndex switch{0=>issue.Row,1=>issue.Column+1,_=>issue.Message};
   };
   grid.RowCount=findings.Count;
   ManagementLayout.AddRow(root,grid,SizeType.Percent);
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(close);
   ManagementLayout.AddRow(root,actions);
   dialog.AcceptButton=close;
   dialog.CancelButton=close;
   ApplyColors(dialog);
   dialog.ShowDialog(owner);
  }

  void AddProductCatalogPicker(TableLayoutPanel fields,Form owner,LabelSettings template,Dictionary<string,TextBox> editors,
      Dictionary<string,TemplateInputValue> samples,Action selectionChanged){
   var catalog=template.Catalog;
   if(catalog==null||!catalog.Bindings.Exists(binding=>template.Inputs.Exists(input=>input.Id==binding.Target)))return;
   var selected=Description("");
   selected.Name="selectedCatalogItem";
   selected.Visible=false;
   var choose=Btn(Loc.T("Vybrať položku z katalógu…"),delegate{
    var item=ChooseCatalogItem(owner,catalog);
    if(item==null)return;
    samples.Clear();
    foreach(var value in catalog.ValuesFor(item)){
     if(!editors.TryGetValue(value.Key,out var editor))continue;
     samples.Add(value.Key,value.Value);
     editor.Text=value.Value.Value;
    }
    selected.Text=item.ToString();
    selected.Visible=true;
    selectionChanged();
   },HeaderIcon.Table);
   choose.Name="quickPrintCatalog";
   StackAdd(fields,choose);
   StackAdd(fields,selected);
  }

  ProductCatalogEntry ChooseCatalogItem(Form owner,ProductCatalog catalog)=>BrowseCatalogItems(owner,catalog,null,out _);

  ProductCatalogEntry BrowseCatalogItems(Form owner,ProductCatalog catalog,List<SharedCatalog> shared,out SharedCatalog chosenCatalog){
   using var dialog=FeatureForm(shared==null?"Vybrať položku z katalógu…":CatalogQuickPrintTitle,680,505);
   var root=Rows();
   dialog.Controls.Add(root);
   var inputs=Stack();
   inputs.Padding=Padding.Empty;
   ModernComboBox catalogs=null;
   if(shared!=null){
    catalogs=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="quickPrintSharedCatalog",FormattingEnabled=true};
    catalogs.Format+=FormatSharedCatalog;
    catalogs.Items.AddRange(shared.ToArray());
    catalogs.SelectedIndex=0;
    StackField(inputs,Loc.T("Zdieľaný katalóg"),catalogs);
   }
   var search=Input(inputs,"Hľadať podľa kódu alebo názvu","");
   search.Name="catalogSearch";
   search.MaxLength=4000;
   ManagementLayout.AddRow(root,inputs);
   var found=Description("");
   ManagementLayout.AddRow(root,found);
   var items=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true,
    Name="catalogSearchResults",AccessibleName=Loc.T("Položky katalógu")};
   ManagementLayout.AddRow(root,items,SizeType.Percent);
   ProductCatalogEntry choice=null;
   var use=Btn(Loc.T(shared==null?"Použiť položku":"Pokračovať"),delegate{
    if(items.SelectedItem is ProductCatalogEntry selected){
     choice=selected;
     dialog.DialogResult=DialogResult.OK;
    }
   });
   use.Name="useCatalogItem";
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(use);actions.AddAction(cancel);
   ManagementLayout.AddRow(root,actions);
   dialog.AcceptButton=use;
   dialog.CancelButton=cancel;
   void Search(){
    const int limit=100;
    var matches=catalog!=null?catalog.Find(search.Text,limit+1):((SharedCatalog)catalogs.SelectedItem).Find(search.Text,limit+1);
    bool truncated=matches.Count>limit;
    if(truncated)matches.RemoveAt(limit);
    items.BeginUpdate();
    try{
     items.Items.Clear();
     items.Items.AddRange(matches.ToArray());
     if(matches.Count==1||matches.Count>1&&string.Equals(matches[0].Code,search.Text.Trim(),StringComparison.OrdinalIgnoreCase))
      items.SelectedIndex=0;
    }finally{items.EndUpdate();}
    found.Text=matches.Count==0?Loc.T("Žiadna zodpovedajúca položka."):
     truncated?Loc.T("Zobrazuje sa prvých 100 výsledkov. Spresnite vyhľadávanie."):"";
    use.Enabled=items.SelectedIndex>=0;
   }
   search.TextChanged+=delegate{Search();};
   if(catalogs!=null)catalogs.SelectedIndexChanged+=delegate{Search();};
   search.KeyDown+=delegate(object sender,KeyEventArgs args){
    if(args.KeyCode==Keys.Down&&items.Items.Count>0){
     if(items.SelectedIndex<0)items.SelectedIndex=0;
     items.Focus();args.SuppressKeyPress=true;
    }
   };
   items.SelectedIndexChanged+=delegate{use.Enabled=items.SelectedIndex>=0;};
   items.MouseDoubleClick+=delegate(object sender,MouseEventArgs args){if(items.IndexFromPoint(args.Location)>=0)use.PerformClick();};
   dialog.Shown+=delegate{search.Focus();};
   Search();
   ApplyColors(dialog);
   bool accepted=dialog.ShowDialog(owner)==DialogResult.OK;
   chosenCatalog=accepted?catalogs?.SelectedItem as SharedCatalog:null;
   return accepted?choice:null;
  }
 }
}
