using System;using System.IO;using System.Collections.Generic;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public class VariableTypeChoice {public string Key{get;set;}public string Name{get;set;}}
public partial class MainForm {
 void EditSheet(){
  using var window=FeatureForm("Samolepiace hárky",580,495);
  window.MinimumSize=new Size(465,440);
  var snapshot=Read();
  var sheet=snapshot.Layout;
  var root=ManagementLayout.Rows();window.Controls.Add(root);
  var enabled=new CheckBox{Name="enableSheetGrid",Text=Loc.T("Viac etikiet na hárku"),Checked=sheet.Enabled,AutoSize=true};
  ManagementLayout.AddRow(root,enabled);
  var viewport=new Panel{Name="sheetSettingsViewport"};
  ManagementLayout.AddRow(root,viewport,SizeType.Percent);
  viewport.Margin=new Padding(0,0,0,4);
  var content=ManagementLayout.ScrollRows(viewport);
  content.Padding=new Padding(0,0,4,0);
  var paper=ManagementLayout.PairedFields(1);
  ManagementLayout.AddRow(content,paper);
  var width=Field(paper,0,0,"Šírka (mm)","Width",(decimal)snapshot.PageWidth,10,500,2);
  var height=Field(paper,0,1,"Výška (mm)","Height",(decimal)snapshot.PageHeight,10,500,2);
  width.AccessibleName=Loc.T("Šírka papiera (mm)");
  height.AccessibleName=Loc.T("Výška papiera (mm)");
  var gridSettings=ManagementLayout.PairedFields(5);
  gridSettings.Name="sheetGridSettings";
  ManagementLayout.AddRow(content,gridSettings);
  var columns=Field(gridSettings,0,0,"Stĺpce","Columns",sheet.Columns,1,100,0);
  var rows=Field(gridSettings,0,1,"Riadky","Rows",sheet.Rows,1,100,0);
  var first=Field(gridSettings,1,0,"Prvá voľná pozícia (od 1)","FirstSlot",sheet.FirstSlot+1,1,10000,0);
  var count=Field(gridSettings,1,1,"Počet etikiet","Count",sheet.Count,1,10000,0);
  var left=Field(gridSettings,2,0,"Ľavý okraj (mm)","Left",(decimal)sheet.Left,0,1000,2);
  var right=Field(gridSettings,2,1,"Pravý okraj (mm)","Right",(decimal)sheet.Right,0,1000,2);
  var top=Field(gridSettings,3,0,"Horný okraj (mm)","Top",(decimal)sheet.Top,0,1000,2);
  var bottom=Field(gridSettings,3,1,"Dolný okraj (mm)","Bottom",(decimal)sheet.Bottom,0,1000,2);
  var gapX=Field(gridSettings,4,0,"Vodorovná medzera (mm)","GapX",(decimal)sheet.HorizontalGap,0,1000,2);
  var gapY=Field(gridSettings,4,1,"Zvislá medzera (mm)","GapY",(decimal)sheet.VerticalGap,0,1000,2);
  gridSettings.Visible=enabled.Checked;
  enabled.CheckedChanged+=delegate{gridSettings.Visible=enabled.Checked;};

  var apply=Btn(Loc.T("Použiť"),delegate{
   try{
    sheet.Enabled=enabled.Checked;
    sheet.Columns=(int)columns.Value;sheet.Rows=(int)rows.Value;sheet.FirstSlot=(int)first.Value-1;sheet.Count=(int)count.Value;
    sheet.Left=(double)left.Value;sheet.Right=(double)right.Value;sheet.Top=(double)top.Value;sheet.Bottom=(double)bottom.Value;
    sheet.HorizontalGap=(double)gapX.Value;sheet.VerticalGap=(double)gapY.Value;
    snapshot.PageWidth=(double)width.Value;snapshot.PageHeight=(double)height.Value;
    snapshot.UsePaper=true;snapshot.PaperPreset="Custom";
    OutputPlan.ValidateLayout(snapshot);
    ChangeDocument(label=>{
     label.Layout=sheet;label.PageWidth=snapshot.PageWidth;label.PageHeight=snapshot.PageHeight;
     label.UsePaper=true;label.PaperPreset="Custom";
    });
    window.DialogResult=DialogResult.OK;
   }catch(Exception ex){UiMessageBox.Show(window,ex.Message,window.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  });
  var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
  var actions=new UiMessageBox.ActionRow();
  actions.AddAction(apply);actions.AddAction(cancel);ManagementLayout.AddRow(root,actions);
  window.AcceptButton=apply;window.CancelButton=cancel;
  ApplyColors(window);window.ShowDialog(this);

  static NumericUpDown Field(TableLayoutPanel target,int row,int column,string caption,string key,decimal value,int min,int max,int decimals){
   var control=new ClickWheelNumericUpDown{Name="sheet"+key,Minimum=min,Maximum=max,
    DecimalPlaces=decimals,Value=Math.Clamp(value,min,max)};
   ManagementLayout.AddPairedField(target,row,column,caption,control);
   return control;
  }
 }
 void EditVariables(){using(var f=FeatureForm("Premenné polia",1050,520)){var table=new DataGridView{Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.AllCells};
  string[] names={"Názov","Typ (Number/Date/Fixed)","Začiatok","Krok","Číslice","Prefix","Suffix","Formát dátumu","Posun dní","Posun mesiacov","Pevný dátum","Dátum","Pevná hodnota"};for(int i=0;i<names.Length;i++){if(i==1){var types=new List<VariableTypeChoice>{new VariableTypeChoice{Key="Number",Name=Loc.T("Číslovanie")},new VariableTypeChoice{Key="Date",Name=Loc.T("Dátum")},new VariableTypeChoice{Key="Fixed",Name=Loc.T("Pevný text")}};table.Columns.Add(new DataGridViewComboBoxColumn{HeaderText=Loc.T("Typ"),DataSource=types,DisplayMember="Name",ValueMember="Key"});}else if(i==10)table.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText=Loc.T(names[i])});else table.Columns.Add(names[i],Loc.T(names[i]));}table.DefaultValuesNeeded+=delegate(object sender,DataGridViewRowEventArgs e){object[] defaults={"serial","Number",1,1,6,"","","yyyy-MM-dd",0,0,false,DateTime.Today.ToString("yyyy-MM-dd"),""};for(int i=0;i<defaults.Length;i++)e.Row.Cells[i].Value=defaults[i];};
  foreach(var v in variables)table.Rows.Add(v.Name,v.Type,v.Start,v.Step,v.Digits,v.Prefix,v.Suffix,v.Format,v.Days,v.Months,v.FixedDate,v.Date.ToString("yyyy-MM-dd"),v.FixedValue);
  f.Controls.Add(table);var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};footer.Controls.Add(new Label{Text=Loc.T("Použitie v texte alebo kóde: {serial}. Typ: Number, Date alebo Fixed."),AutoSize=true});footer.Controls.Add(Btn(Loc.T("Použiť"),delegate{try{table.EndEdit();var list=new List<VariableField>();foreach(DataGridViewRow r in table.Rows){if(r.IsNewRow)continue;Func<int,string,string> get=(i,fallback)=>string.IsNullOrEmpty(Convert.ToString(r.Cells[i].Value))?fallback:Convert.ToString(r.Cells[i].Value);list.Add(new VariableField{Name=get(0,"serial"),Type=get(1,"Number"),Start=long.Parse(get(2,"1")),Step=long.Parse(get(3,"1")),Digits=int.Parse(get(4,"6")),Prefix=get(5,""),Suffix=get(6,""),Format=get(7,"yyyy-MM-dd"),Days=int.Parse(get(8,"0")),Months=int.Parse(get(9,"0")),FixedDate=bool.Parse(get(10,"false")),Date=DateTime.ParseExact(get(11,DateTime.Today.ToString("yyyy-MM-dd")),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),FixedValue=get(12,"")});}var test=Read();test.Variables=list;BatchData.Variables(test,0,DateTime.Now);ChangeDocument(s=>s.Variables=list);f.Close();}catch(Exception ex){Error(ex);}}));f.Controls.Add(footer);ApplyColors(f);f.ShowDialog(this);}}
 void ExportJob(OutputPlan plan,double dpiValue,string preferred=null,IWin32Window parent=null,Action<LabelIssue> navigate=null,string fileStem=null){
  var owner=parent??this;PreflightReport report;
  if(!RunWork(owner,"validate-output","Kontrolujem výstup…",()=>PreflightReport.Inspect(plan),out report))return;
  if(!ReviewExport(owner,report,preferred==null?Loc.T("Vybrané záznamy"):preferred.ToUpperInvariant(),navigate??NavigateOutputIssue))return;
  using(var dialog=new SaveFileDialog{Filter="PDF|*.pdf|Word|*.docx|"+(plan.PageCount>1?"SVG (ZIP)|*.zip":"SVG|*.svg")+"|ZPL|*.zpl",FilterIndex=Math.Max(1,Array.IndexOf(new[]{"pdf","docx","svg","zpl"},preferred)+1),FileName=fileStem??"ND-LabelDesigner"})if(showExportSave(dialog,owner)==DialogResult.OK){
   string format=new[]{"pdf","docx","svg","zpl"}[dialog.FilterIndex-1],path=dialog.FileName;bool done;
   if(RunWork(owner,"export-"+format,"Exportujem…",delegate{AtomicOutput.Save(path,p=>JobOutput.Export(p,format,plan,dpiValue));return true;},out done))status.Text=Loc.T("Export uložený: ")+path;
  }
 }
 void ShowBatch(){using(var window=new BatchWindow(this))window.Show();}
}
}
