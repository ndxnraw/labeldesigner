using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  const string ProjectSheetCommandTitle="Spoločný tlačový hárok…";

  void ShowProjectSheet(){
   if(activeProject==null||!CanSwitchProjects())return;
   CaptureActiveProject();
   var captions=openProjects.ToLookup(tab=>DocumentCaption(tab.Path,tab.Title),StringComparer.CurrentCultureIgnoreCase);
   var sources=openProjects.Select(tab=>{
    string caption=DocumentCaption(tab.Path,tab.Title);
    if(captions[caption].Count()>1)caption=tab.Path??tab.SourcePath??caption;
    return new ProjectSheetSource(caption,LabelLayoutVariant.Project(tab.Document,tab.Variant),tab==activeProject?1:0);
   }).ToArray();
   var active=sources[openProjects.IndexOf(activeProject)].Label;
   ShowProjectSheetDialog(sources,ProjectSheetFormat(active));
  }

  static LabelSettings ProjectSheetFormat(LabelSettings label){
   bool existingPaper=label.Layout.Enabled||label.UsePaper||label.Sheet;
   var format=new LabelSettings{
    Width=label.Width,Height=label.Height,Dpi=label.Dpi,HideBarcode=true,
    UsePaper=true,PaperPreset="Custom",PageWidth=existingPaper?label.PageWidth:210,
    PageHeight=existingPaper?label.PageHeight:297
   };
   if(label.Layout.Enabled){
    format.Layout=ProjectXml.Decode<SheetLayout>(ProjectXml.Encode(label.Layout));
    return format;
   }
   var layout=format.Layout;
   layout.Enabled=true;
   if(existingPaper){
    layout.Left=label.MarginX;layout.Top=label.MarginY;
    layout.Right=label.MarginRight;layout.Bottom=label.MarginBottom;
    layout.HorizontalGap=label.GapX;layout.VerticalGap=label.GapY;
   }
   layout.Columns=FitSheetAxis(format.PageWidth,layout.Left+layout.Right,format.Width,layout.HorizontalGap);
   layout.Rows=FitSheetAxis(format.PageHeight,layout.Top+layout.Bottom,format.Height,layout.VerticalGap);
   return format;
  }

  static int FitSheetAxis(double paper,double margins,double label,double gap)=>
   Math.Clamp((int)Math.Floor((paper-margins+gap+.001)/(label+gap)),1,100);

  (OutputPlan Plan,Bitmap Preview)? PrepareProjectSheet(Form owner,LabelSettings format,
    IReadOnlyList<ProjectSheetSource> sources,IReadOnlyCollection<int> freeSlots){
   var instant=DateTime.Now;
   bool prepared=RunWork(owner,"prepare-project-sheet","Pripravujem náhľad…",()=>{
    var plan=OutputPlan.CreateProjectSheet(sources,format,freeSlots,instant);
    using var scene=plan.Scene(0);
    return (plan,JobOutput.Raster(scene,120));
   },out var result);
   return prepared?result:null;
  }

  void PrintProjectSheet(Form owner,LabelSettings format,OutputPlan plan){
   using var window=CreateJobPrintWindow(format,plan,routedMedia:true,actualSizeSheet:true);
   window.Text="ND LabelDesigner — "+Loc.T("Spoločný tlačový hárok");
   var panel=(PrintPanel)window.Controls[0];
   window.FormClosing+=(_,e)=>{if(panel.Sending)e.Cancel=true;};
   panel.PrintSubmitted+=warning=>{
    status.Text=Loc.T("Úloha bola odoslaná do tlačového systému Windows.")+" "+warning;
    window.DialogResult=DialogResult.OK;
   };
   if(window.ShowDialog(owner)==DialogResult.OK)owner.DialogResult=DialogResult.OK;
  }

  void ExportProjectSheet(Form owner,OutputPlan plan){
   if(!RunWork(owner,"validate-project-sheet","Kontrolujem výstup…",()=>PreflightReport.Inspect(plan),out var report)||
     !ReviewExport(owner,report,"PDF",null))return;
   using var dialog=new SaveFileDialog{Filter="PDF|*.pdf",FileName="ND-LabelDesigner-Sheet"};
   if(showExportSave(dialog,owner)!=DialogResult.OK)return;
   string path=dialog.FileName;
   if(RunWork(owner,"export-project-sheet","Exportujem…",()=>{
    AtomicOutput.Save(path,temp=>SceneOutput.Pdf(temp,plan));
    return true;
   },out _))status.Text=Loc.T("Export uložený: ")+path;
  }
 }
}
