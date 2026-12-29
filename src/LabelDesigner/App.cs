using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety {
public partial class MainForm:Form {
 Dictionary<string,NumericUpDown> nums=new Dictionary<string,NumericUpDown>();
 TextBox ean=new TextBox();ComboBox kind=new ModernComboBox(),dpi=new ModernComboBox();CheckBox digits=new CheckBox(),sheet=new CheckBox();
 DataGridView grid=new DataGridView();PreviewPanel preview=new PreviewPanel();Label status=new Label();Label formatHint=new Label();Timer timer=new Timer();
 bool loading=false,dirty=false;string settingsPath=null;Button pdf,docx,zpl,svg;
 public MainForm():this(StartupStore.DefaultPath){}
 public MainForm(string preferencesPath):this(preferencesPath,false){}
 internal MainForm(string preferencesPath,bool printStationOnly){startupPath=preferencesPath;
  if(printStationOnly){InitializePrintStationHost();return;}
  Text="ND LabelDesigner — Pre-release";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Font=UiFonts.Default;Size=new Size(1440,980);MinimumSize=new Size(1180,800);StartPosition=FormStartPosition.CenterScreen;BackColor=Color.White;AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Padding=new Padding(14)};root.RowStyles.Add(new RowStyle(SizeType.Absolute,50));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,70));root.RowStyles.Add(new RowStyle(SizeType.Percent,30));root.RowStyles.Add(new RowStyle(SizeType.Absolute,82));Controls.Add(root);
  var toolbar=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};root.Controls.Add(toolbar,0,1);
  var heading=new Label{Padding=new Padding(54,0,0,0),Text="ND LabelDesigner — Pre-release",Dock=DockStyle.Fill,Font=new Font("Segoe UI",21,FontStyle.Bold)};heading.Paint+=delegate(object sender,PaintEventArgs e){using(var logo=BrandLogo.Image(38))e.Graphics.DrawImage(logo,6,(heading.Height-38)/2,38,38);};root.Controls.Add(heading,0,0);

  toolbar.Controls.Add(Btn(Loc.T("Otvoriť"),Open));toolbar.Controls.Add(Btn(Loc.T("Uložiť"),Save));toolbar.Controls.Add(Btn(Loc.T("Uložiť ako"),SaveAs));
  pdf=Btn("Export PDF",delegate{Export("pdf");});docx=Btn("Export Word",delegate{Export("docx");});zpl=Btn("Export ZPL",delegate{Export("zpl");});
  svg=Btn("Export SVG",delegate{Export("svg");});
  foreach(var b in new[]{pdf,docx,zpl,svg}){b.BackColor=Color.FromArgb(28,73,153);b.ForeColor=Color.White;toolbar.Controls.Add(b);}toolbar.Controls.Add(Btn(Loc.T("Tlačiť"),PrintLabel));toolbar.Controls.Add(Btn(Loc.T("Návod"),Help));themeButton=Btn(Loc.T("Svetlý režim"),ToggleTheme);toolbar.Controls.Add(themeButton);
  var upper=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};upper.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,440));upper.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.Controls.Add(upper,0,2);
  var tabs=new ModernTabs{Dock=DockStyle.Fill,Margin=new Padding(0,0,12,0)};upper.Controls.Add(tabs,0,0);upper.Controls.Add(preview,1,0);preview.Dock=DockStyle.Fill;
  var basic=Tab(tabs,Loc.T("Etiketa a kód"));var page=Tab(tabs,Loc.T("Papier a kópie"));
  basic.SuspendLayout();page.SuspendLayout();
  ComboStyle(units);units.DropDownStyle=ComboBoxStyle.DropDownList;units.Items.AddRange(new object[]{"mm","cm"});AddRow(basic,Loc.T("Jednotky rozmerov"),units);units.SelectedIndexChanged+=delegate{ChangeUnit();};
  AddNum(basic,Loc.T("Šírka etikety (mm)"),"Width",10,500,60);AddNum(basic,Loc.T("Výška etikety (mm)"),"Height",10,500,45);
  ComboStyle(kind);kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.Items.AddRange(MoreBarcodes.Names);AddRow(basic,Loc.T("Typ kódu"),kind);kind.SelectedIndexChanged+=delegate(object sender,EventArgs args){formatHint.Text=MoreBarcodes.Hint(MoreBarcodes.Kinds[Math.Max(0,kind.SelectedIndex)]);Changed(sender,args);};
  var gs1Tools=new FlowLayoutPanel{AutoSize=true};gs1Button=Btn(Loc.T("Identifikátory…"),EditGs1);gs1Tools.Controls.Add(gs1Mode);gs1Tools.Controls.Add(gs1Button);AddRow(basic,"Code 128 / GS1",gs1Tools);gs1Mode.CheckedChanged+=delegate{Gs1State();Changed(this,EventArgs.Empty);};kind.SelectedIndexChanged+=delegate{Gs1State();};
  ean.MaxLength=80;AddRow(basic,Loc.T("Obsah kódu (ručne)"),ean);ean.TextChanged+=Changed;formatHint.AutoSize=true;formatHint.MaximumSize=new Size(370,0);formatHint.ForeColor=Color.DimGray;int hintRow=basic.RowCount++;basic.Controls.Add(formatHint,0,hintRow);basic.SetColumnSpan(formatHint,2);
  AddNum(basic,Loc.T("Poloha kódu X (mm)"),"BarX",-500,500,4);AddNum(basic,Loc.T("Poloha kódu Y (mm)"),"BarY",-500,500,12);
  AddNum(basic,Loc.T("Šírka kódu s okrajmi (mm)"),"BarWidth",1,500,50);AddNum(basic,Loc.T("Výška čiar (mm)"),"BarHeight",1,500,22);
  digits.Text=Loc.T("Zobraziť popis");digits.AutoSize=true;AddRow(basic,Loc.T("Popis kódu"),digits);digits.CheckedChanged+=Changed;AddNum(basic,Loc.T("Veľkosť popisu (pt)"),"DigitSize",4,72,10);
  ComboStyle(dpi);dpi.DropDownStyle=ComboBoxStyle.DropDownList;dpi.Items.AddRange(new object[]{"203 DPI",Loc.T("203,2 DPI (8 bodov/mm)"),"300 DPI",Loc.T("304,8 DPI (12 bodov/mm)"),"600 DPI",Loc.T("609,6 DPI (24 bodov/mm)")});AddRow(basic,Loc.T("Rozlíšenie tlačiarne"),dpi);dpi.SelectedIndexChanged+=Changed;
  SetupPaper(page);
  basic.ResumeLayout(true);page.ResumeLayout(true);
  var texts=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0,14,0,0)};texts.RowStyles.Add(new RowStyle(SizeType.AutoSize));texts.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(texts,0,3);
  var textTools=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};textTools.Controls.Add(new Label{Text=Loc.T("Textové polia"),Font=UiFonts.Get(12,FontStyle.Bold),AutoSize=true,Margin=new Padding(0,8,18,0)});textTools.Controls.Add(Btn(Loc.T("Pridať text"),AddText));textTools.Controls.Add(Btn(Loc.T("Odstrániť prvok"),RemoveText));textTools.Controls.Add(Btn(Loc.T("Vybrať kód"),delegate{preview.SelectElement(-1);}));textTools.Controls.Add(Btn(Loc.T("Centrovať kód"),CenterBarcode));textTools.Controls.Add(Btn(Loc.T("Symbol Zálohované"),delegate{EditSymbol(-2);}));textTools.Controls.Add(new Label{Text=Loc.T("Dvojklik: úprava."),AutoSize=true,Margin=new Padding(14,10,0,0)});texts.Controls.Add(textTools,0,0);
  grid.Dock=DockStyle.Fill;grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.None;grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;grid.RowHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.RowHeadersWidth=28;grid.SelectionMode=DataGridViewSelectionMode.CellSelect;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.RowTemplate.Height=34;grid.ColumnHeadersHeight=38;grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
  string[] cols={Loc.T("Text"),"X (mm)","Y (mm)",Loc.T("Šírka (mm)"),Loc.T("Výška (mm)"),Loc.T("Písmo (pt)")};for(int i=0;i<cols.Length;i++){var col=new DataGridViewTextBoxColumn{Name="c"+i,HeaderText=cols[i],FillWeight=i==0?330:90,SortMode=DataGridViewColumnSortMode.NotSortable};grid.Columns.Add(col);}grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="bold",HeaderText=Loc.T("Tučné"),FillWeight=65});grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="center",HeaderText=Loc.T("Na stred"),FillWeight=75});var fontCol=new DataGridViewComboBoxColumn{Name="font",HeaderText=Loc.T("Font"),FillWeight=150,FlatStyle=FlatStyle.Flat};using(var installed=new System.Drawing.Text.InstalledFontCollection()){var names=new List<string>();foreach(var f in installed.Families)names.Add(f.Name);names.Sort();fontCol.Items.AddRange(names.ToArray());}grid.Columns.Add(fontCol);grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="autoWidth",Visible=false});grid.Columns.Add(new DataGridViewTextBoxColumn{Name=MinimumFitColumn,Visible=false});grid.Columns.Add(new DataGridViewTextBoxColumn{Name=TextStylesColumn,Visible=false});grid.Columns.Add(new DataGridViewTextBoxColumn{Name=TextColorColumn,Visible=false});texts.Controls.Add(grid,0,1);
  TrackStyledTableEdits();grid.CellValueChanged+=Changed;grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs e){if(!loading&&!studioSync&&e.RowIndex>=0&&e.ColumnIndex==3)grid.Rows[e.RowIndex].Cells[9].Value=false;};grid.RowsRemoved+=Changed;grid.CurrentCellDirtyStateChanged+=delegate{if(grid.IsCurrentCellDirty&&grid.CurrentCell is DataGridViewCheckBoxCell)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};grid.DataError+=delegate(object sender,DataGridViewDataErrorEventArgs a){a.ThrowException=false;status.Text=Loc.T("Skontrolujte hodnotu v textovej tabuľke.");};
  status.Dock=DockStyle.Fill;status.Padding=new Padding(4,10,0,0);status.AutoEllipsis=true;var footer=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,23));footer.Controls.Add(status,0,0);var bottomLine=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};bottomLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));bottomLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottomLine.Controls.Add(new Label{Text=Loc.T("Verzia Pre-release"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=UiFonts.Get(9)},0,0);bottomLine.Controls.Add(new Label{Text="Created by Daniel Návojský (ndxnraw) using Codex | 2026",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,Font=UiFonts.Get(9)},1,0);footer.Controls.Add(bottomLine,0,1);root.Controls.Add(footer,0,4);
  preview.ElementSelected+=delegate(int index){if(loading)return;loading=true;try{grid.ClearSelection();if(index>=0&&index<grid.Rows.Count){if(grid.CurrentCell==null||grid.CurrentCell.RowIndex!=index)grid.CurrentCell=grid.Rows[index].Cells[0];grid.Rows[index].Selected=true;}}finally{loading=false;}};
  grid.CellEnter+=delegate(object sender,DataGridViewCellEventArgs args){if(!loading&&args.RowIndex>=0)preview.SelectElement(args.RowIndex,false);};
  grid.CellClick+=delegate(object sender,DataGridViewCellEventArgs args){if(!loading&&args.RowIndex>=0)preview.SelectElement(args.RowIndex,false);};
  preview.DragStarted+=delegate{timer.Stop();if(history!=null){history.Record(Read());RefreshHistory();}};preview.ElementEdited+=EditElement;preview.EditFinished+=delegate{timer.Stop();UpdatePreview();if(history!=null&&ProjectXml.Encode(Read())==savedDocument){dirty=false;UpdateWindowTitle();}};preview.TextEditRequested+=BeginInlineText;preview.SymbolEditRequested+=EditSymbol;
  timer.Interval=300;timer.Tick+=delegate{timer.Stop();if(!preview.IsDragging)UpdatePreview();};AddPreferences(root);LoadStartup();BuildStudio();InitializeWorkspace();
// The handwritten layout uses 96-DPI logical sizes. Complete its initial scale
// before modern WinForms applies a later monitor-DPI transition.
AutoScaleDimensions=new SizeF(96,96);PerformAutoScale();
// Top-level non-client rounding can otherwise reduce the minimum after a DPI change.
Load+=delegate{FitEditorWindow(true);};
DpiChanged+=delegate{if(IsHandleCreated&&!IsDisposed&&!Disposing)BeginInvoke((Action)delegate{FitEditorWindow(false);});};
FormClosing+=delegate(object sender,FormClosingEventArgs args){if(!args.Cancel&&!ConfirmCloseProjects())args.Cancel=true;};
 }
 void CenterBarcode(){if(LayoutVariantPreviewActive||preview.InVerticalStack(-1)||elementMetadata.Exists(m=>m.Index==-1&&m.Locked))return;nums["BarX"].Value=(decimal)Display((N("Width")-N("BarWidth"))/2);preview.SelectElement(-1);timer.Stop();UpdatePreview();}
 void EditElement(ElementEdit edit){if(LayoutVariantPreviewActive||preview.InVerticalStack(edit.Index))return;if(elementMetadata.Exists(m=>m.Index==edit.Index&&m.Locked)&&!preview.Restoring)return;edit=AuthoredCalculatedEdit(edit);StoreRotation(edit.Index,edit.Rotation);if(FastMove(edit)||EditSymbolGeometry(edit))return;loading=true;try{if(edit.Index<0){nums["BarX"].Value=(decimal)Display(edit.X);nums["BarY"].Value=(decimal)Display(edit.Y);nums["BarWidth"].Value=(decimal)Display(edit.Width);nums["DigitSize"].Value=(decimal)edit.Font;var settings=Read();double height=Math.Round(Math.Max(1,Math.Min(500,edit.Height-Engine.ExtraHeight(settings,edit.Width,edit.Font))),2);nums["BarHeight"].Value=(decimal)Display(height);}else if(edit.Index<grid.Rows.Count){var row=grid.Rows[edit.Index];row.Cells[1].Value=Display(edit.X);row.Cells[2].Value=Display(edit.Y);if(preview.Restoring&&edit.AutoWidth.HasValue)row.Cells[9].Value=edit.AutoWidth.Value;else if(Math.Abs(Convert.ToDouble(row.Cells[3].Value)*unitFactor-edit.Width)>.001||Math.Abs(Convert.ToDouble(row.Cells[4].Value)*unitFactor-edit.Height)>.001)row.Cells[9].Value=false;row.Cells[3].Value=Display(edit.Width);row.Cells[4].Value=Display(edit.Height);if(TextStyleId(edit.Index)==null&&!HasConditionalTextStyle(edit.Index))row.Cells[5].Value=edit.Font;}}finally{loading=false;}dirty=true;Text=Loc.T("ND LabelDesigner — Pre-release • neuložené zmeny");timer.Stop();UpdatePreview();}
 static void ComboStyle(ComboBox c){c.FlatStyle=FlatStyle.Flat;c.DrawMode=DrawMode.OwnerDrawFixed;c.ItemHeight=24;c.DrawItem+=delegate(object sender,DrawItemEventArgs e){using(var back=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(35,86,134):c.BackColor))e.Graphics.FillRectangle(back,e.Bounds);if(e.Index>=0){TextRenderer.DrawText(e.Graphics,Convert.ToString(c.Items[e.Index]),e.Font,e.Bounds,(e.State&DrawItemState.Selected)!=0?Color.White:c.ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);}e.DrawFocusRectangle();};}
 Button Btn(string text,Action action,HeaderIcon? glyph=null){var b=new ModernButton{Text=text,Glyph=glyph,AutoSize=true,Height=36,Padding=new Padding(8,2,8,2),FlatStyle=FlatStyle.Flat,Margin=new Padding(0,4,8,2)};b.FlatAppearance.BorderColor=Color.LightSteelBlue;b.Click+=delegate{action();};return b;}
 TableLayoutPanel Tab(ModernTabs parent,string name){var tab=parent.AddPage(name);var layout=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,ColumnCount=2,Padding=new Padding(14)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,57));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,43));tab.Controls.Add(layout);return layout;}
 void AddRow(TableLayoutPanel p,string title,Control c){int r=p.RowCount++;p.RowStyles.Add(new RowStyle(SizeType.AutoSize));var label=new Label{Text=title,AutoSize=true,UseMnemonic=false,Anchor=AnchorStyles.Left,Margin=new Padding(3,9,3,9)};c.AccessibleName=title;label.TextChanged+=delegate{c.AccessibleName=label.Text;};p.Controls.Add(label,0,r);c.Dock=DockStyle.Fill;c.Margin=new Padding(3,5,3,5);c.TabIndex=r;p.Controls.Add(c,1,r);}
 void AddNum(TableLayoutPanel p,string title,string key,decimal min,decimal max,decimal val){var n=new ClickWheelNumericUpDown{Minimum=min,Maximum=max,Value=val,DecimalPlaces=2,Increment=.5m};nums.Add(key,n);AddRow(p,title,n);n.ValueChanged+=Changed;}
 void Changed(object sender,EventArgs args){if(loading)return;dirty=true;Text=Loc.T("ND LabelDesigner — Pre-release • neuložené zmeny");timer.Stop();timer.Start();}
 double N(string key){return (double)nums[key].Value*(Dimension(key)?unitFactor:1);}
 static readonly double[] Dpis={203,203.2,300,304.8,600,609.6};
 LabelSettings Read(){grid.EndEdit();var s=new LabelSettings{Ean=ean.Text,Kind=MoreBarcodes.Kinds[Math.Max(0,kind.SelectedIndex)],Digits=digits.Checked,Sheet=false,Copies=1,UsePaper=paperPreset.SelectedIndex!=0,PaperPreset=PaperOptions.Ids[Math.Max(0,paperPreset.SelectedIndex)],Dpi=Dpis[Math.Max(0,dpi.SelectedIndex)],Unit=unitFactor==10?"cm":"mm",DarkMode=dark,Gs1Mode=gs1Mode.Checked,ApplicationIdentifiers=CopyAi(aiValues),Symbols=CopySymbols(symbols)};foreach(var pair in nums){var field=typeof(LabelSettings).GetField(pair.Key);if(field.FieldType==typeof(int))field.SetValue(s,(int)pair.Value.Value);else field.SetValue(s,N(pair.Key));}
  s.Copies=1;s.Sheet=false;if(!s.UsePaper){s.PageWidth=s.Width;s.PageHeight=s.Height;}
  s.EditorReference=editorReference is { } reference?reference with { }:null;s.Safety=labelSafety?.Copy();s.CutContour=labelCutContour?.Copy();s.VerticalStacks=verticalStacks.ConvertAll(stack=>stack.Copy());s.Scenarios=labelScenarios.ConvertAll(item=>item.Copy());s.LayoutVariants=labelLayoutVariants.ConvertAll(item=>item.Copy());s.NamedTextStyles=namedTextStyles.ConvertAll(style=>style.Copy());s.Palette=new List<string>(artworkPalette);s.Inputs=templateInputs.ConvertAll(input=>input.Copy());s.Catalog=productCatalog;s.CatalogLink=catalogLink?.Copy();s.Languages=labelLanguages?.Copy();s.QuickPrintFields=new List<int>(quickPrintFields);s.Batch=batchSetup.Copy();s.BarRotation=barRotation;s.Metadata=ProjectXml.Decode<List<ElementMeta>>(ProjectXml.Encode(elementMetadata));s.Layout=ProjectXml.Decode<SheetLayout>(ProjectXml.Encode(sheetLayout));s.Variables=ProjectXml.Decode<List<VariableField>>(ProjectXml.Encode(variables));s.HideBarcode=hideBarcode;s.Texts.Clear();foreach(DataGridViewRow row in grid.Rows){var t=new TextItem{Rotation=Convert.ToDouble(row.Tag??0d),ColorHex=row.Cells[TextColorColumn].Value as string};t.Text=Convert.ToString(row.Cells[0].Value)??"";t.Styles=new List<TextStyleSpan>(row.Cells[TextStylesColumn].Value as List<TextStyleSpan>??new List<TextStyleSpan>());double[] values=new double[5];for(int i=0;i<5;i++)if(!double.TryParse(Convert.ToString(row.Cells[i+1].Value),out values[i]))throw new Exception(Loc.T("Riadok ")+(row.Index+1)+Loc.T(": zadajte číselnú hodnotu pre ")+grid.Columns[i+1].HeaderText+".");t.X=values[0]*unitFactor;t.Y=values[1]*unitFactor;t.Width=values[2]*unitFactor;t.Height=values[3]*unitFactor;t.Size=values[4];t.Bold=Convert.ToBoolean(row.Cells[6].Value??false);t.Center=Convert.ToBoolean(row.Cells[7].Value??false);t.FontName=Convert.ToString(row.Cells[8].Value)??"Arial";t.MinimumFitSize=Math.Min(t.Size,Convert.ToDouble(row.Cells[MinimumFitColumn].Value??0d));t.AutoWidth=(t.MinimumFitSize<=0||TextStyleId(row.Index)!=null)&&Convert.ToBoolean(row.Cells[9].Value??false);s.Texts.Add(t);}TextAutoLayout.Apply(s);return s;
 }
 void Apply(LabelSettings s){FinishTextEditing(true);if(s.Texts.Exists(t=>t.AutoWidth)){var underlay=s.EditorReference;var catalog=s.Catalog;s=ProjectXml.Clone(s.WithoutEditorReference().WithoutCatalog(keepLink:true));s.EditorReference=underlay;s.Catalog=catalog;TextAutoLayout.Apply(s);}loading=true;try{editorReference=s.EditorReference is { } reference?reference with { }:null;preview.SetEditorReference(editorReference);labelSafety=s.Safety?.Copy();labelCutContour=s.CutContour?.Copy();verticalStacks=s.VerticalStacks.ConvertAll(stack=>stack.Copy());labelScenarios=s.Scenarios.ConvertAll(item=>item.Copy());labelLayoutVariants=s.LayoutVariants.ConvertAll(item=>item.Copy());RefreshCanvasLayout();namedTextStyles=s.NamedTextStyles.ConvertAll(style=>style.Copy());artworkPalette=new List<string>(s.Palette);templateInputs=s.Inputs.ConvertAll(input=>input.Copy());productCatalog=s.Catalog;catalogLink=s.CatalogLink?.Copy();RefreshScenarioPicker();preview.HighlightedSafetyZone=null;labelLanguages=s.Languages?.Copy();quickPrintFields=QuickPrint.Available(s).FindAll(index=>s.QuickPrintFields?.Contains(index)==true);batchSetup=(s.Batch??new BatchSetup()).Copy();elementMetadata=ProjectXml.Decode<List<ElementMeta>>(ProjectXml.Encode(s.Metadata??new List<ElementMeta>()));sheetLayout=ProjectXml.Decode<SheetLayout>(ProjectXml.Encode(s.Layout??new SheetLayout()));variables=ProjectXml.Decode<List<VariableField>>(ProjectXml.Encode(s.Variables??new List<VariableField>()));hideBarcode=s.HideBarcode;barRotation=s.BarRotation;symbols=CopySymbols(s.Symbols);aiValues=CopyAi(s.ApplicationIdentifiers);gs1Mode.Checked=s.Gs1Mode;SetUnit(s.Unit);dark=s.DarkMode;ean.Text=s.Ean;kind.SelectedIndex=Array.IndexOf(MoreBarcodes.Kinds,s.Kind);digits.Checked=s.Digits;sheet.Checked=s.Sheet;int di=Array.IndexOf(Dpis,s.Dpi);if(di<0)throw new Exception(Loc.T("Súbor obsahuje nepodporované DPI."));dpi.SelectedIndex=di;foreach(var pair in nums)pair.Value.Value=Convert.ToDecimal(typeof(LabelSettings).GetField(pair.Key).GetValue(s))/(decimal)(Dimension(pair.Key)?unitFactor:1);grid.Rows.Clear();for(int index=0;index<s.Texts.Count;index++){var t=NamedTextStyle.EffectiveText(s,index);EnsureFont(t.FontName);int row=grid.Rows.Add(t.Text,Display(t.X),Display(t.Y),Display(t.Width),Display(t.Height),t.Size,t.Bold,t.Center,t.FontName,t.AutoWidth&&(t.MinimumFitSize<=0||TextStyleId(index)!=null),t.MinimumFitSize,t.Styles,t.ColorHex);grid.Rows[row].Tag=t.Rotation;}LoadPaper(s);Gs1State();ApplyTheme();}finally{loading=false;}dirty=false;Text="ND LabelDesigner — Pre-release";preview.SelectMany(new int[0],false);UpdatePreview();preview.SelectElement(s.HideBarcode?-2:-1);}
 void AddText(){if(grid.Rows.Count>=50)return;grid.Rows.Add(Loc.T("Nový text"),Display(3),Display(3),Display(Math.Max(1,N("Width")-6)),Display(6),10,false,false,"Arial",true);Changed(this,EventArgs.Empty);timer.Stop();UpdatePreview();preview.SelectElement(grid.Rows.Count-1);}
 void RemoveText(){if(history!=null){RemoveSelected();return;}if(preview.SelectedIndex<=-3){int i=-3-preview.SelectedIndex;if(i<symbols.Count)symbols.RemoveAt(i);preview.SelectElement(-1);Changed(this,EventArgs.Empty);timer.Stop();UpdatePreview();return;}if(grid.CurrentCell!=null){grid.Rows.RemoveAt(grid.CurrentCell.RowIndex);preview.SelectElement(-1);Changed(this,EventArgs.Empty);}}
 bool CanDiscard()=>ConfirmDocumentReplacement(this);
 static DialogResult AskSaveProject(IWin32Window owner,string title)=>
  UiMessageBox.Show(owner,Loc.T("Chcete uložiť aktuálne nastavenie etikety?")+"\r\n"+title,Loc.T("Neuložené nastavenie"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
 bool ConfirmDocumentReplacement(IWin32Window owner){
  CommitProjectNumber();
  grid.EndEdit();
  if(!dirty)return true;
  var answer=AskSaveProject(owner,ActiveProjectTitle());
  if(answer==DialogResult.Cancel)return false;
  if(answer!=DialogResult.Yes)return true;
  if(settingsPath==null)SaveDocumentAs(owner);else Save();
  return !dirty;
 }
 void Open(){using(var d=new OpenFileDialog{Filter=Loc.T("Podporované súbory (*.ean.xml;*.xml;*.zpl;*.prn;*.pdf)|*.ean.xml;*.xml;*.zpl;*.prn;*.pdf|Nastavenie etikety (*.ean.xml)|*.ean.xml|ZPL / PRN (*.zpl;*.prn)|*.zpl;*.prn|PDF (*.pdf)|*.pdf|XML (*.xml)|*.xml")})if(d.ShowDialog(this)==DialogResult.OK)try{OpenImportedFile(d.FileName);}catch(Exception ex){Error(ex);}}
 void SaveDocument(string path){
  path=Path.GetFullPath(path);
  CheckProjectSavePath(path,activeProject);
  CommitInspectorIfFocused();
  CommitProjectNumber();
  var settings=Read();
  Engine.Save(path,settings);
  settingsPath=path;dirty=false;
  UpdatePreview();DocumentSaved();UpdateWindowTitle();
  status.Text=(labelIssues.Exists(i=>i.Blocking)?Loc.T("Koncept uložený")+": ":Loc.T("Nastavenie uložené: "))+settingsPath;
 }
 void Save(){if(settingsPath==null){SaveAs();return;}try{SaveDocument(settingsPath);}catch(Exception ex){Error(ex);}}
 void SaveAs()=>SaveDocumentAs(this);
 static string ChooseProjectSavePath(IWin32Window owner,string fileStem){
  using var dialog=new SaveFileDialog{Filter=Loc.T("Nastavenie etikety (*.ean.xml)|*.ean.xml"),FileName=fileStem+".ean.xml"};
  return dialog.ShowDialog(owner)==DialogResult.OK?dialog.FileName:null;
 }
 void SaveDocumentAs(IWin32Window owner){var path=ChooseProjectSavePath(owner,ActiveProjectFileStem());if(path!=null)try{SaveDocument(path);}catch(Exception ex){Error(ex);}}
 static void Atomic(string target,Action<string> action,bool overwrite=true){string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";try{action(tmp);if(overwrite&&File.Exists(target))File.Replace(tmp,target,null,true);else File.Move(tmp,target);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 void Export(string format){try{
  CommitInspectorIfFocused();CommitProjectNumber();UpdatePreview();if(labelIssues.Exists(i=>i.Blocking)){OpenBlockingOutputIssue();return;}
  var template=Read();var input=ProjectEditorLayout(template);
  if(format=="zpl"&&LayoutVariantPreviewActive&&
     FindLayoutVariantProfile(LabelLayoutVariant.Find(template,activeLayoutVariantId)) is {ZebraZpl:true} profile)
   input.Dpi=profile.ZplDpi;
  var instant=currentTime();PreparedLabelJob job;
  if(!RunWork(this,"prepare-output","Pripravujem výstup…",()=>new PreparedLabelJob(input,instant),out job))return;
  var settings=job.Label;if(settings.Layout.Enabled||format=="svg"&&job.Plan.PageCount>1){ExportJob(job.Plan,settings.Dpi,format,fileStem:ActiveProjectFileStem());return;}
  PreflightReport report;if(!RunWork(this,"validate-output","Kontrolujem výstup…",()=>PreflightReport.Inspect(job.Plan),out report))return;
  if(!ReviewExport(this,report,format.ToUpperInvariant(),NavigateOutputIssue))return;
  using(var dialog=new SaveFileDialog{Filter=format.ToUpper()+" (*."+format+")|*."+format,FileName=ActiveProjectFileStem()+"."+format})if(showExportSave(dialog,this)==DialogResult.OK){
   string path=dialog.FileName;bool finished;
   if(RunWork(this,"export-"+format,"Exportujem…",delegate{AtomicOutput.Save(path,p=>{if(format=="pdf")Engine.Pdf(p,settings);else if(format=="docx")Engine.Docx(p,settings);else if(format=="svg")Engine.Svg(p,settings);else Engine.Zpl(p,settings);});return true;},out finished)){status.Text=Loc.T("Export uložený: ")+path;status.ForeColor=Color.FromArgb(32,84,58);}
  }
 }catch(Exception ex){Error(ex);}}
 void Error(Exception e){var failure=e as BackgroundFailure;string id=failure==null?DiagnosticLog.Write("application",e):failure.DiagnosticId;UiMessageBox.Show(this,UiFailure.Describe(e,id),"ND LabelDesigner — Pre-release",MessageBoxButtons.OK,MessageBoxIcon.Error);}
 void Help(){UiMessageBox.Show(this,Loc.T("Otáčanie: kruhový úchyt nad prvkom. Pri uhloch 0°, 90°, 180° a 270° sa prvok prichytí v tolerancii 3°. Shift prichytáva po 15°. Esc zruší rozpracovanú zmenu. Uhol zadáte aj vo vlastnostiach alebo cez pravé tlačidlo myši. Ctrl+] a Ctrl+[ otáčajú o 90°.")+"\r\n\r\n"+Loc.T("Nastavte rozmery etikety a údaje kódu. Prvky presúvajte myšou, veľkosť meňte úchytmi a text upravte dvojklikom.\r\n\r\nNa karte Papier a kópie vyberte bežný formát, Podľa etikety alebo Vlastné rozmery. Pre papier nastavte všetky štyri okraje. Na každej strane je jedna etiketa.\r\n\r\nTlačiť otvorí samostatné tlačové okno. Vyberte tlačiareň a počet kópií, skontrolujte náhľad a kliknite na Tlačiť. Vlastnosti tlačiarne sú pod Rozšírené nastavenia. Späť do editora alebo Esc obnoví rozpracovaný návrh. Zoom mení iba náhľad; tlačí sa v skutočnej veľkosti.\r\n\r\nWord obsahuje samostatné transparentné SVG objekty: každý text, celý čiarový kód s popisom a každý symbol. Objekty môžete vo Worde presúvať a meniť ich veľkosť; obsah textu upravujte v tomto programe. SVG export celej etikety zostáva transparentný.\r\n\r\nNastavenia spustenia ukladajú iba jazyk, vzhľad, jednotky a rozmery etikety. Projekty ukladajte cez Uložiť / Uložiť ako. GS1 nastavíte cez Code 128 a Identifikátory. ZPL/PRN majú obmedzený import."),Loc.T("Ako používať program"),MessageBoxButtons.OK,MessageBoxIcon.Information);}
 public void CapturePreview(string path){Size=new Size(1320,930);Show();Application.DoEvents();using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(path);}dirty=false;Close();}
}
public static class Program {
 [STAThread]public static void Main(string[] args){
Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==2&&args[0]=="--self-test"){
   try{SelfTest(args[1]);Environment.ExitCode=0;}
   catch(Exception ex){Directory.CreateDirectory(args[1]);File.WriteAllText(Path.Combine(args[1],"failure.txt"),ex.ToString());Environment.ExitCode=1;}
   return;
  }
  bool station=args.Length==1&&args[0]==PrintStationShortcut.Argument;
  if((station||args.Length==0)&&(Control.ModifierKeys&Keys.Shift)==0&&
     UpdateActivation.TryStartupRedirect(station?PrintStationShortcut.Argument:null))return;
  if(station){
   using var host=new MainForm(StartupStore.DefaultPath,true);
   using var window=host.CreatePrintStationWindow();
   Application.Run(window);
  }else{
   using var splash=new LaunchSplash();
   splash.Show();
   splash.Update();
   using var editor=new MainForm();
   editor.ShowWelcome();
   editor.Load+=delegate{splash.Close();};
   Application.Run(editor);
  }
 }
 static void Assert(bool val,string what){if(!val)throw new Exception("Test zlyhal: "+what);}
 static void Reject(Action a,string what){bool rejected=false;try{a();}catch{rejected=true;}Assert(rejected,what);}
 static void SelfTest(string folder){Directory.CreateDirectory(folder);Assert(Engine.Normalize("400638133393",13)=="4006381333931","EAN13 checksum");Assert(Engine.Normalize("9638507",8)=="96385074","EAN8 checksum");Assert(Engine.Normalize("000000000000",13)=="0000000000000","leading zeros");Reject(delegate{Engine.Normalize("4006381333932",13);},"wrong checksum");Reject(delegate{Engine.Normalize("123A567",8);},"letters");Reject(delegate{Engine.Normalize("１２３４５６７",8);},"unicode digits");Assert(Engine.Bits("4006381333931",13).Length==95,"95 modules");Assert(Engine.Bits("96385074",8).Length==67,"67 modules");var s=LabelSettings.Default();Assert(Engine.Normalize(s.Ean,13)==s.Ean,"default valid");
  foreach(int k in new[]{13,8}){s.Kind=k;s.Ean=k==13?"4006381333931":"96385074";using(var b=Engine.Render(s))b.Save(Path.Combine(folder,"ean"+k+".png"));Engine.Pdf(Path.Combine(folder,"ean"+k+".pdf"),s);Engine.Docx(Path.Combine(folder,"ean"+k+".docx"),s);Engine.Zpl(Path.Combine(folder,"ean"+k+".zpl"),s);}
  var sourcePdf=PdfLabelSource.Open(Path.Combine(folder,"ean13.pdf"));
  var imported=sourcePdf.CreateLabel(0,new RectangleF(5,5,50,35),300);
  Assert(sourcePdf.PageCount==1&&imported.Width==50&&imported.Height==35&&Elements.Locked(imported,-3),"offline PDF import at actual size");
  s.Kind=13;s.Ean="4006381333931";s.Sheet=true;s.Copies=25;Assert(Engine.Columns(s)==3&&Engine.Rows(s)==5,"A4 grid");Engine.Pdf(Path.Combine(folder,"sheet.pdf"),s);Engine.Docx(Path.Combine(folder,"sheet.docx"),s);Engine.Save(Path.Combine(folder,"settings.ean.xml"),s);Assert(Engine.Load(Path.Combine(folder,"settings.ean.xml")).Copies==25,"settings roundtrip");s.Width=10;Engine.Validate(s);Assert(Engine.Warnings(s).Count>0,"overflow warning");s=LabelSettings.Default();s.Dpi=203.2;Engine.Zpl(Path.Combine(folder,"203dpi.zpl"),s);using(var b=Engine.Render(s)){Assert(b.Width==480&&b.Height==360,"8dots per mm");}
  s=LabelSettings.Default();s.Width=210;s.Height=100;s.Dpi=600;Engine.Zpl(Path.Combine(folder,"large.zpl"),s);using(var b=Engine.Render(s))b.Save(Path.Combine(folder,"large.png"));
  using(var form=new MainForm(Path.Combine(folder,"self-test-startup.xml")))form.CapturePreview(Path.Combine(folder,"app.png"));File.WriteAllText(Path.Combine(folder,"passed.txt"),"EAN checksum, leading zeros, invalid data, module lengths, label boundaries, A4 pagination, XML roundtrip, PDF/DOCX/ZPL generation, offline PDF import and UI rendering passed.");
 }
}
}
