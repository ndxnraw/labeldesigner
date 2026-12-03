using System;
using System.Collections.Generic;
using System.IO;

namespace EanEtikety {
 public sealed class NamedTextStyle {
  public const int MaximumCount=50;
  public string Id=Guid.NewGuid().ToString("N"),Name,FontName="Arial";
  public double Size=11,MinimumFitSize;
  public bool Center;
  public bool ShouldSerializeMinimumFitSize()=>MinimumFitSize!=0;
  public NamedTextStyle Copy()=>(NamedTextStyle)MemberwiseClone();

  public void Validate(){
   if(!TemplateInput.IsId(Id)||!ValidName(Name,80)||!ValidName(FontName,200)||
      !double.IsFinite(Size)||Size<4||Size>144||!double.IsFinite(MinimumFitSize)||
      MinimumFitSize!=0&&(MinimumFitSize<4||MinimumFitSize>Size))throw Invalid();
  }

  static bool ValidName(string value,int length){
   if(string.IsNullOrWhiteSpace(value)||value.Length>length)return false;
   foreach(char character in value)if(char.IsControl(character))return false;
   return true;
  }

  internal static void Validate(LabelSettings label){
   if(label.NamedTextStyles==null||label.NamedTextStyles.Count>MaximumCount)throw Invalid();
   var ids=new HashSet<string>(StringComparer.Ordinal);
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var style in label.NamedTextStyles){
    if(style==null)throw Invalid();
    style.Validate();
    if(!ids.Add(style.Id)||!names.Add(style.Name.Trim()))throw Invalid();
   }
   var used=new HashSet<int>();
   foreach(var meta in label.Metadata){
    if(meta==null||meta.TextStyleId==null&&!(meta.TextStyleRules?.Count>0))continue;
    if(meta.Index<0||meta.Index>=(label.Texts?.Count??0)||!used.Add(meta.Index)||
       meta.TextStyleId!=null&&!ids.Contains(meta.TextStyleId))throw Invalid();
    if(meta.TextStyleRules!=null)TextStyleRule.Validate(meta.TextStyleRules,ids);
   }
  }

  public static NamedTextStyle ForField(LabelSettings label,int index){
   if(label.NamedTextStyles.Count==0)return null;
   var id=label.Metadata.Find(meta=>meta?.Index==index)?.TextStyleId;
   return id==null?null:label.NamedTextStyles.Find(style=>style.Id==id);
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatný textový štýl alebo jeho priradenie."));

  void ApplyTo(TextItem item){
   item.FontName=FontName;
   item.Size=Size;
   item.Center=Center;
   item.MinimumFitSize=MinimumFitSize;
  }

  // Rendering can read an editor document while its stored direct formatting is older.
  public static TextItem EffectiveText(LabelSettings label,int index){
   var item=label.Texts[index];
   var style=ForField(label,index);
   if(style==null||item.FontName==style.FontName&&item.Size==style.Size&&item.Center==style.Center&&
      item.MinimumFitSize==style.MinimumFitSize)return item;
   var effective=item.Copy();
   style.ApplyTo(effective);
   return effective;
  }

  internal static void Apply(LabelSettings label){
   if(label.NamedTextStyles.Count==0)return;
   foreach(var meta in label.Metadata){
    if(meta?.TextStyleId==null||meta.Index<0||meta.Index>=label.Texts.Count)continue;
    label.NamedTextStyles.Find(style=>style.Id==meta.TextStyleId)?.ApplyTo(label.Texts[meta.Index]);
   }
  }

  public static void Assign(LabelSettings label,IEnumerable<int> fields,string styleId){
   var style=styleId==null?null:label.NamedTextStyles.Find(item=>item.Id==styleId)??throw Invalid();
   foreach(int index in fields){
    if(index<0||index>=label.Texts.Count||Elements.Locked(label,index))continue;
    var before=ForField(label,index);
    if(before==style)continue;
    (style??before)?.ApplyTo(label.Texts[index]);
    Elements.Meta(label,index).TextStyleId=styleId;
   }
  }

  public static void Remove(LabelSettings label,NamedTextStyle style){
   if(!label.NamedTextStyles.Remove(style))return;
   foreach(var meta in label.Metadata){
    meta.TextStyleRules?.RemoveAll(rule=>rule.StyleId==style.Id);
    if(meta.TextStyleId!=style.Id)continue;
    style.ApplyTo(label.Texts[meta.Index]);
    meta.TextStyleId=null;
   }
  }
 }
}
