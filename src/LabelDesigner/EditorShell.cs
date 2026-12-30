using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  UiContextMenuStrip projectMenu,insertMenu,templateMenu,dataMenu,quickMenu;
  Button canvasZoomMode,zoomIn,zoomOut;
  FlowLayoutPanel canvasTools;
  ModernButton scenarioAction;
  ModernButton[] compactHeaderCommands;
  bool layingOutCanvasTools;
  static readonly double[] ZoomPresets={0,.5,1,1.5,2,3,4,6,8};
  static readonly double[] ZoomSteps={.125,.25,.5,.75,1,1.5,2,3,4,6,8};

  void BuildEditorCommands(TableLayoutPanel top) {
   top.ColumnStyles.Clear();
   top.ColumnCount=1;
   top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   headerCommands=editorTools=new FlowLayoutPanel {
    Dock=DockStyle.Fill,WrapContents=true,Margin=new Padding(0),AccessibleName=Loc.T("Príkazy editora")
   };
   top.Controls.Add(headerCommands,0,0);
   headerCommands.SizeChanged+=delegate{UpdateToolbarLayout();};
   projectMenu=new UiContextMenuStrip();
   insertMenu=new UiContextMenuStrip();
   featureMenu=new UiContextMenuStrip();
   AddEditorMenu("projectCommand","Projekt",projectMenu,HeaderIcon.Library,BuildProjectMenu);
   templateMenu=new UiContextMenuStrip();
   dataMenu=new UiContextMenuStrip();
   AddEditorMenu("insertCommand","Vložiť",insertMenu,HeaderIcon.AddText,BuildInsertMenu);
   AddEditorMenu("templateCommand","Šablóna",templateMenu,HeaderIcon.Label,BuildTemplateMenu);
   AddEditorMenu("dataCommand","Dáta",dataMenu,HeaderIcon.Data,BuildDataMenu);
   BuildViewMenu();
   AddEditorMenu("viewCommand","Zobrazenie",viewMenu,HeaderIcon.Panels);
   AddEditorMenu("moreCommand","Nástroje",featureMenu,HeaderIcon.Tools,BuildFeatureMenu);

   undoButton=HeaderAction("Späť",HeaderIcon.Undo,"Ctrl+Z",()=>RunEditorCommand(FindEditorCommand("undo")));
   redoButton=HeaderAction("Znova",HeaderIcon.Redo,"Ctrl+Y",()=>RunEditorCommand(FindEditorCommand("redo")));
   AddEditorCommand(undoButton);
   AddEditorCommand(redoButton);
   BuildQuickTools();
   exportMenu=new UiContextMenuStrip();
   PopulateMenu(exportMenu,"pdf","docx","zpl","svg");
   exportMenu.Opening+=delegate{foreach(ToolStripMenuItem item in exportMenu.Items)RefreshCommandItem(item);};
   AddEditorMenu("exportCommand","Exportovať",exportMenu,HeaderIcon.Export);
   var print=FindEditorCommand("print");
   printPrimary=NamedEditorButton("printCommand",print.Title,()=>RunEditorCommand(print),print.Icon);
   printPrimary.AccessibleDescription="Ctrl+P";
   AddEditorCommand(printPrimary);
   compactHeaderCommands=new[]{"moreCommand","viewCommand","templateCommand","dataCommand","exportCommand","insertCommand","projectCommand","printCommand"}
    .Select(name=>(ModernButton)headerCommands.Controls[name]).ToArray();
  }

  void BuildViewMenu(){
   viewMenu=new UiContextMenuStrip();
   PopulateMenu(viewMenu,"left-panel","toggle-properties","reset-panels","toggle-table","focus-mode");
   var focus=(ToolStripMenuItem)viewMenu.Items[4];
   focus.Name="focusMode";
   AddCanvasViewOptions(viewMenu);
   AddEditorReferenceMenu(viewMenu);
   viewMenu.Items.Add(EditorMenuItem("safety"));
   viewMenu.Items.Add(EditorMenuItem("draw-zone"));
   viewMenu.Items.Add(EditorMenuItem("cut-contour"));
   viewMenu.Opening+=delegate{
    foreach(var item in viewMenu.Items.OfType<ToolStripMenuItem>())RefreshCommandItem(item);
    ((ToolStripMenuItem)viewMenu.Items[0]).Checked=studioBody.ColumnStyles[0].Width>0;
    ((ToolStripMenuItem)viewMenu.Items[1]).Checked=studioBody.ColumnStyles[2].Width>0;
    ((ToolStripMenuItem)viewMenu.Items[3]).Checked=!tableSplit.Panel2Collapsed;
    focus.Checked=focusMode;
   };
  }

  ModernButton NamedEditorButton(string name,string title,Action action,HeaderIcon? glyph=null) {
   var button=(ModernButton)Btn(Loc.T(title),action,glyph);
   button.Name=name;
   button.AccessibleName=button.Text;
   button.MinimumSize=new Size(36,36);
   button.UseMnemonic=false;
   button.FontChanged+=delegate{UpdateToolbarLayout();};
   return button;
  }

  void PrepareEditorTool(ModernButton button,Action update) {
   button.Padding=new Padding(2,0,2,0);
   button.Margin=new Padding(0,2,4,2);
   button.FontChanged+=delegate{update();};
   button.TextChanged+=delegate{update();};
   headerTips.SetToolTip(button,button.AccessibleName);
  }

  void AddEditorCommand(Button button) {
   if(button is ModernButton modern){
    PrepareEditorTool(modern,UpdateToolbarLayout);
    modern.GotFocus+=delegate{
     if(keyboardHeaderFocus&&modern.IconOnly)
      headerTips.Show(headerTips.GetToolTip(modern),modern,0,modern.Height+2,3000);
    };
    modern.LostFocus+=delegate{headerTips.Hide(modern);};
    modern.MouseDown+=delegate{keyboardHeaderFocus=false;headerTips.Hide(modern);};
    modern.Click+=delegate{headerTips.Hide(modern);};
   }
   else button.Margin=new Padding(0,2,4,2);
   button.TabIndex=headerCommands.Controls.Count;
   headerCommands.Controls.Add(button);
  }

  void AddEditorMenu(string name,string title,ContextMenuStrip menu,HeaderIcon glyph,Action prepare=null) {
   Button button=null;
   button=NamedEditorButton(name,title,()=>{
    prepare?.Invoke();
    menu.Font=button.Font;
    menu.Show(button,new Point(0,button.Height));
    if(keyboardHeaderFocus)menu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(item=>item.Enabled)?.Select();
   },glyph);
   button.AccessibleRole=AccessibleRole.ButtonMenu;
   AddEditorCommand(button);
  }

  Control BuildCanvasArea() {
   var area=new TableLayoutPanel {
    Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty,AccessibleName=Loc.T("Plátno etikety")
   };
   area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   area.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   area.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   area.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   preview.Dock=DockStyle.Fill;
   preview.Compact=true;
   preview.Margin=Padding.Empty;
   preview.AccessibleName=Loc.T("Plátno etikety");
   area.Controls.Add(preview,0,0);
   BuildSelectionTools();

   zoomMenu=new UiContextMenuStrip();
   foreach(double value in ZoomPresets) {
    var item=new ToolStripMenuItem(ZoomCaption(value));
    item.Click+=delegate{preview.ViewZoom=value;};
    zoomMenu.Items.Add(item);
   }
   zoomMenu.Opening+=delegate{
    for(int i=0;i<ZoomPresets.Length;i++)((ToolStripMenuItem)zoomMenu.Items[i]).Checked=preview.ViewZoom==ZoomPresets[i];
   };
   canvasTools=new FlowLayoutPanel {
    Dock=DockStyle.Top,AutoSize=false,WrapContents=true,Margin=Padding.Empty,Padding=new Padding(4,0,0,0),
    AccessibleName=Loc.T("Mierka plátna")
   };
   zoomOut=NamedEditorButton("canvasZoomOut","−",()=>AdjustCanvasZoom(false));
   zoomOut.AccessibleName=Loc.T("Zmenšiť náhľad");
   zoomIn=NamedEditorButton("canvasZoomIn","+",()=>AdjustCanvasZoom(true));
   zoomIn.AccessibleName=Loc.T("Zväčšiť náhľad");
   canvasZoomMode=NamedEditorButton("canvasZoomMode","Do okna",
    ()=>zoomMenu.Show(canvasZoomMode,new Point(0,0),ToolStripDropDownDirection.AboveRight));
   canvasZoomMode.AccessibleRole=AccessibleRole.ButtonMenu;
   canvasTools.Controls.AddRange(new Control[]{zoomOut,canvasZoomMode,zoomIn});
   AddLayoutVariantControls(canvasTools);
   AddScenarioControls(canvasTools);
   foreach(var button in canvasTools.Controls.OfType<ModernButton>()){
    PrepareEditorTool(button,UpdateCanvasTools);
    // Inherited font changes can resize the buttons after the FontChanged event.
    button.SizeChanged+=delegate{UpdateCanvasTools();};
   }
   area.Controls.Add(canvasTools,0,1);
   canvasTools.SizeChanged+=delegate{UpdateCanvasTools();};
   canvasTools.VisibleChanged+=delegate{UpdateCanvasTools();};
   AddCanvasImageCropControls(area);
   preview.ZoomChanged+=delegate{RefreshCanvasZoom();PositionInlineText();};
   RefreshCanvasZoom();
   return area;
  }

  void UpdateCanvasTools(){
   if(canvasTools==null||scenarioAction==null||layingOutCanvasTools||!canvasTools.Visible||canvasTools.ClientSize.Width<=0)return;
   layingOutCanvasTools=true;
   try{
    int available=Math.Max(1,canvasTools.ClientSize.Width-canvasTools.Padding.Horizontal-scenarioPicker.Margin.Horizontal);
    int preferred=Math.Min(available,Math.Max(LogicalToDeviceUnits(170),scenarioPicker.Font.Height*6));
    FitEditorCommands(canvasTools,[scenarioAction,canvasLayoutVariant],preferred);
    if(scenarioPicker.Visible){
     int remaining=available-canvasTools.Controls.OfType<Button>().Where(b=>b.Visible).Sum(b=>b.Width+b.Margin.Horizontal);
     int minimum=Math.Max(LogicalToDeviceUnits(120),TextRenderer.MeasureText(Loc.T("Bežný náhľad"),scenarioPicker.Font).Width+32);
     scenarioPicker.Width=remaining>=minimum?Math.Min(preferred,remaining):available;
    }
    // The preferred height can omit a wrapped native combo in a table cell.
    // Measure the actual rows after the final widths and icon choices are applied.
    canvasTools.PerformLayout();
    int height=canvasTools.Controls.Cast<Control>().Where(c=>c.Visible)
     .Select(c=>c.Bottom+c.Margin.Bottom).DefaultIfEmpty(0).Max();
    if(height>0)canvasTools.Height=height+canvasTools.Padding.Bottom;
   }
   finally{layingOutCanvasTools=false;}
  }

  // Keep the command instances and tab order when switching between captions and icons.
  static void FitEditorCommands(FlowLayoutPanel row,ModernButton[] compactFirst,int? comboWidth=null){
   int available=row.ClientSize.Width-row.Padding.Horizontal;
   int width=0;
   foreach(Control control in row.Controls){
    if(!control.Visible)continue;
    width+=control.Margin.Horizontal;
    width+=control switch{
     ModernButton button=>Math.Max(button.MinimumSize.Width,button.CaptionWidth),
     ComboBox=>comboWidth??control.Width,
     _=>control.Width
    };
   }
   row.SuspendLayout();
   try{
    foreach(var button in compactFirst){
     bool compact=width>available;
     button.IconOnly=compact;
     if(compact)width-=Math.Max(button.MinimumSize.Width,button.CaptionWidth)-button.IconPreferredSize.Width;
    }
   }finally{row.ResumeLayout(true);}
  }

  static string ZoomCaption(double value)=>value==0?Loc.T("Prispôsobiť"):(value*100).ToString("0.#",CultureInfo.CurrentCulture)+" %";

  void RefreshCanvasZoom() {
   if(canvasZoomMode==null)return;
   canvasZoomMode.Text=preview.ViewZoom==0?Loc.T("Do okna"):ZoomCaption(preview.ViewZoom);
   canvasZoomMode.AccessibleName=Loc.T("Mierka plátna")+" · "+ZoomCaption(preview.ViewZoom);
   headerTips.SetToolTip(canvasZoomMode,canvasZoomMode.AccessibleName);
   headerTips.SetToolTip(zoomOut,zoomOut.AccessibleName);
   headerTips.SetToolTip(zoomIn,zoomIn.AccessibleName);
  }

  void AdjustCanvasZoom(bool increase) {
   double scale=preview.ViewZoom;
   if(scale==0&&preview.Settings!=null)
    scale=preview.LabelRectangle().Width/preview.Settings.Width*25.4/preview.DeviceDpi;
   if(increase) {
    foreach(double step in ZoomSteps)if(step>scale+.01){preview.ViewZoom=step;return;}
   } else {
    for(int i=ZoomSteps.Length-1;i>=0;i--)if(ZoomSteps[i]<scale-.01){preview.ViewZoom=ZoomSteps[i];return;}
   }
  }

  void BuildEditorStatus() {
   status.Dock=DockStyle.Fill;
   status.AutoSize=true;
   status.AutoEllipsis=true;
   status.TextAlign=ContentAlignment.MiddleLeft;
   status.Padding=new Padding(8,0,0,0);
   var footer=new TableLayoutPanel {
    Dock=DockStyle.Fill,ColumnCount=1,Margin=Padding.Empty,AccessibleName=Loc.T("Stav editora")
   };
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   footer.Controls.Add(status,0,0);
   footer.AutoSize=true;
   studio.RowStyles[3].SizeType=SizeType.AutoSize;
   studio.Controls.Add(footer,0,3);
  }
 }
}
