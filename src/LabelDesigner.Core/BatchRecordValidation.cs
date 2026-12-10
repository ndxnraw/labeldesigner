using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public static partial class BatchData {
  public static BatchRecord Record(LabelSettings template,string[] row,List<ColumnBinding> mappings,
      int quantityColumn,int index,int rowNumber,DateTime instant) {
   int catalogColumn=ProductCatalog.BatchColumn(mappings);
   var catalog=catalogColumn>=0&&template.CatalogLink==null?template.Catalog:null;
   return Record(template,row,mappings,quantityColumn,index,rowNumber,instant,false,
    catalogColumn:catalogColumn,catalog:catalog,catalogIndex:catalog?.IndexByCode());
  }

  internal static BatchRecord Record(LabelSettings template,string[] row,List<ColumnBinding> mappings,
      int quantityColumn,int index,int rowNumber,DateTime instant,bool csv,TextInputKind[] inputKinds=null,
      IReadOnlyDictionary<int,string> worksheetErrors=null,int catalogColumn=-1,ProductCatalog catalog=null,
      IReadOnlyDictionary<string,ProductCatalogEntry> catalogIndex=null) {
   var record=new BatchRecord { Row=rowNumber, PreparedAt=instant };
   try {
    WorkContext.Check();
    ProductCatalogEntry item=null;
    if(catalogColumn>=0){
     string code=Value(row,catalogColumn).Trim();
     string error=catalog==null?Loc.T("Šablóna nemá katalóg položiek."):worksheetErrors?.GetValueOrDefault(catalogColumn);
     if(error==null){
      if(code.Length==0)error=Loc.T("Chýba kód položky.");
      else if(!catalogIndex.TryGetValue(code,out item)){
       string display=code.Length<=120?code:code[..119]+"…";
       error=string.Format(Loc.T("Kód položky „{0}“ v katalógu chýba."),display);
      }
     }
     if(error!=null){
      record.Count=0;
      record.AddIssue(catalogColumn,ProductCatalog.BatchTarget,error);
      return record;
     }
     record.CatalogCode=item.Code;
    }
    var label=JobPreparation.CloneForPreparation(template);
    var columns=new Dictionary<string,int>(StringComparer.Ordinal);
    var namedValues=item==null?new Dictionary<string,TemplateInputValue>(StringComparer.Ordinal):catalog.ValuesFor(item);
    foreach(string id in namedValues.Keys)columns.Add(TemplateInput.Target(id),catalogColumn);
    var kinds=new Dictionary<int,TextInputKind>();
    string requestedLanguage=null;
    foreach(var binding in mappings) {
     if(binding.Column<0||binding.Target==ProductCatalog.BatchTarget)continue;
     if(TemplateInput.TryTarget(binding.Target,out string inputId)){
      string raw=Value(row,binding.Column);
      string error=csv&&binding.Column>=row.Length?Loc.T("V riadku chýba namapovaný stĺpec."):
       worksheetErrors?.GetValueOrDefault(binding.Column);
      namedValues[inputId]=new(raw,inputKinds!=null&&binding.Column<inputKinds.Length?inputKinds[binding.Column]:TextInputKind.Text,error);
      columns[binding.Target]=binding.Column;
      continue;
     }
     bool language=binding.Target==LabelLanguages.BatchTarget;
     if(language&&label.Languages==null)continue;
     bool element=Elements.TryFieldIndex(binding.Target,out int field);
     if(element&&(LabelLanguages.Translated(label,field)||FieldCalculation.ForField(label,field)!=null||
        NamedInputBinding.ForField(label,field)!=null))continue;
     string value=Value(row,binding.Column);
     string issue=csv&&binding.Column>=row.Length?Loc.T("V riadku chýba namapovaný stĺpec."):
      value.StartsWith("!ERROR:",StringComparison.Ordinal)?value:null;
     if(issue!=null)record.AddIssue(binding.Column,binding.Target,issue);
     columns[binding.Target]=binding.Column;
     if(element&&inputKinds!=null&&binding.Column<inputKinds.Length)kinds[field]=inputKinds[binding.Column];
     if(language)requestedLanguage=issue==null?value:"";
     else SetBoundValue(label,binding.Target,issue==null?value:"");
    }
    var outputCulture=LabelDataFormat.HasFields(label)?LabelDataFormat.CultureFor(template,requestedLanguage):null;
    var inputs=TemplateInputResolution.Resolve(label,namedValues,(id,message)=>{
     string target=TemplateInput.Target(id);
     record.AddIssue(columns.GetValueOrDefault(target,-1),target,message);
    });
    LabelLanguages.Resolve(label,requestedLanguage,(field,message)=>record.AddIssue(
     columns.TryGetValue(LabelLanguages.BatchTarget,out int column)?column:-1,Elements.FieldTarget(field),message));

    if(quantityColumn>=0) {
     int count;
     if(!int.TryParse(Value(row,quantityColumn),NumberStyles.Integer,CultureInfo.InvariantCulture,out count)
         ||count<1||count>10000) {
      record.AddIssue(quantityColumn,"quantity",Loc.T("Neplatný počet etikiet"));
      record.Count=0;
     }else record.Count=count;
    }

    var values=Variables(template,index,instant);
    record.VariableValues=JobPreparation.Describe(values);
    Func<string,string,string> resolve=(target,value)=>{
     try{return XmlConvert.VerifyXmlChars(Expand(value,values));}
     catch(InvalidDataException ex){AddFieldIssue(record,columns,target,ex.Message);return "";}
     catch(XmlException){AddFieldIssue(record,columns,target,Loc.T("Hodnota obsahuje nepovolený znak."));return "";}
    };
    var mainBinding=NamedInputBinding.ForField(label,-1);
    if(mainBinding==null)label.Ean=resolve("code",label.Ean);
    foreach(var ai in label.ApplicationIdentifiers)
     if(mainBinding==null||Engine.IsGs1(label)&&ai.AI!=mainBinding.ApplicationIdentifier)ai.Data=resolve("code",ai.Data);
    for(int i=0;i<label.Texts.Count;i++) {
     if(FieldCalculation.ForField(label,i)!=null||NamedInputBinding.ForField(label,i)!=null)continue;
     var text=label.Texts[i];
     try {
      // A formatted source cell is a literal typed value.
      if(outputCulture!=null&&columns.ContainsKey(Elements.FieldTarget(i))&&LabelDataFormat.ForField(label,i)!=null)XmlConvert.VerifyXmlChars(text.Text);
      else Expand(text,values);
     }
     catch(InvalidDataException ex){AddFieldIssue(record,columns,"text:"+i,ex.Message);StyledText.ReplaceField(text,"");}
     catch(XmlException){AddFieldIssue(record,columns,"text:"+i,Loc.T("Hodnota obsahuje nepovolený znak."));StyledText.ReplaceField(text,"");}
    }
    for(int i=0;i<label.Symbols.Count;i++) {
     var symbol=label.Symbols[i];
     string target="symbol:"+i;
     var binding=NamedInputBinding.ForField(label,-3-i);
     if(symbol.Matrix!=null&&binding==null)symbol.Matrix.Data=resolve(target,symbol.Matrix.Data);
     if(symbol.Code!=null) {
      if(binding==null)symbol.Code.Ean=resolve(target,symbol.Code.Ean);
      foreach(var ai in symbol.Code.ApplicationIdentifiers)
       if(binding==null||QuickPrint.UsesAiLines(label,-3-i)&&ai.AI!=binding.ApplicationIdentifier)ai.Data=resolve(target,ai.Data);
     }
    }
    void BindingProblem(int field,BoundArtworkInput input,string message)=>record.AddIssue(
     columns.GetValueOrDefault(Elements.FieldTarget(field),columns.GetValueOrDefault(TemplateInput.Target(input.Binding.InputId),-1)),
     Elements.FieldTarget(field),input.Describe(template,Elements.SourceIndex(label,field),message));
    var bound=NamedInputBinding.Apply(label,inputs,kinds,BindingProblem);
    foreach(var pair in bound)
     if(columns.TryGetValue(TemplateInput.Target(pair.Value.Binding.InputId),out int column))
      columns[Elements.FieldTarget(pair.Key)]=column;
    string Describe(int field,string message){
     int original=Elements.SourceIndex(label,field);
     return bound.TryGetValue(original,out var input)?input.Describe(template,original,message):message;
    }
    FieldCalculation.Apply(label,kinds,inputs,index=>record.Issues.Exists(issue=>issue.Blocking&&issue.Target==Elements.FieldTarget(index)),
     (field,source,id,message)=>{
      string input=id!=null?TemplateInput.Target(id):source>=0?Elements.FieldTarget(source):null;
      int column=input==null?-1:record.Issues.Find(issue=>issue.Target==input&&issue.Blocking&&issue.Column>=0)?.Column??
       columns.GetValueOrDefault(input,-1);
      record.AddIssue(column,Elements.FieldTarget(field),message);
     });
    if(JobPreparation.HasDynamicArtwork(label)){
     var ruleErrors=new HashSet<(int Column,string Message)>();
     var hidden=JobPreparation.ProjectArtwork(label,values,inputs,index=>record.Issues.Exists(issue=>issue.Blocking&&issue.Target==Elements.FieldTarget(index)),
      (index,message)=>ruleErrors.Add((index!=-2&&columns.TryGetValue(Elements.FieldTarget(index),out int column)?column:-1,message)));
     if(hidden.Count>0){
      record.Issues.RemoveAll(issue=>Elements.TryFieldIndex(issue.Target,out int index)&&hidden.Contains(index));
      record.Error=record.Issues.Find(issue=>issue.Blocking)?.Message;
      var remap=new Dictionary<string,string>(StringComparer.Ordinal);
      foreach(int element in Elements.Indices(label))remap[Elements.FieldTarget(Elements.SourceIndex(label,element))]=Elements.FieldTarget(element);
      var filteredColumns=new Dictionary<string,int>(StringComparer.Ordinal);
      foreach(var pair in columns){
       if(TemplateInput.TryTarget(pair.Key,out _))filteredColumns[pair.Key]=pair.Value;
       else if(remap.TryGetValue(pair.Key,out string target))filteredColumns[target]=pair.Value;
      }
      columns=filteredColumns;
      foreach(var issue in record.Issues)if(issue.Target!=null&&remap.TryGetValue(issue.Target,out string target))issue.Target=target;
     }
     foreach(var error in ruleErrors)record.AddIssue(error.Column,null,error.Message);
    }
    List<(SymbolItem Symbol,LabelIssue Issue)> tableFailures=null;
    LabelTableInputs.Apply(label,inputs,(symbol,issue)=>(tableFailures??=new()).Add((symbol,issue)));
    if(outputCulture!=null)LabelDataFormat.ApplyFields(label,outputCulture,field=>
     kinds.GetValueOrDefault(Elements.SourceIndex(label,field)),
     (field,message)=>AddFieldIssue(record,columns,Elements.FieldTarget(field),Describe(field,message)));
    NamedInputBinding.ApplyAffixes(label,bound,BindingProblem);
    label.Variables.Clear();
    TextAutoLayout.Apply(label);
    VerticalStack.Apply(label);
    if(label.StackIssues!=null)foreach(var issue in label.StackIssues){
     string target=Elements.FieldTarget(issue.Element);
     record.AddIssue(columns.GetValueOrDefault(target,-1),target,issue.Message,issue.Blocking);
    }
    ValidatePreparedLabel(record,label,columns,Describe,
     field=>bound.ContainsKey(Elements.SourceIndex(label,field)),tableFailures);
   }catch(OperationCanceledException){throw;}
    catch(Exception ex){record.AddIssue(-1,null,ex.Message);}
   WorkContext.Check();
   return record;
  }

  static void SetBoundValue(LabelSettings label,string target,string value) {
   if(target=="code")label.Ean=value;
   else if(target.StartsWith("text:",StringComparison.Ordinal))
    StyledText.ReplaceField(label.Texts[int.Parse(target.Substring(5),CultureInfo.InvariantCulture)],value);
   else if(target.StartsWith("symbol:",StringComparison.Ordinal)) {
    var symbol=label.Symbols[int.Parse(target.Substring(7),CultureInfo.InvariantCulture)];
    if(symbol.Matrix!=null)symbol.Matrix.Data=value;
    else if(symbol.Code!=null)symbol.Code.Ean=value;
   }
  }

  static void AddFieldIssue(BatchRecord record,Dictionary<string,int> columns,string target,string message) {
   if(record.Issues.Exists(issue=>issue.Target==target&&issue.Blocking))return;
   int column;
   record.AddIssue(columns.TryGetValue(target,out column)?column:-1,target,message);
  }

  static void ValidatePreparedLabel(BatchRecord record,LabelSettings label,Dictionary<string,int> columns,
      Func<int,string,string> describe,Predicate<int> linked,List<(SymbolItem Symbol,LabelIssue Issue)> tableFailures) {
   try { Engine.Validate(label); }
   catch(OperationCanceledException){throw;}
   catch(Exception) {
    // Keep the usable artwork for the row inspector. The sanitized label
    // can only be assigned to the preview, never to the printable record.
    var invalidCodes=new List<int>();
    if(!label.HideBarcode&&!ValidField(record,columns,-1,describe,()=>{
     if(Engine.Module(label)<1)throw new InvalidDataException(Loc.T("Kód je pre zvolené rozlíšenie príliš úzky."));
    })) {
     invalidCodes.Add(-1);
     label.Ean="";
    }
    for(int i=0;i<label.Symbols.Count;i++){
     WorkContext.Check();
     var symbol=label.Symbols[i];
     if((symbol.Code!=null||symbol.Matrix!=null)&&!ValidField(record,columns,-3-i,describe,()=>{
      if(symbol.Code!=null)Engine.Validate(symbol.Code.Settings());
      if(symbol.Matrix!=null)Engine.ValidateMatrix(symbol,label.Dpi);
     }))invalidCodes.Add(-3-i);
    }
    if(invalidCodes.Count>0)Elements.Remove(label,invalidCodes);
    for(int i=0;i<label.Texts.Count;i++) {
     if(label.Texts[i].Text.Length<=4000)continue;
     AddFieldIssue(record,columns,"text:"+i,Loc.T("Text je príliš dlhý."));
     StyledText.ReplaceField(label.Texts[i],"");
    }
    Engine.Validate(label);
   }
   for(int i=0;i<label.Texts.Count;i++) {
    var text=label.Texts[i];
    bool bound=linked(i);
    if((!bound&&text.MinimumFitSize<=0&&text.Styles.Count==0)||LabelChecks.TextFits(text,label.Dpi,bound))continue;
    string target="text:"+i;
    string warning=Loc.T("Text sa nezmestí do poľa");
    string message=bound?describe(i,warning):QuickPrint.Name(label,i)+" — "+warning;
    record.AddIssue(columns.TryGetValue(target,out int column)?column:-1,target,message,false);
   }
   if(tableFailures!=null)foreach(var (symbol,issue) in tableFailures)
    AddTableIssue(issue,-3-label.Symbols.IndexOf(symbol));
   for(int i=0;i<label.Symbols.Count;i++)
    if(label.Symbols[i].Table!=null)
     foreach(var issue in LabelTableContent.Inspect(label.Symbols[i],-3-i))AddTableIssue(issue,issue.Element);
   if(record.Error==null)record.Label=label;
   else record.PartialPreview=label;

   void AddTableIssue(LabelIssue issue,int element){
    int column=issue.InputId==null?-1:columns.GetValueOrDefault(TemplateInput.Target(issue.InputId),-1);
    record.AddIssue(column,Elements.FieldTarget(element),issue.Message,issue.Blocking);
   }
  }

  static bool ValidField(BatchRecord record,Dictionary<string,int> columns,int field,Func<int,string,string> describe,Action validate) {
   try{validate();return true;}
   catch(OperationCanceledException){throw;}
   catch(Exception ex){AddFieldIssue(record,columns,Elements.FieldTarget(field),describe(field,ex.Message));return false;}
  }
 }
}
