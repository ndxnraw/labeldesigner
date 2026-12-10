using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string FontPortabilityTitle="Kontrola písiem…";
  sealed record FontUsageTarget(int Element,string StyleId,string Caption){public override string ToString()=>Caption;}
  sealed record FontFinding(LabelScenario Scenario,LabelIssue Issue){
   public override string ToString()=>(Scenario?.Name??Loc.T("Bežný náhľad"))+" · "+
    (Issue.Element>=0?string.Format(Loc.T("Text {0}"),Issue.Element+1)+" · ":"")+Issue.Message;
  }

  void ManageLabelFonts(){
   CommitInspectorIfFocused();
   var template=Read().WithoutEditorReference().WithoutCatalog();
   var inventory=FontPortability.Inventory(template);
   var fonts=FontPortability.InstalledFonts();
   Dictionary<string,string> approved=null;
   FontUsageTarget destination=null;
   FontFinding finding=null;
   using var window=FeatureForm(FontPortabilityTitle,840,545);
   window.Name="labelFontPortability";
   window.MinimumSize=new Size(570,400);
   var root=Rows();window.Controls.Add(root);
   var summary=Description(string.Format(Loc.T("Chýbajúce písma: {0} · Použité písma: {1}"),
    inventory.Count(item=>!item.Available),inventory.Count));
   ManagementLayout.AddRow(root,summary);
   var grid=new DataGridView{
    Name="labelFontMappings",AccessibleName=Loc.T(FontPortabilityTitle),AllowUserToAddRows=false,AllowUserToDeleteRows=false,
    RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,MultiSelect=false,
    SelectionMode=DataGridViewSelectionMode.FullRowSelect,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize
   };
   foreach(string title in new[]{"Font","Stav"})grid.Columns.Add(new DataGridViewTextBoxColumn{
    HeaderText=Loc.T(title),ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable
   });
   var replacement=new DataGridViewComboBoxColumn{Name="replacement",HeaderText=Loc.T("Náhradné písmo"),
    FlatStyle=FlatStyle.Flat,SortMode=DataGridViewColumnSortMode.NotSortable};
   replacement.Items.Add("");
   foreach(string font in fonts)replacement.Items.Add(font);
   grid.Columns.Add(replacement);
   foreach(var use in inventory)grid.Rows.Add(use.Name,Loc.T(use.Available?"Dostupné":"Písmo chýba"),"");
   ManagementLayout.AddRow(root,grid,SizeType.Percent);
   ManagementLayout.AddRow(root,Description("Použitie vybraného písma"));
   var uses=new ListBox{Name="labelFontUses",AccessibleName=Loc.T("Použitie vybraného písma"),
    IntegralHeight=false,HorizontalScrollbar=true,Height=96};
   ManagementLayout.AddRow(root,uses);
   var footer=new UiMessageBox.ActionRow();ManagementLayout.AddRow(root,footer);
   var go=Btn(Loc.T("Prejsť v editore"),()=>{
    if(uses.SelectedItem is not FontUsageTarget use)return;
    destination=use;window.DialogResult=DialogResult.OK;
   });
   var review=Btn(Loc.T("Náhľad a kontrola scenárov…"),Inspect,HeaderIcon.Visibility);
   review.Name="reviewFontMappings";
   var close=Btn(Loc.T("Zavrieť"),()=>window.DialogResult=DialogResult.Cancel);
   footer.AddAction(go);footer.AddAction(review);footer.AddAction(close);
   window.CancelButton=close;
   grid.CurrentCellChanged+=delegate{ShowUses();};
   uses.SelectedIndexChanged+=delegate{go.Enabled=uses.SelectedIndex>=0;};
   uses.DoubleClick+=delegate{go.PerformClick();};
   ShowUses();
   ApplyColors(window);
   if(window.ShowDialog(this)!=DialogResult.OK)return;
   if(approved!=null)ChangeDocument(label=>FontPortability.Replace(label,approved));
   if(destination?.StyleId is string styleId)ManageNamedTextStylesAt(styleId);
   else if(destination is { } field)NavigateOutputIssue(new LabelIssue{Element=field.Element});
   else if(finding!=null){
    SelectScenario(finding.Scenario?.Id);
    SelectEditorIssue(finding.Issue);
    if(finding.Issue.Element>=0)FocusInspector();else FocusProblems();
   }

   void ShowUses(){
    uses.Items.Clear();
    int row=grid.CurrentCell?.RowIndex??-1;
    if(row>=0&&row<inventory.Count){
     var use=inventory[row];
     foreach(int element in use.Elements)uses.Items.Add(new FontUsageTarget(element,null,QuickPrint.Name(template,element)));
     foreach(string id in use.StyleIds){
      var style=template.NamedTextStyles.Find(item=>item.Id==id);
      uses.Items.Add(new FontUsageTarget(-2,id,Loc.T("Textový štýl")+" · "+style.Name));
     }
    }
    if(uses.Items.Count>0)uses.SelectedIndex=0;
    go.Enabled=uses.SelectedIndex>=0;
   }

   void Inspect(){
    if(!grid.EndEdit())return;
    try{
     var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
     for(int row=0;row<grid.Rows.Count;row++){
      string name=inventory[row].Name;
      if(grid.Rows[row].Cells["replacement"].Value is string { Length:>0 } substitute&&
         !string.Equals(name,substitute,StringComparison.OrdinalIgnoreCase))map.Add(name,substitute);
     }
     var before=ProjectEditorLayout(template);
     var after=ProjectXml.Clone(before);
     FontPortability.Replace(after,map);
     var instant=currentTime();
     if(!RunWork(window,"template-fonts","Kontrolujem scenáre…",()=>InspectFontScenarios(before,after,instant),out var problems))return;
     var result=ShowFontReview(window,before,after,instant,problems,map.Count>0);
     if(result.Apply)approved=map;
     finding=result.Finding;
     if(approved!=null||finding!=null)window.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(window,ex.Message,window.Text);}
   }
  }

  static QuickPrintDraft PrepareFontSample(LabelSettings label,LabelScenario scenario,DateTime instant)=>
   scenario==null?QuickPrint.PrepareEditor(label,instant):QuickPrint.PrepareScenario(label,scenario,instant);

  static List<FontFinding> InspectFontScenarios(LabelSettings before,LabelSettings after,DateTime instant){
   var results=new List<FontFinding>();
   var scenarios=new List<LabelScenario>{null};scenarios.AddRange(before.Scenarios);
   for(int index=0;index<scenarios.Count;index++){
    WorkContext.Report("Kontrolujem scenáre…",index,scenarios.Count);
    var scenario=scenarios[index];
    try{
     var original=PrepareFontSample(before,scenario,instant);
     var proposed=PrepareFontSample(after,scenario,instant);
     foreach(var issue in FontPortability.InspectPrepared(proposed.Label,original.Label))results.Add(new FontFinding(scenario,issue));
     foreach(var issue in proposed.SourceIssues().Where(issue=>issue.Blocking))results.Add(new FontFinding(scenario,issue));
    }catch(OperationCanceledException){throw;}
    catch(Exception ex){results.Add(new FontFinding(scenario,new LabelIssue{Message=ex.Message,Blocking=true}));}
   }
   return results;
  }

  (bool Apply,FontFinding Finding) ShowFontReview(Form owner,LabelSettings before,LabelSettings after,DateTime instant,
      List<FontFinding> problems,bool canApply){
   using var window=FeatureForm("Náhľad náhrady písma",970,650);
   window.Name="fontReplacementReview";
   window.MinimumSize=new Size(620,450);
   var root=Rows();window.Controls.Add(root);
   var scenario=new ModernComboBox{Name="fontReviewScenario",DropDownStyle=ComboBoxStyle.DropDownList};
   scenario.Items.Add(Loc.T("Bežný náhľad"));scenario.Items.AddRange(before.Scenarios.ToArray());
   scenario.SelectedIndex=before.Scenarios.FindIndex(item=>item.Id==activeScenarioId)+1;
   StackField(root,Loc.T("Scenár náhľadu"),scenario);
   var views=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
   views.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));views.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   ManagementLayout.AddRow(root,views,SizeType.Percent);
   var left=Pane(0,"Pôvodná etiketa","fontReviewBefore");
   var right=Pane(1,"Po náhrade písma","fontReviewAfter");
   var status=Description(problems.Count==0?"Bez problémov":"Zistené problémy pri kontrole písiem");
   ManagementLayout.AddRow(root,status);
   var list=new ListBox{Name="fontReviewIssues",AccessibleName=status.Text,IntegralHeight=false,Height=102,HorizontalScrollbar=true};
   list.Items.AddRange(problems.ToArray());ManagementLayout.AddRow(root,list);
   FontFinding destination=null;
   var go=Btn(Loc.T("Prejsť v editore"),()=>{
    if(list.SelectedItem is not FontFinding item)return;
    destination=item;window.DialogResult=DialogResult.Retry;
   });
   go.Enabled=false;
   var apply=Btn(Loc.T("Použiť náhrady"),()=>window.DialogResult=DialogResult.OK,HeaderIcon.Save);
   apply.Name="applyFontMappings";apply.Enabled=false;apply.Visible=canApply;
   var close=Btn(Loc.T("Zavrieť"),()=>window.DialogResult=DialogResult.Cancel);
   var footer=new UiMessageBox.ActionRow();footer.AddAction(go);footer.AddAction(apply);footer.AddAction(close);
   ManagementLayout.AddRow(root,footer);window.CancelButton=close;
   scenario.SelectedIndexChanged+=delegate{RefreshViews();};
   list.SelectedIndexChanged+=delegate{
    var item=list.SelectedItem as FontFinding;
    go.Enabled=item!=null;
    left.FocusedElement=right.FocusedElement=item?.Issue.Element??-2;
    if(item!=null)scenario.SelectedIndex=before.Scenarios.FindIndex(sample=>sample.Id==item.Scenario?.Id)+1;
    left.Invalidate();right.Invalidate();
   };
   list.DoubleClick+=delegate{go.PerformClick();};
   window.Shown+=delegate{RefreshViews();};
   try{
    ApplyColors(window);
    var result=window.ShowDialog(owner);
    return (result==DialogResult.OK,result==DialogResult.Retry?destination:null);
   }finally{left.Scene?.Dispose();right.Scene?.Dispose();}

   ArtworkComparisonCanvas Pane(int column,string caption,string name){
    var rows=Rows();rows.Padding=new Padding(5,0,5,0);views.Controls.Add(rows,column,0);
    ManagementLayout.AddRow(rows,Description(caption));
    var canvas=new ArtworkComparisonCanvas{Name=name,AccessibleName=Loc.T(caption)};
    canvas.ComparisonSize=new SizeF((float)before.Width,(float)before.Height);
    ManagementLayout.AddRow(rows,canvas,SizeType.Percent);
    return canvas;
   }
   void RefreshViews(){
    var sample=scenario.SelectedItem as LabelScenario;
    apply.Enabled=false;
    left.Scene?.Dispose();right.Scene?.Dispose();left.Scene=right.Scene=null;
    left.Invalidate();right.Invalidate();
    try{
     if(!RunWork(window,"font-sample","Pripravujem náhľad…",()=>{
      var first=PrepareFontSample(before,sample,instant);
      var second=PrepareFontSample(after,sample,instant);
      var original=PreviewValidation.Build(first.Label,first.Issues);
      try{return (First:first.Label,Original:original,Second:second.Label,Replacement:PreviewValidation.Build(second.Label,second.Issues));}
      catch{original.Dispose();throw;}
     },out var art))return;
     left.Geometry=art.First;left.Scene=art.Original;right.Geometry=art.Second;right.Scene=art.Replacement;
     left.Invalidate();right.Invalidate();apply.Enabled=canApply;
    }catch(Exception ex){UiMessageBox.Show(window,ex.Message,window.Text);}
   }
  }
 }
}
