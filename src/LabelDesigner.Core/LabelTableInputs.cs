using System;
using System.Collections.Generic;

namespace EanEtikety {
 internal static class LabelTableInputs {
  internal static bool HasBindings(LabelSettings label)=>label.Symbols?.Exists(symbol=>
   symbol?.Table?.Rows?.Exists(row=>row?.Left?.InputId!=null||row?.Right?.InputId!=null)==true)==true;

  internal static bool UsesInput(SymbolItem symbol,string inputId)=>inputId!=null&&
   symbol?.Table?.Rows?.Exists(row=>row?.Left?.InputId==inputId||row?.Right?.InputId==inputId)==true;

  internal static void Apply(LabelSettings label,IReadOnlyDictionary<string,ResolvedInput> inputs,
      Action<SymbolItem,LabelIssue> report){
   for(int index=0;index<label.Symbols.Count;index++){
    var symbol=label.Symbols[index];
    if(symbol.Table==null)continue;
    for(int row=0;row<symbol.Table.Rows.Count;row++){
     var cells=symbol.Table.Rows[row];
     Resolve(cells.Left,row,0);
     Resolve(cells.Right,row,1);
    }

    void Resolve(LabelTableCell cell,int row,int column){
     WorkContext.Check();
     if(cell.InputId is not string id)return;
     cell.SourceInputId=id;
     cell.InputId=null;
     if(!inputs.TryGetValue(id,out var value)){
      report(symbol,new LabelIssue{
       Element=-3-index,InputId=id,Blocking=true,
       Message=LabelTableContent.DescribeCell(row,column,Loc.T("Pomenovaný vstup už nie je dostupný."))
      });
     }
     cell.Text=value?.Valid==true?value.Value:"";
    }
   }
  }
 }
}
