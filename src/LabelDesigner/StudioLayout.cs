using System;using System.IO;using System.Drawing;using System.Windows.Forms;using System.Collections.Generic;
namespace EanEtikety {
public static class StudioTheme {
 static Func<bool> detectHighContrast=()=>SystemInformation.HighContrast;
 internal static bool HighContrast=>detectHighContrast();
 public static Color Bg(bool dark){return HighContrast?SystemColors.Control:ColorTranslator.FromHtml(dark?"#111722":"#F4F6F9");}
 public static Color Panel(bool dark){return HighContrast?SystemColors.Control:ColorTranslator.FromHtml(dark?"#192231":"#FFFFFF");}
 public static Color Text(bool dark){return HighContrast?SystemColors.ControlText:ColorTranslator.FromHtml(dark?"#EDF2FA":"#182235");}
 public static Color Edge(bool dark){return HighContrast?SystemColors.WindowText:ColorTranslator.FromHtml(dark?"#778BA7":"#7D8CA2");}
 public static readonly Color Accent=Color.FromArgb(36,88,211);
}
public sealed class StudioMenuColors:ProfessionalColorTable {
 readonly bool dark;public StudioMenuColors(bool value){dark=value;UseSystemColors=false;}
 public override Color ToolStripDropDownBackground{get{return StudioTheme.Panel(dark);}}
 public override Color ImageMarginGradientBegin{get{return StudioTheme.Panel(dark);}}
 public override Color ImageMarginGradientMiddle{get{return StudioTheme.Panel(dark);}}
 public override Color ImageMarginGradientEnd{get{return StudioTheme.Panel(dark);}}
 public override Color MenuItemSelected{get{return StudioTheme.HighContrast?SystemColors.Highlight:dark?Color.FromArgb(35,65,110):Color.FromArgb(214,228,255);}}
 public override Color MenuItemSelectedGradientBegin{get{return MenuItemSelected;}}
 public override Color MenuItemSelectedGradientEnd{get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientBegin{get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientMiddle{get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientEnd{get{return MenuItemSelected;}}
 public override Color MenuItemBorder{get{return StudioTheme.HighContrast?SystemColors.HighlightText:StudioTheme.Accent;}}
 public override Color MenuBorder{get{return StudioTheme.Edge(dark);}}
}
public partial class MainForm {
 TableLayoutPanel studio,studioBody,codeInspector,textInspector;Panel inspectorHost;ListBox elementList;SplitContainer tableSplit;Label selectionTitle;bool studioSync;
 TextBox inspectText;NumericUpDown[] inspectNumbers;FontChoiceButton inspectFont;CheckBox inspectBold,inspectAutoWidth;TextAlignmentChoices inspectAlignment;Button printPrimary;ContextMenuStrip exportMenu,viewMenu,zoomMenu;string studioStatusDetails;
 static TableLayoutPanel Stack(){var p=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(12)};p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return p;}
 static void StackAdd(TableLayoutPanel p,Control c){c.Dock=DockStyle.Top;c.Margin=new Padding(0,4,0,8);c.TabIndex=p.Controls.Count;p.Controls.Add(c,0,p.RowCount++);p.RowStyles.Add(new RowStyle(SizeType.AutoSize));}
 void StackField(TableLayoutPanel p,string title,Control c){c.AccessibleName=title;var label=new Label{Text=title,AutoSize=true,UseMnemonic=false};label.TextChanged+=delegate{c.AccessibleName=label.Text;};StackAdd(p,label);StackAdd(p,c);}
 void MoveField(TableLayoutPanel source,Control c,TableLayoutPanel target){var label=source.GetControlFromPosition(0,source.GetRow(c));StackField(target,label==null?c.AccessibleName:label.Text,c);}
 void BuildStudio(){SuspendLayout();var old=Controls[0];var basic=(TableLayoutPanel)units.Parent;
  studio=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(6,0,6,6)};studio.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));studio.RowStyles.Add(new RowStyle(SizeType.Absolute,44));studio.RowStyles.Add(new RowStyle(SizeType.Absolute,46));studio.RowStyles.Add(new RowStyle(SizeType.Percent,100));studio.RowStyles.Add(new RowStyle(SizeType.Absolute,34));Controls.Add(studio);
  var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Margin=new Padding(0)};headerSurface=top;top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));studio.Controls.Add(top,0,0);

  BuildEditorCommands(top);
  BuildProjectTabs();
  tableSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,Panel2Collapsed=true,SplitterWidth=6,Panel1MinSize=180,Panel2MinSize=100};studio.Controls.Add(tableSplit,0,2);grid.Dock=DockStyle.Fill;for(int i=1;i<=5;i++)grid.Columns[i].DefaultCellStyle.Format="0.###";tableSplit.Panel2.Controls.Add(grid);
  studioBody=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};studioBody.RowStyles.Add(new RowStyle(SizeType.Percent,100));studioBody.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,240));studioBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));studioBody.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,300));tableSplit.Panel1.Controls.Add(studioBody);
  var left=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};studioBody.Controls.Add(left,0,0);var leftStack=Stack();left.Controls.Add(leftStack);
  var lp=Stack();var pp=Stack();
  BuildWorkspaceSettings(lp,pp);
  InitializeEditorWorkspace(leftStack,left,lp,pp);
  studioBody.Controls.Add(BuildCanvasArea(),1,0);
  var right=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
  studioBody.Controls.Add(right,2,0);
  inspectorHost=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
  right.Controls.Add(inspectorHost);
  InitializePanelDividers(left,right);
  // Populate each inspector once before measuring its auto-sized rows.
  // Otherwise every insertion or margin change measures the whole sidebar.
  inspectorHost.SuspendLayout();
  codeInspector=Stack();
  textInspector=Stack();
  selectionInspector=Stack();
  TableLayoutPanel[] panels=[codeInspector,textInspector,selectionInspector];
  foreach(var panel in panels){
   panel.SuspendLayout();
   inspectorHost.Controls.Add(panel);
  }
  BuildCodeInspector(basic);
  BuildInspector();
  InitializeSelectionInspector();
  foreach(var panel in panels){
   CompactInspector(panel);
   panel.ResumeLayout(true);
  }
  inspectorHost.ResumeLayout(true);
  InitializeRotationMenu();BuildEditorStatus();
  // Keep legacy export enable-state controls and preferences alive without displaying them.
  old.Visible=false;Controls.Remove(old);old.Parent=new Panel();legacyStudio=old.Parent;
  preview.ElementSelected+=delegate{SyncStudio();};grid.CellEnter+=delegate{if(!loading)SyncStudio();};grid.CellClick+=delegate{if(!loading)SyncStudio();};grid.CellValueChanged+=delegate{if(!loading)SyncStudio();};preview.SizeChanged+=delegate{PositionInlineText();};preview.Scroll+=delegate{PositionInlineText();};preview.EditFinished+=delegate{SyncStudio();};TextChanged+=delegate{UpdateWindowTitle();};

  Disposed+=delegate{captionDelay.Dispose();headerTips.Dispose();legacyStudio.Dispose();foreach(var menu in new[]{zoomMenu,canvasLayoutMenu,exportMenu,viewMenu,projectMenu,insertMenu,templateMenu,dataMenu,quickMenu})menu.Dispose();};LoadStudioLayout();studioPanelsReady=true;FormClosing+=delegate{if(welcome==null)SaveStudioLayout();};MinimumSize=new Size(1024,640);Size=new Size(1440,900);ApplyTheme();Gs1State();SyncStudio();InitializeWindowHeader();ResumeLayout(true);UpdateToolbarLayout();
 }
 Control legacyStudio;Button centerBarcode;
 class StudioItem{public int Index;public string Name;public override string ToString(){return Name;}}
 void BuildInspector(){
  selectionTitle=InspectorHeading(textInspector,"Text");
  inspectText=new TextEditBox{Multiline=true,Height=64,MaxLength=4000,HideSelection=false};
  void FitTextBox(object sender,EventArgs args){
   if(inspectText.ClientSize.Width<16)return;
   int lines=TextRenderer.MeasureText(inspectText.Text,inspectText.Font,new Size(inspectText.ClientSize.Width-4,0),
    TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Height;
   int height=Math.Clamp(lines,inspectText.Font.Height,inspectText.Font.Height*3)+10;
   if(inspectText.Height!=height)inspectText.Height=height;
  }
  inspectText.FontChanged+=FitTextBox;
  inspectText.SizeChanged+=FitTextBox;
  inspectText.TextChanged+=FitTextBox;
  inspectText.AccessibleName=Loc.T("Obsah");
  StackAdd(textInspector,inspectText);
  BuildInspectorFormatting();
  inspectText.TextChanged+=delegate{if(!studioSync&&!loading)CommitInspectorText();};
  inspectText.KeyDown+=InspectorTextKey;
  ((TextEditBox)inspectText).EndRequested+=commit=>InspectorTextKey(inspectText,new KeyEventArgs(commit?Keys.Enter:Keys.Escape));
  inspectText.Validated+=delegate{FinishTextEditing(true);};
  ((TextEditBox)inspectText).FormatRequested+=style=>ApplySelectionStyle(inspectText,style);

  inspectNumbers=new NumericUpDown[5];
  for(int i=0;i<inspectNumbers.Length;i++){
   int field=i;
   var number=new ClickWheelNumericUpDown{DecimalPlaces=3,Minimum=i<2?-500:i==4?4:1,Maximum=i==4?144:500,Increment=.1m};
   inspectNumbers[i]=number;
   number.ValueChanged+=delegate{
    if(studioSync)return;
    if((field==2||field==3)&&inspectAutoWidth!=null)inspectAutoWidth.Checked=false;
    CommitInspector();
   };
  }
  projectedTextStyleLabel=ManagementLayout.Description("");
  projectedTextStyleLabel.Name="projectedTextStyle";
  StackAdd(textInspector,projectedTextStyleLabel);
  inspectFont=new FontChoiceButton{Name="inspectFont"};
  inspectFont.Click+=delegate{ChooseInspectorFont();};
  typographyFields=InspectorPair(textInspector,Loc.T("Font"),inspectFont,Loc.T("Veľkosť (pt)"),inspectNumbers[4]);
  inspectAlignment=new TextAlignmentChoices{Name="inspectAlignment"};
  StackAdd(textInspector,inspectAlignment);
  inspectAlignment.AlignmentChanged+=delegate{if(!studioSync)CommitInspector();};

  AddImageInspectorActions(textInspector);
  BuildTableInspector(textInspector);
  textPosition=AddInspectorSection(textInspector,"textPosition","Poloha a rozmery",true);
  var position=textPosition.Body;
  InspectorPair(position,"X (mm)",inspectNumbers[0],"Y (mm)",inspectNumbers[1]);
  InspectorPair(position,Loc.T("Šírka")+" (mm)",inspectNumbers[2],Loc.T("Výška")+" (mm)",inspectNumbers[3]);
  textRotation=AddRotationField(position);
  textFit=AddInspectorSection(textInspector,"textFit","Text v poli");
  inspectAutoWidth=new CheckBox{Text=Loc.T("Šírka podľa textu"),AutoSize=true};
  StackAdd(textFit.Body,inspectAutoWidth);
  inspectAutoWidth.CheckedChanged+=delegate{TextSizingChanged(false);};
  BuildTextFitInspector();

  textData=AddInspectorSection(textInspector,"textData","Údaje a preklady");
  elementInputBinding=Btn(Loc.T(InputBindingTitle),EditNamedInputBinding,HeaderIcon.Data);
  elementInputBinding.Name="elementInputBinding";
  StackAdd(textData.Body,elementInputBinding);
  textTranslations=Btn(Loc.T("Preklady textu…"),EditTextTranslations,HeaderIcon.AddText);
  StackAdd(textData.Body,textTranslations);
  textDataFormat=Btn(Loc.T("Formát údajov…"),EditTextDataFormat,HeaderIcon.Data);
  StackAdd(textData.Body,textDataFormat);
  textCalculation=Btn(Loc.T(CalculationTitle),EditFieldCalculation,HeaderIcon.Data);
  StackAdd(textData.Body,textCalculation);

  textRules=AddInspectorSection(textInspector,"textRules","Štýly a pravidlá");
  inspectBold=new CheckBox{Text=Loc.T("Tučné písmo v celom poli"),AutoSize=true};
  StackAdd(textRules.Body,inspectBold);
  inspectBold.CheckedChanged+=delegate{if(!studioSync)CommitInspector();};
  textStylesAction=TextStylesAction("editTextStyles");
  StackAdd(textRules.Body,textStylesAction);
  conditionalTextStylesAction=NamedEditorButton("editConditionalTextStyles",ConditionalTextStylesTitle,
   EditConditionalTextStyles,HeaderIcon.Visibility);
  StackAdd(textRules.Body,conditionalTextStylesAction);
  StackAdd(textRules.Body,VisibilityAction());
  textStack=StackAction();
  StackAdd(textRules.Body,textStack);
  StackAdd(textInspector,Btn(Loc.T("Odstrániť prvok"),RemoveSelected,HeaderIcon.Delete));
 }
 void SyncStudio(){if(studio==null||studioSync)return;studioSync=true;try{UpdateWindowTitle();SyncConditionalTextStyle(preview.SelectedIndex);foreach(ToolStripItem item in exportMenu.Items)item.Enabled=pdf.Enabled;printPrimary.Enabled=pdf.Enabled;SyncQuickTools();int index=preview.SelectedIndex;SyncImageInspector(index);SyncTableInspector(index);if(textEditBefore!=null&&textEditIndex!=index)FinishTextEditing(true);SyncElementList();
  bool layoutPreview=LayoutVariantPreviewActive;nums["Width"].Enabled=nums["Height"].Enabled=!layoutPreview;SyncRotation();SyncNamedInputBinding(index);bool locked=elementMetadata.Exists(m=>m.Index==index&&m.Locked);textInspector.Enabled=!locked;foreach(DataGridViewRow row in grid.Rows){row.ReadOnly=elementMetadata.Exists(m=>m.Index==row.Index&&m.Locked);if(!row.ReadOnly){row.Cells[0].ReadOnly=SelectedInputBinding(row.Index)!=null;for(int column=1;column<=4;column++)row.Cells[column].ReadOnly=layoutPreview;bool styled=TextStyleId(row.Index)!=null;row.Cells[5].ReadOnly=row.Cells[7].ReadOnly=row.Cells[8].ReadOnly=styled;}}bool mainLocked=elementMetadata.Exists(m=>m.Index==-1&&m.Locked);codeInspector.Enabled=!mainLocked;bool inStack=preview.InVerticalStack(index);bool mainInStack=preview.InVerticalStack(-1);codeStack.Visible=index==-1&&mainInStack;textStack.Visible=inStack;codeStack.Enabled=textStack.Enabled=!layoutPreview;nums["BarX"].Enabled=nums["BarY"].Enabled=!mainInStack&&!layoutPreview;centerBarcode.Enabled=!mainLocked&&!hideBarcode&&!mainInStack&&!layoutPreview;centerBarcode.Visible=index==-1;if(ShowSelectionInspector())return;bool isCode=index==-1||index==-2;codeInspector.Visible=isCode;textInspector.Visible=!isCode;if(isCode){SyncInspectorSections(-1,false);return;}var el=ElementTransform.Get(preview.Settings,index);if(el==null)return;bool text=index>=0,translated=text&&HasTextTranslations(index),bound=SelectedInputBinding(index)!=null;bool calculated=text&&elementMetadata.Exists(meta=>meta.Index==index&&meta.Calculation!=null);UpdateUnitLabels(textInspector);selectionTitle.Text=text?Loc.T("Text"):symbols[-3-index].Name;
  bool directText=text&&!translated&&!calculated&&!bound;
  bool inline=inlineText!=null&&textEditIndex==index;
  inspectText.Visible=directText&&!inline;
  textTranslations.Visible=text&&!calculated&&!bound;
  textDataFormat.Visible=text;
  textCalculation.Visible=text&&!bound;
  formattingBar.Visible=text&&!inline;
  boldSelection.Visible=italicSelection.Visible=styleTextButton.Visible=directText;
  typographyFields.Visible=inspectAlignment.Visible=text&&!inline;
  textStylesAction.Visible=inspectBold.Visible=text;
  inspectNumbers[4].Enabled=text;inspectAutoWidth.Enabled=(!translated||bound)&&!inStack;inspectNumbers[0].Enabled=inspectNumbers[1].Enabled=!inStack&&!layoutPreview;inspectNumbers[2].Enabled=inspectNumbers[3].Enabled=!layoutPreview;
  textArtworkColor.Visible=text;
  if(text){
   var color=(grid.Rows[index].Cells[TextColorColumn].Value as string)??"#000000";
   textArtworkColor.AccessibleName=Loc.T("Farba textu…");
   string help=textArtworkColor.AccessibleName+" · "+color;
   if(headerTips.GetToolTip(textArtworkColor)!=help){
    textArtworkColor.AccessibleDescription=color;
    headerTips.SetToolTip(textArtworkColor,help);
    textArtworkColor.Invalidate();
   }
  }
  bool line=index<=-3&&symbols[-3-index].Shape!=null&&symbols[-3-index].Shape.IsLine;
  double[] values={el.X/unitFactor,el.Y/unitFactor,el.Width/unitFactor,el.Height/unitFactor,el.Font};for(int i=0;i<5;i++){inspectNumbers[i].Minimum=i<2?-500/(decimal)unitFactor:i==4?4:(i==3&&line?(decimal)ShapeContent.MinimumLineThickness:1)/(decimal)unitFactor;inspectNumbers[i].Maximum=i==4?144:500/(decimal)unitFactor;if(!inspectNumbers[i].ContainsFocus)inspectNumbers[i].Value=Math.Max(inspectNumbers[i].Minimum,Math.Min(inspectNumbers[i].Maximum,(decimal)values[i]));}
  if(text){var row=grid.Rows[index];if(!inspectText.ContainsFocus||inspectedTextIndex!=index)inspectText.Text=Convert.ToString(row.Cells[0].Value);inspectFont.Text=Convert.ToString(row.Cells[8].Value);headerTips.SetToolTip(inspectFont,inspectFont.Text);inspectBold.Checked=Convert.ToBoolean(row.Cells[6].Value);inspectAlignment.Centered=Convert.ToBoolean(row.Cells[7].Value);SyncTextFitInspector(row);SyncNamedTextStyleInspector(index);inspectedTextIndex=index;RefreshInspectorFormatting();}
  SyncInspectorSections(index,text);
 }finally{studioSync=false;PositionSelectionTools();}}
 static void InspectorVisible(Control field,bool visible){
  var parent=(TableLayoutPanel)field.Parent;
  int captionRow=parent.GetRow(field)-1;
  field.Visible=visible;
  foreach(Control child in parent.Controls)
   if(child is Label&&parent.GetRow(child)==captionRow)child.Visible=visible;
 }
 void CommitInspector(){if(studioSync||loading||preview.Selection.Count!=1||elementMetadata.Exists(m=>m.Index==preview.SelectedIndex&&m.Locked))return;int index=preview.SelectedIndex;if(index>=0&&index<grid.Rows.Count){loading=true;try{var r=grid.Rows[index];if(SelectedInputBinding(index)==null)WriteStyledText(r,inspectText.Text);for(int i=LayoutVariantPreviewActive?4:0;i<5;i++)r.Cells[i+1].Value=(double)inspectNumbers[i].Value;r.Cells[6].Value=inspectBold.Checked;r.Cells[7].Value=inspectAlignment.Centered;if(TextStyleId(index)==null||!inspectFixedFit.Checked)r.Cells[9].Value=inspectAutoWidth.Checked;inspectFitMinimum.Maximum=inspectNumbers[4].Value;r.Cells[MinimumFitColumn].Value=inspectFixedFit.Checked?(double)inspectFitMinimum.Value:0d;}finally{loading=false;}StoreAutoGeometry(index);Changed(this,EventArgs.Empty);}else if(!LayoutVariantPreviewActive&&index<=-3&&-3-index<symbols.Count){var symbol=symbols[-3-index];symbol.X=(double)inspectNumbers[0].Value*unitFactor;symbol.Y=(double)inspectNumbers[1].Value*unitFactor;symbol.Width=(double)inspectNumbers[2].Value*unitFactor;symbol.Height=(double)inspectNumbers[3].Value*unitFactor;if(symbol.Matrix!=null&&BarcodeCatalog.Square(symbol.Matrix.Type))symbol.Height=symbol.Width;Changed(this,EventArgs.Empty);}}
 void StyleStudioMenus(){foreach(var menu in new[]{featureMenu,projectMenu,insertMenu,templateMenu,dataMenu,quickMenu,exportMenu,viewMenu,zoomMenu,canvasLayoutMenu,rotationMenu,layerMenu})if(menu!=null){menu.Renderer=new StudioFeatureRenderer(dark);menu.ForeColor=StudioTheme.Text(dark);foreach(ToolStripItem item in menu.Items)if(item is StudioIconMenuItem icon)icon.RefreshIcon(menu.ForeColor,(int)(20*PanelScale));}}
 void RefreshStudioMenus(){RefreshHeaderActions();RefreshCommandHints();foreach(var menu in new[]{exportMenu,viewMenu,zoomMenu,rotationMenu,layerMenu})if(menu!=null)foreach(ToolStripItem item in menu.Items){item.Text=Loc.T(item.Text);var dropdown=item as ToolStripDropDownItem;if(dropdown!=null)foreach(ToolStripItem child in dropdown.DropDownItems)child.Text=Loc.T(child.Text);}RefreshCanvasLayout();RefreshCanvasZoom();UpdateToolbarLayout();}
 void LoadStudioLayout(){try{string path=startupPath+".layout";if(!File.Exists(path))return;var v=File.ReadAllLines(path);tableSplit.Panel2Collapsed=v[0]!="1";LoadStudioPanels(v);LoadCanvasViewOptions(v);int size;if(v.Length>3&&int.TryParse(v[3],out size))Shown+=delegate{if(!tableSplit.Panel2Collapsed)tableSplit.SplitterDistance=Math.Max(tableSplit.Panel1MinSize,Math.Min(tableSplit.Height-tableSplit.Panel2MinSize-6,size));};}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}}
 void SaveStudioLayout(){try{RememberStudioPanelWidths();Atomic(startupPath+".layout",delegate(string p){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllLines(p,new[]{TableVisibleInLayout?"1":"0",leftOpen?"1":"0",rightOpen?"1":"0",tableSplit.SplitterDistance.ToString(),leftPanelWidth.ToString(System.Globalization.CultureInfo.InvariantCulture),inspectorPanelWidth.ToString(System.Globalization.CultureInfo.InvariantCulture),preview.ShowRulers?"1":"0",preview.SnapToGuides?"1":"0"});});}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}}
 void StudioPreferences(){using(var dialog=new Form{Text=Loc.T("Nastavenia"),Size=new Size(440,330),MinimumSize=new Size(360,260),StartPosition=FormStartPosition.CenterParent,Font=Font,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.Dpi}){
  var viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true};dialog.Controls.Add(viewport);var stack=Stack();viewport.Controls.Add(stack);var oldParent=language.Parent;int oldIndex=oldParent.Controls.GetChildIndex(language);
  var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(12,4,12,8),FlowDirection=FlowDirection.RightToLeft};dialog.Controls.Add(actions);var close=Btn(Loc.T("Zavrieť"),()=>dialog.Close());actions.Controls.Add(close);dialog.CancelButton=close;
  try{
   StackField(stack,Loc.T("Jazyk"),language);
   StackAdd(stack,Btn(Loc.T("Zmeniť tému"),delegate{ToggleTheme();ApplyColors(dialog);}));
   StackAdd(stack,Btn(Loc.T("Uložiť nastavenia spustenia"),delegate{
    if(TrySaveStartup()&&welcome!=null)dialog.DialogResult=DialogResult.OK;
   }));
   ApplyColors(dialog);dialog.ShowDialog(this);
  }
  finally{oldParent.Controls.Add(language);oldParent.Controls.SetChildIndex(language,Math.Min(oldIndex,oldParent.Controls.Count-1));}
 }if(welcome==null)SyncStudio();}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(welcome!=null)return welcome.Command(key)||base.ProcessCmdKey(ref msg,key);
  if(HeaderKey(key))return true;
  if(InlineToolbarKey(key))return true;
  if(CanvasCommandKey(key))return true;
  keyboardHeaderFocus=(key&Keys.KeyCode)==Keys.Tab;
  if(ProcessProjectKey(key))return true;
  if(key==EditorShortcutBindings.SearchKey){ShowEditorCommandSearch();return true;}
  if(key==Keys.Escape&&preview.ImageCropKey(key))return true;
  if(key==(Keys.Control|Keys.Oemplus)||key==(Keys.Control|Keys.Shift|Keys.Oemplus)||key==(Keys.Control|Keys.Add)){AdjustCanvasZoom(true);return true;}
  if(key==(Keys.Control|Keys.OemMinus)||key==(Keys.Control|Keys.Subtract)){AdjustCanvasZoom(false);return true;}
  if(key==(Keys.Control|Keys.D0)||key==(Keys.Control|Keys.NumPad0)){preview.ViewZoom=0;return true;}
  if(key==Keys.F6||key==(Keys.Shift|Keys.F6)){CycleEditorSection(key==(Keys.Shift|Keys.F6));return true;}
  if(key==Keys.F8){RememberCommand("check");FocusProblems();return true;}
  if(key==Keys.F4){RememberCommand("properties");FocusInspector();return true;}
  if(key==Keys.F11&&!EditorShortcuts.ContainsValue(key)){RememberCommand("focus-mode");ToggleFocusMode();return true;}
  if((key==(Keys.Shift|Keys.F10)||key==Keys.Apps)&&elementList!=null&&elementList.Focused){OpenLayerMenuFromKeyboard();return true;}
  if((key==Keys.F2||key==Keys.Enter)&&elementList!=null&&elementList.Focused){EditSelection();return true;}
  if(!EditingText()&&(key==(Keys.Control|Keys.Z)||key==(Keys.Control|Keys.Y))){RememberCommand(key==(Keys.Control|Keys.Y)?"redo":"undo");StepHistory(key==(Keys.Control|Keys.Y));return true;}
  if(!EditingText()&&(key==(Keys.Control|Keys.OemCloseBrackets)||key==(Keys.Control|Keys.OemOpenBrackets))){RotateSelected(key==(Keys.Control|Keys.OemCloseBrackets)?90:-90);return true;}
  if((key==(Keys.Control|Keys.C)||key==(Keys.Control|Keys.V))&&!EditingText()){if(key==(Keys.Control|Keys.C))CopyElement();else PasteElement();return true;}
  if(key==Keys.Delete&&(elementList.Focused||preview.Focused)){RemoveSelected();return true;}
  if(key==(Keys.Control|Keys.O)){RememberCommand("open");Open();return true;}
  if(key==(Keys.Control|Keys.S)){RememberCommand("save");Save();return true;}
  if(key==(Keys.Control|Keys.Shift|Keys.S)){RememberCommand("save-as");SaveAs();return true;}
  if(key==(Keys.Control|Keys.P)){RememberCommand("print");PrintLabel();return true;}
  if(TryRunCustomShortcut(key))return true;
  return base.ProcessCmdKey(ref msg,key);
 }
}
}
