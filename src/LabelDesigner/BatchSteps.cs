using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  sealed partial class BatchWindow {
   const int SourceStep=0,MappingStep=1,ReviewStep=2;
   readonly ModernTabs batchSteps=new(){Dock=DockStyle.Fill,Name="batchSteps"};
   readonly Label sourceInfo=new(){AutoSize=true,UseMnemonic=false};
   TableLayoutPanel csvSettings,sheetSettings,generatedSettings;
   LabelSettings batchLayoutTemplate;
   ModernComboBox batchLayoutVariant;
   Label batchLayoutMedia;
   Button csvOptions,useGenerated,sourceContinue,drop;
   bool showCsvOptions;

   readonly UiToolTip batchTips=new();
   readonly UiContextMenuStrip reviewMenu=new();
   readonly Size minimum=new(760,540);

   void BuildBatchSteps() {
    window.MinimumSize=minimum;
    window.Shown+=delegate{window.MinimumSize=minimum;};
    batchSteps.Padding=new Padding(8);
    batchSteps.CompactColumns=3;
    batchSteps.CompactTabTips=batchTips;
    batchSteps.AccessibleName=Loc.T("Kroky dávky");
    window.Controls.Add(batchSteps);
    BuildSourceStep(batchSteps.AddEditorPage(Loc.T("Zdroj"),HeaderIcon.Open));
    BuildMappingStep(batchSteps.AddEditorPage(Loc.T("Mapovanie"),HeaderIcon.Table));
    BuildReviewStep(batchSteps.AddEditorPage(Loc.T("Kontrola"),HeaderIcon.Check));
    records.Command=ReviewKey;mapping.Command=MappingKey;
    window.KeyPreview=true;
    window.KeyDown+=(_,e)=>{
     if(batchSteps.SelectedIndex==MappingStep&&MappingKey(e.KeyData)||
        batchSteps.SelectedIndex==ReviewStep&&ReviewKey(e.KeyData))e.SuppressKeyPress=true;
    };
   }

   // Collapse secondary captions before removing the primary action's caption.
   FlowLayoutPanel Commands(params Button[] buttons){
    var bar=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Top,WrapContents=false,Margin=Padding.Empty};
    bool fitting=false;
    void Fit(){
     if(fitting||!bar.Visible||bar.Width<=1)return;
     fitting=true;
     try{FitEditorCommands(bar,Array.ConvertAll(Array.FindAll(buttons,b=>b.Visible),b=>(ModernButton)b));}
     finally{fitting=false;}
    }
    foreach(var button in buttons){
     button.Margin=new Padding(0,3,6,3);
     button.Padding=Padding.Empty;
     button.TabIndex=bar.Controls.Count;
     button.MinimumSize=new Size(36,36);
     void Caption(){
      button.AccessibleName=button.Text;
      batchTips.SetToolTip(button,button.Text);
      Fit();
     }
     button.TextChanged+=delegate{Caption();};
     button.FontChanged+=delegate{Fit();};
     button.VisibleChanged+=delegate{Fit();};
     Caption();
     bar.Controls.Add(button);
    }
    bar.SizeChanged+=delegate{Fit();};
    bar.VisibleChanged+=delegate{Fit();};
    return bar;
   }

   static void Line(Label label){
    label.AutoSize=false;
    label.Dock=DockStyle.Top;
    label.AutoEllipsis=true;
    label.TextAlign=ContentAlignment.MiddleLeft;
    label.Margin=Padding.Empty;
    label.UseMnemonic=false;
    void SizeLine()=>label.Height=label.Font.Height+8;
    label.FontChanged+=delegate{SizeLine();};
    SizeLine();
   }

   void BuildSourceStep(Panel page) {
    page.AutoScroll=false;
    var layout=StepLayout();
    page.Controls.Add(layout);
    drop=owner.Btn(Loc.T("Presuňte sem CSV / XLSX alebo kliknite…"),Import,HeaderIcon.Open);
    drop.Name="batchDrop";
    drop.AccessibleName=drop.Text;
    drop.Dock=DockStyle.Top;
    drop.MinimumSize=new Size(1,58);
    drop.Margin=new Padding(0,0,0,6);
    layout.Controls.Add(drop,0,0);
    foreach(Control target in new Control[]{page,layout,drop}){
     target.AllowDrop=true;
     target.DragEnter+=(_,e)=>e.Effect=DropFile(e)!=null?DragDropEffects.Copy:DragDropEffects.None;
     target.DragDrop+=(_,e)=>{
      if(DropFile(e) is string path)LoadFile(path,Separator,CodePage);
     };
    }

    var viewport=new Panel{AutoScroll=true,Dock=DockStyle.Fill,Margin=Padding.Empty,TabIndex=1};
    layout.Controls.Add(viewport,0,1);
    var fields=Stack();
    fields.Padding=new Padding(2);
    viewport.Controls.Add(fields);
    useGenerated=owner.Btn(Loc.T("Použiť generované záznamy"),UseGeneratedSource,HeaderIcon.Rows);
    var presets=owner.Btn(Loc.T("Predvoľby dávky…"),ShowPresets,HeaderIcon.Library);
    var variables=owner.Btn(Loc.T("Premenné polia"),delegate{owner.EditVariables();Map();},HeaderIcon.AddText);
    referenceButton=owner.Btn(Loc.T("Referenčná dávka…"),ShowBatchReference,HeaderIcon.Open);
    csvOptions=owner.Btn(Loc.T("Nastavenia CSV"),delegate{showCsvOptions=!showCsvOptions;RefreshSourceStep();},HeaderIcon.Settings);
    StackAdd(fields,Commands(variables,referenceButton,csvOptions,useGenerated,presets));
    StackAdd(fields,sourceInfo);
    fields.SizeChanged+=delegate{sourceInfo.MaximumSize=new Size(Math.Max(1,fields.ClientSize.Width-fields.Padding.Horizontal),0);};
    csvSettings=Stack();
    csvSettings.Padding=Padding.Empty;
    csvSettings.ColumnCount=2;
    csvSettings.ColumnStyles[0].Width=40;
    csvSettings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
    void CsvColumn(int index,string title,ModernComboBox choice){
     var column=Stack();column.Padding=Padding.Empty;
     owner.StackField(column,Loc.T(title),choice);
     csvSettings.Controls.Add(column,index,0);
    }
    CsvColumn(0,"Oddeľovač",separator);
    CsvColumn(1,"Kódovanie",encoding);
    StackAdd(fields,csvSettings);
    sheetSettings=Stack();
    sheetSettings.Padding=Padding.Empty;
    owner.StackField(sheetSettings,Loc.T("Pracovný hárok"),sheet);
    StackAdd(fields,sheetSettings);
    StackAdd(fields,header);
    generatedSettings=Stack();
    generatedSettings.Padding=Padding.Empty;
    owner.StackField(generatedSettings,Loc.T("Počet záznamov"),generated);
    StackAdd(fields,generatedSettings);
    CompactInspector(fields);
    fields.Padding=Padding.Empty;
    csvSettings.Margin=sheetSettings.Margin=Padding.Empty;
    foreach(var choice in new[]{separator,encoding,sheet})FitInspectorCombo(choice);
    sourceContinue=owner.Btn(Loc.T("Pokračovať na mapovanie"),ContinueFromSource,HeaderIcon.Check);
    sourceContinue.Name="batchSourceContinue";
    var footer=Commands(sourceContinue);footer.TabIndex=2;
    layout.Controls.Add(footer,0,2);
   }

   static string DropFile(DragEventArgs e){
    if(!e.AllowedEffect.HasFlag(DragDropEffects.Copy)||e.Data?.GetData(DataFormats.FileDrop) is not string[]{Length:1} paths)return null;
    string extension=Path.GetExtension(paths[0]);
    return string.Equals(extension,".csv",StringComparison.OrdinalIgnoreCase)||
     string.Equals(extension,".xlsx",StringComparison.OrdinalIgnoreCase)?paths[0]:null;
   }

   void BuildMappingStep(Panel page) {
    page.AutoScroll=false;
    var layout=StepLayout();
    page.Controls.Add(layout);
    mapping.Name="batchMapping";
    mapping.AccessibleName=Loc.T("Mapovanie stĺpcov");
    var chooser=(DataGridViewComboBoxColumn)mapping.Columns["column"];
    chooser.FlatStyle=FlatStyle.Flat;
    chooser.DisplayStyleForCurrentCellOnly=true;
    mapping.Columns.Add("sample",Loc.T("Ukážka"));
    mapping.Columns["sample"].ReadOnly=true;
    mapping.Columns["sample"].SortMode=DataGridViewColumnSortMode.NotSortable;
    mapping.Columns["sample"].DisplayIndex=2;
    ConfigureGrid(mapping);
    ShortHeading(mapping,"sample",Loc.T("Dáta"));
    ShortHeading(mapping,"schema",Loc.T("Stav"));
    var options=Stack();options.Padding=Padding.Empty;
    layout.Controls.Add(options,0,0);
    Line(mappingInfo);
    StackAdd(options,mappingInfo);mappingInfo.Margin=Padding.Empty;
    mappingInfo.TextChanged+=delegate{mappingInfo.Visible=mappingInfo.Text.Length>0;};
    mappingInfo.Visible=false;
    batchLayoutTemplate=owner.Read();
    if(batchLayoutTemplate.LayoutVariants.Count>0){
     batchLayoutVariant=CreateLayoutVariantPicker(batchLayoutTemplate,owner.activeLayoutVariantId,"batchLayoutVariant");
     batchLayoutVariant.AccessibleName=Loc.T("Variant rozloženia");
     var variantFields=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=2,AutoSize=true};
     variantFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
     variantFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
     batchLayoutMedia=new Label{Name="batchLayoutMedia"};
     Line(batchLayoutMedia);
     batchLayoutVariant.Dock=DockStyle.Top;
     FitInspectorCombo(batchLayoutVariant);
     variantFields.Controls.Add(batchLayoutVariant,0,0);
     variantFields.Controls.Add(batchLayoutMedia,1,0);
     StackAdd(options,variantFields);
     batchLayoutVariant.SelectedIndexChanged+=delegate{Clear();RefreshBatchLayoutSelection();ScheduleSample();};
    }
    layout.Controls.Add(BuildSamplePane(),0,1);
    var back=owner.Btn(Loc.T("Späť na zdroj"),()=>batchSteps.SelectedIndex=SourceStep,HeaderIcon.Previous);
    sampleButton=owner.Btn(Loc.T("Náhľad prvých záznamov…"),ShowSample,HeaderIcon.Visibility);
    templateRulesButton=owner.Btn(Loc.T("Pravidlá výberu šablóny…"),EditTemplateRules,HeaderIcon.Library);
    templateRulesButton.Name="batchTemplateRules";
    prepareButton=owner.Btn(Loc.T("Pripraviť dávku"),Prepare,HeaderIcon.Check);
    prepareButton.Name="batchPrepare";
    var footer=Commands(back,templateRulesButton,sampleButton,prepareButton);footer.TabIndex=2;
    layout.Controls.Add(footer,0,2);
   }

   // Numeric and status changes must not resize the surrounding table layout.
   static Panel FixedLine(Label label){
    Line(label);
    var line=new Panel{Dock=DockStyle.Top,Margin=Padding.Empty,Height=label.Height};
    label.Dock=DockStyle.None;
    label.Width=line.ClientSize.Width;
    label.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
    label.FontChanged+=delegate{line.Height=label.Font.Height+8;};
    line.Controls.Add(label);
    return line;
   }

   void BuildReviewStep(Panel page){
    page.AutoScroll=false;
    var layout=StepLayout();
    page.Controls.Add(layout);
    var top=Stack();top.Padding=Padding.Empty;
    layout.Controls.Add(top,0,0);
    var preparedLine=FixedLine(preparedInfo);
    top.Controls.Add(preparedLine,0,0);
    top.Controls.Add(BuildFilters(),0,1);
    ConfigureGrid(records);
    records.AccessibleName=Loc.T("Pripravené záznamy");
    records.Name="batchRecords";
    var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
    right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    Line(previewCaption);right.Controls.Add(previewCaption,0,0);
    view.Dock=DockStyle.Fill;view.SizeMode=PictureBoxSizeMode.Zoom;view.AccessibleName=Loc.T("Náhľad etikety");
    right.Controls.Add(view,0,1);
    reviewSplit=Divide(records,right);
    layout.Controls.Add(reviewSplit,0,1);
    var footer=Stack();footer.TabIndex=2;footer.Padding=Padding.Empty;
    Line(detail);footer.Controls.Add(detail,0,0);
    selectionInfo.Name="batchSummary";
    var summaryLine=FixedLine(selectionInfo);
    footer.Controls.Add(summaryLine,0,1);
    void FitReview(){
     bool compact=layout.Height<layout.Font.Height*9+90;
     preparedLine.Visible=!compact||detail.Text.Length==0;
    }
    layout.SizeChanged+=delegate{FitReview();};
    layout.FontChanged+=delegate{FitReview();};
    detail.TextChanged+=delegate{FitReview();};
    reviewMenu.Renderer=new StudioFeatureRenderer(owner.dark);
    reviewMenu.ForeColor=StudioTheme.Text(owner.dark);
    issuesButton=new ToolStripMenuItem(Loc.T("Problémy vstupných dát…"),null,delegate{ShowIssues();});
    compareButton=new ToolStripMenuItem(Loc.T("Porovnať dávku…"),null,delegate{CompareBatch();});
    var details=new ToolStripMenuItem(Loc.T("Podrobnosti"),null,delegate{
     string message=preparedInfo.Text+Environment.NewLine+selectionInfo.AccessibleName;
     if(ActiveRecord>=0)message+=Environment.NewLine+previewCaption.Text+Environment.NewLine+detail.Text;
     UiMessageBox.Show(window,message.Trim(),window.Text);
    });
    reviewMenu.Opening+=delegate{details.Enabled=batch.Count>0;};
    reviewMenu.Items.AddRange(new ToolStripItem[]{details,issuesButton,compareButton});
    var more=owner.Btn(Loc.T("Ďalšie možnosti"),()=>{},HeaderIcon.Tools);
    more.Name="batchMore";
    more.AccessibleRole=AccessibleRole.ButtonMenu;
    more.Click+=delegate{reviewMenu.Font=more.Font;reviewMenu.Show(more,new Point(0,0),ToolStripDropDownDirection.AboveRight);};
    var back=owner.Btn(Loc.T("Vrátiť sa"),()=>batchSteps.SelectedIndex=CurrentTable==null&&!CanChooseBatchLayout?SourceStep:MappingStep,HeaderIcon.Previous);
    exportSelected=owner.Btn(Loc.T("Exportovať"),Export,HeaderIcon.Export);
    printSelected=owner.Btn(Loc.T("Tlačiť"),Print,HeaderIcon.Print);
    printSelected.Name="batchPrint";exportSelected.Name="batchExport";
    var actions=Commands(back,more,exportSelected,printSelected);
    footer.Controls.Add(actions,0,2);
    layout.Controls.Add(footer,0,2);
    ConfigureRecords();
    summaryLine.SizeChanged+=delegate{DisplaySummary();};
   }

   sealed class BatchGrid:DataGridView {
    internal Func<Keys,bool> Command;
    protected override bool ProcessCmdKey(ref Message message,Keys key)=>
     Command?.Invoke(key)==true||base.ProcessCmdKey(ref message,key);
   }

   static void ShortHeading(DataGridView grid,string name,string brief){
    var column=grid.Columns[name];
    string full=column.HeaderText;
    column.ToolTipText=full;
    void Fit(){
     bool compact=TextRenderer.MeasureText(full,grid.Font).Width+12>column.Width;
     string text=compact?brief:full;
     if(column.HeaderText!=text)column.HeaderText=text;
    }
    grid.ColumnWidthChanged+=(_,e)=>{if(e.Column==column)Fit();};
    grid.FontChanged+=delegate{Fit();};
    Fit();
   }

   static void ConfigureGrid(DataGridView grid){
    grid.RowHeadersVisible=false;
    grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
    grid.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.False;
    grid.AllowUserToResizeRows=false;
    grid.AllowUserToResizeColumns=false;
    if(grid.VirtualMode)grid.RowHeightInfoNeeded+=(_,e)=>e.Height=grid.RowTemplate.Height;
    void SizeRows(){
     grid.ColumnHeadersHeight=grid.Font.Height+8;
     grid.RowTemplate.Height=grid.Font.Height+8;
     if(grid.VirtualMode){
      if(grid.RowCount>0)grid.UpdateRowHeightInfo(0,true);
     }else foreach(DataGridViewRow row in grid.Rows)row.Height=grid.RowTemplate.Height;
    }
    grid.FontChanged+=delegate{SizeRows();};
    SizeRows();
   }

   SplitContainer reviewSplit;
   static SplitContainer Divide(Control left,Control right){
    var split=new SplitContainer{Dock=DockStyle.Fill,SplitterWidth=8,Width=800,SplitterDistance=460,
     Panel1MinSize=280,Panel2MinSize=160,Margin=Padding.Empty,TabIndex=1,
     AccessibleName=Loc.T("Prispôsobiť šírku náhľadu")};
    split.Panel1.Controls.Add(left);split.Panel2.Controls.Add(right);
    return split;
   }

   static TableLayoutPanel StepLayout() {
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(6)};
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    return layout;
   }


   void StyleBatchPrimaryActions() {
    if(SystemInformation.HighContrast)return;
    foreach(var button in new[]{sourceContinue,prepareButton,printSelected}){
     button.BackColor=StudioTheme.Accent;
     button.ForeColor=Color.White;
     button.FlatAppearance.BorderColor=StudioTheme.Accent;
    }
   }

   bool CanChooseBatchLayout=>batchLayoutVariant!=null&&!RoutingSelected;

   bool SourceCanPrepareDirectly()=>CanPrepare()&&!CanChooseBatchLayout&&(CurrentTable==null||
    (ActivePreset!=null&&header.Checked));

   void ContinueFromSource() {
    if(SourceCanPrepareDirectly()){Prepare();return;}
    if(CurrentTable==null&&!CanChooseBatchLayout)return;
    batchSteps.SelectedIndex=MappingStep;
    if(CanChooseBatchLayout)batchLayoutVariant.Focus();
    else mapping.Focus();
   }

   void RefreshBatchLayoutSelection(){
    if(batchLayoutVariant==null)return;
    batchLayoutVariant.Enabled=CanChooseBatchLayout;
    batchLayoutMedia.Text=CanChooseBatchLayout?Loc.T("Profil média")+" · "+LayoutVariantMediaCaption(
     LabelLayoutVariant.Find(batchLayoutTemplate,SelectedLayoutVariant(batchLayoutVariant))):
     Loc.T("Rozloženie a médium určujú pravidlá výberu šablóny.");
   }

   void UseGeneratedSource() {
    csvPath=tableSourcePath=null;
    setup.ActivePresetName=null;
    showCsvOptions=false;
    InstallTables(new System.Collections.Generic.List<DataTableSource>());
   }

   void RefreshSourceStep() {
    bool imported=tables.Count>0;
    bool csv=csvPath!=null;
    csvOptions.Visible=!imported||csv;
    csvSettings.Visible=(!imported||csv)&&showCsvOptions;
    sheetSettings.Visible=imported&&!csv;
    header.Visible=(imported||showCsvOptions)&&ActivePreset==null;
    generatedSettings.Visible=!imported&&ActivePreset==null;
    useGenerated.Visible=imported||ActivePreset!=null;
    referenceButton.Visible=ActivePreset!=null;
    string title=Loc.T("Presuňte sem CSV / XLSX alebo kliknite…");
    string name=Path.GetFileName(tableSourcePath)??sheet.Text;
    drop.Text=imported?(name.Length>32?name[..15]+"…"+name[^14..]:name):title;
    drop.AccessibleName=imported?title+" "+name:title;
    batchTips.SetToolTip(drop,imported?tableSourcePath+"\n"+title:title);
    sourceInfo.Text=mappingInfo.Text;
    sourceInfo.Visible=sourceInfo.Text.Length>0;
    RefreshBatchLayoutSelection();
    bool skip=SourceCanPrepareDirectly();
    sourceContinue.Text=Loc.T(skip?"Pripraviť dávku":"Pokračovať na mapovanie");
    sourceContinue.Enabled=skip||CurrentTable!=null||CanChooseBatchLayout&&CanPrepare();
   }
  }
 }
}
