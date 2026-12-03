using System;
using System.Collections.Generic;

namespace EanEtikety {
 public enum VisibilityMode { Filled, EqualsValue }

 public sealed class VisibilityRule {
  public int Field=-2;
  public string Variable;
  public string InputId;
  public VisibilityMode Mode;
  public string Value;
  public VisibilityRule Copy()=> (VisibilityRule)MemberwiseClone();
 }

 internal sealed class ArtworkConditionValues(LabelSettings label,Dictionary<string,string> values,
     IReadOnlyDictionary<string,ResolvedInput> inputs,Func<int,bool> invalidSource){
  readonly HashSet<int> available=new(QuickPrint.Available(label));

  internal bool? Matches(VisibilityRule rule,Action<string> report,string missing,string invalid){
   string value;
   if(rule.InputId!=null){
    if(!inputs.TryGetValue(rule.InputId,out var input)){report(Loc.T(missing));return null;}
    if(!input.Valid)return null;
    if(rule.Mode==VisibilityMode.Filled)return !string.IsNullOrWhiteSpace(input.Value);
    if(!input.Definition.TryNormalize(new(rule.Value),false,out string expected,out string error)){
     report(input.Definition.NamedError(error));return null;
    }
    return string.Equals(input.Value.Trim(),expected.Trim(),StringComparison.Ordinal);
   }
   if(!string.IsNullOrEmpty(rule.Variable)){
    if(!values.TryGetValue(rule.Variable,out value)){report(Loc.T(missing));return null;}
   }else{
    if(!available.Contains(rule.Field)){report(Loc.T(missing));return null;}
    if(invalidSource(rule.Field)){report(Loc.T(invalid));return null;}
    value=QuickPrint.Value(label,rule.Field,true);
   }
   return rule.Mode==VisibilityMode.Filled?!string.IsNullOrWhiteSpace(value):
    string.Equals(value?.Trim()??"",rule.Value?.Trim()??"",StringComparison.Ordinal);
  }
 }

 public static class ConditionalVisibility {
  public static bool HasRules(LabelSettings label)=>label.Metadata.Exists(meta=>meta!=null&&(meta.Visibility!=null||meta.GroupVisibility!=null));

  // Apply only to an owned copy after data substitution. Frozen output can then
  // use the ordinary validators and renderers without evaluating rules again.
  internal static HashSet<int> FindHidden(LabelSettings label,ArtworkConditionValues conditions,Action<string> report) {
   var hidden=new HashSet<int>();
   if(!HasRules(label))return hidden;
   var indices=Elements.Indices(label);
   var hiddenGroups=new HashSet<string>(StringComparer.Ordinal);
   var evaluatedGroups=new HashSet<string>(StringComparer.Ordinal);

   bool Matches(VisibilityRule rule)=>conditions.Matches(rule,report,
    "Zdroj pravidla zobrazenia už nie je dostupný.","Zdroj pravidla zobrazenia obsahuje chybu.")??true;

   foreach(var meta in label.Metadata)
    if(indices.Contains(meta.Index)&&!string.IsNullOrEmpty(meta.Group)&&meta.GroupVisibility!=null&&evaluatedGroups.Add(meta.Group)&&!Matches(meta.GroupVisibility))
     hiddenGroups.Add(meta.Group);

   foreach(var meta in label.Metadata){
    if(indices.Contains(meta.Index)&&(hiddenGroups.Contains(meta.Group??"")||meta.Visibility!=null&&!Matches(meta.Visibility)))hidden.Add(meta.Index);
    meta.Visibility=null;
    meta.GroupVisibility=null;
   }

   return hidden;
  }
 }
}
