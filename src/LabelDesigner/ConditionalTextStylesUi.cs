using System;
using System.Collections.Generic;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string ConditionalTextStylesTitle="Štýl podľa údajov…";
  Button conditionalTextStylesAction;
  Label projectedTextStyleLabel;
  readonly Dictionary<int,string> projectedTextStyles=new();

  bool HasConditionalTextStyle(int index)=>
   elementMetadata.Find(meta=>meta.Index==index)?.TextStyleRules?.Count>0;

  void SyncConditionalTextStyle(int index){
   conditionalTextStylesAction.Visible=index>=0;
   projectedTextStyleLabel.Visible=index>=0&&projectedTextStyles.TryGetValue(index,out _);
   projectedTextStyleLabel.Text=projectedTextStyles.TryGetValue(index,out string style)?
    string.Format(Loc.T("Použitý štýl · {0}"),style):"";
  }

  void EditConditionalTextStyles()=>EditConditionalStyleFor(preview.SelectedIndex);

  void EditConditionalStyleFor(int index){
   if(index<0||index>=grid.Rows.Count||elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked))return;
   CommitInspectorIfFocused();
   var template=Read();
   var meta=Elements.Meta(template,index);
   var rules=meta.TextStyleRules??=new();
   using var dialog=FeatureForm(ConditionalTextStylesTitle,730,490);
   var root=Rows();
   dialog.Controls.Add(root);
   var settings=Stack();
   settings.Padding=Padding.Empty;
   var basic=StyleChoice("conditionalBaseStyle",template);
   var direct=Loc.T("Vlastné formátovanie");
   basic.Items.Insert(0,direct);
   basic.SelectedItem=(object)NamedTextStyle.ForField(template,index)??direct;
   StackField(settings,Loc.T("Základný štýl"),basic);
   ManagementLayout.AddRow(root,settings);
   ManagementLayout.AddRow(root,Description(template.NamedTextStyles.Count==0?
    "Najprv pridajte pomenovaný textový štýl.":"Použije sa prvé vyhovujúce pravidlo. Inak sa použije základný štýl."));
   var list=new ListBox{IntegralHeight=false,HorizontalScrollbar=true,FormattingEnabled=true,
    Name="conditionalStyleRules",AccessibleName=Loc.T("Poradie pravidiel")};
   list.Format+=delegate(object sender,ListControlConvertEventArgs args){
    if(args.ListItem is TextStyleRule rule)args.Value=DescribeRule(template,rules.IndexOf(rule)+1,rule);
   };
   ManagementLayout.AddRow(root,list,SizeType.Percent);
   bool changed=false;
   ScenarioFinding navigation=null;
   Button add=null,edit=null,remove=null,up=null,down=null;
   add=Btn(Loc.T("Pridať"),()=>EditRule(-1));
   add.Name="addConditionalStyleRule";
   edit=Btn(Loc.T("Upraviť"),()=>{if(list.SelectedIndex>=0)EditRule(list.SelectedIndex);});
   edit.Name="editConditionalStyleRule";
   remove=Btn(Loc.T("Odstrániť"),delegate{
    int selected=list.SelectedIndex;
    if(selected<0)return;
    rules.RemoveAt(selected);
    changed=true;
    Refresh(Math.Min(selected,rules.Count-1));
   },HeaderIcon.Delete);
   up=Btn(Loc.T("Vyššie"),()=>Move(-1));
   up.Name="moveConditionalStyleUp";
   down=Btn(Loc.T("Nižšie"),()=>Move(1));
   down.Name="moveConditionalStyleDown";
   var actions=new UiMessageBox.ActionRow();
   foreach(var button in new[]{add,edit,remove,up,down})actions.AddAction(button);
   ManagementLayout.AddRow(root,actions);
   var check=Btn(Loc.T("Skontrolovať všetky scenáre"),delegate{
    try{
     var instant=currentTime();
     if(!RunWork(dialog,"conditional-style-scenarios","Kontrolujem scenáre…",
        ()=>InspectScenarios(template,instant),out var findings))return;
     navigation=ShowScenarioFindings(dialog,template,findings,
      changed?"Použiť štýly a prejsť v editore":"Prejsť v editore");
     if(navigation!=null)dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   },HeaderIcon.Check);
   check.Name="checkConditionalStyles";
   check.Enabled=template.Scenarios.Count>0;
   var apply=Btn(Loc.T("Použiť"),()=>dialog.DialogResult=DialogResult.OK,HeaderIcon.Save);
   var cancel=Btn(Loc.T("Zrušiť"),()=>dialog.DialogResult=DialogResult.Cancel);
   var footer=new UiMessageBox.ActionRow();
   footer.AddAction(check);footer.AddAction(apply);footer.AddAction(cancel);
   ManagementLayout.AddRow(root,footer);
   dialog.AcceptButton=apply;dialog.CancelButton=cancel;
   basic.SelectedIndexChanged+=delegate{
    NamedTextStyle.Assign(template,new[]{index},(basic.SelectedItem as NamedTextStyle)?.Id);
    changed=true;
   };
   list.SelectedIndexChanged+=delegate{UpdateActions();};
   list.DoubleClick+=delegate{edit.PerformClick();};
   Refresh(rules.Count==0?-1:0);
   ApplyColors(dialog);
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(changed)ChangeDocument(label=>{
    var target=Elements.Meta(label,index);
    target.TextStyleId=meta.TextStyleId;
    target.TextStyleRules=rules.Count>0?rules:null;
    label.Texts[index]=template.Texts[index];
   });
   if(navigation!=null){
    SelectScenario(navigation.Scenario.Id);
    SelectEditorIssue(navigation.Issue);
    if(navigation.Issue.Element!=-2){
     preview.SelectMany(new[]{navigation.Issue.Element},true);
     FocusInspector();
    }
    else FocusProblems();
   }

   void Refresh(int selected){
    list.Items.Clear();
    list.Items.AddRange(rules.ToArray());
    list.SelectedIndex=selected;
    UpdateActions();
   }
   void UpdateActions(){
    int selected=list.SelectedIndex;
    add.Enabled=template.NamedTextStyles.Count>0&&rules.Count<TextStyleRule.MaximumCount;
    edit.Enabled=remove.Enabled=selected>=0;
    up.Enabled=selected>0;
    down.Enabled=selected>=0&&selected<rules.Count-1;
   }
   void EditRule(int selected){
    var edited=EditConditionalStyleRule(dialog,template,selected<0?null:rules[selected]);
    if(edited==null)return;
    if(selected<0){selected=rules.Count;rules.Add(edited);}
    else rules[selected]=edited;
    changed=true;
    Refresh(selected);
   }
   void Move(int delta){
    int selected=list.SelectedIndex,target=selected+delta;
    if(selected<0||target<0||target>=rules.Count)return;
    (rules[selected],rules[target])=(rules[target],rules[selected]);
    changed=true;
    Refresh(target);
   }
  }

  static string DescribeRule(LabelSettings template,int order,TextStyleRule rule){
   var condition=rule.Condition;
   string unavailable=Loc.T("Zdroj pravidla textového štýlu už nie je dostupný.");
   string source=condition.InputId!=null?
    (template.Inputs.Find(input=>input.Id==condition.InputId) is { } input?TemplateInputCaption(input):unavailable):
    !string.IsNullOrEmpty(condition.Variable)?Loc.T("Premenná")+" · "+condition.Variable:
    QuickPrint.Available(template).Contains(condition.Field)?QuickPrint.Name(template,condition.Field):unavailable;
   string operation=condition.Mode==VisibilityMode.Filled?Loc.T("Ak je pole vyplnené"):
    Loc.T("Ak sa hodnota rovná")+" "+(condition.Value??"");
   return order+" · "+source+" · "+operation+" → "+template.NamedTextStyles.Find(item=>item.Id==rule.StyleId)?.Name;
  }

  static ModernComboBox StyleChoice(string name,LabelSettings template){
   var styles=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FormattingEnabled=true,Name=name};
   styles.Format+=delegate(object sender,ListControlConvertEventArgs args){
    if(args.ListItem is NamedTextStyle style)args.Value=style.Name;
   };
   styles.Items.AddRange(template.NamedTextStyles.ToArray());
   return styles;
  }

  TextStyleRule EditConditionalStyleRule(Form owner,LabelSettings template,TextStyleRule previous){
   using var dialog=FeatureForm("Pravidlo textového štýlu",570,430);
   var fields=FeatureStack(dialog);
   var source=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="conditionalRuleSource"};
   AddArtworkSources(source,template,true);
   StackField(fields,Loc.T("Zdroj údajov"),source);
   var before=previous?.Condition;
   for(int index=0;before!=null&&index<source.Items.Count;index++){
    var data=(ArtworkDataSource)source.Items[index];
    if(data.Field==before.Field&&data.Variable==before.Variable&&data.InputId==before.InputId){source.SelectedIndex=index;break;}
   }
   var mode=Choice(fields,"Podmienka",new[]{"Ak je pole vyplnené","Ak sa hodnota rovná"},before?.Mode==VisibilityMode.EqualsValue?1:0);
   mode.Name="conditionalRuleMode";
   var expected=Input(fields,"Porovnávaná hodnota",before?.Value??"");
   expected.Name="conditionalRuleValue";
   expected.MaxLength=4000;
   var choice=StyleChoice("conditionalRuleStyle",template);
   StackField(fields,Loc.T("Štýl pri zhode"),choice);
   choice.SelectedItem=template.NamedTextStyles.Find(style=>style.Id==previous?.StyleId);
   TextStyleRule result=null;
   AddAccept(dialog,fields,()=>{
    var data=(ArtworkDataSource)source.SelectedItem;
    var condition=new VisibilityRule{InputId=data.InputId,Variable=data.Variable,Field=data.Field,
     Mode=mode.SelectedIndex==1?VisibilityMode.EqualsValue:VisibilityMode.Filled,
     Value=mode.SelectedIndex==1?expected.Text:null};
    result=new TextStyleRule{StyleId=((NamedTextStyle)choice.SelectedItem).Id,Condition=condition};
   });
   void UpdateActions(){
    expected.Enabled=mode.SelectedIndex==1;
    ((Button)dialog.AcceptButton).Enabled=source.SelectedIndex>=0&&choice.SelectedIndex>=0;
   }
   mode.SelectedIndexChanged+=delegate{UpdateActions();};
   source.SelectedIndexChanged+=delegate{UpdateActions();};
   choice.SelectedIndexChanged+=delegate{UpdateActions();};
   UpdateActions();
   return dialog.ShowDialog(owner)==DialogResult.OK?result:null;
  }
 }
}
