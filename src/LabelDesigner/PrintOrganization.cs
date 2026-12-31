using System;using System.Drawing;using System.Drawing.Printing;using System.Windows.Forms;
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
 readonly Label deviceStatus = new() { Name="printDeviceStatus", AutoSize=true, UseMnemonic=false };
 readonly Label mediaSizeCaption = new() { AutoSize=true, UseMnemonic=false };
 readonly ModernTabs printSections = new() { Dock=DockStyle.Fill, Name="printSections",
  AccessibleName=Loc.T("Nastavenia tlače"), CompactColumns=2, SingleTabStop=true };
 TableLayoutPanel printDetails;
 PaperSize documentChoice;

 static TableLayoutPanel PrintSettingsStack(Padding padding) {
  var fields=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=padding};
  fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  return fields;
 }

 void BuildPrintBasics(TableLayoutPanel side) {
  var fields=PrintSettingsStack(new Padding(6,0,6,6));
  side.Controls.Add(fields,0,0);
  deviceStatus.Text=Loc.T("Tlačiareň");
  Add(fields,deviceStatus);
  var device=new TableLayoutPanel{AutoSize=true,ColumnCount=3,RowCount=1};
  device.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  device.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  device.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  printers.AccessibleName=Loc.T("Tlačiareň");
  printers.Dock=DockStyle.Top;
  void FitDevice(){
   device.MinimumSize=new Size(0,printers.Height+2);
   refreshPrinters.Size=new Size(printers.Height,printers.Height);
  }
  printers.Margin=new Padding(0,0,4,0);
  device.Controls.Add(printers,0,0);
  refreshPrinters=new HeaderActionButton(HeaderIcon.Update){Name="refreshPrinters",
   AccessibleName=Loc.T("Obnoviť tlačiarne"),Margin=Padding.Empty,TabIndex=1};
  refreshPrinters.Click+=delegate{StartRequest(true,false);};
  printerTip.SetToolTip(refreshPrinters,refreshPrinters.AccessibleName);
  device.Controls.Add(refreshPrinters,1,0);
  driverProperties=Button("",()=>ConfigurePrinter(d=>d.ShowDialog(FindForm())));
  driverProperties.Glyph=HeaderIcon.Settings;
  driverProperties.IconOnly=true;
  driverProperties.AccessibleName=Loc.T("Vlastnosti tlačiarne…");
  driverProperties.Name="driverProperties";
  driverProperties.Margin=new Padding(4,0,0,0);
  driverProperties.TabIndex=2;
  printerTip.SetToolTip(driverProperties,driverProperties.AccessibleName);
  device.Controls.Add(driverProperties,2,0);
  printers.SizeChanged+=delegate{FitDevice();};
  FitDevice();
  Add(fields,device);
  Add(fields,stationMediaCaption);
 }

 void BuildPrintFooter(TableLayoutPanel layout) {
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,
   AutoSize=true,Padding=new Padding(2,8,2,0),Margin=Padding.Empty};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  layout.Controls.Add(footer,0,1);
  copiesRow=new TableLayoutPanel{AutoSize=true,ColumnCount=4,RowCount=1,Anchor=AnchorStyles.Left,Margin=Padding.Empty};
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
  copiesRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  var label=new Label{Text=Loc.T("Opakovania"),AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,0,10,0)};
  copiesRow.Controls.Add(label,0,0);
  copies.Minimum=1;copies.Maximum=32767;copies.Value=1;
  copies.AccessibleName=Loc.T("Opakovania celej úlohy");
  copies.TextAlign=HorizontalAlignment.Center;
  copies.Dock=DockStyle.Fill;
  copies.Margin=Padding.Empty;
  copies.TabIndex=1;
  copiesRow.Controls.Add(copies,2,0);
  var minus=Step("−","Znížiť počet",1,-1);
  var plus=Step("+","Zvýšiť počet",3,1);
  ModernButton Step(string symbol,string description,int column,int delta) {
   var button=Button(symbol,()=>copies.Value=Math.Clamp(copies.Value+delta,copies.Minimum,copies.Maximum));
   button.Name=delta<0?"printFewer":"printMore";
   button.AccessibleName=Loc.T(description);
   button.TabIndex=column==1?0:2;
   button.MinimumSize=new Size(38,38);
   button.Margin=Padding.Empty;
   printerTip.SetToolTip(button,button.AccessibleName);
   copiesRow.Controls.Add(button,column,0);
   return button;
  }
  void Counts(){
   minus.Enabled=copies.Enabled&&copies.Value>copies.Minimum;
   plus.Enabled=copies.Enabled&&copies.Value<copies.Maximum;
  }
  copies.EnabledChanged+=delegate{Counts();};
  copies.ValueChanged+=delegate{Counts();UpdateOutputSummary();};
  Counts();
  footer.Controls.Add(copiesRow,0,0);
  var actions=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.Right,WrapContents=false,Margin=Padding.Empty};
  footer.Controls.Add(actions,1,0);
  printBack=Button(Loc.T("Späť do editora"),Back);
  printBack.Glyph=HeaderIcon.Previous;
  actions.Controls.Add(printBack);
  BuildProofAction(actions);
  print.AutoSize=true;
  print.AutoSizeMode=AutoSizeMode.GrowAndShrink;
  print.MinimumSize=new Size(130,42);
  print.Glyph=HeaderIcon.Print;
  printProof.Glyph=HeaderIcon.Label;
  print.FlatStyle=FlatStyle.Flat;
  print.Click+=delegate{Submit();};
  actions.Controls.Add(print);
  print.Enabled=false;
  BuildRepairAction(actions);
  foreach(ModernButton button in actions.Controls)button.MinimumSize=new Size(button.MinimumSize.Width,42);

  bool fitting=false;
  void FitFooter() {
   if(fitting)return;
   fitting=true;
   try {
    int width=Math.Max(88,TextRenderer.MeasureText("32767",copies.Font).Width+36);
    copiesRow.ColumnStyles[2].Width=width;
    copiesRow.MinimumSize=new Size(0,copies.PreferredHeight+4);
    // PreferredWidth can still reflect the previous font while WinForms
    // propagates FontChanged. Reserve the full single-line label and margins.
    int labelWidth=TextRenderer.MeasureText(label.Text,Font).Width+label.Margin.Horizontal;
    int controls=width+minus.PreferredSize.Width+plus.PreferredSize.Width;
    var primary=fixIssue.Visible?fixIssue:print;
    int available=footer.ClientSize.Width-footer.Padding.Horizontal-controls-
     primary.PreferredSize.Width-primary.Margin.Horizontal-
     printBack.Margin.Horizontal-printProof.Margin.Horizontal-12;
    int proofWidth=Math.Max(printProof.MinimumSize.Width,printProof.CaptionWidth);
    int backWidth=Math.Max(printBack.MinimumSize.Width,printBack.CaptionWidth);
    printBack.IconOnly=available<labelWidth+backWidth+proofWidth;
    int afterBack=available-(printBack.IconOnly?printBack.IconPreferredSize.Width:backWidth);
    printProof.IconOnly=afterBack<labelWidth+proofWidth;
    label.Visible=afterBack>=labelWidth+(printProof.IconOnly?printProof.IconPreferredSize.Width:proofWidth);
   } finally {fitting=false;}
  }
  void NameActions(){
   foreach(var action in new[]{printBack,printProof}){
    action.AccessibleName=action.Text;
    printerTip.SetToolTip(action,action.Text);
   }
  }
  NameActions();
  printBack.TextChanged+=delegate{NameActions();FitFooter();};
  footer.Layout+=delegate{FitFooter();};
  footer.SizeChanged+=delegate{FitFooter();};
  print.TextChanged+=delegate{FitFooter();};
  fixIssue.VisibleChanged+=delegate{FitFooter();};
  FontChanged+=delegate{FitFooter();};
  FitFooter();
 }

 TableLayoutPanel PrintSection(string name) {
  var page=printSections.AddPage(Loc.T(name));
  var stack=PrintSettingsStack(new Padding(6,4,6,4));
  page.Controls.Add(stack);
  return stack;
 }

 void OrganizePrintSettings(TableLayoutPanel side) {
  advancedFields=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=Padding.Empty};
  advancedFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  advancedFields.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  advancedFields.Controls.Add(printSections,0,0);
  side.Controls.Add(advancedFields,0,1);
  var basic=PrintSection("Tlač");
  printDetails=PrintSection("Rozšírené");
  Add(basic,mediaSizeCaption);
  papers.DropDownStyle=ComboBoxStyle.DropDownList;
  papers.DisplayMember="PaperName";
  papers.AccessibleName=Loc.T("Papier");
  Add(basic,papers);
  landscape.Text=Loc.T("Na šírku");
  landscape.AutoSize=true;
  Add(basic,landscape);
  ZebraControls(basic);
  CalibrationControls(printDetails);
  AddPrintDiagnostics(printDetails);
  AddReadabilityButton(printDetails);
  AddHistoryOption(printDetails);
  paperInfo.AutoSize=true;
  paperInfo.UseMnemonic=false;
  Add(printDetails,paperInfo);
 }

 void ShowPrintDimensions(PrintDiagnostics diagnostics){
  paperInfo.Text=diagnostics?.Summary()??"";
  mediaSizeCaption.Text=Loc.T("Dokument")+" · "+$"{outputPlan.Width:0.##} × {outputPlan.Height:0.##} mm";
  if(diagnostics!=null)printerTip.SetToolTip(mediaSizeCaption,paperInfo.Text);
 }
}
}
