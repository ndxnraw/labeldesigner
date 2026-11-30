using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public sealed class ProductCatalogEntry {
  public string Code,Name;
  public int Row;
  public string[] Values;
  public TextInputKind[] Kinds;
  public string[] SourceErrors;

  public TemplateInputValue ValueAt(int index)=>new(Values[index],Kinds?[index]??TextInputKind.Text,SourceErrors?[index]);

  public override string ToString()=>string.IsNullOrEmpty(Name)?Code:Code+" · "+Name;
 }

 public sealed class ProductCatalogImport {
  public ProductCatalog Catalog {get;internal set;}
  public readonly List<BatchInputIssue> Issues=new();
 }

 // Catalogs are snapshots. A successful import replaces the snapshot in the project.
 public sealed class ProductCatalog {
  public const string BatchTarget="catalog-item";
  internal const int MaxRows=10000,MaxCharacters=2_000_000;
  internal static readonly StringComparer Codes=StringComparer.OrdinalIgnoreCase;
  public string SourceName,SheetName;
  public bool Header;
  public ColumnBinding CodeColumn,NameColumn;
  public List<ColumnBinding> Bindings=new();
  public List<ProductCatalogEntry> Entries=new();

  internal static int BatchColumn(List<ColumnBinding> bindings)=>
   bindings.Find(binding=>binding.Target==BatchTarget&&binding.Column>=0)?.Column??-1;

  public static ProductCatalogImport Import(DataTableSource table,bool header,int codeColumn,int nameColumn,
      IReadOnlyDictionary<string,int> columns,LabelSettings template,string sourceName){
   int width=0;
   foreach(var row in table.Rows)width=Math.Max(width,row.Length);
   if(codeColumn<0||codeColumn>=width||nameColumn< -1||nameColumn>=width||columns.Count==0||
      columns.Count>TemplateInput.MaximumCount)throw InvalidMapping();
   var catalog=new ProductCatalog{
    SourceName=Path.GetFileName(sourceName),SheetName=table.Name,Header=header,
    CodeColumn=Describe(table,header,codeColumn),NameColumn=nameColumn<0?null:Describe(table,header,nameColumn)
   };
   var inputs=new List<TemplateInput>();
   foreach(var input in template.Inputs){
    if(!columns.TryGetValue(input.Id,out int column))continue;
    if(column<0||column>=width)throw InvalidMapping();
    inputs.Add(input);
    catalog.Bindings.Add(Describe(table,header,column,input.Id));
   }
   if(inputs.Count!=columns.Count)throw InvalidMapping();
   var result=new ProductCatalogImport();
   catalog.Entries=ReadEntries(table,header,codeColumn,nameColumn,result.Issues,(row,entry,issue)=>{
    entry.Values=new string[inputs.Count];
    for(int i=0;i<inputs.Count;i++){
     int column=catalog.Bindings[i].Column;
     if(!inputs[i].TryNormalize(Cell(table,row,column),true,out entry.Values[i],out string error))
      issue(column,inputs[i].NamedError(error));
    }
   });
   if(result.Issues.Count==0){
    catalog.Validate();
    result.Catalog=catalog;
   }
   return result;
  }

  internal static List<ProductCatalogEntry> ReadEntries(DataTableSource table,bool header,int codeColumn,int nameColumn,
      List<BatchInputIssue> issues,Action<int,ProductCatalogEntry,Action<int,string>> readValues){
   var entries=new List<ProductCatalogEntry>();
   var seen=new Dictionary<string,int>(Codes);
   var duplicateFirstRows=new HashSet<int>();
   long characters=0;
   for(int index=header?1:0;index<table.Rows.Count;index++){
    WorkContext.Report("Kontrolujem položky katalógu…",index,table.Rows.Count);
    var source=table.Rows[index];
    if(BatchData.IsBlankRow(source))continue;
    int number=table.SourceRow(index);
    void Issue(int column,string message)=>issues.Add(new BatchInputIssue{
     Row=number,Column=column,Message=message,Blocking=true
    });
    var entry=new ProductCatalogEntry{Row=number};
    var code=Cell(table,index,codeColumn);
    entry.Code=code.Value.Trim();
    bool hasCode=code.Error==null&&!string.IsNullOrEmpty(entry.Code);
    if(!hasCode)Issue(codeColumn,code.Error??Loc.T("Chýbajúci alebo neplatný identifikátor."));
    else if(!ValidText(entry.Code)){Issue(codeColumn,Loc.T("Neplatná hodnota katalógu."));hasCode=false;}
    if(hasCode&&!seen.TryAdd(entry.Code,number)){
     int first=seen[entry.Code];
     string format=Loc.T("Rovnaká hodnota je aj v riadku {0}.");
     if(duplicateFirstRows.Add(first))issues.Add(new BatchInputIssue{
      Row=first,Column=codeColumn,Message=entry.Code+" · "+string.Format(format,number),Blocking=true
     });
     Issue(codeColumn,entry.Code+" · "+string.Format(format,first));
    }
    var name=Cell(table,index,nameColumn);
    entry.Name=name.Value.Trim();
    if(name.Error!=null||!ValidText(entry.Name))Issue(nameColumn,name.Error??Loc.T("Neplatná hodnota katalógu."));
    readValues(index,entry,Issue);
    characters+=CharacterCount(entry);
    if(characters>MaxCharacters||entries.Count>=MaxRows)
     throw new InvalidDataException(Loc.T("Katalóg prekračuje limit veľkosti."));
    entries.Add(entry);
   }
   if(entries.Count==0)throw new InvalidDataException(Loc.T("Tabuľka nemá požadované záznamy."));
   issues.Sort((a,b)=>a.Row!=b.Row?a.Row.CompareTo(b.Row):a.Column.CompareTo(b.Column));
   return entries;
  }

  internal static TemplateInputValue Cell(DataTableSource table,int row,int column)=>new(
   BatchData.Value(table.Rows[row],column),table.InputKind(row,column),table.ErrorsFor(row)?.GetValueOrDefault(column));

  static ColumnBinding Describe(DataTableSource table,bool header,int column,string target=null)=>new(){
   Target=target,Column=column,HeaderName=header?BatchData.Value(table.Rows[0],column).Trim():null
  };

  public List<ProductCatalogEntry> Find(string query,int limit=100)=>Find(Entries,query,limit);

  internal static List<ProductCatalogEntry> Find(List<ProductCatalogEntry> entries,string query,int limit){
   var results=new List<ProductCatalogEntry>();
   string text=query?.Trim()??"";
   var exact=text.Length==0?null:entries.Find(entry=>Codes.Equals(entry.Code,text));
   if(exact!=null&&limit>0)results.Add(exact);
   var comparison=CultureInfo.InvariantCulture.CompareInfo;
   foreach(var entry in entries){
    if(results.Count>=limit)break;
    if(entry==exact)continue;
    if(text.Length==0||entry.Code.Contains(text,StringComparison.OrdinalIgnoreCase)||
       comparison.IndexOf(entry.Name,text,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)
     results.Add(entry);
   }
   return results;
  }

  internal Dictionary<string,ProductCatalogEntry> IndexByCode(){
   var index=new Dictionary<string,ProductCatalogEntry>(Entries.Count,Codes);
   foreach(var entry in Entries){
    WorkContext.Check();
    index.Add(entry.Code,entry);
   }
   return index;
  }

  public Dictionary<string,TemplateInputValue> ValuesFor(ProductCatalogEntry entry){
   var values=new Dictionary<string,TemplateInputValue>(StringComparer.Ordinal);
   for(int i=0;i<Bindings.Count;i++)values.Add(Bindings[i].Target,entry.ValueAt(i));
   return values;
  }

  internal long MemoryCost(){
   long size=0;
   foreach(var row in Entries)size+=64+24L*Bindings.Count+2*CharacterCount(row);
   return size;
  }

  internal void Validate(){
   if(string.IsNullOrWhiteSpace(SourceName)||SourceName.Length>260||SheetName?.Length>100||
      !ValidColumn(CodeColumn)||NameColumn!=null&&!ValidColumn(NameColumn)||
      Bindings==null||Bindings.Count<1||Bindings.Count>TemplateInput.MaximumCount||
      Entries==null||Entries.Count<1||Entries.Count>MaxRows)throw Invalid();
   var targets=new HashSet<string>(StringComparer.Ordinal);
   foreach(var binding in Bindings)
    if(!ValidColumn(binding)||!TemplateInput.IsId(binding.Target)||!targets.Add(binding.Target))throw Invalid();
   ValidateEntries(Entries,Bindings.Count);
  }

  internal static void ValidateEntries(List<ProductCatalogEntry> entries,int columns){
   if(entries==null||entries.Count<1||entries.Count>MaxRows)throw Invalid();
   var codes=new HashSet<string>(Codes);
   long characters=0;
   int previous=0;
   foreach(var entry in entries){
    WorkContext.Check();
    if(entry==null||entry.Row<=previous||string.IsNullOrWhiteSpace(entry.Code)||!ValidText(entry.Code)||
       !codes.Add(entry.Code)||!ValidText(entry.Name)||entry.Values==null||entry.Values.Length!=columns||
       !Array.TrueForAll(entry.Values,ValidText)||
       entry.Kinds!=null&&(entry.Kinds.Length!=columns||!Array.TrueForAll(entry.Kinds,kind=>Enum.IsDefined(kind)))||
       entry.SourceErrors!=null&&(entry.SourceErrors.Length!=columns||!Array.TrueForAll(entry.SourceErrors,error=>error==null||ValidText(error))))
     throw Invalid();
    previous=entry.Row;
    characters+=CharacterCount(entry);
    if(characters>MaxCharacters)throw Invalid();
   }
  }

  static bool ValidColumn(ColumnBinding binding)=>binding!=null&&binding.Column>=0&&binding.Column<256&&
   (binding.HeaderName==null||ValidText(binding.HeaderName));
  internal static bool ValidText(string value){
   if(value==null||value.Length>4000)return false;
   try{XmlConvert.VerifyXmlChars(value);return true;}
   catch(XmlException){return false;}
  }
  static long CharacterCount(ProductCatalogEntry entry){
   long count=entry.Code.Length+entry.Name.Length;
   foreach(string value in entry.Values)count+=value.Length;
   if(entry.SourceErrors!=null)foreach(string error in entry.SourceErrors)count+=error?.Length??0;
   return count;
  }
  static InvalidDataException InvalidMapping()=>new(Loc.T("Vyberte stĺpec kódu a namapujte aspoň jeden vstup."));
  static InvalidDataException Invalid()=>new(Loc.T("Neplatný katalóg položiek."));
 }
}
