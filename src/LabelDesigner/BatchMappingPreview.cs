using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  sealed partial class BatchWindow {
   readonly Timer sampleDelay=new(){Interval=160};
   readonly PictureBox samplePicture=new(){Name="batchMappingPreview",Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
   readonly Label sampleRow=new(){Name="batchSampleRow"},sampleStatus=new();
   sealed class ColumnSearch:TextBox {
    internal Func<Keys,bool> Command;
    protected override bool ProcessCmdKey(ref Message message,Keys key)=>
     Command?.Invoke(key)==true||base.ProcessCmdKey(ref message,key);
   }
   readonly ColumnSearch columnSearch=new(){Name="batchColumnSearch",Dock=DockStyle.Top};
   readonly ListBox matches=new(){Dock=DockStyle.Fill,IntegralHeight=false};
   readonly Panel searchPane=new(){Dock=DockStyle.Fill,Visible=false};
   readonly Label searchTitle=new();
   Button previousSample,nextSample,findColumn;
   int sampleOffset,searchRow=-1;
   SplitContainer mappingSplit;
   double mappingRatio;
   string sampleNumber="";
   BatchPreview samplePreview;

   Control BuildSamplePane(){
    var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
    left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    findColumn=owner.Btn(Loc.T("Vyhľadať stĺpec"),StartSearch,HeaderIcon.Search);
    findColumn.Name="batchFindColumn";
    batchTips.SetToolTip(findColumn,findColumn.Text+" (Ctrl+F)");
    findColumn.Dock=DockStyle.Top;
    left.Controls.Add(findColumn,0,0);
    var body=new Panel{Dock=DockStyle.Fill,TabIndex=1};
    left.Controls.Add(body,0,1);
    body.Controls.Add(mapping);body.Controls.Add(searchPane);
    Line(searchTitle);
    columnSearch.Command=MappingKey;
    columnSearch.AccessibleName=findColumn.Text;
    matches.AccessibleName=Loc.T("Stĺpec");
    matches.TabIndex=1;
    var cancel=owner.Btn(Loc.T("Zrušiť"),()=>FinishSearch(false),HeaderIcon.Previous);
    var apply=owner.Btn(Loc.T("Použiť"),()=>FinishSearch(true),HeaderIcon.Check);
    var choices=Commands(cancel,apply);
    choices.TabIndex=2;choices.Dock=DockStyle.Bottom;
    searchPane.Controls.AddRange(new Control[]{matches,choices,columnSearch,searchTitle});
    matches.SelectedIndexChanged+=delegate{apply.Enabled=matches.SelectedIndex>=0;};
    columnSearch.TextChanged+=delegate{SearchColumns();};
    matches.DoubleClick+=delegate{FinishSearch(true);};
    mapping.CurrentCellChanged+=delegate{CanSearch();};
    var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};
    right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var nav=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=3,RowCount=1};
    nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    ModernButton Step(string name,string title,int delta){
     var button=(ModernButton)owner.Btn(Loc.T(title),()=>{sampleOffset+=delta;ScheduleSample();},delta>0?HeaderIcon.Next:HeaderIcon.Previous);
     button.Name=name;button.IconOnly=true;button.AccessibleName=button.Text;
     button.Padding=Padding.Empty;button.MinimumSize=new Size(34,34);
     button.Margin=new Padding(1);
     batchTips.SetToolTip(button,button.Text);
     return button;
    }
    previousSample=Step("batchPreviousSample","Predchádzajúci záznam",-1);
    nextSample=Step("batchNextSample","Nasledujúci záznam",1);
    Line(sampleRow);Line(sampleStatus);
    sampleRow.Dock=DockStyle.None;
    sampleRow.Anchor=AnchorStyles.Left|AnchorStyles.Right;
    sampleRow.TextAlign=ContentAlignment.MiddleCenter;
    nav.Controls.Add(previousSample,0,0);
    nav.Controls.Add(sampleRow,1,0);
    nav.Controls.Add(nextSample,2,0);
    right.Controls.Add(nav,0,0);
    samplePicture.AccessibleName=Loc.T("Náhľad etikety");
    right.Controls.Add(samplePicture,0,1);
    right.Controls.Add(sampleStatus,0,2);
    mappingSplit=Divide(left,right);
    mappingSplit.Panel2MinSize=256;
    nav.SizeChanged+=delegate{FitSampleHeading();};
    nextSample.SizeChanged+=delegate{FitSampleHeading();};
    previousSample.SizeChanged+=delegate{FitSampleHeading();};
    sampleRow.FontChanged+=delegate{FitSampleHeading();};
    samplePreview=new BatchPreview(samplePicture,message=>sampleStatus.Text=message);
    sampleDelay.Tick+=delegate{sampleDelay.Stop();RenderSample();};
    mappingSplit.VisibleChanged+=delegate{
     if(mappingSplit.Visible)ScheduleSample();
     else{FinishSearch(false);sampleDelay.Stop();samplePreview.RequestImage(null);}
    };
    return mappingSplit;
   }

   bool MappingKey(Keys key){
    if(key==(Keys.Control|Keys.F)){StartSearch();return true;}
    if(!mappingSplit.Panel1Collapsed&&!searchPane.Visible&&(key==(Keys.Control|Keys.Left)||key==(Keys.Control|Keys.Right))){
     AdjustSplit(mappingSplit,key);return true;
    }
    if(!searchPane.Visible)return false;
    if(!columnSearch.Focused&&!matches.Focused&&key!=Keys.Escape)return false;
    switch(key){
     case Keys.Escape:FinishSearch(false);return true;
     case Keys.Enter:FinishSearch(true);return true;
     case Keys.Down:case Keys.Up:
      if(matches.Items.Count>0)matches.SelectedIndex=Math.Clamp(matches.SelectedIndex+(key==Keys.Down?1:-1),0,matches.Items.Count-1);
      return true;
     default:return false;
    }
   }
   void CanSearch(){
    findColumn.Enabled=CurrentTable!=null&&mapping.CurrentCell!=null&&
     !mapping.CurrentRow.Cells["column"].ReadOnly;
   }
   void StartSearch(){
    if(searchPane.Visible){columnSearch.Focus();columnSearch.SelectAll();return;}
    if(!findColumn.Enabled)return;
    mapping.EndEdit();
    searchRow=mapping.CurrentCell.RowIndex;
    columnSearch.Clear();
    searchPane.Visible=true;searchPane.BringToFront();
    mapping.Visible=false;findColumn.Enabled=false;
    SearchColumns();
    columnSearch.Focus();
   }
   void SearchColumns(){
    if(searchRow<0)return;
    var column=(DataGridViewComboBoxColumn)mapping.Columns["column"];
    matches.BeginUpdate();
    try{
     matches.Items.Clear();
     string query=columnSearch.Text.Trim();
     foreach(string value in column.Items)
      if(CultureInfo.InvariantCulture.CompareInfo.IndexOf(value,query,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)
       matches.Items.Add(value);
     if(matches.Items.Count>0)matches.SelectedIndex=0;
     searchTitle.Text=matches.Items.Count==0?Loc.T("Žiadny zodpovedajúci stĺpec."):
      Convert.ToString(mapping.Rows[searchRow].Cells["target"].Value);
    }finally{matches.EndUpdate();}
   }
   void FinishSearch(bool accept){
    if(searchRow<0||accept&&matches.SelectedItem==null)return;
    int row=searchRow;
    searchRow=-1;
    searchPane.Visible=false;mapping.Visible=true;CanSearch();
    if(!mappingSplit.Visible||row>=mapping.RowCount)return;
    if(accept&&!mapping.Rows[row].Cells[1].ReadOnly)mapping.Rows[row].Cells[1].Value=matches.SelectedItem;
    mapping.Focus();
   }

   DataTableSource displayedSample;
   bool CatalogMapped{
    get{
     int row=targets.IndexOf(ProductCatalog.BatchTarget);
     return row>=0&&ColumnFor(row)>=0;
    }
   }

   void FitSampleHeading(){
    if(sampleRow.Parent==null)return;
    string full=sampleNumber==""?"":Loc.T("Riadok")+" "+sampleNumber;
    sampleRow.AccessibleName=full;
    int width=sampleRow.Parent.ClientSize.Width-previousSample.Width-nextSample.Width-
     previousSample.Margin.Horizontal-nextSample.Margin.Horizontal;
    sampleRow.Text=TextRenderer.MeasureText(full,sampleRow.Font).Width+4<=width?full:sampleNumber;
   }

   void ShowMappingColumns(bool show){
    if(show!=mappingSplit.Panel1Collapsed)return;
    // WinForms loses the split proportion when it expands a collapsed panel.
    int width=mappingSplit.Width-mappingSplit.SplitterWidth;
    if(!show){
     mappingRatio=mappingSplit.SplitterDistance/(double)Math.Max(1,width);
     mappingSplit.Panel1Collapsed=true;
    }else{
     mappingSplit.Panel1Collapsed=false;
     int max=width-mappingSplit.Panel2MinSize;
     if(max>=mappingSplit.Panel1MinSize)
      mappingSplit.SplitterDistance=Math.Clamp((int)Math.Round(width*mappingRatio),mappingSplit.Panel1MinSize,max);
    }
   }

   void ScheduleSample(){
    sampleDelay.Stop();
    samplePreview.RequestImage(null);
    findColumn.Visible=CurrentTable!=null;
    sampleButton.Visible=templateRulesButton.Visible=CurrentTable!=null;
    CanSearch();
    if(!mappingSplit.Visible)return;
    ShowMappingColumns(CurrentTable!=null);
    var table=displayedSample=CurrentTable?.PreviewRows(header.Checked,RoutingSelected||CatalogMapped);
    int start=header.Checked?1:0;
    int count=table==null?(CanPrepare()?Math.Min(BatchPresets.SampleLimit,(int)generated.Value):0):
     Math.Max(0,table.Rows.Count-start);
    sampleOffset=Math.Clamp(sampleOffset,0,Math.Max(0,count-1));
    previousSample.Enabled=sampleOffset>0;nextSample.Enabled=sampleOffset+1<count;
    mapping.Columns["sample"].Visible=table!=null&&count>0;
    sampleStatus.Text="";
    if(count==0){
     sampleNumber="";FitSampleHeading();
     sampleStatus.Text=Loc.T("Žiadne zodpovedajúce záznamy.");
     return;
    }
    int index=sampleOffset+start;
    sampleNumber=(table?.SourceRow(index)??sampleOffset+1).ToString();
    FitSampleHeading();
    if(table==null){StartSample();return;}
    var model=batchLayoutTemplate;
    int languageRow=targets.IndexOf(LabelLanguages.BatchTarget);
    int language=languageRow<0?-1:ColumnFor(languageRow);
    var culture=LabelDataFormat.CultureFor(model,language<0?null:BatchData.Value(table.Rows[index],language));
    bool fromCatalog=CatalogMapped;
    for(int i=0;i<targets.Count;i++){
     var cell=mapping.Rows[i].Cells["sample"];
     int column=ColumnFor(i);
     var input=model.Inputs.Find(item=>TemplateInput.Target(item.Id)==targets[i]);
     bool routed=RoutingSelected&&!BatchTemplateRule.SharedTarget(targets[i]);
     string raw=column>=0?BatchData.Value(table.Rows[index],column):input?.DefaultValue??"";
     string value=SampleText(raw),error=null;
     if(routed)value="–";
     else if(column<0&&fromCatalog&&input!=null)value=Loc.T("Kód položky z katalógu");
     else if(input?.Required==true&&string.IsNullOrWhiteSpace(raw))error=Loc.T("Povinné");
     else if(column>=0){
      if(table.HasCsvLineNumbers&&column>=table.Rows[index].Length)error=Loc.T("V riadku chýba namapovaný stĺpec.");
      else if(LabelDataFormat.ForTarget(model,targets[i]) is LabelDataFormat format&&
       format.TryFormat(raw,table.InputKind(index,column),culture,out string output,out error)&&output.Length>0)
       value=SampleText(output);
     }
     cell.Value=error??(value.Length==0?"–":value);
     cell.ToolTipText=error??(raw!=value?SampleText(raw)+" → "+value:value);
     cell.Style.ForeColor=error==null||StudioTheme.HighContrast?Color.Empty:owner.dark?Color.FromArgb(255,195,119):Color.FromArgb(149,66,8);
    }
    if(!CanPrepare()){sampleStatus.Text=mappingInfo.Text;return;}
    StartSample();
   }
   void StartSample(){
    sampleStatus.Text=Loc.T("Pripravujem náhľad…");
    sampleDelay.Start();
   }
   void RenderSample(){
    if(!mappingSplit.Visible||!CanPrepare())return;
    try{
     var candidate=ReadMapping();
     var table=displayedSample;
     int number=table?.SourceRow((candidate.Header?1:0)+sampleOffset)??sampleOffset+1;
     var model=owner.Read();
     model.Batch=candidate;
     var instant=owner.currentTime();
     bool routed=RoutingSelected;
     string variantId=routed?null:SelectedLayoutVariant(batchLayoutVariant);
     samplePreview.RequestWithStatus(()=>{
      List<BatchRecord> rows;
      if(routed)rows=ReadRoutedBatch(table,candidate,instant).Records;
      else{
       var selected=LabelLayoutVariant.Project(model,variantId);
       bool shared=selected.CatalogLink!=null&&candidate.Bindings.Exists(b=>b.Target==ProductCatalog.BatchTarget&&b.Column>=0);
       rows=BatchProcessing.Prepare(shared?owner.ResolveSharedCatalog(selected):selected,table,
        candidate.Header,candidate.Bindings,candidate.QuantityColumn,Math.Min(BatchPresets.SampleLimit,candidate.GeneratedCount),instant);
      }
      var record=rows.Find(r=>r.Row==number);
      if(record?.PreviewLabel==null)return (null,record?.Error??Loc.T("Náhľad tohto riadka nie je dostupný."));
      var label=record.PreviewLabel;
      using var scene=VectorArt.Build(label);
      return (JobOutput.Raster(scene,Math.Min(150,label.Dpi)),record.Error??(record.Issues.Count>0?record.Issues[0].Message:""));
     });
    }catch(Exception ex){sampleStatus.Text=ex.Message;}
   }
  }
 }
}
