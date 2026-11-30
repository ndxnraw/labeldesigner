using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  sealed partial class BatchWindow {
   Button templateRulesButton;
   bool routedReview;
   const string MixedComparisonExplanation="Porovnanie referenčných dávok je dostupné pri tlači z jednej šablóny.";
   Dictionary<(string Printer,string Name),PrinterProfile> reviewProfiles;
   bool RoutingSelected{
    get{int row=targets.IndexOf(BatchTemplateRule.Target);return row>=0&&ColumnFor(row)>=0;}
   }
   static bool SavedByHeader(string target)=>target==BatchTemplateRule.Target||target==ProductCatalog.BatchTarget;
   static (string Printer,string Name) MediaKey(string printer,string name)=>(printer?.ToUpperInvariant(),name?.ToUpperInvariant());

   (List<BatchRecord> Records,Dictionary<(string Printer,string Name),PrinterProfile> Profiles) ReadRoutedBatch(
       DataTableSource table,BatchSetup candidate,DateTime instant){
    var workspace=owner.workspace;
    if(workspace==null)throw new InvalidOperationException(Loc.T("Pracovné úložisko nie je dostupné."));
    var templates=new Dictionary<string,LabelSettings>(StringComparer.OrdinalIgnoreCase);
    var catalogs=new Dictionary<string,SharedCatalog>(StringComparer.OrdinalIgnoreCase);
    var profiles=new Dictionary<(string Printer,string Name),PrinterProfile>();
    PrinterProfileStore media=null;
    var library=owner.LocalCatalogLibrary();

    LabelSettings Load(BatchTemplateRule rule){
     if(rule.Printer!=null){
      var key=MediaKey(rule.Printer,rule.MediaProfile);
      if(!profiles.ContainsKey(key)){
       media??=new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml"));
       var profile=media.Find(rule.Printer,rule.MediaProfile)??throw new InvalidDataException(
        string.Format(Loc.T("Profil média „{0}“ na tlačiarni „{1}“ chýba."),rule.MediaProfile,rule.Printer));
       profiles.Add(key,PrinterProfileStore.ValidatedCopy(profile));
      }
     }
     if(templates.TryGetValue(rule.Template,out var template))return template;
     string path=Path.Combine(workspace.TemplatesPath,rule.Template+".ean.xml");
     using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
     if(!File.Exists(path))throw new FileNotFoundException(Loc.T("Šablóna chýba v knižnici."));
     UpdateFiles.NoReparseParents(workspace.DirectoryPath,path);
     template=Engine.Load(path);
     templates.Add(rule.Template,template);
     return template;
    }
    LabelSettings ResolveCatalog(LabelSettings template){
     string id=template.CatalogLink.CatalogId;
     if(!catalogs.TryGetValue(id,out var catalog))catalogs.Add(id,catalog=library.Load(id));
     return catalog.Resolve(template);
    }
    return (BatchProcessing.PrepareRouted(table,candidate,Load,instant,ResolveCatalog),profiles);
   }

   void EditTemplateRules(){
    try{
     var workspace=owner.workspace;
     if(workspace==null)throw new InvalidOperationException(Loc.T("Pracovné úložisko nie je dostupné."));
     List<PrinterProfile> profiles;
     var templates=new List<string>();
     using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath)){
      foreach(var path in Directory.EnumerateFiles(workspace.TemplatesPath,"*.ean.xml"))templates.Add(Path.GetFileName(path)[..^8]);
      profiles=new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Profiles;
     }
     foreach(var rule in setup.TemplateRules){
      if(!templates.Contains(rule.Template,StringComparer.OrdinalIgnoreCase))templates.Add(rule.Template);
      if(rule.Printer!=null&&!profiles.Exists(profile=>MediaKey(profile.Printer,profile.DisplayName)==MediaKey(rule.Printer,rule.MediaProfile)))
       profiles.Add(new PrinterProfile{Printer=rule.Printer,Name=rule.MediaProfile});
     }
     templates.Sort(StringComparer.CurrentCultureIgnoreCase);
     using var dialog=owner.FeatureForm("Pravidlá výberu šablóny…",900,530);
     var root=Rows();dialog.Controls.Add(root);
     ManagementLayout.AddRow(root,Description("Priraďte hodnoty zo stĺpca k šablónam. Môžete priradiť aj uložený profil média."));
     if(ActivePreset!=null)ManagementLayout.AddRow(root,Description("Ak chcete zmeniť uloženú predvoľbu, uložte do nej aktuálne mapovanie."));
     var grid=RouteGrid("batchTemplateRuleGrid",false);
     var value=new DataGridViewTextBoxColumn{Name="value",HeaderText=Loc.T("Hodnota zo stĺpca"),MaxInputLength=160};
     var template=new DataGridViewComboBoxColumn{Name="template",HeaderText=Loc.T("Šablóna")};
     template.Items.AddRange(templates.ToArray());
     var media=new DataGridViewComboBoxColumn{Name="media",HeaderText=Loc.T("Profil média")};
     media.Items.Add(Loc.T("Rozmery dokumentu"));
     for(int i=0;i<profiles.Count;i++)media.Items.Add((i+1)+" · "+profiles[i].Printer+" · "+profiles[i].DisplayName);
     grid.Columns.AddRange(value,template,media);
     foreach(var rule in setup.TemplateRules){
      int index=rule.Printer==null?-1:profiles.FindIndex(profile=>MediaKey(profile.Printer,profile.DisplayName)==MediaKey(rule.Printer,rule.MediaProfile));
      grid.Rows.Add(rule.Value,templates.Find(name=>string.Equals(name,rule.Template,StringComparison.OrdinalIgnoreCase)),media.Items[index+1]);
     }
     ManagementLayout.AddRow(root,grid,SizeType.Percent);
     var actions=new UiMessageBox.ActionRow();
     var add=owner.Btn(Loc.T("Pridať pravidlo"),delegate{
      if(templates.Count==0||grid.Rows.Count>=BatchTemplateRule.Limit)return;
      var row=grid.Rows[grid.Rows.Add("",templates[0],media.Items[0])];
      grid.CurrentCell=row.Cells[0];grid.BeginEdit(true);
     },HeaderIcon.AddText);
     add.Enabled=templates.Count>0;
     var remove=owner.Btn(Loc.T("Odstrániť"),delegate{if(grid.CurrentRow is { } row)grid.Rows.Remove(row);});
     List<BatchTemplateRule> applied=null;
     var use=owner.Btn(Loc.T("Použiť"),delegate{
      if(!grid.EndEdit())return;
      try{
       var rules=new List<BatchTemplateRule>();
       foreach(DataGridViewRow row in grid.Rows){
        int index=media.Items.IndexOf(row.Cells[2].Value)-1;
        rules.Add(new BatchTemplateRule{Value=(row.Cells[0].Value as string)?.Trim(),Template=row.Cells[1].Value as string,
         Printer=index<0?null:profiles[index].Printer,MediaProfile=index<0?null:profiles[index].DisplayName});
       }
       BatchTemplateRule.Validate(rules);
       applied=rules;
       dialog.DialogResult=DialogResult.OK;
      }catch(InvalidDataException error){UiMessageBox.Show(dialog,error.Message,dialog.Text);}
     });
     use.Name="applyBatchTemplateRules";
     var cancel=owner.Btn(Loc.T("Zrušiť"),dialog.Close);
     foreach(var button in new[]{add,remove,use,cancel})actions.AddAction(button);
     ManagementLayout.AddRow(root,actions);dialog.CancelButton=cancel;
     owner.ApplyColors(dialog);
     if(dialog.ShowDialog(window)!=DialogResult.OK)return;
     setup.TemplateRules=applied;
     Clear();UpdateMappingState();
    }catch(Exception error){owner.Error(error);}
   }

   void ShowMediaJobs(bool printing){
    var records=SelectedRecords();
    if(!owner.RunWork(window,"plan-media-jobs","Pripravujem tlačovú úlohu…",()=>BatchProcessing.PlanByMedia(records),out var jobs))return;
    using var dialog=owner.FeatureForm("Úlohy podľa média",960,535);
    var root=Rows();dialog.Controls.Add(root);
    ManagementLayout.AddRow(root,Description(printing?"Otvorte náhľad vybranej úlohy a pred tlačou skontrolujte vložené médium.":
     "Vyberte skupinu etikiet na export."));
    var list=RouteGrid("batchMediaJobs",true);
    foreach(string name in new[]{"Šablóny","Rozmery dokumentu","Profil média","Tlačiareň","Počet etikiet"})
     list.Columns[list.Columns.Add(name,Loc.T(name))].SortMode=DataGridViewColumnSortMode.NotSortable;
    foreach(var job in jobs){
     list.Rows.Add(string.Join(", ",job.Templates),$"{job.Plan.Width:0.##} × {job.Plan.Height:0.##} mm",
      job.Media.MediaProfile??Loc.T("Rozmery dokumentu"),job.Media.Printer??"–",job.Plan.Placements.Count);
    }
    ManagementLayout.AddRow(root,list,SizeType.Percent);
    void Open(){
     if(list.CurrentRow==null)return;
     var job=jobs[list.CurrentRow.Index];
     try{
      if(printing){
       reviewProfiles.TryGetValue(MediaKey(job.Media.Printer,job.Media.MediaProfile),out var profile);
       using var preview=owner.CreateJobPrintWindow(job.Media.Format,job.Plan,NavigateMediaIssue,routedMedia:true,mediaProfile:profile);
       preview.ShowDialog(dialog);
      }else owner.ExportJob(job.Plan,job.Media.Format.Dpi,null,dialog,NavigateMediaIssue);
     }catch(Exception error){owner.Error(error);}
    }
    void NavigateMediaIssue(LabelIssue issue){dialog.Close();NavigateIssue(issue);}
    var actions=new UiMessageBox.ActionRow();
    var open=owner.Btn(Loc.T(printing?"Otvoriť náhľad tlače":"Exportovať vybranú skupinu…"),Open,printing?HeaderIcon.Print:HeaderIcon.Export);
    open.Name="openBatchMediaJob";
    var close=owner.Btn(Loc.T("Zavrieť"),dialog.Close);
    actions.AddAction(open);actions.AddAction(close);ManagementLayout.AddRow(root,actions);
    list.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs args){if(args.RowIndex>=0)Open();};
    dialog.AcceptButton=open;dialog.CancelButton=close;
    owner.ApplyColors(dialog);dialog.ShowDialog(window);
   }

   static DataGridView RouteGrid(string name,bool readOnly)=>new(){
    Name=name,AccessibleName=Loc.T(readOnly?"Úlohy podľa média":"Pravidlá výberu šablóny…"),ReadOnly=readOnly,
    AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToOrderColumns=false,MultiSelect=false,
    RowHeadersVisible=false,SelectionMode=readOnly?DataGridViewSelectionMode.FullRowSelect:DataGridViewSelectionMode.CellSelect,
    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill
   };
  }
 }
}
