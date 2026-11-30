using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public sealed class NamedInputBinding {
  public string InputId,Prefix,Suffix,ApplicationIdentifier;
  public NamedInputBinding Copy()=>(NamedInputBinding)MemberwiseClone();

  public static NamedInputBinding ForField(LabelSettings label,int index)=>
   label.Metadata.Find(meta=>meta.Index==index)?.InputBinding;

  public static bool Supports(LabelSettings label,int index){
   if(index>=0)return index<label.Texts?.Count;
   if(index==-1)return !label.HideBarcode;
   return index<=-3&&-3-index<label.Symbols?.Count&&
    (label.Symbols[-3-index]?.Code!=null||label.Symbols[-3-index]?.Matrix!=null);
  }

  internal static bool HasFields(LabelSettings label)=>label.Metadata.Exists(meta=>meta?.InputBinding!=null);

  internal void Validate(){
   if(!TemplateInput.IsId(InputId)||(long)(Prefix?.Length??0)+(Suffix?.Length??0)>4000||
      ApplicationIdentifier!=null&&
      (ApplicationIdentifier.Length<2||ApplicationIdentifier.Length>4||Array.Exists(ApplicationIdentifier.ToCharArray(),c=>!char.IsAsciiDigit(c))))
    throw new InvalidDataException(Loc.T("Neplatné prepojenie na pomenovaný vstup."));
   if(Prefix!=null)XmlConvert.VerifyXmlChars(Prefix);
   if(Suffix!=null)XmlConvert.VerifyXmlChars(Suffix);
  }

  internal static IReadOnlyDictionary<int,BoundArtworkInput> Apply(LabelSettings label,
      IReadOnlyDictionary<string,ResolvedInput> inputs,Dictionary<int,TextInputKind> kinds,
      Action<int,BoundArtworkInput,string> report){
   Dictionary<int,BoundArtworkInput> bindings=null;
   foreach(var meta in label.Metadata){
    var binding=meta.InputBinding;
    if(binding==null)continue;
    meta.InputBinding=null;
    int index=meta.Index;
    if(index==-1&&label.HideBarcode)continue;
    inputs.TryGetValue(binding.InputId,out var input);
    var prepared=new BoundArtworkInput(binding,input?.Definition.Name);
    (bindings??=new()).Add(index,prepared);
    if(!Supports(label,index)){
     report(index,prepared,Loc.T("Neplatné prepojenie na pomenovaný vstup."));
     continue;
    }
    string error=input switch{
     null=>Loc.T("Pomenovaný vstup už nie je dostupný."),
     {Valid:false}=>Loc.T("Pomenovaný vstup nemá platnú hodnotu."),
     _=>null
    };
    string value=error==null?input.Value:"";
    if(index>=0){
     var kind=input?.Definition.Kind;
     if(kind==TemplateInputKind.Text||error!=null)meta.DataFormat=null;
     else if(meta.DataFormat!=null&&meta.DataFormat.Kind!=(kind==TemplateInputKind.Date?TextDataKind.Date:TextDataKind.Number)){
      error=Loc.T("Formát textu nezodpovedá typu pomenovaného vstupu.");
      meta.DataFormat=null;
     }
     kinds[index]=kind switch{
      TemplateInputKind.Number=>TextInputKind.WorksheetNumber,TemplateInputKind.Date=>TextInputKind.WorksheetDate,_=>TextInputKind.Text
     };
     StyledText.ReplaceField(label.Texts[index],error==null?value:"");
    }else{
     if(error==null&&input.Definition.Kind!=TemplateInputKind.Text)
      error=Loc.T("Pre kód zvoľte pomenovaný vstup typu Text.");
     var symbol=index<=-3?label.Symbols[-3-index]:null;
     if(QuickPrint.UsesAiLines(label,index)){
      var items=symbol==null?label.ApplicationIdentifiers:symbol.Code.ApplicationIdentifiers;
      var identifier=items.Find(item=>item.AI==binding.ApplicationIdentifier);
      if(identifier==null){
       error??=Loc.T("Vyberte existujúci aplikačný identifikátor GS1.");
       items.Clear();
      }
      else identifier.Data=error==null?value:"";
     }else{
      if(binding.ApplicationIdentifier!=null)error??=Loc.T("Vybraný typ kódu nepoužíva tento aplikačný identifikátor GS1.");
      if(index==-1)label.Ean=error==null?value:"";
      else if(symbol.Matrix!=null)symbol.Matrix.Data=error==null?value:"";
      else symbol.Code.Ean=error==null?value:"";
     }
    }
    if(error!=null)report(index,prepared,error);
   }
   return bindings??Empty;
  }

  static readonly Dictionary<int,BoundArtworkInput> Empty=new();

  internal static void ApplyAffixes(LabelSettings label,IReadOnlyDictionary<int,BoundArtworkInput> bindings,
      Action<int,BoundArtworkInput,string> report){
   if(bindings.Count==0)return;
   for(int index=0;index<label.Texts.Count;index++){
    var text=label.Texts[index];
    if(text.Text.Length==0||!bindings.TryGetValue(Elements.SourceIndex(label,index),out var prepared))continue;
    string value=prepared.Binding.Prefix+text.Text+prepared.Binding.Suffix;
    if(value.Length>4000){
     report(index,prepared,Loc.T("Text je príliš dlhý."));
     value="";
    }
    if(value!=text.Text)StyledText.ReplaceField(text,value);
   }
  }
 }

 internal sealed record BoundArtworkInput(NamedInputBinding Binding,string Name){
  internal string Describe(LabelSettings template,int index,string detail){
   string target=NamedInputBinding.Supports(template,index)?QuickPrint.Name(template,index):Loc.T("Prvok");
   return Name==null?target+" · "+detail:target+" · "+Name+" · "+detail;
  }
 }
}
