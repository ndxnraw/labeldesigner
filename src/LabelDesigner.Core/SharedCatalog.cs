using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace EanEtikety {
 public sealed class SharedCatalogBinding {
  public string InputId,Column;
 }

 public sealed class SharedCatalogLink {
  public string CatalogId;
  public List<SharedCatalogBinding> Bindings=new();

  public SharedCatalogLink Copy()=>new(){CatalogId=CatalogId,Bindings=Bindings.ConvertAll(binding=>
   new SharedCatalogBinding{InputId=binding.InputId,Column=binding.Column})};

  internal void Validate(List<TemplateInput> inputs){
   if(!TemplateInput.IsId(CatalogId)||Bindings==null||Bindings.Count<1||Bindings.Count>TemplateInput.MaximumCount)
    throw Invalid();
   var ids=new HashSet<string>(StringComparer.Ordinal);
   foreach(var binding in Bindings)
    if(binding==null||!ids.Add(binding.InputId)||!SharedCatalog.ValidColumn(binding.Column)||
       !inputs.Exists(input=>input.Id==binding.InputId))throw Invalid();
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatné mapovanie zdieľaného katalógu."));
 }

 public sealed class SharedCatalogImport {
  public SharedCatalog Catalog {get;internal set;}
  public readonly List<BatchInputIssue> Issues=new();
 }

 public sealed class CatalogPrintRules {
  public string SourceTemplate,PresetName,Column;

  public CatalogPrintRules Copy()=>(CatalogPrintRules)MemberwiseClone();

  internal void Validate(){
   if(!BatchTemplateRule.ValidTemplateName(SourceTemplate)||!BatchTemplateRule.ValidText(PresetName,80)||!SharedCatalog.ValidColumn(Column))
    throw new InvalidDataException(Loc.T("Neplatné nastavenie tlače z katalógu."));
  }

  public BatchTemplateRule SelectRule(SharedCatalog catalog,ProductCatalogEntry item,BatchPreset preset){
   Validate();
   if(preset==null||!string.Equals(preset.Name,PresetName,StringComparison.OrdinalIgnoreCase)||
      !preset.Bindings.Exists(binding=>binding.Target==BatchTemplateRule.Target)||preset.TemplateRules.Count==0)
    throw new InvalidDataException(Loc.T("Uložená predvoľba s pravidlami výberu šablóny chýba."));
   BatchTemplateRule.Validate(preset.TemplateRules);
   int column=catalog.PrintColumn(Column);
   var value=item.ValueAt(column);
   if(value.Error!=null)throw new InvalidDataException(value.Error);
   return preset.TemplateRules.Find(rule=>string.Equals(rule.Value,value.Value.Trim(),StringComparison.OrdinalIgnoreCase));
  }
 }

 public sealed record SharedCatalogItemChange(ProductCatalogEntry Before,ProductCatalogEntry After,IReadOnlyList<string> Columns);

 public sealed class SharedCatalogChanges {
  public readonly List<SharedCatalogItemChange> Items=new();
  public readonly List<string> AddedColumns=new(),RemovedColumns=new();
  public int Added,Changed,Removed;
 }

 public sealed class SharedCatalog {
  const string HeadingPrefix="name:",PositionPrefix="position:";
  static readonly StringComparer ColumnComparer=StringComparer.OrdinalIgnoreCase;
  public string Id=Guid.NewGuid().ToString("N"),Revision=Guid.NewGuid().ToString("N");
  public string Name,SourceName,SheetName;
  public bool Header;
  public int CodeColumn,NameColumn=-1;
  public CatalogPrintRules PrintRules;
  public List<string> Columns=new();
  public List<ProductCatalogEntry> Entries=new();

  public List<ProductCatalogEntry> Find(string query,int limit=100)=>ProductCatalog.Find(Entries,query,limit);

  public SharedCatalog WithPrintRules(CatalogPrintRules rules){
   if(rules!=null){rules.Validate();PrintColumn(rules.Column);}
   var copy=(SharedCatalog)MemberwiseClone();
   copy.PrintRules=rules?.Copy();
   copy.Revision=Guid.NewGuid().ToString("N");
   return copy;
  }

  internal int PrintColumn(string key){
   int column=ColumnIndex(key);
   if(column<0)throw new InvalidDataException(string.Format(Loc.T("V katalógu „{0}“ chýba stĺpec „{1}“ na výber šablóny."),Name,ColumnCaption(key)));
   return column;
  }

  static int SourceWidth(DataTableSource table){
   int width=table.Rows.Count==0?0:table.Rows.Max(row=>row.Length);
   if(width>256)throw Invalid();
   return width;
  }

  public static List<string> PatchSourceColumns(DataTableSource table,bool header)=>
   Enumerable.Range(0,SourceWidth(table)).Select(column=>header?BatchPresets.Heading(BatchData.Value(table.Rows[0],column)):"").ToList();

  public static List<string> ReadColumns(DataTableSource table,bool header){
   int width=SourceWidth(table);
   var result=new List<string>(width);
   var seen=new HashSet<string>(ColumnComparer);
   for(int column=0;column<width;column++){
    string heading=header?BatchPresets.Heading(BatchData.Value(table.Rows[0],column)):"";
    string key=heading.Length==0?PositionPrefix+(column+1).ToString(CultureInfo.InvariantCulture):HeadingPrefix+heading;
    if(!ValidColumn(key))throw Invalid();
    if(!seen.Add(key))throw new InvalidDataException(string.Format(Loc.T("Názov stĺpca „{0}“ je v hlavičke viackrát."),heading));
    result.Add(key);
   }
   return result;
  }

  internal static bool ValidColumn(string key){
   if(!ProductCatalog.ValidText(key))return false;
   if(key.StartsWith(HeadingPrefix,StringComparison.Ordinal))return key.Length>HeadingPrefix.Length;
   return key.StartsWith(PositionPrefix,StringComparison.Ordinal)&&
    int.TryParse(key.AsSpan(PositionPrefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out int index)&&index is >=1 and <=256;
  }

  public static string ColumnCaption(string key)=>key.StartsWith(HeadingPrefix,StringComparison.Ordinal)?
   key[HeadingPrefix.Length..]:Loc.T("Stĺpec")+" "+key[PositionPrefix.Length..];

  public static SharedCatalogImport Import(DataTableSource table,bool header,int codeColumn,int nameColumn,
      string name,string sourceName,string id=null){
   var catalog=new SharedCatalog{
    Id=id??Guid.NewGuid().ToString("N"),Name=(name??"").Trim(),SourceName=Path.GetFileName(sourceName),
    SheetName=table.Name,Header=header,CodeColumn=codeColumn,NameColumn=nameColumn,Columns=ReadColumns(table,header)
   };
   catalog.ValidateStructure();
   var result=new SharedCatalogImport();
   int width=catalog.Columns.Count;
   catalog.Entries=ProductCatalog.ReadEntries(table,header,codeColumn,nameColumn,result.Issues,(row,entry,issue)=>{
    entry.Values=new string[width];
    for(int column=0;column<width;column++){
     var sample=ProductCatalog.Cell(table,row,column);
     if(!ProductCatalog.ValidText(sample.Value)||sample.Error!=null&&!ProductCatalog.ValidText(sample.Error)){
      issue(column,Loc.T("Neplatná hodnota katalógu."));
      entry.Values[column]="";
      continue;
     }
     entry.Values[column]=sample.Value;
     if(sample.Kind!=TextInputKind.Text)(entry.Kinds??=new TextInputKind[width])[column]=sample.Kind;
     if(sample.Error!=null)(entry.SourceErrors??=new string[width])[column]=sample.Error;
    }
   });
   if(result.Issues.Count==0){
    catalog.Validate();
    result.Catalog=catalog;
   }
   return result;
  }

  public SharedCatalogImport Patch(DataTableSource table,bool header,int codeColumn,IReadOnlyDictionary<int,int> mapping){
   int width=SourceWidth(table);
   if(codeColumn<0||codeColumn>=width||mapping.Count==0||
      mapping.Any(pair=>pair.Key<0||pair.Key>=Columns.Count||pair.Key==CodeColumn||pair.Value<0||pair.Value>=width))
    throw Invalid();
   var result=new SharedCatalogImport();
   var positions=Entries.Select((entry,index)=>(entry.Code,index))
    .ToDictionary(item=>item.Code,item=>item.index,ProductCatalog.Codes);
   var seen=new Dictionary<string,int>(ProductCatalog.Codes);
   var duplicateFirstRows=new HashSet<int>();
   var replacements=new List<ProductCatalogEntry>(Entries);
   bool changed=false;
   for(int index=header?1:0;index<table.Rows.Count;index++){
    WorkContext.Report("Kontrolujem položky katalógu…",index,table.Rows.Count);
    var code=ProductCatalog.Cell(table,index,codeColumn);
    if(BatchData.IsBlankRow(table.Rows[index])&&code.Error==null){
     var errors=table.ErrorsFor(index);
     if(errors==null||!mapping.Values.Any(errors.ContainsKey))continue;
    }
    int number=table.SourceRow(index);
    void Report(int row,int column,string message)=>result.Issues.Add(new BatchInputIssue{
     Row=row,Column=column,Message=message,Blocking=true
    });
    string key=code.Value.Trim();
    ProductCatalogEntry original=null;
    int position=-1;
    if(code.Error!=null||key.Length==0)
     Report(number,codeColumn,code.Error??Loc.T("Chýbajúci alebo neplatný identifikátor."));
    else if(!ProductCatalog.ValidText(key))Report(number,codeColumn,Loc.T("Neplatná hodnota katalógu."));
    else if(!seen.TryAdd(key,number)){
     int first=seen[key];
     string format=Loc.T("Rovnaká hodnota je aj v riadku {0}.");
     if(duplicateFirstRows.Add(first))Report(first,codeColumn,key+" · "+string.Format(format,number));
     Report(number,codeColumn,key+" · "+string.Format(format,first));
    }else if(!positions.TryGetValue(key,out position))
     Report(number,codeColumn,string.Format(Loc.T("Kód „{0}“ v katalógu chýba."),key));
    else original=Entries[position];
    ProductCatalogEntry replacement=null;
    foreach(var (target,source) in mapping){
     var value=ProductCatalog.Cell(table,index,source);
     if(value.Error!=null){Report(number,source,value.Error);continue;}
     if(string.IsNullOrWhiteSpace(value.Value))continue;
     if(!ProductCatalog.ValidText(value.Value)){Report(number,source,Loc.T("Neplatná hodnota katalógu."));continue;}
     // The XML catalog reads CRLF and CR as LF.
     value=value with {Value=value.Value.Replace("\r\n","\n",StringComparison.Ordinal).Replace('\r','\n')};
     if(original==null||original.ValueAt(target)==value)continue;
     replacement??=new ProductCatalogEntry{
      Code=original.Code,Name=original.Name,Row=original.Row,Values=(string[])original.Values.Clone(),
      Kinds=(TextInputKind[])original.Kinds?.Clone(),SourceErrors=(string[])original.SourceErrors?.Clone()
     };
     replacement.Values[target]=value.Value;
     if(replacement.Kinds!=null||value.Kind!=TextInputKind.Text)
      (replacement.Kinds??=new TextInputKind[Columns.Count])[target]=value.Kind;
     if(replacement.SourceErrors!=null)replacement.SourceErrors[target]=null;
     if(target==NameColumn)replacement.Name=value.Value.Trim();
    }
    if(replacement!=null){replacements[position]=replacement;changed=true;}
   }
   result.Issues.Sort((a,b)=>a.Row!=b.Row?a.Row.CompareTo(b.Row):a.Column.CompareTo(b.Column));
   if(result.Issues.Count>0)return result;
   if(!changed){result.Catalog=this;return result;}
   var candidate=(SharedCatalog)MemberwiseClone();
   candidate.Revision=Guid.NewGuid().ToString("N");
   candidate.Entries=replacements;
   candidate.Validate();
   result.Catalog=candidate;
   return result;
  }

  public static SharedCatalog FromEmbedded(LabelSettings template,string name){
   var embedded=template.Catalog;
   if(embedded==null)throw Invalid();
   var table=new DataTableSource{Name=embedded.SheetName};
   var headings=new List<string>{Loc.T("Kód položky"),Loc.T("Názov položky")};
   var seen=new HashSet<string>(headings,ColumnComparer);
   foreach(var binding in embedded.Bindings){
    string heading=template.Inputs.Find(input=>input.Id==binding.Target)?.Name;
    if(string.IsNullOrWhiteSpace(heading))heading=binding.HeaderName;
    if(string.IsNullOrWhiteSpace(heading))heading=Loc.T("Stĺpec")+" "+(binding.Column+1);
    string unique=heading;
    for(int suffix=2;!seen.Add(unique);suffix++)unique=heading+" ("+suffix+")";
    headings.Add(unique);
   }
   table.Rows.Add(headings.ToArray());
   table.ReferenceRows.Add(1);
   foreach(var row in embedded.Entries){
    table.Rows.Add(new[]{row.Code,row.Name}.Concat(row.Values).ToArray());
    table.ReferenceRows.Add(Math.Max(table.ReferenceRows[^1]+1,row.Row));
   }
   return Import(table,true,0,1,name,embedded.SourceName).Catalog??throw Invalid();
  }

  public int ColumnIndex(string key)=>Columns.FindIndex(column=>ColumnComparer.Equals(column,key));

  public List<string> MissingColumns(SharedCatalogLink link)=>link.Bindings
   .Select(binding=>binding.Column).Distinct(ColumnComparer).Where(key=>ColumnIndex(key)<0).Select(ColumnCaption).ToList();

  List<ColumnBinding> MappedBindings(LabelSettings template){
   var link=template.CatalogLink;
   if(link==null||link.CatalogId!=Id)throw new InvalidDataException(Loc.T("Šablóna nie je pripojená k vybranému katalógu."));
   link.Validate(template.Inputs);
   var missing=MissingColumns(link);
   if(missing.Count>0)throw new InvalidDataException(string.Format(Loc.T("V zdieľanom katalógu „{0}“ chýbajú stĺpce {1}."),Name,string.Join(", ",missing)));
   return link.Bindings.ConvertAll(binding=>new ColumnBinding{
    Target=binding.InputId,Column=ColumnIndex(binding.Column),HeaderName=ColumnCaption(binding.Column)
   });
  }

  public Dictionary<string,TemplateInputValue> InputValues(LabelSettings template,ProductCatalogEntry item){
   var values=new Dictionary<string,TemplateInputValue>(StringComparer.Ordinal);
   foreach(var binding in MappedBindings(template))values.Add(binding.Target,item.ValueAt(binding.Column));
   return values;
  }

  public LabelSettings Resolve(LabelSettings template){
   var product=new ProductCatalog{
    SourceName=SourceName,SheetName=SheetName,Header=Header,
    CodeColumn=new ColumnBinding{Column=CodeColumn},
    NameColumn=NameColumn<0?null:new ColumnBinding{Column=NameColumn},Bindings=MappedBindings(template)
   };
   int width=product.Bindings.Count;
   foreach(var source in Entries){
    WorkContext.Check();
    var row=new ProductCatalogEntry{Row=source.Row,Code=source.Code,Name=source.Name,Values=new string[width]};
    for(int index=0;index<width;index++){
     var value=source.ValueAt(product.Bindings[index].Column);
     row.Values[index]=value.Value;
     if(value.Kind!=TextInputKind.Text)(row.Kinds??=new TextInputKind[width])[index]=value.Kind;
     if(value.Error!=null)(row.SourceErrors??=new string[width])[index]=value.Error;
    }
    product.Entries.Add(row);
   }
   var resolved=template.WithoutCatalog();
   resolved.Catalog=product;
   return resolved;
  }

  public static SharedCatalogChanges Compare(SharedCatalog before,SharedCatalog after){
   var result=new SharedCatalogChanges();
   if(before==null){
    result.Added=after.Entries.Count;
    result.Items.AddRange(after.Entries.Select(entry=>new SharedCatalogItemChange(null,entry,Array.Empty<string>())));
    return result;
   }
   var oldColumns=before.Columns.Select((key,index)=>(key,index)).ToDictionary(pair=>pair.key,pair=>pair.index,ColumnComparer);
   var newColumns=after.Columns.Select((key,index)=>(key,index)).ToDictionary(pair=>pair.key,pair=>pair.index,ColumnComparer);
   result.RemovedColumns.AddRange(before.Columns.Where(key=>!newColumns.ContainsKey(key)).Select(ColumnCaption));
   result.AddedColumns.AddRange(after.Columns.Where(key=>!oldColumns.ContainsKey(key)).Select(ColumnCaption));
   var common=after.Columns.Where(oldColumns.ContainsKey).Select(key=>(key,oldColumns[key],newColumns[key])).ToArray();
   var oldRows=before.Entries.ToDictionary(entry=>entry.Code,ProductCatalog.Codes);
   var remaining=new HashSet<string>(oldRows.Keys,ProductCatalog.Codes);
   foreach(var current in after.Entries){
    WorkContext.Check();
    if(!oldRows.TryGetValue(current.Code,out var previous)){
     result.Added++;
     result.Items.Add(new SharedCatalogItemChange(null,current,Array.Empty<string>()));
     continue;
    }
    remaining.Remove(current.Code);
    var changed=common.Where(pair=>previous.ValueAt(pair.Item2)!=current.ValueAt(pair.Item3)).Select(pair=>pair.key).ToList();
    if(changed.Count==0&&previous.Name==current.Name&&previous.Code==current.Code)continue;
    result.Changed++;
    result.Items.Add(new SharedCatalogItemChange(previous,current,changed));
   }
   foreach(var removed in before.Entries.Where(entry=>remaining.Contains(entry.Code))){
    result.Removed++;
    result.Items.Add(new SharedCatalogItemChange(removed,null,Array.Empty<string>()));
   }
   return result;
  }

  public void Validate(){
   ValidateStructure();
   ProductCatalog.ValidateEntries(Entries,Columns.Count);
  }

  void ValidateStructure(){
   if(!TemplateInput.IsId(Id)||!TemplateInput.IsId(Revision)||string.IsNullOrWhiteSpace(Name)||Name.Length>80||
      !ProductCatalog.ValidText(Name)||string.IsNullOrWhiteSpace(SourceName)||SourceName.Length>260||
      !ProductCatalog.ValidText(SourceName)||SheetName!=null&&(SheetName.Length>100||!ProductCatalog.ValidText(SheetName))||
      Columns==null||Columns.Count is <1 or >256||Columns.Any(column=>!ValidColumn(column))||
      Columns.Distinct(ColumnComparer).Count()!=Columns.Count||
      CodeColumn<0||CodeColumn>=Columns.Count||NameColumn< -1||NameColumn>=Columns.Count)throw Invalid();
   PrintRules?.Validate();
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatný zdieľaný katalóg."));
 }
}
