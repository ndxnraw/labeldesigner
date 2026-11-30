using System;
using System.IO;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  void EditSharedCatalogLink(){
   CommitInspectorIfFocused();
   var template=Read();
   if(EditSharedCatalogLink(this,template))ChangeDocument(doc=>doc.CatalogLink=template.CatalogLink);
  }

  void ConfigureLibrarySharedCatalog(Form owner,string path)=>UpdateSavedTemplate(path,template=>EditSharedCatalogLink(owner,template));

  bool EditSharedCatalogLink(Form owner,LabelSettings template){
   var previous=template.CatalogLink;
   var library=LocalCatalogLibrary();
   if(!RunWork(owner,"list-shared-catalogs","Načítavam zdieľaný katalóg…",library.List,out var catalogs))return false;
   using var dialog=FeatureForm(SharedCatalogLinkTitle,780,500);
   var root=Rows();
   dialog.Controls.Add(root);
   var options=Stack();
   options.Padding=Padding.Empty;
   var catalog=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="sharedCatalogTemplateChoice"};
   catalog.FormattingEnabled=true;
   catalog.Format+=FormatSharedCatalog;
   catalog.Items.Add(Loc.T("Vyberte katalóg"));
   catalog.Items.AddRange(catalogs.ToArray());
   StackField(options,Loc.T("Zdieľaný katalóg"),catalog);
   ManagementLayout.AddRow(root,options);
   var status=Description("");
   ManagementLayout.AddRow(root,status);
   var grid=new DataGridView{AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,
    MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,Name="sharedCatalogTemplateMapping",
    AccessibleName=Loc.T("Mapovanie katalógu")};
   grid.Columns.Add(new DataGridViewTextBoxColumn{Name="input",HeaderText=Loc.T("Pomenovaný vstup"),ReadOnly=true});
   var columns=new DataGridViewComboBoxColumn{Name="column",HeaderText=Loc.T("Stĺpec")};
   grid.Columns.Add(columns);
   foreach(var input in template.Inputs)grid.Rows[grid.Rows.Add(TemplateInputCaption(input))].Tag=input;
   ManagementLayout.AddRow(root,grid,SizeType.Percent);

   SharedCatalogLink replacement=previous;
   var apply=Btn(Loc.T("Použiť"),delegate{
    if(!grid.EndEdit()||catalog.SelectedItem is not SharedCatalog selected)return;
    var link=new SharedCatalogLink{CatalogId=selected.Id};
    foreach(DataGridViewRow row in grid.Rows){
     int column=Column(row);
     if(column>=0)link.Bindings.Add(new SharedCatalogBinding{
      InputId=((TemplateInput)row.Tag).Id,Column=selected.Columns[column]
     });
    }
    if(link.Bindings.Count==0)return;
    try{
     if(!RunWork(dialog,"validate-shared-link","Načítavam zdieľaný katalóg…",()=>library.Load(link.CatalogId).MissingColumns(link),out var missing))return;
     if(missing.Count>0)throw new InvalidDataException(string.Format(Loc.T("V zdieľanom katalógu „{0}“ chýbajú stĺpce {1}."),
      selected.Name,string.Join(", ",missing)));
     replacement=link;
     dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   });
   apply.Name="saveSharedCatalogLink";
   var detach=Btn(Loc.T("Odpojiť katalóg"),delegate{replacement=null;dialog.DialogResult=DialogResult.OK;});
   detach.Enabled=previous!=null;
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(apply);actions.AddAction(detach);actions.AddAction(cancel);
   ManagementLayout.AddRow(root,actions);
   dialog.AcceptButton=apply;dialog.CancelButton=cancel;
   bool loadingColumns=false;
   int Column(DataGridViewRow row)=>row.Cells[1].Value==null?-2:columns.Items.IndexOf(row.Cells[1].Value)-1;
   void UpdateState(){
    if(loadingColumns)return;
    bool mapped=false,pending=false;
    foreach(DataGridViewRow row in grid.Rows){int col=Column(row);mapped|=col>=0;pending|=col< -1;}
    apply.Enabled=catalog.SelectedItem is SharedCatalog&&mapped&&!pending;
    status.Text=catalogs.Count==0?Loc.T("Najprv importujte katalóg do knižnice katalógov."):
     template.Inputs.Count==0?Loc.T("Najprv pridajte pomenovaný vstup šablóny."):
     pending?Loc.T("Priraďte chýbajúce stĺpce alebo odstráňte ich priradenie."):
     previous!=null&&catalog.SelectedIndex==0?Loc.T("Zdieľaný katalóg nie je dostupný v tomto pracovnom priestore."):"";
   }
   void Reload(){
    loadingColumns=true;
    try{
     grid.CancelEdit();
     foreach(DataGridViewRow row in grid.Rows)row.Cells[1].Value=null;
     columns.Items.Clear();
     columns.Items.Add(Loc.T("Bez mapovania"));
     var selected=catalog.SelectedItem as SharedCatalog;
     if(selected!=null)for(int i=0;i<selected.Columns.Count;i++)
      columns.Items.Add((i+1)+" · "+SharedCatalog.ColumnCaption(selected.Columns[i]));
     foreach(DataGridViewRow row in grid.Rows){
      var input=(TemplateInput)row.Tag;
      bool same=previous!=null&&selected?.Id==previous.CatalogId;
      var saved=same?previous.Bindings.Find(binding=>binding.InputId==input.Id):null;
      var key=same?saved?.Column:"name:"+input.Name.Trim();
      int column=key==null?-1:selected?.ColumnIndex(key)??-1;
      if(saved!=null&&column<0){
       row.Cells[1].ToolTipText=SharedCatalog.ColumnCaption(saved.Column);
       continue;
      }
      row.Cells[1].ToolTipText="";
      row.Cells[1].Value=columns.Items[column+1];
     }
     grid.Enabled=selected!=null;
    }finally{loadingColumns=false;}
    UpdateState();
   }
   catalog.SelectedIndexChanged+=delegate{Reload();};
   grid.CurrentCellDirtyStateChanged+=delegate{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
   grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs args){
    if(!loadingColumns&&args.ColumnIndex==1&&args.RowIndex>=0)UpdateState();
   };
   catalog.SelectedIndex=catalogs.FindIndex(item=>item.Id==previous?.CatalogId)+1;
   ApplyColors(dialog);
   if(dialog.ShowDialog(owner)!=DialogResult.OK||
      ProjectXml.Encode(previous)==ProjectXml.Encode(replacement))return false;
   template.CatalogLink=replacement;
   return true;
  }
 }
}
