using System;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public partial class PrintPanel {
 ModernButton fixIssue;
 LabelIssue blockedRepair;

 void BuildRepairAction(FlowLayoutPanel actions){
  fixIssue=Button(Loc.T("Prejsť na opravu"),()=>GoToRepair(blockedRepair));
  fixIssue.Name="fixPrintIssue";
  fixIssue.Visible=false;
  actions.Controls.Add(fixIssue);
 }

 void UpdateRepairAction(){
  blockedRepair=busy||sending||replaying||EditIssueRequested==null?null:
   currentReport?.Issues.Find(issue=>issue.Blocking&&OutputReviewDialog.HasRepairTarget(issue));
  fixIssue.Visible=blockedRepair!=null;
  print.Visible=blockedRepair==null;
  fixIssue.AccessibleDescription=blockedRepair?.ToString();
  UpdateProofAction();
 }

 void GoToRepair(LabelIssue issue){
  var navigate=EditIssueRequested;
  if(navigate==null||issue==null||sending||busy)return;
  BackRequested?.Invoke(this,EventArgs.Empty);
  navigate(issue);
 }

 HeaderActionButton refreshPrinters;
 TableLayoutPanel copiesRow;
 void BuildPrintBasics(TableLayoutPanel side){
  var fields=PrintSettingsStack(new Padding(8,0,8,2));
  side.Controls.Add(fields,0,0);
  Add(fields,new Label{Text=Loc.T("Tlačiareň"),AutoSize=true});
  var device=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1};
  device.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  device.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  printers.DropDownStyle=ComboBoxStyle.DropDownList;
  printers.AccessibleName=Loc.T("Tlačiareň");
  printers.Anchor=AnchorStyles.Left|AnchorStyles.Right;
  printers.Margin=new Padding(0,0,6,0);
  device.Controls.Add(printers,0,0);
  refreshPrinters=new HeaderActionButton(HeaderIcon.Update){Name="refreshPrinters",
   AccessibleName=Loc.T("Obnoviť tlačiarne"),Margin=Padding.Empty,TabIndex=1};
  refreshPrinters.Click+=delegate{StartRequest(true,false);};
  printerTip.SetToolTip(refreshPrinters,refreshPrinters.AccessibleName);
  device.Controls.Add(refreshPrinters,1,0);
  Add(fields,device);
  Add(fields,stationMediaCaption);

  copiesRow=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1};
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
  var label=new Label{Text=Loc.T("Opakovania"),AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,0,6,0)};
  copiesRow.Controls.Add(label,0,0);
  copies.Minimum=1;copies.Maximum=32767;copies.Value=1;
  copies.AccessibleName=Loc.T("Opakovania celej úlohy");
  copies.Dock=DockStyle.Fill;
  copies.Margin=Padding.Empty;
  copies.ValueChanged+=delegate{UpdateOutputSummary();};
  copiesRow.Controls.Add(copies,1,0);
  Add(fields,copiesRow);
  void FitCopies(){
   int width=Math.Max(88,TextRenderer.MeasureText("32767",copies.Font).Width+30);
   copiesRow.ColumnStyles[1].Width=width;
   label.MaximumSize=new Size(Math.Max(1,copiesRow.ClientSize.Width-width-label.Margin.Horizontal),0);
  }
  copiesRow.SizeChanged+=delegate{FitCopies();};
  copies.FontChanged+=delegate{FitCopies();};
  FitCopies();
 }

 TableLayoutPanel printDetails;
 readonly Label mediaSizeCaption=new Label{AutoSize=true,UseMnemonic=false};
 readonly ModernTabs printSections=new ModernTabs{Dock=DockStyle.Fill,Name="printSections",AccessibleName=Loc.T("Nastavenia tlače"),
  CompactColumns=4,SingleTabStop=true};
 static TableLayoutPanel PrintSettingsStack(Padding padding){
  var fields=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=padding};
  fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  return fields;
 }
 TableLayoutPanel PrintSection(string name){var page=printSections.AddPage(Loc.T(name));var stack=PrintSettingsStack(new Padding(8));page.Controls.Add(stack);return stack;}
 void OrganizePrintSettings(TableLayoutPanel side){
  advancedFields=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=new Padding(0)};advancedFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));advancedFields.RowStyles.Add(new RowStyle(SizeType.Percent,100));advancedFields.Controls.Add(printSections,0,0);side.Controls.Add(advancedFields,0,1);
  TableLayoutPanel media=PrintSection("Médium"),calibration=PrintSection("Kalibrácia"),zebra=PrintSection("Zebra"),diagnostics=PrintSection("Detaily");printDetails=diagnostics;
  ProfileSelector(media);Add(media,new Label{Text=Loc.T("Papier"),AutoSize=true});papers.DropDownStyle=ComboBoxStyle.DropDownList;papers.DisplayMember="PaperName";papers.AccessibleName=Loc.T("Papier");Add(media,papers);landscape.Text=Loc.T("Na šírku");landscape.AutoSize=true;Add(media,landscape);Add(media,mediaSizeCaption);
  driverProperties=Button(Loc.T("Vlastnosti tlačiarne…"),delegate{ConfigurePrinter(d=>d.ShowDialog(FindForm()));});Add(media,driverProperties);ProfileControls(calibration,media,zebra);
  paperInfo.AutoSize=true;paperInfo.UseMnemonic=false;Add(diagnostics,paperInfo);
  AddPrintDiagnostics(diagnostics);AddReadabilityButton(diagnostics);AddHistoryOption(diagnostics);
 }

 void ShowPrintDimensions(PrintDiagnostics diagnostics){
  paperInfo.Text=diagnostics?.Summary()??"";
  mediaSizeCaption.Text=diagnostics==null?"":
   Loc.T("Dokument")+" · "+SizeInMillimetres(diagnostics.Document)+Environment.NewLine+
   Loc.T("Médium nastavené v ovládači")+" · "+SizeInMillimetres(diagnostics.ConfiguredMedia);
  mediaSizeCaption.Visible=diagnostics!=null;

  static string SizeInMillimetres(SizeF size)=>$"{size.Width:0.##} × {size.Height:0.##} mm";
 }
}
}
