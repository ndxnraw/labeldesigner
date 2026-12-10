using System;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
sealed class StudioFeatureRenderer:ToolStripProfessionalRenderer {
 public StudioFeatureRenderer(bool dark):base(new StudioMenuColors(dark)){}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
  if(e.Item.Enabled)e.ArrowColor=StudioTheme.HighContrast&&e.Item.Selected?SystemColors.HighlightText:e.Item.ForeColor;
  base.OnRenderArrow(e);
 }
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
  if(StudioTheme.HighContrast&&e.Item.Enabled&&e.Item.Selected)e.TextColor=SystemColors.HighlightText;
  base.OnRenderItemText(e);
 }
}
sealed class StudioIconMenuItem:ToolStripMenuItem {
 readonly HeaderIcon icon;
 public StudioIconMenuItem(string text,HeaderIcon icon,Color color,int size):base(text){this.icon=icon;RefreshIcon(color,size);}
 public void RefreshIcon(Color color,int size){var old=Image;ForeColor=color;Image=HeaderActionButton.MenuImage(icon,color,size);old?.Dispose();}
 protected override void Dispose(bool disposing){if(disposing&&Image!=null){var old=Image;Image=null;old.Dispose();}base.Dispose(disposing);}
}
public partial class MainForm {
 ToolStripMenuItem FeatureGroup(string text,HeaderIcon icon){var item=FeatureItem(text,icon,null);item.DropDown.Renderer=featureMenu.Renderer;item.DropDown.ForeColor=featureMenu.ForeColor;featureMenu.Items.Add(item);return item;}
 ToolStripMenuItem FeatureItem(string text,HeaderIcon icon,Action action){var item=new StudioIconMenuItem(Loc.T(text),icon,StudioTheme.Text(dark),(int)Math.Round(20*PanelScale));if(action!=null)item.Click+=delegate{try{action();}catch(Exception ex){Error(ex);}};return item;}
 void PrepareFeatureMenu(ContextMenuStrip menu) {
  while(menu.Items.Count>0){var old=menu.Items[0];menu.Items.RemoveAt(0);old.Dispose();}
  menu.Renderer=new StudioFeatureRenderer(dark);
  menu.ForeColor=StudioTheme.Text(dark);
  menu.ImageScalingSize=new Size((int)(20*PanelScale),(int)(20*PanelScale));
 }
 void BuildProjectMenu() {
  PrepareFeatureMenu(projectMenu);
   projectMenu.Items.AddRange(new ToolStripItem[]{EditorMenuItem("open"),EditorMenuItem("save"),EditorMenuItem("save-as"),
    EditorMenuItem("new-project"),EditorMenuItem("close-project"),EditorMenuItem("project-sheet"),new ToolStripSeparator(),
   EditorMenuItem("templates"),
   FeatureItem("Upraviteľné polia šablóny…",HeaderIcon.AddText,ConfigureQuickPrintFields),
   EditorMenuItem("text-styles"),
   EditorMenuItem("font-portability"),
   EditorMenuItem("artwork-palette"),
   FeatureItem(TemplateInputsTitle,HeaderIcon.Data,()=>EditTemplateInputs()),
   FeatureItem(CatalogTitle,HeaderIcon.Table,EditProductCatalog),
   EditorMenuItem("catalogs"),
   EditorMenuItem("catalog-print"),
   EditorMenuItem("print-station"),
   EditorMenuItem("print-station-setup"),
   FeatureItem(CatalogSessionTitle,HeaderIcon.Print,ShowCatalogPrintSession),
   FeatureItem(SharedCatalogLinkTitle,HeaderIcon.Data,EditSharedCatalogLink),
   EditorMenuItem("label-languages"),
   FeatureItem("Automatické ukladanie",HeaderIcon.AutoSave,RecoveryPreferences)});
 }
 void BuildInsertMenu() {
  PrepareFeatureMenu(insertMenu);
  insertMenu.Items.AddRange(new ToolStripItem[]{
   EditorMenuItem("add-text"),
   EditorMenuItem("blocks"),
   EditorMenuItem("add-image"),
   FeatureItem(MappedImageTitle,HeaderIcon.Image,()=>EditMappedImage(-2)),
   EditorMenuItem("add-code"),
   EditorMenuItem("add-line"),
   EditorMenuItem("add-rectangle"),
   EditorMenuItem("add-label-table"),
   FeatureItem("Symbol Zálohované",HeaderIcon.Deposit,()=>EditSymbol(-2)),EditorMenuItem("paste-image")});
  if(hideBarcode)insertMenu.Items.Insert(5,FeatureItem("Obnoviť hlavný kód",HeaderIcon.Barcode,AddBarcodeObject));
 }
 void GroupedFeatureMenu() {
  PrepareFeatureMenu(featureMenu);
  var layout=FeatureGroup("Rozloženie",HeaderIcon.Panels);
  layout.DropDownItems.Add(FeatureItem("Rozloženie a výber",HeaderIcon.Panels,ShowArrange));
  var stack=FeatureItem(StackTitle,HeaderIcon.Panels,ConfigureStack);
  stack.Enabled=CanConfigureStack();layout.DropDownItems.Add(stack);
  layout.DropDownItems.Add(EditorMenuItem("resize-label"));
  layout.DropDownItems.Add(FeatureItem("Uložiť výber ako blok…",HeaderIcon.Save,SaveSelectionAsBlock));
  layout.DropDownItems.Add(EditorMenuItem("sheet"));
  var maintenance=FeatureGroup("Kontrola a údržba",HeaderIcon.Tools);
  maintenance.DropDownItems.Add(FeatureItem("História tlače",HeaderIcon.Print,ShowPrintHistory));
  maintenance.DropDownItems.Add(EditorMenuItem("management"));
  var help=FeatureGroup("Nastavenia a pomoc",HeaderIcon.Settings);
  var search=FeatureItem(SearchCommandsTitle,HeaderIcon.Zoom,ShowEditorCommandSearch);
  search.ShortcutKeyDisplayString="Ctrl+K";
  help.DropDownItems.Add(search);
  help.DropDownItems.Add(EditorMenuItem("shortcuts"));
  help.DropDownItems.Add(EditorMenuItem("preferences"));
  help.DropDownItems.Add(FeatureItem("Návod",HeaderIcon.Help,Help));
  help.DropDownItems.Add(FeatureItem("O aplikácii",HeaderIcon.About,()=>UiMessageBox.Show(this,
   "ND LabelDesigner — Pre-release\r\n\r\nCreated by Daniel Návojský (ndxnraw) using Codex | 2026",Loc.T("O aplikácii"))));
 }
}
}
