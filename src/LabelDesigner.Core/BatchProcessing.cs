using System;
using System.Collections.Generic;


namespace EanEtikety {
 public static partial class BatchProcessing {
  public static List<BatchRecord> Prepare(LabelSettings template,DataTableSource table,bool header,List<ColumnBinding> bindings,int quantity,int generated,DateTime instant){
   var reader=new RecordReader(template,bindings);
   int start=table!=null&&header&&table.Rows.Count>0?1:0,count=table==null?generated:table.Rows.Count-start;
   if(count<0||count>10000)throw new InvalidOperationException(Loc.T("Najviac 10000 záznamov"));
   var result=new List<BatchRecord>();
   bool csv=table!=null&&table.HasCsvLineNumbers;
   int uniqueColumn=table==null?-1:template.Batch.UniqueColumn;
   var identifiers=uniqueColumn<0?null:new Dictionary<string,BatchRecord>(StringComparer.Ordinal);
   for(int i=0;i<count;i++){
    WorkContext.Report("Pripravujem záznamy…",i,count);
    int rowIndex=start+i;
    var row=table==null?new string[0]:table.Rows[rowIndex];
    if(reader.UsesCatalog&&table!=null&&BatchData.IsBlankRow(row))continue;
    int number=table==null?i+1:table.SourceRow(rowIndex);
    var record=reader.Read(table,row,rowIndex,quantity,result.Count,number,instant,csv);
    result.Add(record);
    if(identifiers!=null)CheckUnique(record,row,uniqueColumn,identifiers);
   }
   WorkContext.Report("Pripravujem záznamy…",count,count);return result;
  }

  sealed class RecordReader {
   readonly List<ColumnBinding> bindings;
   readonly int catalogColumn;
   readonly ProductCatalog catalog;
   readonly Dictionary<string,ProductCatalogEntry> catalogIndex;
   public readonly LabelSettings Format;
   public bool UsesCatalog=>catalogColumn>=0;

   public RecordReader(LabelSettings template,List<ColumnBinding> bindings){
    this.bindings=bindings;
    catalogColumn=ProductCatalog.BatchColumn(bindings);
    catalog=UsesCatalog&&template.CatalogLink==null?template.Catalog:null;
    catalogIndex=catalog?.IndexByCode();
    Format=template.WithoutEditorReference().WithoutCatalog();
    if(Format.Batch.Presets.Count>0||Format.Batch.TemplateRules.Count>0){
     Format=ProjectXml.Clone(Format);
     Format.Batch.Presets.Clear();
     Format.Batch.ActivePresetName=null;
     Format.Batch.TemplateRules.Clear();
    }
   }

   public BatchRecord Read(DataTableSource table,string[] row,int rowIndex,int quantity,int index,int number,DateTime instant,bool csv){
    var record=BatchData.Record(Format,row,bindings,quantity,index,number,instant,csv,
     table?.InputKinds(rowIndex),table?.ErrorsFor(rowIndex),catalogColumn,catalog,catalogIndex);
    if(record.Label!=null&&record.Label.HideBarcode&&record.Label.Symbols.Count==0&&
        !record.Label.Texts.Exists(text=>!string.IsNullOrWhiteSpace(text.Text))){
     record.AddIssue(-1,null,Loc.T("Dokument neobsahuje nič na tlač."));
     record.PartialPreview=record.Label;record.Label=null;
    }
    return record;
   }
  }
  static void CheckUnique(BatchRecord record,string[] row,int column,Dictionary<string,BatchRecord> identifiers){
   string key=BatchData.Value(row,column);
   if(string.IsNullOrWhiteSpace(key)||key.StartsWith("!ERROR:",StringComparison.Ordinal))return;
   BatchRecord first;
   if(!identifiers.TryGetValue(key,out first)){identifiers.Add(key,record);return;}
   string format=Loc.T("Rovnaká hodnota je aj v riadku {0}.");
   if(!first.Issues.Exists(issue=>issue.Target=="unique"))
    first.AddIssue(column,"unique",string.Format(format,record.Row),false);
   record.AddIssue(column,"unique",string.Format(format,first.Row),false);
  }
  public static List<string> CheckOutput(OutputPlan plan){
   var report=PreflightReport.Inspect(plan);report.EnsureValid();return report.Messages();
  }
 }

}
