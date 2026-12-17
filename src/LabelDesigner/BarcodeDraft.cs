using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EanEtikety {
 // The editable content and the resolved artwork have separate lifetimes. In particular,
 // a preview of a default input or a serial number must never overwrite the template.
 internal sealed class BarcodeDraft {
  internal SymbolItem Item { get; private set; }
  internal LabelSettings Artwork { get; private set; }
  internal int Dots { get; private set; }
  internal string CheckDigit { get; private set; }
  internal string Warning { get; private set; }
  internal static string Human(IEnumerable<AiValue> values)=>
   string.Concat(values.Select(v=>"("+v.AI+")"+v.Data));

  internal static Bitmap Render(LabelSettings label){
   using var scene=VectorArt.Build(label);
   return JobOutput.Raster(scene,Math.Min(300,1600*25.4/Math.Max(label.Width,label.Height)));
  }

  internal BarcodeDraft(LabelSettings doc,SymbolItem original,BarcodeDefinition type,
    string text,List<AiValue> identifiers,double width,double bars,bool digits,double fontSize,
    NamedInputBinding binding,TemplateInput input,DateTime instant){
   var item=Item=original?.Copy()??new SymbolItem();
   item.Width=width;
   var artwork=Artwork=new LabelSettings{Dpi=doc.Dpi,HideBarcode=true};
   Dictionary<string,string> variables=null;
   string Expand(string data)=>data.Contains('{')
    ?BatchData.Expand(data,variables??=BatchData.Variables(doc,0,instant)):data;
   string sample=input?.DefaultValue;
   bool pending=binding!=null&&string.IsNullOrEmpty(sample);
   if(type.MatrixType!=null){
    item.Matrix=new MatrixContent{Type=type.MatrixType,Data=binding==null?text:original.Matrix.Data};
    item.Height=BarcodeCatalog.Square(type.MatrixType)?width:original?.Height??width;
    if(!pending){
     var resolved=item.Copy();
     resolved.Matrix.Data=binding==null?Expand(text):sample;
     var bits=Assets.Matrix(resolved.Matrix);
     if(!BarcodeCatalog.Square(type.MatrixType))
      item.Height=resolved.Height=width*bits.Height/bits.Width;
     if(type.MatrixType.StartsWith("GS1 ",StringComparison.Ordinal))
      Warning=string.Join(" ",Gs1.Warnings(Gs1.Parse(resolved.Matrix.Data)));
     Dots=(int)Math.Floor(Math.Min(width/bits.Width,item.Height/bits.Height)*doc.Dpi/25.4+1e-7);
     artwork.Symbols.Add(resolved);
    }
   }else{
    var code=item.Code??=BarcodeContent.From(new LabelSettings{DigitSize=12,Dpi=doc.Dpi,BarX=0,BarY=0});
    bool resize=original==null||Math.Abs(width-original.Width)>.0005||Math.Abs(fontSize-code.DigitSize)>.0005||
     Math.Abs(bars-code.BarHeight)>.0005||digits!=code.Digits||type.Kind!=code.Kind;
    code.Kind=type.Kind;
    code.Gs1Mode=type.Gs1;
    code.Digits=digits;
    code.DigitSize=fontSize;
    if(resize){
     code.Width=width;
     code.BarHeight=bars;
     code.Dpi=doc.Dpi;
    }
    if(type.Gs1)code.ApplicationIdentifiers=identifiers??Gs1.ParseFields(text);
    else if(binding==null)code.Ean=text;
    if(resize)item.Height=Engine.BarcodeHeight(code.Settings());
    if(!pending){
     var resolved=item.Copy();
     if(type.Gs1){
      foreach(var value in resolved.Code.ApplicationIdentifiers)
       value.Data=value.AI==binding?.ApplicationIdentifier?sample:Expand(value.Data);
      Gs1.Payload(resolved.Code.ApplicationIdentifiers);
      Warning=string.Join(" ",Gs1.Warnings(resolved.Code.ApplicationIdentifiers));
     }else resolved.Code.Ean=binding==null?Expand(text):sample;
     var settings=resolved.Code.Settings();
     double minimum=Math.Ceiling(Engine.Modules(settings)*25.4/settings.Dpi*100)/100;
     if(settings.BarWidth+1e-6<minimum&&Engine.Module(settings)<1)
      throw new ArgumentException(Loc.T("Minimálna šírka pri tomto DPI")+" "+minimum.ToString("0.##")+" mm.");
     Engine.Validate(settings);
     if(settings.Digits&&!Engine.CaptionFits(settings))
      Warning=Loc.T("Popis kódu je príliš široký a bude orezaný. Zmenšite jeho písmo alebo zväčšite kód.");
     Dots=(int)Math.Floor(width*doc.Dpi/25.4/Engine.Modules(settings)+1e-7);
     if(type.Kind is 8 or 12 or 13 or 14 or 114 or 112)
      CheckDigit=Engine.Normalize(settings.Ean,type.Kind)[^1].ToString();
     artwork.Symbols.Add(resolved);
    }
   }
   if(item.Height<1||item.Height>500)
    throw new ArgumentException(Loc.T("Výška kódu musí byť od 1 do 500 mm."));
   if(pending){
    Artwork=null;
    Warning=Loc.T("Náhľad bude dostupný po vyplnení vstupu.");
    return;
   }
   artwork.Width=Math.Max(10,width);
   artwork.Height=Math.Max(10,item.Height);
   var symbol=artwork.Symbols[0];
   symbol.X=(artwork.Width-width)/2;
   symbol.Y=(artwork.Height-item.Height)/2;
   symbol.Rotation=0;
   if(Dots<2&&string.IsNullOrEmpty(Warning))
    Warning=Loc.T("Úzke moduly. Zväčšite šírku kódu.");
  }
 }
}
