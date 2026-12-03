using System;
using System.Collections.Generic;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  static DataGridView OutputListGrid(string name,string title)=>new(){
   Name=name,AccessibleName=title,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
   MultiSelect=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
   AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill
  };

  static void OutputListColumn(DataGridView grid,string name,string caption){
   grid.Columns[grid.Columns.Add(name,Loc.T(caption))].SortMode=DataGridViewColumnSortMode.NotSortable;
  }

  void ShowMediaJobList(Form parent,IReadOnlyList<BatchMediaJob> jobs,bool printing,
      Func<Form,BatchMediaJob,Action<LabelIssue>,bool> openJob,Action<LabelIssue> navigate,bool trackSubmissions=false){
   using var dialog=FeatureForm("Úlohy podľa média",960,535);
   var root=Rows();dialog.Controls.Add(root);
   ManagementLayout.AddRow(root,Description(printing?"Otvorte náhľad vybranej úlohy a pred tlačou skontrolujte vložené médium.":
    "Vyberte skupinu etikiet na export."));
   var list=OutputListGrid(trackSubmissions?"catalogSessionMediaJobs":"batchMediaJobs",dialog.Text);
   foreach(string name in new[]{"Šablóny","Rozmery dokumentu","Profil média","Tlačiareň","Počet etikiet"})OutputListColumn(list,name,name);
   if(trackSubmissions)OutputListColumn(list,"status","Stav");
   foreach(var job in jobs){
    int row=list.Rows.Add(string.Join(", ",job.Templates),$"{job.Plan.Width:0.##} × {job.Plan.Height:0.##} mm",
     job.Media.MediaProfile??Loc.T("Rozmery dokumentu"),job.Media.Printer??"–",job.Plan.Placements.Count);
    if(trackSubmissions)list.Rows[row].Cells["status"].Value=Loc.T("Pripravené");
   }
   ManagementLayout.AddRow(root,list,SizeType.Percent);
   var sent=new HashSet<int>();
   bool CanOpen()=>list.CurrentRow!=null&&!sent.Contains(list.CurrentRow.Index);
   void Repair(LabelIssue issue){if(dialog.IsDisposed)return;dialog.Close();navigate(issue);}
   var open=Btn(Loc.T(printing?"Otvoriť náhľad tlače":"Exportovať vybranú skupinu…"),delegate{
    if(!CanOpen())return;
    int index=list.CurrentRow.Index;
    try{
     if(!openJob(dialog,jobs[index],Repair)||!trackSubmissions)return;
     sent.Add(index);
     list.Rows[index].Cells["status"].Value=Loc.T("Odoslané");
     if(index+1<jobs.Count&&!sent.Contains(index+1))list.CurrentCell=list.Rows[index+1].Cells[0];
    }catch(Exception error){Error(error);}
   },printing?HeaderIcon.Print:HeaderIcon.Export);
   open.Name=trackSubmissions?"openCatalogMediaJob":"openBatchMediaJob";
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(open);actions.AddAction(close);ManagementLayout.AddRow(root,actions);
   list.CurrentCellChanged+=delegate{open.Enabled=CanOpen();};
   open.Click+=delegate{if(!dialog.IsDisposed)open.Enabled=CanOpen();};
   list.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs args){if(args.RowIndex>=0)open.PerformClick();};
   open.Enabled=CanOpen();
   dialog.AcceptButton=open;dialog.CancelButton=close;
   ApplyColors(dialog);dialog.ShowDialog(parent);
  }
 }
}
