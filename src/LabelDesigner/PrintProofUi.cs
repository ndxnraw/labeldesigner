using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class PrintPanel {
  const string ProofTitle="Skúšobný výtlačok";
  ModernButton printProof;

  void BuildProofAction(FlowLayoutPanel tools){
   printProof=Button(Loc.T(ProofTitle)+"…",ChoosePrintProof);
   printProof.Name="printProof";
   printProof.Glyph=HeaderIcon.Print;
   printProof.Enabled=false;
   tools.Controls.Add(printProof);
  }

  bool CanPrepareProof()=>!closed&&!sending&&!busy&&!calibrationTargetMode&&
   currentReport!=null&&selectedPrinter!=null&&selectedPage!=null&&outputPlan.Placements.Count>0;

  void UpdateProofAction(){
   printProof.Visible=!calibrationTargetMode;
   printProof.Enabled=CanPrepareProof();
  }

  void ChoosePrintProof(){
   if(!CanPrepareProof())return;
   var job=outputPlan;
   try{
    var proof=ChooseProofPlacement(job);
    if(proof!=null&&ReferenceEquals(job,outputPlan)&&CanPrepareProof())
     RunPrintRequest(false,false,null,proof);
   }catch(Exception ex){info.Text=ex.Message;}
  }

  OutputPlan ChooseProofPlacement(OutputPlan job){
   var slots=job.ProofSlots(snapshot);
   var labels=job.PlacementsForPage(preview.Page);
   int selected=(int)detailIndex.Value-1;
   var active=selected>=0&&selected<labels.Count?labels[selected]:job.Placements[0];
   using var dialog=new Form{
    Name="proofPrintOptions",Text=Loc.T(ProofTitle),Font=Font,ClientSize=new Size(500,290),
    MinimumSize=new Size(380,290),AutoScaleMode=AutoScaleMode.Dpi,StartPosition=FormStartPosition.CenterParent,
    MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false
   };
   var viewport=new Panel{Dock=DockStyle.Fill};
   dialog.Controls.Add(viewport);
   var fields=ManagementLayout.ScrollRows(viewport);
   var record=ProofSelector(fields,"proofRecord",actualSizeSheet?"Etiketa":"Riadok dávky",actualSizeSheet||job.RecordCount>1);
   var placementIndices=new List<int>();
   var seen=new HashSet<int>();
   for(int i=0;i<job.Placements.Count;i++){
    int row=job.Placements[i].Record;
    if(!seen.Add(row))continue;
    placementIndices.Add(i);
    record.Items.Add(string.Format(Loc.T(actualSizeSheet?"Etiketa {0}":"Riadok dávky {0}"),row));
    if(row==active.Record)record.SelectedIndex=record.Items.Count-1;
   }
   var slot=ProofSelector(fields,"proofSlot","Políčko na hárku",snapshot.Layout.Enabled||snapshot.UsePaper||snapshot.Sheet);
   foreach(int number in slots){
    slot.Items.Add(string.Format(Loc.T("Políčko {0}"),number));
    if(number==active.Slot)slot.SelectedIndex=slot.Items.Count-1;
   }
   if(slot.SelectedIndex<0)slot.SelectedIndex=0;
   ManagementLayout.AddRow(fields,ManagementLayout.Description(
    "Vytlačí sa jedna etiketa. Pripravený počet etikiet zostane zachovaný."));
   var next=Button(Loc.T("Skontrolovať skúšobný výtlačok"),()=>dialog.DialogResult=DialogResult.OK);
   var cancel=Button(Loc.T("Zrušiť"),()=>dialog.DialogResult=DialogResult.Cancel);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(next);actions.AddAction(cancel);
   ManagementLayout.AddRow(fields,actions);
   dialog.AcceptButton=next;dialog.CancelButton=cancel;
   calibrationStyle?.Invoke(dialog);
   return dialog.ShowDialog(this)==DialogResult.OK
    ?job.CreateProof(snapshot,placementIndices[record.SelectedIndex],slots[slot.SelectedIndex]):null;
  }

  static ComboBox ProofSelector(TableLayoutPanel fields,string name,string caption,bool visible){
   var label=ManagementLayout.Description(caption);
   var control=new ModernComboBox{Name=name,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=label.Text};
   ManagementLayout.AddRow(fields,label);
   ManagementLayout.AddRow(fields,control);
   label.Visible=control.Visible=visible;
   return control;
  }

  void ApplyProofResult(PrintResult result){
   FinishPrintRequest();
   print.Enabled=currentReport!=null&&!currentReport.Blocking;
   if(result.Error!=null)info.Text=Loc.T("Tlač sa nepodarila: ")+result.Error;
   else if(result.RequiresReview)info.Text=Loc.T("Nastavenia alebo upozornenia sa zmenili. Skontrolujte výstup znova.");
   else if(result.Cancelled)info.Text=Loc.T("Tlač bola zrušená.");
   else if(result.Sent)info.Text=Loc.T("Skúšobný výtlačok bol odoslaný do tlačového systému Windows.");
   else if(result.Report!=null){
    var report=result.Report;
    info.Text=Loc.T(ProofTitle);
    using var dialog=new OutputReviewDialog(report,1,Loc.T("Vytlačiť skúšobnú etiketu"),printerName.Text,Font,FindForm()?.Icon,false);
    calibrationStyle?.Invoke(dialog);
    if(dialog.ShowDialog(this)==DialogResult.OK&&CanPrepareProof())
     RunPrintRequest(false,true,null,report.Plan,report.Fingerprint);
    else info.Text=Loc.T("Skúšobná tlač bola zrušená.");
   }
  }
 }
}
