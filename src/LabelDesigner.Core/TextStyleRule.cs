using System;
using System.Collections.Generic;
using System.IO;

namespace EanEtikety {
 public sealed class TextStyleRule {
  public const int MaximumCount=20;
  public string StyleId;
  public VisibilityRule Condition;
  internal static bool HasRules(LabelSettings label)=>label.Metadata.Exists(meta=>meta?.TextStyleRules?.Count>0);

  public static bool HasRules(LabelSettings label,int index)=>
   label.Metadata.Exists(meta=>meta?.Index==index&&meta.TextStyleRules?.Count>0);

  internal static void Validate(List<TextStyleRule> rules,HashSet<string> styleIds){
   if(rules.Count>MaximumCount)throw Invalid();
   foreach(var rule in rules){
    var condition=rule?.Condition;
    if(condition==null||!styleIds.Contains(rule.StyleId)||!Enum.IsDefined(condition.Mode)||
       condition.Value?.Length>4000||condition.Variable?.Length>200)throw Invalid();
    if(condition.InputId!=null&&(!TemplateInput.IsId(condition.InputId)||!string.IsNullOrEmpty(condition.Variable))||
       condition.Field!=-2&&(condition.InputId!=null||!string.IsNullOrEmpty(condition.Variable)))throw Invalid();
   }
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatné pravidlo textového štýlu."));

  // Resolve on the job's copy before fitting text and freeze the selected style.
  internal static void Apply(LabelSettings label,ArtworkConditionValues conditions,HashSet<int> hidden,Action<int,string> report){
   foreach(var meta in label.Metadata){
    var rules=meta?.TextStyleRules;
    if(rules?.Count is not >0)continue;
    meta.TextStyleRules=null;
    if(hidden.Contains(meta.Index))continue;
    foreach(var rule in rules){
     WorkContext.Check();
     var matches=conditions.Matches(rule.Condition,message=>report(meta.Index,message),
      "Zdroj pravidla textového štýlu už nie je dostupný.","Zdroj pravidla textového štýlu obsahuje chybu.");
     if(matches==false)continue;
     if(matches==true)meta.TextStyleId=rule.StyleId;
     break;
    }
   }
  }
 }
}
