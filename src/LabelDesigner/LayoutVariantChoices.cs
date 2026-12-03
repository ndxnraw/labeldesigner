using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  sealed record LayoutVariantChoice(string Id,string Caption){
   public override string ToString()=>Caption;
  }

  static ModernComboBox CreateLayoutVariantPicker(LabelSettings template,string selectedId,string name){
   var picker=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name=name,
    AccessibleName=Loc.T("Variant rozloženia")};
   FillLayoutVariantPicker(picker,template.LayoutVariants,selectedId);
   return picker;
  }

  static void FillLayoutVariantPicker(ComboBox picker,IEnumerable<LabelLayoutVariant> variants,string selectedId){
   picker.BeginUpdate();
   try{
    picker.Items.Clear();
    picker.Items.Add(new LayoutVariantChoice(null,Loc.T("Základné rozloženie")));
    int selected=0;
    foreach(var variant in variants){
     int index=picker.Items.Add(new LayoutVariantChoice(variant.Id,variant.ToString()));
     if(variant.Id==selectedId)selected=index;
    }
    picker.SelectedIndex=selected;
   }finally{picker.EndUpdate();}
  }

  static string SelectedLayoutVariant(ComboBox picker)=>(picker?.SelectedItem as LayoutVariantChoice)?.Id;

  List<PrinterProfile> ReadLayoutVariantProfiles()=>workspace==null?new():
   new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Profiles;

  PrinterProfile FindLayoutVariantProfile(LabelLayoutVariant variant){
   if(variant?.Printer==null)return null;
   var found=ReadLayoutVariantProfiles().Find(profile=>
    string.Equals(profile.Printer,variant.Printer,StringComparison.OrdinalIgnoreCase)&&
    string.Equals(profile.DisplayName,variant.MediaProfile,StringComparison.OrdinalIgnoreCase));
   return found==null?null:PrinterProfileStore.ValidatedCopy(found);
  }

  static string LayoutVariantMediaCaption(LabelLayoutVariant variant)=>variant?.Printer==null?
   Loc.T(variant==null?"Nastavenia tlače":"Rozmery dokumentu"):variant.Printer+" · "+variant.MediaProfile;
 }
}
