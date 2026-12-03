using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace EanEtikety {
 public sealed class BatchTemplateRule {
  public const string Target="batch-template";
  public const int Limit=64;
  internal static readonly string[] SharedTargets={Target,ProductCatalog.BatchTarget,"quantity","unique"};
  public string Value,Template,Printer,MediaProfile;

  public BatchTemplateRule Copy()=>(BatchTemplateRule)MemberwiseClone();
  internal static List<BatchTemplateRule> Copy(List<BatchTemplateRule> rules)=>rules?.ConvertAll(rule=>rule?.Copy());
  public static bool SharedTarget(string target)=>Array.IndexOf(SharedTargets,target)>=0;
  public static int Column(BatchSetup setup)=>setup.Bindings.Find(binding=>binding.Target==Target)?.Column??-1;

  public static void Validate(List<BatchTemplateRule> rules){
   if(rules==null||rules.Count>Limit)throw Invalid();
   var values=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var rule in rules){
    if(rule==null||!ValidText(rule.Value,160)||!ValidTemplateName(rule.Template)||
       (rule.Printer==null)!=(rule.MediaProfile==null)||
       rule.Printer!=null&&(!ValidText(rule.Printer,512)||!ValidText(rule.MediaProfile,120)))throw Invalid();
    if(!values.Add(rule.Value))throw new InvalidDataException(string.Format(Loc.T("Hodnota „{0}“ má viac pravidiel výberu šablóny."),rule.Value));
   }
  }

  public static bool ValidTemplateName(string value)=>ValidText(value,247)&&value.IndexOfAny(Path.GetInvalidFileNameChars())<0;

  internal static bool ValidText(string value,int max){
   if(string.IsNullOrWhiteSpace(value)||value.Length>max||value!=value.Trim())return false;
   try{XmlConvert.VerifyXmlChars(value);return true;}catch(XmlException){return false;}
  }

  internal static InvalidDataException Invalid()=>new(Loc.T("Neplatné pravidlá výberu šablóny."));
 }

 public sealed record BatchTemplateFormat(string Name,string Printer,string MediaProfile,LabelSettings Format){
  public string MediaSnapshot {get;init;}
 }
 public sealed record BatchMediaJob(BatchTemplateFormat Media,OutputPlan Plan,IReadOnlyList<string> Templates);

 public static partial class BatchProcessing {
  sealed record Destination(RecordReader Reader,BatchTemplateFormat Format,string Error);

  public static List<BatchRecord> PrepareRouted(DataTableSource table,BatchSetup setup,
      Func<BatchTemplateRule,LabelSettings> load,DateTime instant,Func<LabelSettings,LabelSettings> resolveCatalog=null){
   BatchTemplateRule.Validate(setup.TemplateRules);
   int column=BatchTemplateRule.Column(setup);
   if(table==null||column is <0 or >=256||setup.TemplateRules.Count==0)throw BatchTemplateRule.Invalid();
   int start=setup.Header&&table.Rows.Count>0?1:0,count=table.Rows.Count-start;
   if(count>10000)throw new InvalidOperationException(Loc.T("Najviac 10000 záznamov"));
   var rules=setup.TemplateRules.ToDictionary(rule=>rule.Value,StringComparer.OrdinalIgnoreCase);
   var destinations=new Dictionary<BatchTemplateRule,Destination>();
   int width=table.Rows.Count==0?0:table.Rows.Max(row=>row.Length);
   var result=new List<BatchRecord>();
   var identifiers=setup.UniqueColumn<0?null:new Dictionary<string,BatchRecord>(StringComparer.Ordinal);
   for(int index=start;index<table.Rows.Count;index++){
    WorkContext.Report("Pripravujem záznamy…",index-start,count);
    var row=table.Rows[index];
    if(BatchData.IsBlankRow(row))continue;
    int number=table.SourceRow(index);
    var key=BatchData.Value(row,column).Trim();
    string error=table.ErrorsFor(index)?.GetValueOrDefault(column);
    Destination destination=null;
    if(error==null){
     if(key.Length==0)error=Loc.T("Chýba hodnota na výber šablóny.");
     else if(!rules.TryGetValue(key,out var rule)){
      string value=key.Length<=120?key:key[..119]+"…";
      error=string.Format(Loc.T("Pre hodnotu „{0}“ chýba pravidlo výberu šablóny."),value);
     }else{
      if(!destinations.TryGetValue(rule,out destination)){
       destination=LoadDestination(rule,load,table,setup,width,resolveCatalog);
       destinations.Add(rule,destination);
      }
      error=destination.Error;
     }
    }
    BatchRecord record;
    if(error!=null){
     record=new BatchRecord{Row=number,Count=0,PreparedAt=instant};
     record.AddIssue(column,BatchTemplateRule.Target,error);
    }else record=destination.Reader.Read(table,row,index,setup.QuantityColumn,result.Count,number,instant,table.HasCsvLineNumbers);
    record.Template=destination?.Format;
    result.Add(record);
    if(identifiers!=null)CheckUnique(record,row,setup.UniqueColumn,identifiers);
   }
   WorkContext.Report("Pripravujem záznamy…",count,count);
   return result;
  }

  static Destination LoadDestination(BatchTemplateRule rule,Func<BatchTemplateRule,LabelSettings> load,
      DataTableSource table,BatchSetup setup,int width,Func<LabelSettings,LabelSettings> resolveCatalog){
   try{
    var template=load(rule);
    var bindings=DestinationBindings(template,table,setup,width);
    OutputPlan.ValidateLayout(template);
    if(resolveCatalog!=null&&template.CatalogLink!=null&&ProductCatalog.BatchColumn(bindings)>=0)template=resolveCatalog(template);
    var reader=new RecordReader(template,bindings);
    return new Destination(reader,new BatchTemplateFormat(rule.Template,rule.Printer,rule.MediaProfile,reader.Format),null);
   }catch(OperationCanceledException){throw;}
   catch(Exception error){
    return new Destination(null,new BatchTemplateFormat(rule.Template,rule.Printer,rule.MediaProfile,null),
     string.Format(Loc.T("Šablóna „{0}“: {1}"),rule.Template,error.Message));
   }
  }

  static List<ColumnBinding> DestinationBindings(LabelSettings template,DataTableSource table,BatchSetup setup,int width){
   var result=new List<ColumnBinding>();
   var catalog=setup.Bindings.Find(binding=>binding.Target==ProductCatalog.BatchTarget&&binding.Column>=0);
   if(catalog!=null)result.Add(catalog);
   var preset=template.Batch.Presets.Find(item=>string.Equals(item.Name,template.Batch.ActivePresetName,StringComparison.OrdinalIgnoreCase));
   var source=preset?.Bindings??template.Batch.Bindings;
   var bindings=source.FindAll(binding=>binding.Column>=0&&(binding.Target==ProductCatalog.BatchTarget?
    catalog==null:!BatchTemplateRule.SharedTarget(binding.Target)));
   if(bindings.Count==0)return result;
   bool hasHeader=preset?.Header??template.Batch.Header;
   if(hasHeader!=setup.Header)throw new InvalidDataException(Loc.T("Hlavička dávky sa líši od mapovania cieľovej šablóny."));
   if(hasHeader&&bindings.Exists(binding=>string.IsNullOrWhiteSpace(binding.HeaderName)))
    throw new InvalidDataException(Loc.T("Uložte mapovanie cieľovej šablóny ako predvoľbu so záhlaviami stĺpcov."));
   var schema=new BatchPreset{Header=hasHeader,Bindings=bindings};
   var resolved=BatchPresets.Resolve(schema,table,width);
   if(resolved.Problems.Count>0)throw new InvalidDataException(string.Join(" ",resolved.Problems.Values));
   foreach(var binding in bindings)result.Add(new ColumnBinding{Target=binding.Target,Column=resolved.Columns[binding.Target]});
   return result;
  }

  public static List<BatchMediaJob> PlanByMedia(List<BatchRecord> records){
   if(records.Count==0)throw new InvalidDataException(Loc.T("Dokument neobsahuje nič na tlač."));
   long count=0;
   foreach(var record in records){
    WorkContext.Check();
    if(record.Error!=null)throw new InvalidDataException(Loc.T("Dávka obsahuje chyby")+": "+record.Row+" — "+record.Error);
    if(record.Template?.Format==null||record.Label==null)throw BatchTemplateRule.Invalid();
    count+=record.Count;
    if(count>OutputPlan.MaxLabels)throw new InvalidDataException(Loc.T("Najviac 10000 etikiet"));
   }
   var result=new List<BatchMediaJob>();
   var layouts=new Dictionary<BatchTemplateFormat,object>(ReferenceEqualityComparer.Instance);
   foreach(var group in records.GroupBy(record=>{
    var media=record.Template;
    if(!layouts.TryGetValue(media,out var layout))layouts.Add(media,layout=OutputPlan.MediaLayoutKey(media.Format));
    return (media.Printer?.ToUpperInvariant(),media.MediaProfile?.ToUpperInvariant(),media.MediaSnapshot,layout);
   })){
    WorkContext.Check();
    var media=group.First().Template;
    result.Add(new BatchMediaJob(media,OutputPlan.Create(group.ToList(),media.Format),
     group.Select(record=>record.Template.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()));
   }
   return result;
  }
 }
}
