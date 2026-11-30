using System;
using System.Windows.Forms;
using System.Xml;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string InputBindingTitle="Prepojenie na vstup…";
  Button codeInputBinding,elementInputBinding;

  NamedInputBinding SelectedInputBinding(int index)=>elementMetadata.Find(meta=>meta.Index==index)?.InputBinding;

  bool OffersInputBinding(int index){
   if(SelectedInputBinding(index)!=null)return true;
   if(preview.Settings==null||!NamedInputBinding.Supports(preview.Settings,index)||
      elementMetadata.Exists(meta=>meta.Index==index&&meta.Calculation!=null))return false;
   return index>=0?templateInputs.Count>0:templateInputs.Exists(input=>input.Kind==TemplateInputKind.Text);
  }

  void SyncNamedInputBinding(int index){
   if(codeInputBinding==null||elementInputBinding==null)return;
   var binding=SelectedInputBinding(index);
   var input=binding==null?null:templateInputs.Find(candidate=>candidate.Id==binding.InputId);
   codeInputBinding.Visible=index==-1&&OffersInputBinding(index);
   elementInputBinding.Visible=index!=-1&&OffersInputBinding(index);
   var button=index==-1?codeInputBinding:elementInputBinding;
   button.AccessibleDescription=binding==null?null:input?.Name??Loc.T("Pomenovaný vstup už nie je dostupný.");
   if(textDataFormat!=null)textDataFormat.Enabled=input?.Kind!=TemplateInputKind.Text;
   ean.ReadOnly=SelectedInputBinding(-1)!=null;
  }

  void EditNamedInputBinding(){
   if(preview.Selection.Count==1)EditNamedInputBindingFor(preview.SelectedIndex);
  }

  void EditNamedInputBindingFor(int index){
   if(!OffersInputBinding(index)||elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked))return;
   try{
    CommitInspectorIfFocused();
    var template=Read();
    var previous=NamedInputBinding.ForField(template,index);
    var updated=ChooseNamedInputBinding(template,index,previous);
    if(!updated.Accepted)return;
    if(previous?.InputId==updated.Binding?.InputId&&previous?.ApplicationIdentifier==updated.Binding?.ApplicationIdentifier&&
       (previous?.Prefix??"")==(updated.Binding?.Prefix??"")&&(previous?.Suffix??"")==(updated.Binding?.Suffix??""))return;
    ChangeDocument(label=>Elements.Meta(label,index).InputBinding=updated.Binding);
   }catch(Exception ex){Error(ex);}
  }

  (bool Accepted,NamedInputBinding Binding) ChooseNamedInputBinding(LabelSettings template,int index,NamedInputBinding previous){
   var dialog=CreateFieldSettingsDialog(InputBindingTitle);
   using var window=dialog.Window;
   using var refreshTimer=new Timer{Interval=160};
   bool text=index>=0;
   bool supported=NamedInputBinding.Supports(template,index);
   bool gs1=supported&&QuickPrint.UsesAiLines(template,index);
   var source=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="namedInputBindingSource"};
   source.Items.Add(new InputBindingSource(null,Loc.T("Bez prepojenia"),true));
   foreach(var input in template.Inputs){
    bool compatible=supported&&(text||input.Kind==TemplateInputKind.Text);
    if(compatible||input.Id==previous?.InputId)
     source.Items.Add(new InputBindingSource(input.Id,TemplateInputCaption(input),compatible));
   }
   int selected=0;
   if(previous!=null){
    for(int i=1;i<source.Items.Count;i++)
     if(source.Items[i] is InputBindingSource option&&option.Id==previous.InputId){selected=i;break;}
    if(selected==0)
     selected=source.Items.Add(new InputBindingSource(previous.InputId,Loc.T("Pomenovaný vstup už nie je dostupný."),false));
   }
   source.SelectedIndex=selected;
   StackField(dialog.Fields,Loc.T("Zdroj údajov"),source);

   var options=Stack();options.Padding=Padding.Empty;StackAdd(dialog.Fields,options);
   TextBox prefix=null,suffix=null;
   if(text){
    prefix=Input(options,"Text pred hodnotou",previous?.Prefix);
    suffix=Input(options,"Text za hodnotou",previous?.Suffix);
    prefix.Name="namedInputBindingPrefix";suffix.Name="namedInputBindingSuffix";
    foreach(var affix in new[]{prefix,suffix}){
     affix.MaxLength=4000;affix.Multiline=true;affix.AcceptsReturn=true;affix.Height=52;
     affix.ScrollBars=ScrollBars.Vertical;
    }
   }
   ModernComboBox identifier=null;
   if(gs1){
    identifier=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="namedInputBindingAi"};
    var values=index==-1?template.ApplicationIdentifiers:template.Symbols[-3-index].Code.ApplicationIdentifiers;
    int selectedAi=-1;
    foreach(var value in values){
     if(value?.AI==null)continue;
     string caption="("+value.AI+")";
     var known=Gs1.Catalog.Find(definition=>definition.Code==value.AI);
     if(known!=null)caption=known.ToString();
     int item=identifier.Items.Add(new InputBindingIdentifier(value.AI,caption,known!=null));
     if(value.AI==previous?.ApplicationIdentifier)selectedAi=item;
    }
    if(selectedAi<0&&previous?.ApplicationIdentifier is { } missing)
     selectedAi=identifier.Items.Add(new InputBindingIdentifier(missing,"("+missing+") · "+Loc.T("Chýbajúci alebo neplatný identifikátor."),false));
    identifier.SelectedIndex=selectedAi>=0?selectedAi:identifier.Items.Count>0?0:-1;
    StackField(options,Loc.T("Identifikátor GS1"),identifier);
   }

   var result=new TextBox{ReadOnly=true,Multiline=true,Height=80,ScrollBars=ScrollBars.Vertical,Name="namedInputBindingSample"};
   StackField(dialog.Fields,Loc.T("Náhľad obsahu"),result);
   var issue=Description("");StackAdd(dialog.Fields,issue);
   var scenario=template.Scenarios.Find(item=>item.Id==activeScenarioId);
   if(scenario!=null)StackAdd(dialog.Fields,Description(Loc.T("Testovací scenár")+" · "+scenario.Name));
   var meta=Elements.Meta(template,index);

   NamedInputBinding ReadBinding(){
    var option=(InputBindingSource)source.SelectedItem;
    return option.Id==null?null:new NamedInputBinding{
     InputId=option.Id,Prefix=prefix?.Text,Suffix=suffix?.Text,
     ApplicationIdentifier=(identifier?.SelectedItem as InputBindingIdentifier)?.Id
    };
   }
   string ConfigurationProblem(NamedInputBinding binding){
    if(binding==null)return null;
    if(!supported)return Loc.T("Neplatné prepojenie na pomenovaný vstup.");
    if(source.SelectedItem is InputBindingSource{Compatible:false})
     return template.Inputs.Exists(input=>input.Id==binding.InputId)?
      Loc.T("Pre kód zvoľte pomenovaný vstup typu Text."):Loc.T("Pomenovaný vstup už nie je dostupný.");
    if(gs1&&identifier.SelectedItem is not InputBindingIdentifier{Available:true})
     return Loc.T("Vyberte existujúci aplikačný identifikátor GS1.");
    if(text){
     if(prefix.Text.Length+suffix.Text.Length>4000)return Loc.T("Text je príliš dlhý.");
     try{XmlConvert.VerifyXmlChars(prefix.Text);XmlConvert.VerifyXmlChars(suffix.Text);}
     catch(XmlException){return Loc.T("Hodnota obsahuje nepovolený znak.");}
    }
    return null;
   }
   void RefreshPreview(){
    refreshTimer.Stop();
    var binding=ReadBinding();
    issue.Text=ConfigurationProblem(binding)??"";
    result.Clear();
    if(issue.Text.Length>0)return;
    try{
     meta.InputBinding=binding;
     var draft=scenario==null?QuickPrint.PrepareEditor(template,currentTime()):
      QuickPrint.PrepareScenario(template,scenario,currentTime());
     var findings=draft.SourceIssues();
     var problem=findings.Find(finding=>finding.Element==index&&finding.Blocking)??
      findings.Find(finding=>binding!=null&&finding.Element==-2&&finding.InputId==binding.InputId&&finding.Blocking);
     if(problem!=null){issue.Text=problem.Message;return;}
     var indices=Elements.Indices(draft.Label);
     int placed=indices.FindIndex(field=>Elements.SourceIndex(draft.Label,field)==index);
     if(placed<0){issue.Text=Loc.T("Skryté pravidlom");return;}
     int field=indices[placed];
     if(field==-1)result.Text=Engine.Caption(draft.Label);
     else if(field<=-3&&draft.Label.Symbols[-3-field].Code is { } code)result.Text=Engine.Caption(code.Settings());
     else if(NamedInputBinding.Supports(draft.Label,field))result.Text=QuickPrint.Value(draft.Label,field);
    }catch(Exception ex){issue.Text=ex.Message;}
   }
   void SchedulePreview(){
    var binding=ReadBinding();
    options.Visible=binding!=null&&(text||gs1);
    dialog.Apply.Enabled=ConfigurationProblem(binding)==null;
    refreshTimer.Stop();refreshTimer.Start();
   }
   source.SelectedIndexChanged+=delegate{SchedulePreview();};
   if(prefix!=null)prefix.TextChanged+=delegate{SchedulePreview();};
   if(suffix!=null)suffix.TextChanged+=delegate{SchedulePreview();};
   if(identifier!=null)identifier.SelectedIndexChanged+=delegate{SchedulePreview();};
   refreshTimer.Tick+=delegate{RefreshPreview();};
   options.Visible=previous!=null&&(text||gs1);
   dialog.Apply.Enabled=ConfigurationProblem(ReadBinding())==null;
   RefreshPreview();
   ApplyColors(window);
   return window.ShowDialog(this)==DialogResult.OK?(true,ReadBinding()):(false,null);
  }

  sealed record InputBindingSource(string Id,string Caption,bool Compatible){
   public override string ToString()=>Caption;
  }
  sealed record InputBindingIdentifier(string Id,string Caption,bool Available){
   public override string ToString()=>Caption;
  }
 }
}
