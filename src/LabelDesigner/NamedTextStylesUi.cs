using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string TextStylesTitle="Textové štýly…";
  List<NamedTextStyle> namedTextStyles=new();
  Button textStylesAction,multiTextStylesAction;

  Button TextStylesAction(string name)=>NamedEditorButton(name,TextStylesTitle,ManageNamedTextStyles,HeaderIcon.AddText);
  string TextStyleId(int index)=>elementMetadata.Find(meta=>meta.Index==index)?.TextStyleId;

  void SyncNamedTextStyleInspector(int index){
   var style=namedTextStyles.Find(item=>item.Id==TextStyleId(index));
   bool direct=style==null;
   textStylesAction.AccessibleDescription=style?.Name??Loc.T("Vlastné formátovanie");
   inspectFont.Enabled=inspectNumbers[4].Enabled=inspectAlignment.Enabled=inspectFixedFit.Enabled=inspectFitMinimum.Enabled=direct;
   inspectAutoWidth.Enabled&=direct||style.MinimumFitSize==0;
  }

  void ManageNamedTextStyles()=>ManageNamedTextStylesAt(null);
  void ManageNamedTextStylesAt(string styleId){
   CommitInspectorIfFocused();
   var selection=new List<int>(preview.Selection);
   var template=Read();
   var fields=selection.FindAll(index=>index>=0&&index<template.Texts.Count&&!Elements.Locked(template,index));
   var styles=template.NamedTextStyles;
   using var dialog=FeatureForm(TextStylesTitle,710,470);
   var root=Rows();
   dialog.Controls.Add(root);
   var list=new ListBox{IntegralHeight=false,HorizontalScrollbar=true,FormattingEnabled=true,
    Name="namedTextStyles",AccessibleName=Loc.T(TextStylesTitle)};
   list.Format+=delegate(object sender,ListControlConvertEventArgs args){
    if(args.ListItem is NamedTextStyle style)args.Value=style.Name;
   };
   ManagementLayout.AddRow(root,list,SizeType.Percent);
   var selectionInfo=Description("");
   ManagementLayout.AddRow(root,selectionInfo);
   bool changed=false;
   ScenarioFinding navigation=null;
   NamedTextStyle Selected()=>list.SelectedItem as NamedTextStyle;
   Button add=null,edit=null,remove=null,assign=null,detach=null;
   add=Btn(Loc.T("Pridať"),()=>SaveStyle(null),HeaderIcon.AddText);
   add.Name="addNamedTextStyle";
   edit=Btn(Loc.T("Upraviť"),()=>{if(Selected()!=null)SaveStyle(Selected());});
   edit.Name="editNamedTextStyle";
   remove=Btn(Loc.T("Odstrániť"),delegate{
    if(Selected() is not NamedTextStyle style)return;
    NamedTextStyle.Remove(template,style);
    changed=true;
    RefreshStyles(null);
   },HeaderIcon.Delete);
   assign=Btn(Loc.T("Priradiť k výberu"),delegate{
    if(Selected() is not NamedTextStyle style)return;
    NamedTextStyle.Assign(template,fields,style.Id);
    changed=true;
    UpdateActions();
   });
   assign.Name="assignNamedTextStyle";
   detach=Btn(Loc.T("Odpojiť štýl"),delegate{
    NamedTextStyle.Assign(template,fields,null);
    changed=true;
    UpdateActions();
   });
   detach.Name="detachNamedTextStyle";
   var check=Btn(Loc.T("Skontrolovať všetky scenáre"),delegate{
    try{
     var instant=currentTime();
     if(!RunWork(dialog,"named-text-style-scenarios","Kontrolujem scenáre…",
        ()=>InspectScenarios(template,instant),out var findings))return;
     navigation=ShowScenarioFindings(dialog,template,findings,
      changed?"Použiť štýly a prejsť v editore":"Prejsť v editore");
     if(navigation!=null)dialog.DialogResult=DialogResult.OK;
    }catch(Exception ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text);}
   },HeaderIcon.Check);
   check.Name="checkNamedStyleScenarios";
   check.Enabled=template.Scenarios.Count>0;
   var actions=new UiMessageBox.ActionRow();
   foreach(var button in new[]{add,edit,remove,assign,detach})actions.AddAction(button);
   ManagementLayout.AddRow(root,actions);
   var apply=Btn(Loc.T("Použiť"),()=>dialog.DialogResult=DialogResult.OK,HeaderIcon.Save);
   var cancel=Btn(Loc.T("Zrušiť"),()=>dialog.DialogResult=DialogResult.Cancel);
   var footer=new UiMessageBox.ActionRow();
   footer.AddAction(check);footer.AddAction(apply);footer.AddAction(cancel);
   ManagementLayout.AddRow(root,footer);
   dialog.AcceptButton=apply;dialog.CancelButton=cancel;
   list.SelectedIndexChanged+=delegate{UpdateActions();};
   list.DoubleClick+=delegate{edit.PerformClick();};
   var first=fields.Count>0?NamedTextStyle.ForField(template,fields[0]):null;
   RefreshStyles(styleId??first?.Id);
   ApplyColors(dialog);
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(changed){
    ChangeDocument(label=>{
     label.NamedTextStyles=styles;
     label.Metadata=template.Metadata;
     label.Texts=template.Texts;
    });
    preview.SelectMany(selection,true);
   }
   if(navigation!=null){
    SelectScenario(navigation.Scenario.Id);
    SelectEditorIssue(navigation.Issue);
    if(navigation.Issue.Element!=-2)FocusInspector();
    else FocusProblems();
   }

   void RefreshStyles(string id){
    list.Items.Clear();
    list.Items.AddRange(styles.ToArray());
    if(styles.Count>0)list.SelectedIndex=Math.Max(0,styles.FindIndex(style=>style.Id==id));
    UpdateActions();
   }
   void UpdateActions(){
    var style=Selected();
    add.Enabled=styles.Count<NamedTextStyle.MaximumCount;
    edit.Enabled=remove.Enabled=style!=null;
    assign.Enabled=style!=null&&fields.Exists(index=>NamedTextStyle.ForField(template,index)!=style);
    detach.Enabled=fields.Exists(index=>NamedTextStyle.ForField(template,index)!=null);
    string chosen=string.Format(Loc.T("Vybrané odomknuté texty · {0}"),fields.Count);
    selectionInfo.Text=style==null?chosen:chosen+"   ·   "+string.Format(
     Loc.T("Texty s týmto štýlom · {0}"),template.Metadata.Count(meta=>meta.TextStyleId==style.Id));
    if(style!=null){
     int ruleCount=template.Metadata.Sum(meta=>meta.TextStyleRules?.Count(rule=>rule.StyleId==style.Id)??0);
     if(ruleCount>0)selectionInfo.Text+=Environment.NewLine+string.Format(Loc.T("Pravidlá s týmto štýlom · {0}"),ruleCount);
    }
   }
   void SaveStyle(NamedTextStyle previous){
    var edited=EditNamedTextStyle(dialog,template,previous,fields.Count>0?fields[0]:-1);
    if(edited==null)return;
    if(previous==null)styles.Add(edited);
    else styles[styles.IndexOf(previous)]=edited;
    changed=true;
    RefreshStyles(edited.Id);
   }
  }

  NamedTextStyle EditNamedTextStyle(Form owner,LabelSettings template,NamedTextStyle previous,int sourceField){
   var style=previous?.Copy()??new NamedTextStyle();
   if(previous==null&&sourceField>=0){
    var text=NamedTextStyle.EffectiveText(template,sourceField);
    style.FontName=text.FontName;style.Size=text.Size;style.MinimumFitSize=text.MinimumFitSize;style.Center=text.Center;
   }
   using var dialog=FeatureForm("Textový štýl",520,485);
   var fields=FeatureStack(dialog);
   var name=Input(fields,"Názov štýlu",style.Name??"");
   name.Name="namedTextStyleName";
   name.MaxLength=80;
   var font=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="namedTextStyleFont"};
   foreach(var item in ((DataGridViewComboBoxColumn)grid.Columns[8]).Items)font.Items.Add(item);
   if(!font.Items.Contains(style.FontName))font.Items.Add(style.FontName);
   font.SelectedItem=style.FontName;
   StackField(fields,Loc.T("Font"),font);
   var size=Number(fields,"Veľkosť (pt)",(decimal)style.Size,4,144,2);
   size.Name="namedTextStyleSize";
   var alignment=new TextAlignmentChoices{Name="namedTextStyleAlignment",Centered=style.Center};
   StackField(fields,Loc.T("Zarovnanie"),alignment);
   var fit=Check(fields,"Prispôsobiť text pevnému poľu",style.MinimumFitSize>0);
   fit.Name="namedTextStyleFit";
   var minimum=Number(fields,"Minimálne písmo (pt)",style.MinimumFitSize>0?(decimal)style.MinimumFitSize:6m,4,size.Value,2);
   minimum.Name="namedTextStyleMinimum";
   minimum.Enabled=fit.Checked;
   size.ValueChanged+=delegate{minimum.Maximum=size.Value;};
   fit.CheckedChanged+=delegate{minimum.Enabled=fit.Checked;};
   AddAccept(dialog,fields,()=>{
    style.Name=name.Text.Trim();
    style.FontName=(string)font.SelectedItem;
    style.Size=(double)size.Value;
    style.Center=alignment.Centered;
    style.MinimumFitSize=fit.Checked?(double)minimum.Value:0;
    style.Validate();
    if(template.NamedTextStyles.Exists(item=>item.Id!=style.Id&&string.Equals(item.Name.Trim(),style.Name,StringComparison.OrdinalIgnoreCase)))
     throw new InvalidDataException(Loc.T("Textový štýl s týmto názvom už existuje."));
   });
   return dialog.ShowDialog(owner)==DialogResult.OK?style:null;
  }
 }
}
