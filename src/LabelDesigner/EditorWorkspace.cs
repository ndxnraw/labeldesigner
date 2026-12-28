using System;using System.Collections.Generic;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
 public partial class MainForm {
  Control paperDimensions,horizontalMargins,verticalMargins;
  Label marginHeading,paperHint;

  void BuildWorkspaceSettings(TableLayoutPanel label,TableLayoutPanel paper){
   var choices=new FlowLayoutPanel{AutoSize=true,WrapContents=true,AccessibleRole=AccessibleRole.Grouping};
   void Unit(string name,string symbol){
    var option=new RadioButton{Name=name,Text=symbol,AutoSize=true,Margin=new Padding(0,0,symbol=="mm"?8:0,0),
     TabIndex=choices.Controls.Count,Checked=Equals(units.SelectedItem,symbol)};
    option.CheckedChanged+=delegate{if(option.Checked&&!Equals(units.SelectedItem,symbol))units.SelectedItem=symbol;};
    units.SelectedIndexChanged+=delegate{option.Checked=Equals(units.SelectedItem,symbol);};
    choices.Controls.Add(option);
   }
   Unit("unitMm","mm");Unit("unitCm","cm");
   StackField(label,Loc.T("Jednotky"),choices);
   Control Dimensions(TableLayoutPanel panel,string width,string height)=>
    InspectorPair(panel,Loc.T("Šírka (mm)"),nums[width],Loc.T("Výška (mm)"),nums[height],true);
   Dimensions(label,"Width","Height");
   StackField(label,Loc.T("Rozlíšenie"),dpi);
   FitInspectorCombo(dpi);
   StackField(paper,Loc.T("Formát papiera"),paperPreset);
   FitInspectorCombo(paperPreset);
   paperDimensions=Dimensions(paper,"PageWidth","PageHeight");
   marginHeading=InspectorHeading(paper,"Okraje papiera");
   horizontalMargins=InspectorPair(paper,Loc.T("Ľavý (mm)"),nums["MarginX"],Loc.T("Pravý (mm)"),nums["MarginRight"],true);
   verticalMargins=InspectorPair(paper,Loc.T("Horný (mm)"),nums["MarginY"],Loc.T("Dolný (mm)"),nums["MarginBottom"],true);
   paperHint=ManagementLayout.Description("");
   StackAdd(paper,paperHint);
   CompactInspector(label);
   CompactInspector(paper);
   UpdatePaperFields();
   UpdateUnitLabels(label);
   UpdateUnitLabels(paper);
  }

  void UpdatePaperFields(){
   if(paperHint==null)return;
   bool usePaper=paperPreset.SelectedIndex>0;
   paperDimensions.Visible=paperPreset.SelectedIndex==7;
   marginHeading.Visible=horizontalMargins.Visible=verticalMargins.Visible=usePaper;
   paperHint.Visible=!usePaper;
   if(!usePaper)paperHint.Text=$"{nums["Width"].Value:0.###} × {nums["Height"].Value:0.###} {(unitFactor==10?"cm":"mm")}";
  }
  ModernTabs workspaceTabs;IssueView problemView;TableLayoutPanel selectionInspector;Label selectionOverview;Button selectionVisibility;readonly List<Button> selectionActions=new List<Button>();
  void InitializeEditorWorkspace(TableLayoutPanel stack,Panel left,Control labelSettings,Control paperSettings){
   workspaceTabs=new ModernTabs{Dock=DockStyle.Fill,AccessibleName=Loc.T("Panely editora"),CompactColumns=2,CompactTabTips=headerTips};
   var layers=workspaceTabs.AddEditorPage(Loc.T("Prvky"),HeaderIcon.Layers);
   layers.AutoScroll=false;
   var problems=workspaceTabs.AddEditorPage(Loc.T("Kontrola"),HeaderIcon.Check);
   workspaceTabs.AddEditorPage(Loc.T("Etiketa"),HeaderIcon.Label).Controls.Add(labelSettings);
   workspaceTabs.AddEditorPage(Loc.T("Papier"),HeaderIcon.Table).Controls.Add(paperSettings);
   elementList=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false,
    SelectionMode=SelectionMode.MultiExtended,DrawMode=DrawMode.OwnerDrawFixed,AccessibleName=Loc.T("Prvky")};
   elementList.DrawItem+=DrawEditorLayer;
   elementList.FontChanged+=delegate{elementList.ItemHeight=elementList.Font.Height+4;};
   elementList.ItemHeight=elementList.Font.Height+4;
   elementList.MouseMove+=delegate(object sender,MouseEventArgs args){
    int index=elementList.IndexFromPoint(args.Location);
    string fullName=index<0?null:elementList.GetItemText(elementList.Items[index]);
    if(fullName!=null&&TextRenderer.MeasureText(fullName,elementList.Font,Size.Empty,LayerTextFlags).Width<=elementList.ClientSize.Width-8)
     fullName=null;
    if((fullName??"")!=headerTips.GetToolTip(elementList))headerTips.SetToolTip(elementList,fullName);
   };
   elementList.MouseLeave+=delegate{headerTips.SetToolTip(elementList,null);};
   layers.Controls.Add(elementList);
   BuildLayerMenu();
   elementList.SelectedIndexChanged+=delegate{if(!studioSync)SelectFromLayerList();};
   elementList.MouseDoubleClick+=delegate(object sender,MouseEventArgs args){
    if(args.Button!=MouseButtons.Left)return;
    int index=LayerElementAt(elementList.IndexFromPoint(args.Location));
    if(index>=0&&SelectedInputBinding(index)!=null)BeginInlineText(index);
    else EditSelection();
   };
   problemView=new IssueView{Dock=DockStyle.Fill};problemView.SelectedIssueChanged+=SelectEditorIssue;
   problemView.RepairRequested+=issue=>{
    if(issue.Element!=-2){SelectEditorIssue(issue);FocusInspector();}
    else if(issue.InputId!=null&&activeScenarioId==null)EditTemplateInputs(issue.InputId);
   };
   problems.Controls.Add(problemView);
   StackAdd(stack,workspaceTabs);
   workspaceTabs.Margin=Padding.Empty;
   workspaceTabs.Dock=DockStyle.Fill;
   left.AutoScroll=false;
   stack.Padding=new Padding(8,4,0,0);
   stack.AutoSize=false;
   stack.Dock=DockStyle.Fill;
   stack.RowStyles[0]=new RowStyle(SizeType.Percent,100);
  }
  const TextFormatFlags LayerTextFlags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
  void DrawEditorLayer(object sender,DrawItemEventArgs args){
   args.DrawBackground();
   if(args.Index>=0&&args.Index<elementList.Items.Count){
    var bounds=Rectangle.Inflate(args.Bounds,-4,0);
    bounds.Width=Math.Min(bounds.Width,elementList.ClientSize.Width-8);
    if(bounds.Width>0)TextRenderer.DrawText(args.Graphics,elementList.GetItemText(elementList.Items[args.Index]),
     args.Font,bounds,args.ForeColor,LayerTextFlags|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsClipping);
   }
   args.DrawFocusRectangle();
  }
  void BuildLayerMenu(){
   layerMenu=new UiContextMenuStrip();
   var edit=FeatureItem("Upraviť prvok",HeaderIcon.AddText,EditSelection);
   edit.ShortcutKeyDisplayString="F2";
   var visibility=FeatureItem(VisibilityTitle,HeaderIcon.Visibility,EditVisibility);
   var stack=FeatureItem(StackTitle,HeaderIcon.Panels,ConfigureStack);
   var crop=FeatureItem(ImageCropTitle,HeaderIcon.Image,()=>BeginImageCrop(layerContextTarget));
   var replaceImage=FeatureItem(ReplaceCanvasImageTitle,HeaderIcon.Image,()=>ReplaceImage(layerContextTarget));
   var inputBinding=FeatureItem(InputBindingTitle,HeaderIcon.Data,()=>EditNamedInputBindingFor(layerContextTarget));
   var textStyle=FeatureItem(ConditionalTextStylesTitle,HeaderIcon.Visibility,()=>EditConditionalStyleFor(layerContextTarget));
   layerMenu.Items.AddRange(new ToolStripItem[]{edit,crop,replaceImage,inputBinding,textStyle,visibility,stack,
    FeatureItem("Do popredia",HeaderIcon.Panels,()=>Arrange("front")),
    FeatureItem("Do pozadia",HeaderIcon.Panels,()=>Arrange("back")),
    FeatureItem("Zamknúť / odomknúť",HeaderIcon.Settings,ToggleSelectionLock),
    new ToolStripSeparator(),FeatureItem("Odstrániť prvok",HeaderIcon.Delete,RemoveSelected)});
   layerMenu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs args){
    var selection=SelectedElements();
    layerContextTarget=pendingLayerContextTarget??LayerElementAt(FocusedLayerRow());
    pendingLayerContextTarget=null;
    args.Cancel=selection.Count==0;
    visibility.Enabled=CanEditVisibility();
    stack.Enabled=CanConfigureStack();
    edit.Enabled=selection.Count==1&&(!LayoutVariantPreviewActive||selection[0]>=-1)&&!elementMetadata.Exists(m=>m.Index==selection[0]&&m.Locked);
    crop.Visible=replaceImage.Visible=IsAuthoredImage(layerContextTarget);
    replaceImage.Enabled=CanReplaceImage(layerContextTarget);
    crop.Enabled=replaceImage.Enabled&&!preview.HiddenElements.Contains(layerContextTarget);
    inputBinding.Visible=OffersInputBinding(layerContextTarget);
    inputBinding.Enabled=!elementMetadata.Exists(m=>m.Index==layerContextTarget&&m.Locked);
    textStyle.Visible=layerContextTarget>=0&&layerContextTarget<grid.Rows.Count;
    textStyle.Enabled=inputBinding.Enabled;
   };
   elementList.ContextMenuStrip=layerMenu;
   elementList.MouseDown+=delegate(object sender,MouseEventArgs args){
    if(args.Button!=MouseButtons.Right)return;
    int index=elementList.IndexFromPoint(args.Location);
    pendingLayerContextTarget=LayerElementAt(index);
    if(index>=0&&!elementList.GetSelected(index)){
     preview.SelectElement(pendingLayerContextTarget.Value);
    }
   };
   Disposed+=delegate{layerMenu.Dispose();};
  }
  UiContextMenuStrip layerMenu;
  int? pendingLayerContextTarget;
  int layerContextTarget=-2;
  const int ListBoxGetCaretIndex=0x019F;
  [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
  static extern IntPtr SendLayerListMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
  int FocusedLayerRow()=>elementList.IsHandleCreated?
   SendLayerListMessage(elementList.Handle,ListBoxGetCaretIndex,IntPtr.Zero,IntPtr.Zero).ToInt32():elementList.SelectedIndex;
  int LayerElementAt(int row)=>row>=0&&row<elementList.Items.Count?((StudioItem)elementList.Items[row]).Index:-2;
  void OpenLayerMenuFromKeyboard(){
   int index=FocusedLayerRow();
   pendingLayerContextTarget=LayerElementAt(index);
   var row=index>=0&&index<elementList.Items.Count?elementList.GetItemRectangle(index):Rectangle.Empty;
   layerMenu.Show(elementList,new Point(row.Left+12,Math.Max(0,Math.Min(row.Bottom,elementList.ClientSize.Height))));
  }
  void InitializeSelectionInspector(){selectionInspector=Stack();inspectorHost.Controls.Add(selectionInspector);selectionOverview=new FocusText{AutoSize=true,UseMnemonic=false,Font=new Font(Font,FontStyle.Bold)};StackAdd(selectionInspector,selectionOverview);
   string[] names={"Zoskupiť","Rozoskupiť","Rozloženie a výber","Odstrániť prvok"};
   var icons=new[]{HeaderIcon.Group,HeaderIcon.Ungroup,HeaderIcon.Settings,HeaderIcon.Delete};
   for(int i=0;i<names.Length;i++){int command=i;var button=Btn(Loc.T(names[i]),delegate{try{if(command==0)Arrange("group");else if(command==1)Arrange("ungroup");else if(command==2)ShowArrange();else RemoveSelected();}catch(Exception ex){Error(ex);}},icons[i]);selectionActions.Add(button);StackAdd(selectionInspector,button);}selectionVisibility=VisibilityAction();StackAdd(selectionInspector,selectionVisibility);
   selectionStack=StackAction();StackAdd(selectionInspector,selectionStack);
   multiTextStylesAction=TextStylesAction("multiTextStyles");
   StackAdd(selectionInspector,multiTextStylesAction);
  }
  void SyncElementList(){
   var items=new List<StudioItem>();if(!hideBarcode)items.Add(new StudioItem{Index=-1,Name=MoreBarcodes.Name(MoreBarcodes.Kinds[Math.Max(0,kind.SelectedIndex)])});for(int i=0;i<grid.Rows.Count;i++)items.Add(new StudioItem{Index=i,Name=Convert.ToString(grid.Rows[i].Cells[0].Value)});for(int i=0;i<symbols.Count;i++)items.Add(new StudioItem{Index=-3-i,Name=symbols[i].Name+" "+(i+1)});
   Func<int,int> layer=index=>{var meta=elementMetadata.Find(m=>m.Index==index);return meta==null?(index==-1?50:index>=0?index:100-index):meta.Layer;};
   Func<int,int> paintOrder=index=>index==-1?grid.Rows.Count:index>=0?index:grid.Rows.Count+1+(-3-index);
   items.Sort((a,b)=>{int order=layer(b.Index).CompareTo(layer(a.Index));return order==0?paintOrder(b.Index).CompareTo(paintOrder(a.Index)):order;});
   foreach(var item in items){var meta=elementMetadata.Find(m=>m.Index==item.Index);if(preview.HiddenElements.Contains(item.Index))item.Name="["+Loc.T("Skryté pravidlom")+"] "+item.Name;if(meta!=null&&meta.Locked)item.Name="["+Loc.T("Zamknuté")+"] "+item.Name;if(meta!=null&&!string.IsNullOrEmpty(meta.Group))item.Name="["+Loc.T(preview.InVerticalStack(item.Index)?"Zvislá skupina":"Skupina")+"] "+item.Name;}
   bool rebuild=items.Count!=elementList.Items.Count;
   if(!rebuild)for(int i=0;i<items.Count;i++){var old=(StudioItem)elementList.Items[i];if(old.Index!=items[i].Index||old.Name!=items[i].Name){rebuild=true;break;}}
   // Keep the native range-selection anchor and scroll position on selection-only updates.
   int top=elementList.TopIndex;elementList.BeginUpdate();try{if(rebuild){elementList.Items.Clear();elementList.Items.AddRange(items.ToArray());}for(int i=0;i<items.Count;i++){bool selected=preview.Selection.Contains(items[i].Index);if(elementList.GetSelected(i)!=selected)elementList.SetSelected(i,selected);}if(rebuild&&items.Count>0)elementList.TopIndex=Math.Max(0,Math.Min(top,items.Count-1));}finally{elementList.EndUpdate();}
   elementList.AccessibleDescription=Loc.T("Vybrané prvky")+": "+preview.Selection.Count;
  }
  void SelectFromLayerList(){
   var selected=new List<int>();foreach(StudioItem item in elementList.SelectedItems)selected.Add(item.Index);
   if((Control.ModifierKeys&(Keys.Control|Keys.Shift))==0&&selected.Count==1){preview.SelectElement(selected[0]);return;}
   var removedGroups=new HashSet<string>();if((Control.ModifierKeys&(Keys.Control|Keys.Shift))!=0)foreach(int previous in preview.Selection)if(!selected.Contains(previous)){var meta=elementMetadata.Find(m=>m.Index==previous);if(!preview.InVerticalStack(previous)&&meta!=null&&!string.IsNullOrEmpty(meta.Group))removedGroups.Add(meta.Group);}
   selected.RemoveAll(index=>{var meta=elementMetadata.Find(m=>m.Index==index);return meta!=null&&removedGroups.Contains(meta.Group??"");});
   var groups=new HashSet<string>();foreach(int index in selected){var meta=elementMetadata.Find(m=>m.Index==index);if(!preview.InVerticalStack(index)&&meta!=null&&!string.IsNullOrEmpty(meta.Group))groups.Add(meta.Group);}foreach(var meta in elementMetadata)if(groups.Contains(meta.Group??"")&&!selected.Contains(meta.Index))selected.Add(meta.Index);
   int primary=selected.Find(i=>!preview.Selection.Contains(i));if(selected.Contains(preview.SelectedIndex))primary=preview.SelectedIndex;if(selected.Contains(primary)){selected.Remove(primary);selected.Insert(0,primary);}preview.SelectMany(selected,true);
  }
  bool ShowSelectionInspector(){int count=preview.Selection.Count;bool show=count!=1||preview.SelectedIndex==-2;selectionInspector.Visible=show;if(!show)return false;selectionOverview.Text=count==0?Loc.T("Nie je vybraný prvok"):Loc.T("Vybrané prvky")+": "+count;foreach(var button in selectionActions)button.Enabled=count>0;bool grouped=SelectedVisibilityGroup()!=null;
   selectionActions[0].Visible=count>1&&!grouped;
   selectionActions[1].Visible=count>1&&grouped;
   selectionActions[0].Enabled=selectionActions[1].Enabled=MovableSelection();
   selectionVisibility.Enabled=CanEditVisibility();selectionStack.Enabled=CanConfigureStack();multiTextStylesAction.Visible=preview.Selection.Exists(index=>index>=0&&!elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked));codeInspector.Visible=textInspector.Visible=false;return true;}
  void ToggleSelectionLock(){var selected=SelectedElements();bool unlock=selected.Count>0&&selected.TrueForAll(index=>elementMetadata.Exists(m=>m.Index==index&&m.Locked));Arrange(unlock?"unlock":"lock");}
  void EditSelection(){if(preview.Selection.Count!=1)return;int index=preview.SelectedIndex;if(elementMetadata.Exists(m=>m.Index==index&&m.Locked))return;if(index==-1){if(LayoutVariantPreviewActive)FocusInspector();else ChooseBarcode(true);return;}if(index>=0)BeginInlineText(index);else if(index<=-3&&!LayoutVariantPreviewActive)EditSymbol(index);}
  void SelectEditorIssue(LabelIssue issue){preview.HighlightedSafetyZone=issue?.SafetyZone;if(issue!=null&&issue.Element!=-2){preview.SelectElement(issue.Element);preview.ProblemElements.Clear();preview.ProblemElements.Add(issue.Element);}preview.Invalidate();}
  void SyncIssueViews(){if(problemView==null)return;var issues=scenarioPreviewIssues??labelIssues;problemView.SetIssues(issues);workspaceTabs.SetTitle(1,Loc.T("Kontrola")+(issues.Count==0?"":" ("+issues.Count+")"));}
  void FocusProblems(){if(workspaceTabs==null)return;if(studioBody.ColumnStyles[0].Width==0)SetStudioPanel(0,true);workspaceTabs.SelectedIndex=1;problemView.FocusList();}
  void FocusInspector(){
   if(studioBody.ColumnStyles[2].Width==0)SetStudioPanel(2,true);
   int index=preview.SelectedIndex;
   Control target;
   if(preview.Selection.Count!=1||index==-2)target=selectionOverview;
   else if(SelectedInputBinding(index)!=null)target=index==-1?codeInputBinding:elementInputBinding;
   else if(index==-1)target=ean.Visible?ean:gs1Button;
   else if(index<0)target=inspectNumbers[0];
   else if(elementMetadata.Exists(meta=>meta.Index==index&&meta.Calculation!=null))target=textCalculation;
   else target=HasTextTranslations(index)?textTranslations:inspectText;
   if(target.Parent==textData.Body)textData.Expand();
   if(target==inspectNumbers[0])textPosition.Expand();
   if(target.CanSelect)target.Focus();
  }
  void CycleEditorSection(bool backwards){
   if(studioBody==null)return;
   var left=studioBody.GetControlFromPosition(0,0);
   Control[] sections={headerCommands,left,preview.Parent,inspectorHost.Parent};
   int current=Array.FindIndex(sections,section=>section.ContainsFocus);
   if(current<0)current=backwards?0:sections.Length-1;
   for(int step=1;step<=sections.Length;step++){
    int next=(current+(backwards?sections.Length-step:step))%sections.Length;
    if(next==1&&studioBody.ColumnStyles[0].Width==0||next==3&&studioBody.ColumnStyles[2].Width==0)continue;
    if(next==2?preview.Focus():sections[next].SelectNextControl(null,true,true,true,false))return;
   }
  }
 }
}
