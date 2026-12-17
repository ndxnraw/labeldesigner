using System;
using System.Windows.Forms;

namespace EanEtikety {
public partial class MainForm {
 void AddBarcodeObject(){
  if(!Read().HideBarcode){ChooseBarcode(false);return;}
  ChangeDocument(s=>s.HideBarcode=false);
  preview.SelectElement(-1);
 }
 void ChooseBarcode(bool primary)=>OpenCodeEditor(primary?-1:-2);

 void OpenCodeEditor(int index,string category=null){
  CommitInspectorIfFocused();
  var current=Read();
  using var dialog=new BarcodeEditor(this,current,index,category);
  if(dialog.ShowDialog(this)!=DialogResult.OK)return;
  var draft=dialog.Result;
  ChangeDocument(s=>{
   if(index==-1){
    var code=draft.Code;
    s.Kind=code.Kind;
    s.Ean=code.Ean;
    s.Gs1Mode=code.Gs1Mode;
    s.ApplicationIdentifiers=code.ApplicationIdentifiers;
    s.BarWidth=code.Width;
    s.BarHeight=code.BarHeight;
    s.Digits=code.Digits;
    s.DigitSize=code.DigitSize;
   }else if(index<=-3)s.Symbols[-3-index]=draft;
   else{
    if(s.Symbols.Count>=20)throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));
    s.Symbols.Add(draft);
   }
  });
  preview.SelectElement(index==-2?-3-(symbols.Count-1):index);
  dialog.Remember();
 }
}
}
