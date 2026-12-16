using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace EanEtikety {
 public partial class MainForm {
  sealed partial class BatchWindow {
   enum RecordFilter { All,Errors,Warnings,Selected }
   readonly List<int> visibleRows=new();
   readonly Label detail=new(){Name="batchDetail"};
   sealed class FilterButton:ModernButton {
    internal bool Active;
    protected override bool SelectedVisual=>Active;
    protected override AccessibleObject CreateAccessibilityInstance()=>new FilterAccess(this);
    sealed class FilterAccess(FilterButton button):Control.ControlAccessibleObject(button){
     public override AccessibleStates State=>base.State|(button.Active?AccessibleStates.Checked:AccessibleStates.None);
     public override string DefaultAction=>Loc.T("Vybrať");
     public override void DoDefaultAction()=>button.PerformClick();
    }
    internal void SetActive(bool value){
     if(Active==value)return;
     Active=value;
     AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
    }
   }
   readonly FilterButton[] filters=new FilterButton[4];
   RecordFilter filter;
   int selectedCount,selectedErrors,visibleSelected;
   long labelCount;
   bool refreshingRows,refreshPending;
   int RecordIndex(int row)=>row>=0&&row<visibleRows.Count?visibleRows[row]:-1;
   int ActiveRecord=>RecordIndex(records.CurrentCell?.RowIndex??-1);

   Control BuildFilters(){
    var bar=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
    string[] titles={"Všetky","Chyby","Upozornenia","Vybrané"};
    for(int i=0;i<filters.Length;i++){
     var id=(RecordFilter)i;
     string title=Loc.T(titles[i]);
     var button=new FilterButton{AutoSize=true,Text=title,FlatStyle=FlatStyle.Flat,WrapLongWords=true};
     button.Click+=delegate{FilterRows(id);};
     filters[i]=button;
     button.Name="batchFilter"+i;
     button.AccessibleRole=AccessibleRole.RadioButton;
     button.AccessibleName=title;
     button.TabIndex=i;
     button.Dock=DockStyle.Top;
     button.Padding=Padding.Empty;button.Margin=new Padding(0,2,4,4);
     batchTips.SetToolTip(button,title+" (Ctrl+"+(i+1)+")");
     bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==2?33:i==3?25:21));
     bar.Controls.Add(button,i,0);
    }
    return bar;
   }

   bool ReviewKey(Keys key){
    if(key==(Keys.Control|Keys.A)){ToggleVisible();return true;}
    if((key&Keys.Modifiers)==Keys.Control&&(key&Keys.KeyCode) is >=Keys.D1 and <=Keys.D4){
     var next=(RecordFilter)((key&Keys.KeyCode)-Keys.D1);
     FilterRows(next);
     filters[(int)next].Focus();
     return true;
    }
    if(key==(Keys.Control|Keys.Left)||key==(Keys.Control|Keys.Right)){
     AdjustSplit(reviewSplit,key);return true;
    }
    return false;
   }

   static void AdjustSplit(SplitContainer split,Keys key){
    int max=split.Width-split.SplitterWidth-split.Panel2MinSize;
    if(max>=split.Panel1MinSize)split.SplitterDistance=Math.Clamp(split.SplitterDistance+
     ((key&Keys.KeyCode)==Keys.Left?-24:24),split.Panel1MinSize,max);
   }

   void ConfigureRecords(){
    var include=records.Columns["include"];
    include.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;
    include.HeaderCell.ToolTipText=Loc.T("Vybrať alebo zrušiť výber zobrazených riadkov")+" (Ctrl+A)";
    void SizeSelection()=>include.Width=Math.Max(38,records.Font.Height+8);
    records.FontChanged+=delegate{SizeSelection();};
    SizeSelection();
    records.Columns["error"].HeaderText=Loc.T("Stav");
    records.Columns["count"].HeaderText=Loc.T("Počet");
    ShortHeading(records,"row","#");
    ShortHeading(records,"count",Loc.T("ks"));
    records.Columns["row"].FillWeight=80;
    records.Columns["count"].FillWeight=65;
    records.Columns["error"].FillWeight=135;
    records.CellFormatting+=(_,e)=>{
     if(e.ColumnIndex!=3||e.Value is not string title||title!=Loc.T("Upozornenie"))return;
     if(TextRenderer.MeasureText(title,records.Font).Width+8>records.Columns[3].Width)e.Value=Loc.T("Pozor");
    };
    records.CellPainting+=(_,e)=>{
     if(e.RowIndex!=-1||e.ColumnIndex!=0)return;
     e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border);
     var state=visibleRows.Count==0?CheckBoxState.UncheckedDisabled:visibleSelected==0?
      CheckBoxState.UncheckedNormal:visibleSelected==visibleRows.Count?CheckBoxState.CheckedNormal:CheckBoxState.MixedNormal;
     Size size=CheckBoxRenderer.GetGlyphSize(e.Graphics,state);
     CheckBoxRenderer.DrawCheckBox(e.Graphics,new Point(e.CellBounds.Left+(e.CellBounds.Width-size.Width)/2,
      e.CellBounds.Top+(e.CellBounds.Height-size.Height)/2),state);
     e.Handled=true;
    };
    records.ColumnHeaderMouseClick+=(_,e)=>{if(e.ColumnIndex==0&&e.Button==MouseButtons.Left)ToggleVisible();};
    records.CellValueNeeded+=(_,e)=>{
     int index=RecordIndex(e.RowIndex);
     if(index<0||index>=batch.Count)return;
     var record=batch[index];
     e.Value=e.ColumnIndex switch{
      0=>included[index],1=>record.Row,2=>record.Count,
      3=>record.Error!=null?Loc.T("Chyba"):(record.Issues.Count>0?Loc.T("Upozornenie"):Loc.T("Pripravené")),4=>record.Template?.Name,_=>null
     };
    };
    records.CellValuePushed+=(_,e)=>{
     int index=RecordIndex(e.RowIndex);
     if(e.ColumnIndex!=0||index<0||refreshingRows)return;
     ChangeSelection(index,Convert.ToBoolean(e.Value));
     DisplaySummary();
     // Rebuild outside CellValuePushed so the virtual grid finishes its edit.
     if(filter==RecordFilter.Selected&&!refreshPending&&window.IsHandleCreated){
      refreshPending=true;
      window.BeginInvoke((Action)delegate{
       refreshPending=false;
       if(!window.IsDisposed&&filter==RecordFilter.Selected)FilterRows(filter);
      });
     }
    };
    records.CurrentCellDirtyStateChanged+=delegate{
     if(records.IsCurrentCellDirty)records.CommitEdit(DataGridViewDataErrorContexts.Commit);
    };
    records.CurrentCellChanged+=delegate{if(!refreshingRows)ShowRecordPreview();};
   }

   void ToggleVisible(){
    records.EndEdit();
    bool select=visibleSelected<visibleRows.Count;
    foreach(int index in visibleRows)ChangeSelection(index,select);
    if(filter==RecordFilter.Selected)FilterRows(filter);
    else{records.Invalidate();DisplaySummary();}
   }

   void ChangeSelection(int index,bool value){
    if(included[index]==value)return;
    included[index]=value;
    int delta=value?1:-1;
    selectedCount+=delta;
    visibleSelected+=delta;
    labelCount+=delta*batch[index].Count;
    if(batch[index].Error!=null)selectedErrors+=delta;
   }

   void UpdateSelectionSummary(){
    selectedCount=selectedErrors=0;labelCount=0;
    for(int i=0;i<batch.Count;i++)if(included[i]){
     selectedCount++;labelCount+=batch[i].Count;
     if(batch[i].Error!=null)selectedErrors++;
    }
    issuesButton.Enabled=batch.Exists(record=>record.Issues.Count>0);
    compareButton.Enabled=comparisonTable!=null&&!routedReview;
    FilterRows(batch.Count==0?RecordFilter.All:filter);
   }

   void DisplaySummary(){
    // The summary always occupies exactly one line. Updating its numbers
    // must not measure the entire tab hierarchy again on every checkbox.
    string selected=Loc.T("Vybrané")+": "+selectedCount+" / "+batch.Count;
    string errors=Loc.T("Chyby")+": "+selectedErrors;
    string full=selected+"  •  "+Loc.T("Počet etikiet")+": "+labelCount+"  •  "+errors;
    bool Fits(string text)=>TextRenderer.MeasureText(text,selectionInfo.Font).Width+10<=selectionInfo.Parent.ClientSize.Width;
    string summary=full;
    if(!Fits(summary)){
     string counts=labelCount+" "+Loc.T("ks")+"  •  "+errors;
     summary=selected+"  •  "+counts;
     if(!Fits(summary))summary=selectedCount+"/"+batch.Count+"  •  "+counts;
    }
    selectionInfo.AccessibleName=full;
    selectionInfo.Text=summary;
    exportSelected.Enabled=printSelected.Enabled=selectedCount>0&&selectedErrors==0;
    records.InvalidateCell(0,-1);
   }

   void FilterRows(RecordFilter next){
    records.EndEdit();
    int current=ActiveRecord;
    filter=next;
    refreshingRows=true;
    try{
     visibleRows.Clear();visibleSelected=0;
     for(int i=0;i<batch.Count;i++){
      var item=batch[i];
      bool match=filter switch{
       RecordFilter.Errors=>item.Error!=null,
       RecordFilter.Warnings=>item.Issues.Exists(issue=>!issue.Blocking),
       RecordFilter.Selected=>included[i],_=>true
      };
      if(!match)continue;
      if(included[i])visibleSelected++;
      visibleRows.Add(i);
     }
     if(records.RowCount!=visibleRows.Count)records.RowCount=visibleRows.Count;
     if(visibleRows.Count>0)records.CurrentCell=records.Rows[Math.Max(0,visibleRows.IndexOf(current))].Cells[0];
     records.Invalidate();
    }finally{refreshingRows=false;}
    for(int i=0;i<filters.Length;i++){
     bool active=i==(int)filter;
     var button=filters[i];
     button.SetActive(active);
     button.BackColor=active?(StudioTheme.HighContrast?SystemColors.Highlight:StudioTheme.Accent):StudioTheme.Panel(owner.dark);
     button.ForeColor=active?(StudioTheme.HighContrast?SystemColors.HighlightText:Color.White):StudioTheme.Text(owner.dark);
     button.FlatAppearance.BorderSize=active?2:1;
    }
    DisplaySummary();
    ShowRecordPreview();
   }
  }
 }
}
