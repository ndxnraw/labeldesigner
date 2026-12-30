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
 void PopulateMenu(ContextMenuStrip menu,params string[] commands){
  PrepareFeatureMenu(menu);
  foreach(var id in commands){
   if(id==null)menu.Items.Add(new ToolStripSeparator());
   else if(id!="restore-code"||hideBarcode)menu.Items.Add(EditorMenuItem(id));
  }
 }

 void BuildProjectMenu(){
  PopulateMenu(projectMenu,"open","save","save-as","save-all","new-project","new-format","templates","project-sheet");
  var tabs=FeatureItem("Otvorené projekty",HeaderIcon.Layers,null);
  tabs.DropDown.Renderer=projectMenu.Renderer;
  tabs.DropDown.ForeColor=projectMenu.ForeColor;
  foreach(string id in new[]{"home","duplicate-project","close-project","close-all"})
   tabs.DropDownItems.Add(EditorMenuItem(id));
  projectMenu.Items.Insert(6,tabs);
 }

 void BuildInsertMenu()=>PopulateMenu(insertMenu,"add-text","blocks","add-image","mapped-image","add-code",
  "restore-code","add-line","add-rectangle","add-label-table","deposit","paste-image");

 void BuildTemplateMenu()=>PopulateMenu(templateMenu,"inputs","quick-fields","label-languages","variants","scenarios",
  null,"text-styles","conditional-style","visibility","artwork-palette","font-portability");

 void BuildDataMenu()=>PopulateMenu(dataMenu,"batch",null,"catalog","catalogs","catalog-link",
  null,"catalog-print","catalog-session","print-station","print-station-setup");

 void GroupedFeatureMenu() {
  PrepareFeatureMenu(featureMenu);
  void Group(string title,HeaderIcon icon,params string[] ids){
   var group=FeatureGroup(title,icon);
   foreach(string id in ids)group.DropDownItems.Add(EditorMenuItem(id));
  }
  Group("Rozloženie",HeaderIcon.Panels,"arrange","stack","resize-label","save-block","sheet");
  Group("Kontrola a údržba",HeaderIcon.Tools,"history","management","backups","autosave");
  Group("Nastavenia a pomoc",HeaderIcon.Settings,"quick-tools","shortcuts","preferences","guide","about");
 }
}
}
