using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using Media=System.Windows.Media;
using Wpf=System.Windows;

namespace EanEtikety {
 public sealed record LabelFontUse(string Name,bool Available,IReadOnlyList<int> Elements,IReadOnlyList<string> StyleIds);

 public static class FontPortability {
  static string Name(string font)=>string.IsNullOrWhiteSpace(font)?"Arial":font;

  public static bool Available(string name){
   try{using var family=new FontFamily(Name(name));return true;}
   catch(ArgumentException){return false;}
  }

  internal static string MissingMessage(string name)=>
   string.Format(Loc.T("Písmo „{0}“ nie je v tomto počítači dostupné."),Name(name));

  public static IReadOnlyList<string> InstalledFonts(){
   var families=FontFamily.Families;
   try{return families.Select(family=>family.Name).Distinct(StringComparer.OrdinalIgnoreCase)
    .OrderBy(value=>value,StringComparer.CurrentCultureIgnoreCase).ToArray();}
   finally{foreach(var family in families)family.Dispose();}
  }

  public static IReadOnlyList<LabelFontUse> Inventory(LabelSettings label){
   var elements=Enumerable.Range(0,label.Texts.Count).ToLookup(index=>Name(NamedTextStyle.EffectiveText(label,index).FontName),
    StringComparer.OrdinalIgnoreCase);
   var styles=label.NamedTextStyles.ToLookup(style=>Name(style.FontName),StringComparer.OrdinalIgnoreCase);
   return elements.Select(group=>group.Key).Union(styles.Select(group=>group.Key),StringComparer.OrdinalIgnoreCase)
    .Select(font=>new LabelFontUse(font,Available(font),elements[font].ToArray(),styles[font].Select(style=>style.Id).ToArray()))
    .OrderBy(use=>use.Available).ThenBy(use=>use.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
  }

  public static void Replace(LabelSettings label,IReadOnlyDictionary<string,string> replacements){
   var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var pair in replacements){
    if(string.IsNullOrWhiteSpace(pair.Value)||!Available(pair.Value))throw new ArgumentException(MissingMessage(pair.Value));
    map.Add(pair.Key,pair.Value);
   }
   foreach(var style in label.NamedTextStyles)style.FontName=map.GetValueOrDefault(Name(style.FontName),style.FontName);
   foreach(var text in label.Texts)text.FontName=map.GetValueOrDefault(Name(text.FontName),text.FontName);
  }

  public static List<LabelIssue> InspectPrepared(LabelSettings label,LabelSettings before=null){
   var findings=new List<LabelIssue>();
   var previous=new Dictionary<int,TextItem>();
   if(before!=null)for(int field=0;field<before.Texts.Count;field++)
    previous[Elements.SourceIndex(before,field)]=NamedTextStyle.EffectiveText(before,field);
   var faceMaps=new Dictionary<(string Family,TextEmphasis Style),IDictionary<int,ushort>>();
   var availableFonts=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
   for(int field=0;field<label.Texts.Count;field++){
    WorkContext.Check();
    var text=NamedTextStyle.EffectiveText(label,field);
    int element=Elements.SourceIndex(label,field);
    string font=Name(text.FontName);
    if(!availableFonts.TryGetValue(font,out bool available))availableFonts[font]=available=Available(font);
    if(!available)findings.Add(new LabelIssue{Element=element,Message=MissingMessage(font)});
    if(string.IsNullOrWhiteSpace(text.Text))continue;
    if(!LabelChecks.TextFits(text,label.Dpi,true))
     findings.Add(new LabelIssue{Element=element,Message=Loc.T("Text sa nezmestí do poľa")});
    if(previous.TryGetValue(element,out var original)&&original.Text==text.Text&&
       !string.Equals(Name(original.FontName),font,StringComparison.OrdinalIgnoreCase)&&
       !FontLineLayout.LineStarts(original).SequenceEqual(FontLineLayout.LineStarts(text)))
     findings.Add(new LabelIssue{Element=element,Message=Loc.T("Po náhrade písma sa zmenilo zalomenie textu.")});
    if(!available)continue;
    if(CharacterWarning(text,faceMaps) is string message)findings.Add(new LabelIssue{Element=element,Message=message});
   }
   return findings;
  }

  public static string CharacterWarning(TextItem text){
   if(!Available(text.FontName))return MissingMessage(text.FontName);
   if(string.IsNullOrWhiteSpace(text.Text))return null;
   return CharacterWarning(text,new());
  }

  static string CharacterWarning(TextItem text,
      Dictionary<(string Family,TextEmphasis Style),IDictionary<int,ushort>> maps){
   var missing=MissingCharacters(text,maps);
   if(missing.Count==0)return null;
   string codes=string.Join(", ",missing.Take(8).Select(code=>"U+"+code.ToString("X4",CultureInfo.InvariantCulture)));
   if(missing.Count>8)codes+=" …";
   return string.Format(Loc.T("Písmo „{0}“ neobsahuje znaky {1}."),Name(text.FontName),codes);
  }

  static SortedSet<int> MissingCharacters(TextItem text,
      Dictionary<(string Family,TextEmphasis Style),IDictionary<int,ushort>> maps){
   using var family=VectorArt.Family(text.FontName);
   var plain=(TextEmphasis)(int)VectorArt.Style(family,text.Bold);
   var missing=new SortedSet<int>();
   int offset=0;
   foreach(var rune in text.Text.EnumerateRunes()){
    var emphasis=text.Styles.Count==0?plain:StyledText.At(text,offset);
    offset+=rune.Utf16SequenceLength;
    if(Rune.IsWhiteSpace(rune)||Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format||
       rune.Value is >=0xFE00 and <=0xFE0F or >=0xE0100 and <=0xE01EF)continue;
    var key=(family.Name,emphasis);
    if(!maps.TryGetValue(key,out var map)){
     var typeface=new Media.Typeface(new Media.FontFamily(key.Name),
      emphasis.HasFlag(TextEmphasis.Italic)?Wpf.FontStyles.Italic:Wpf.FontStyles.Normal,
      emphasis.HasFlag(TextEmphasis.Bold)?Wpf.FontWeights.Bold:Wpf.FontWeights.Normal,Wpf.FontStretches.Normal);
     map=typeface.TryGetGlyphTypeface(out var face)?face.CharacterToGlyphMap:null;
     maps.Add(key,map);
    }
    if(map!=null&&(!map.TryGetValue(rune.Value,out ushort glyph)||glyph==0))missing.Add(rune.Value);
   }
   return missing;
  }
 }
}
