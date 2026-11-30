using System;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public partial class MainForm {
 void AddBarcodeObject(){
  var settings=Read();
  if(settings.HideBarcode){ChangeDocument(s=>s.HideBarcode=false);preview.SelectElement(-1);return;}
  var symbol=new SymbolItem{X=settings.BarX+2,Y=settings.BarY+2,Width=settings.BarWidth,
   Height=ElementTransform.Get(settings,-1).Height,Rotation=settings.BarRotation,Code=BarcodeContent.From(settings)};
  EditBarcodeObject(-2,symbol);
 }
 void EditBarcodeObject(int index,SymbolItem symbol){
  var binding=SelectedInputBinding(index);
  using var f=FeatureForm("Čiarový kód",500,620);
  var p=FeatureStack(f);
  var types=Array.ConvertAll(MoreBarcodes.Kinds,MoreBarcodes.Name);
  var code=symbol.Code;
  var type=Choice(p,"Typ kódu",types,Array.IndexOf(MoreBarcodes.Kinds,code.Kind));
  var data=Input(p,"Obsah kódu",code.Ean);
  data.ReadOnly=binding!=null;
  var show=Check(p,"Zobraziť číslice",code.Digits);
  var gs1=Check(p,"GS1-128",code.Gs1Mode);
  var ai=new DataGridView{Height=220,AutoGenerateColumns=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
  ai.Columns.Add("ai","AI");
  ai.Columns.Add("data",Loc.T("Dáta"));
  foreach(var value in code.ApplicationIdentifiers){
   var row=ai.Rows[ai.Rows.Add(value.AI,value.Data)];
   if(binding?.ApplicationIdentifier is { } identifier&&value.AI==identifier)row.ReadOnly=true;
  }
  ai.UserDeletingRow+=delegate(object sender,DataGridViewRowCancelEventArgs args){
   if(args.Row.ReadOnly)args.Cancel=true;
  };
  StackAdd(p,ai);
  StackAdd(p,new Label{Text=Loc.T("Poradie riadkov určuje poradie identifikátorov GS1."),AutoSize=true,MaximumSize=new Size(430,0)});
  AddAccept(f,p,delegate{
   ai.EndEdit();
   code.Kind=MoreBarcodes.Kinds[type.SelectedIndex];
   if(binding==null)code.Ean=data.Text;
   code.Digits=show.Checked;
   code.Gs1Mode=gs1.Checked&&code.Kind==128;
   code.ApplicationIdentifiers.Clear();
   foreach(DataGridViewRow row in ai.Rows)
    if(!row.IsNewRow)code.ApplicationIdentifiers.Add(new AiValue{AI=Convert.ToString(row.Cells[0].Value),Data=Convert.ToString(row.Cells[1].Value)});
   if(binding==null)Engine.Validate(code.Settings());
   else Engine.ValidateDraft(code.Settings());
   ChangeDocument(s=>{
    if(index<=-3)s.Symbols[-3-index]=symbol;
    else{
     if(s.Symbols.Count>=20)throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));
     s.Symbols.Add(symbol);
    }
   });
   preview.SelectElement(index<=-3?index:-3-symbols.Count+1);
  });
  f.ShowDialog(this);
 }
}
}
