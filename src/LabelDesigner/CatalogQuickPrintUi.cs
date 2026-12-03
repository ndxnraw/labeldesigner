using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string CatalogQuickPrintTitle="Tlač z katalógu…";
  const string CatalogPrintRulesTitle="Pravidlá tlače z katalógu…";

  sealed record CatalogQuickPrintJob(string CatalogName,string TemplateName,LabelSettings Template,ProductCatalogEntry Item,
   Dictionary<string,TemplateInputValue> Values,PrinterProfile Profile);

  sealed record CatalogPresetSource(string Template,string Name,string Heading){
   public override string ToString()=>Template+" · "+Name;
  }

  void ShowCatalogQuickPrint(){
   var job=SelectCatalogPrintJob(this);
   if(job!=null)RunQuickPrint(this,job.Template,job);
  }

  CatalogQuickPrintJob SelectCatalogPrintJob(Form owner){
   var library=LocalCatalogLibrary();
   if(!RunWork(owner,"list-catalogs-for-print","Načítavam zdieľaný katalóg…",library.List,out var catalogs))return null;
   if(catalogs.Count==0){
    UiMessageBox.Show(owner,Loc.T("Najprv importujte katalóg do knižnice katalógov."),Loc.T(CatalogQuickPrintTitle));
    return null;
   }
   var item=BrowseCatalogItems(owner,null,catalogs,out var catalog);
   if(item==null)return null;
   if(!RunWork(owner,"prepare-catalog-print","Pripravujem náhľad…",()=>ResolveCatalogPrint(catalog,item),out var prepared))return null;
   var job=prepared.Job;
   if(job==null){
    var selected=ChooseCatalogPrintTemplate(owner,catalog,prepared.Problem);
    if(selected==null)return null;
    if(!RunWork(owner,"prepare-selected-catalog-template","Pripravujem náhľad…",
       ()=>PrepareSelectedCatalogPrint(catalog,item,selected),out job))return null;
   }
   return job;
  }

  (CatalogQuickPrintJob Job,string Problem) ResolveCatalogPrint(SharedCatalog catalog,ProductCatalogEntry item){
   using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
   LocalCatalogLibrary().EnsureCurrent(catalog);
   var rules=catalog.PrintRules;
   if(rules==null)return (null,Loc.T("Pre tento katalóg nie sú nastavené pravidlá výberu šablóny."));
   try{
    var source=LoadLibraryTemplate(rules.SourceTemplate);
    var preset=source.Batch.Presets.Find(candidate=>string.Equals(candidate.Name,rules.PresetName,StringComparison.OrdinalIgnoreCase));
    var rule=rules.SelectRule(catalog,item,preset);
    if(rule==null)return (null,Loc.T("Položka nemá zodpovedajúce pravidlo tlače."));
    var template=string.Equals(rule.Template,rules.SourceTemplate,StringComparison.OrdinalIgnoreCase)?source:LoadLibraryTemplate(rule.Template);
    var profile=rule.Printer==null?null:new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).FindRuleMedia(rule);
    return (PrepareCatalogPrint(catalog,item,rule.Template,template,profile),null);
   }catch(OperationCanceledException){throw;}
   catch(Exception error){return (null,error.Message);}
  }

  CatalogQuickPrintJob PrepareSelectedCatalogPrint(SharedCatalog catalog,ProductCatalogEntry item,string name){
   using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
   LocalCatalogLibrary().EnsureCurrent(catalog);
   return PrepareCatalogPrint(catalog,item,name,LoadLibraryTemplate(name),null);
  }

  static CatalogQuickPrintJob PrepareCatalogPrint(SharedCatalog catalog,ProductCatalogEntry item,string name,LabelSettings template,PrinterProfile profile){
   var values=catalog.InputValues(template,item);
   OutputPlan.ValidateLayout(template);
   var jobTemplate=template.WithoutCatalog();
   jobTemplate.Batch=new BatchSetup();
   return new CatalogQuickPrintJob(catalog.Name,name,jobTemplate,item,values,profile);
  }

  string ChooseCatalogPrintTemplate(Form owner,SharedCatalog catalog,string problem){
   if(!RunWork(owner,"list-catalog-print-templates","Načítavam šablóny…",
      ()=>CatalogTemplates().Where(item=>CanPrintCatalogTemplate(catalog,item.Template)).Select(item=>item.Name).ToList(),out var choices))return null;
   if(choices.Count==0){
    UiMessageBox.Show(owner,problem+Environment.NewLine+Loc.T("Pripojte ku katalógu šablónu s platným rozložením a mapovaním."),Loc.T(CatalogQuickPrintTitle));
    return null;
   }
   using var dialog=FeatureForm("Výber šablóny na tlač",630,325);
   var fields=FeatureStack(dialog);
   var heading=Description(problem+Environment.NewLine+Loc.T("Vyberte šablónu na tlač tejto položky."));
   heading.MaximumSize=new Size(500,0);
   StackAdd(fields,heading);
   var templates=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="catalogPrintManualTemplate"};
   templates.Items.AddRange(choices.ToArray());
   StackField(fields,Loc.T("Šablóna"),templates);
   var use=Btn(Loc.T("Pokračovať"),()=>dialog.DialogResult=DialogResult.OK);
   use.Enabled=false;
   use.Name="confirmCatalogPrintTemplate";
   templates.SelectedIndexChanged+=delegate{use.Enabled=templates.SelectedIndex>=0;};
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(use);actions.AddAction(cancel);StackAdd(fields,actions);
   dialog.AcceptButton=use;dialog.CancelButton=cancel;
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK?templates.SelectedItem as string:null;
  }

  static bool CanPrintCatalogTemplate(SharedCatalog catalog,LabelSettings template){
   if(template.CatalogLink?.CatalogId!=catalog.Id||catalog.MissingColumns(template.CatalogLink).Count!=0)return false;
   try{OutputPlan.ValidateLayout(template);return true;}
   catch(InvalidDataException){return false;}
  }

  IEnumerable<(string Name,LabelSettings Template)> CatalogTemplates(){
   var paths=Directory.GetFiles(workspace.TemplatesPath,"*.ean.xml");
   Array.Sort(paths,StringComparer.CurrentCultureIgnoreCase);
   foreach(string path in paths){
    WorkContext.Check();
    string name=Path.GetFileName(path)[..^8];
    LabelSettings template;
    try{template=LoadLibraryTemplate(name);}
    catch(OperationCanceledException){throw;}
    catch(Exception){continue;}
    yield return (name,template);
   }
  }

  bool ChooseCatalogPrintRules(Form owner,SharedCatalog catalog,out CatalogPrintRules result){
   result=null;
   var existing=catalog.PrintRules;
   if(!RunWork(owner,"list-catalog-print-rules","Načítavam šablóny…",()=>CatalogTemplates().SelectMany(item=>
      item.Template.Batch.Presets.Where(preset=>preset.TemplateRules.Count>0).Select(preset=>new CatalogPresetSource(item.Name,preset.Name,
       preset.Bindings.Find(binding=>binding.Target==BatchTemplateRule.Target)?.HeaderName))).ToList(),
      out var choices))return false;
   using var dialog=FeatureForm(CatalogPrintRulesTitle,705,425);
   var fields=FeatureStack(dialog);
   var explanation=Description(choices.Count==0?"Uložte do knižnice šablónu s predvoľbou, ktorá obsahuje pravidlá výberu šablóny.":
    "Vyberte predvoľbu dávky a stĺpec katalógu, podľa ktorého sa vyberie šablóna a médium.");
   explanation.MaximumSize=new Size(560,0);
   StackAdd(fields,explanation);
   var presets=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="catalogPrintPreset"};
   presets.Items.AddRange(choices.ToArray());
   StackField(fields,Loc.T("Predvoľba dávky"),presets);
   var columns=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="catalogPrintRuleColumn"};
   for(int i=0;i<catalog.Columns.Count;i++)columns.Items.Add((i+1)+" · "+SharedCatalog.ColumnCaption(catalog.Columns[i]));
   StackField(fields,Loc.T("Stĺpec výberu šablóny"),columns);
   CatalogPrintRules selected=null;
   var apply=Btn(Loc.T("Použiť"),delegate{
    if(presets.SelectedItem is not CatalogPresetSource preset||columns.SelectedIndex<0)return;
    selected=new CatalogPrintRules{SourceTemplate=preset.Template,PresetName=preset.Name,Column=catalog.Columns[columns.SelectedIndex]};
    dialog.DialogResult=DialogResult.OK;
   },HeaderIcon.Save);
   apply.Name="saveCatalogPrintRules";
   var detach=Btn(Loc.T("Odpojiť pravidlá"),()=>dialog.DialogResult=DialogResult.OK);
   detach.Enabled=existing!=null;
   var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   foreach(var button in new[]{apply,detach,cancel})actions.AddAction(button);
   StackAdd(fields,actions);
   dialog.AcceptButton=apply;dialog.CancelButton=cancel;
   void Update()=>apply.Enabled=presets.SelectedIndex>=0&&columns.SelectedIndex>=0;
   presets.SelectedIndexChanged+=delegate{
    var heading=(presets.SelectedItem as CatalogPresetSource)?.Heading;
    columns.SelectedIndex=heading==null?-1:catalog.ColumnIndex("name:"+heading);
    Update();
   };
   columns.SelectedIndexChanged+=delegate{Update();};
   if(existing!=null){
    presets.SelectedIndex=choices.FindIndex(candidate=>string.Equals(candidate.Template,existing.SourceTemplate,StringComparison.OrdinalIgnoreCase)&&
      string.Equals(candidate.Name,existing.PresetName,StringComparison.OrdinalIgnoreCase));
    columns.SelectedIndex=catalog.ColumnIndex(existing.Column);
   }else if(choices.Count==1)presets.SelectedIndex=0;
   Update();
   ApplyColors(dialog);
   if(dialog.ShowDialog(owner)!=DialogResult.OK)return false;
   result=selected;
   return true;
  }
 }
}
