using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string CatalogSessionTitle="Tlač viacerých položiek…";

  sealed class CatalogSessionRow(int number,CatalogQuickPrintJob job,QuickPrintSelection values){
   public int Number {get;}=number;
   public CatalogQuickPrintJob Job {get;}=job;
   public QuickPrintSelection Values {get;set;}=values;
   public bool Submitted {get;set;}
   public bool Ready=>Values.Quantity>0&&Values.Failure==null&&Values.Draft?.CanPrint==true;
   public LabelLayoutVariant Variant=>LabelLayoutVariant.Find(Job.Template,Values.LayoutVariantId);
   public string TemplateName=>Variant is { } variant?Job.TemplateName+" · "+variant.Name:Job.TemplateName;

   public BatchRecord CreateRecord(){
    var draft=Values.Draft;
    var profile=Values.MediaProfile;
    var media=new BatchTemplateFormat(TemplateName,profile?.Printer,profile?.DisplayName,draft.Label){
     MediaSnapshot=profile==null?null:ProjectXml.Encode(profile)
    };
    return draft.CreateRecord(Values.Quantity,Number,media);
   }
  }

  void ShowCatalogPrintSession(){
   var instant=DateTime.Now;
   var rows=new List<CatalogSessionRow>();
   int nextNumber=1;
   using var dialog=FeatureForm(CatalogSessionTitle,1120,700);
   var root=Rows();dialog.Controls.Add(root);
   var summary=Description("");
   summary.Name="catalogSessionSummary";
   root.SizeChanged+=delegate{summary.MaximumSize=new Size(Math.Max(1,root.ClientSize.Width-root.Padding.Horizontal),0);};
   ManagementLayout.AddRow(root,summary);
   var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
   content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
   content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
   ManagementLayout.AddRow(root,content,SizeType.Percent);
   var grid=OutputListGrid("catalogSessionRows",dialog.Text);
   grid.Dock=DockStyle.Fill;
   grid.VirtualMode=true;
   foreach(var (name,heading) in new[]{("row","Riadok"),("item","Položky katalógu"),("template","Šablóna"),
    ("media","Profil média"),("quantity","Počet etikiet"),("status","Stav")})OutputListColumn(grid,name,heading);
   grid.Columns["row"].FillWeight=45;
   grid.Columns["item"].FillWeight=145;
   grid.Columns["quantity"].FillWeight=78;
   content.Controls.Add(grid,0,0);
   var details=Rows();details.Padding=Padding.Empty;
   var itemTitle=Description("");
   itemTitle.Name="catalogSessionPreviewTitle";
   itemTitle.AutoSize=false;
   itemTitle.AutoEllipsis=true;
   itemTitle.Height=itemTitle.Font.Height+4;
   itemTitle.FontChanged+=delegate{itemTitle.Height=itemTitle.Font.Height+4;};
   ManagementLayout.AddRow(details,itemTitle);
   var picture=new PictureBox{BackColor=Color.White,Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,
    Name="catalogSessionPreview",AccessibleName=Loc.T("Náhľad etikety")};
   ManagementLayout.AddRow(details,picture,SizeType.Percent);
   var issues=new TextBox{ReadOnly=true,Multiline=true,Height=96,ScrollBars=ScrollBars.Vertical,
    Name="catalogSessionIssues",AccessibleName=Loc.T("Výsledok kontroly položky")};
   ManagementLayout.AddRow(details,issues);
   content.Controls.Add(details,1,0);
   using var preview=new BatchPreview(picture,message=>issues.AppendText(Environment.NewLine+message));
   bool updating=false;
   Button edit=null,remove=null,print=null;
   CatalogSessionRow Selected()=>grid.CurrentRow is { } row&&row.Index<rows.Count?rows[row.Index]:null;

   void Edit(CatalogSessionRow row,LabelIssue issue=null){
    if(row==null||row.Submitted)return;
    try{
     var selection=RunQuickPrint(dialog,row.Job.Template,row.Job,instant,row.Values,
      issue??(row.Values.Quantity==0?null:row.Values.Draft?.SourceIssues().Find(problem=>problem.Blocking)));
     if(selection==null)return;
     row.Values=selection;
     Refresh(row);
    }catch(Exception error){Error(error);}
   }

   var add=Btn(Loc.T("Pridať položku…"),delegate{
    try{
     var job=SelectCatalogPrintJob(dialog);
     if(job==null)return;
     var values=RunQuickPrint(dialog,job.Template,job,instant);
     if(values==null)return;
     var row=new CatalogSessionRow(nextNumber++,job,values);
     rows.Add(row);
     Refresh(row);
    }catch(Exception error){Error(error);}
   },HeaderIcon.Library);
   add.Name="addCatalogSessionItem";
   edit=Btn(Loc.T("Náhľad a úprava…"),()=>Edit(Selected()),HeaderIcon.Visibility);
   edit.Name="editCatalogSessionItem";
   remove=Btn(Loc.T("Odstrániť"),delegate{
    var row=Selected();
    if(row==null||row.Submitted)return;
    int index=grid.CurrentRow.Index;
    rows.RemoveAt(index);
    Refresh(rows.Count>0?rows[Math.Min(index,rows.Count-1)]:null);
   },HeaderIcon.Delete);
   remove.Name="removeCatalogSessionItem";
   print=Btn(Loc.T("Tlačiť podľa média…"),Print,HeaderIcon.Print);
   print.Name="printCatalogSession";
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   foreach(var button in new[]{add,edit,remove,print,close})actions.AddAction(button);
   ManagementLayout.AddRow(root,actions);
   dialog.CancelButton=close;

   void Refresh(CatalogSessionRow current){
    updating=true;
    try{
     grid.RowCount=rows.Count;
     if(current!=null){int index=rows.IndexOf(current);if(index>=0)grid.CurrentCell=grid.Rows[index].Cells[0];}
     grid.Invalidate();
    }finally{updating=false;}
    var pending=rows.Where(row=>!row.Submitted).ToList();
    long count=pending.Sum(row=>(long)row.Values.Quantity);
    int errors=pending.Count(row=>!row.Ready);
    print.Enabled=pending.Count>0&&errors==0&&count<=OutputPlan.MaxLabels;
    summary.Text=rows.Count==0?Loc.T("Pridajte položky pre túto tlačovú reláciu."):
     string.Format(Loc.T("Na odoslanie {0} položiek · Etikety {1} · Chyby {2} · Odoslané {3}"),pending.Count,count,errors,rows.Count-pending.Count);
    if(count>OutputPlan.MaxLabels)summary.Text+=Environment.NewLine+Loc.T("Najviac 10000 etikiet");
    UpdateSelection();
   }

   void UpdateSelection(){
    if(updating)return;
    var row=Selected();
    edit.Enabled=remove.Enabled=row!=null&&!row.Submitted;
    itemTitle.Text=row==null?"":row.Job.CatalogName+" · "+row.Job.Item;
    var draft=row?.Values.Draft;
    var messages=new List<string>();
    if(row!=null){
     if(row.Values.Quantity==0)messages.Add(Loc.T(QuickPrintQuantityError));
     if(row.Values.Failure!=null)messages.Add(row.Values.Failure);
     var mediaWarning=MissingLayoutVariantProfile(row.Variant,row.Values.MediaProfile);
     if(mediaWarning!=null)messages.Add(mediaWarning);
     if(draft!=null)messages.AddRange(draft.Issues.Select(issue=>issue.ToString()));
    }
    issues.Text=string.Join(Environment.NewLine,messages);
    preview.RequestImage(draft==null?null:()=>QuickPrintImage(draft));
   }

   void Print(){
    var pending=rows.Where(row=>!row.Submitted).ToArray();
    try{
     if(!print.Enabled||!RunWork(dialog,"plan-catalog-session","Pripravujem tlačovú úlohu…",
        ()=>BatchProcessing.PlanByMedia(pending.Select(row=>row.CreateRecord()).ToList()),out var jobs))return;
     var byNumber=pending.ToDictionary(row=>row.Number);
     var current=Selected();
     LabelIssue requested=null;
     ShowMediaJobList(dialog,jobs,true,(selector,job,repair)=>{
      var first=byNumber[job.Plan.Placements[0].Record];
      if(!SubmitCatalogMediaJob(selector,job,first.Values.MediaProfile,repair))return false;
      foreach(int number in job.Plan.Placements.Select(placement=>placement.Record).Distinct())byNumber[number].Submitted=true;
      return true;
     },issue=>requested=issue,trackSubmissions:true);
     if(requested!=null)byNumber.TryGetValue(requested.Record,out current);
     Refresh(current);
     if(requested!=null)Edit(current,requested);
    }catch(Exception error){Error(error);}
   }

   grid.CellValueNeeded+=delegate(object sender,DataGridViewCellValueEventArgs args){
    if(args.RowIndex<0||args.RowIndex>=rows.Count)return;
    var row=rows[args.RowIndex];
    args.Value=args.ColumnIndex switch{
     0=>row.Number,1=>row.Job.Item.ToString(),2=>row.TemplateName,
     3=>row.Values.MediaProfile?.DisplayName??Loc.T("Rozmery dokumentu"),4=>row.Values.QuantityText,
     5=>Loc.T(row.Submitted?"Odoslané":!row.Ready?"Chyba":row.Values.Draft.Issues.Count>0?"Upozornenie":"Pripravené"),_=>null
    };
   };
   grid.CurrentCellChanged+=delegate{UpdateSelection();};
   grid.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs args){if(args.RowIndex>=0)Edit(Selected());};
   ApplyColors(dialog);
   Refresh(null);
   dialog.Shown+=delegate{add.Focus();};
   dialog.ShowDialog(this);
  }

  bool SubmitCatalogMediaJob(Form owner,BatchMediaJob job,PrinterProfile profile,Action<LabelIssue> repair){
   using var preview=CreateJobPrintWindow(job.Media.Format,job.Plan,repair,routedMedia:true,mediaProfile:profile);
   var panel=(PrintPanel)preview.Controls[0];
   panel.LimitToSingleRun();
   bool submitted=false;
   string warning=null;
   preview.FormClosing+=delegate(object sender,FormClosingEventArgs args){if(panel.Sending)args.Cancel=true;};
   panel.PrintSubmitted+=message=>{submitted=true;warning=message;preview.DialogResult=DialogResult.OK;};
   preview.ShowDialog(owner);
   if(warning!=null)UiMessageBox.Show(owner,warning,Loc.T("Tlačiť"));
   return submitted;
  }
 }
}
