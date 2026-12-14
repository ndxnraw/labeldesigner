using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 internal sealed record EditorCommand(string Id,string Title,string Group,HeaderIcon Icon,
  Action Execute,Func<bool> Available=null,Keys Default=Keys.None,string Subgroup=null){
  internal bool Enabled=>Available?.Invoke()??true;
  internal string MenuPath=>Subgroup==null?Loc.T(Group):Loc.T(Group)+" → "+Loc.T(Subgroup);
 }

 public partial class MainForm {
  const string SearchCommandsTitle="Vyhľadať príkaz…";
  const string ShortcutSettingsTitle="Klávesové skratky…";
  IReadOnlyList<EditorCommand> editorCommands;
  IReadOnlyList<EditorCommand> EditorCommands=>editorCommands??=CreateEditorCommands();

  EditorCommand[] CreateEditorCommands(){
   const string project="Projekt",insert="Vložiť",view="Zobrazenie",tools="Nástroje",export="Exportovať";
   const string layout="Rozloženie",maintenance="Kontrola a údržba",help="Nastavenia a pomoc";
   bool WorkspaceReady()=>workspace!=null;
   bool OutputReady()=>pdf.Enabled;
   return new EditorCommand[]{
    new("open","Otvoriť",project,HeaderIcon.Open,Open,Default:Keys.Control|Keys.O),
    new("save","Uložiť",project,HeaderIcon.Save,Save,Default:Keys.Control|Keys.S),
    new("save-as","Uložiť ako",project,HeaderIcon.SaveAs,SaveAs,Default:Keys.Control|Keys.Shift|Keys.S),
    new("new-project",NewProjectTitle,project,HeaderIcon.AddText,NewProjectTab,Default:NewProjectKey),
    new("close-project",CloseProjectTitle,project,HeaderIcon.Delete,CloseProjectTab,Default:CloseProjectKey),
    new("project-sheet",ProjectSheetCommandTitle,project,HeaderIcon.Table,ShowProjectSheet,CanSwitchProjects),
    new("templates","Šablóny a nedávne projekty",project,HeaderIcon.Library,ShowLibrary,WorkspaceReady),
    new("catalog-print",CatalogQuickPrintTitle,project,HeaderIcon.Print,ShowCatalogQuickPrint,WorkspaceReady),
    new("print-station",PrintStationTitle,project,HeaderIcon.Print,ShowPrintStation,WorkspaceReady),
    new("print-station-setup",PrintStationSetupTitle,project,HeaderIcon.Settings,ConfigurePrintStation,WorkspaceReady),
    new("catalogs",SharedCatalogLibraryTitle,project,HeaderIcon.Library,ShowSharedCatalogLibrary,WorkspaceReady),
    new("text-styles",TextStylesTitle,project,HeaderIcon.AddText,ManageNamedTextStyles),
    new("font-portability",FontPortabilityTitle,project,HeaderIcon.Check,ManageLabelFonts),
    new("artwork-palette",ArtworkPaletteTitle,project,HeaderIcon.Image,ManageArtworkPalette),
    new("label-languages","Jazyky etikety…",project,HeaderIcon.Data,EditLabelLanguages),
    new("add-text","Pridať text",insert,HeaderIcon.AddText,AddText,()=>grid.Rows.Count<50),
    new("add-image","Vložiť obrázok",insert,HeaderIcon.Image,AddImage,()=>symbols.Count<20),
    new("paste-image","Vložiť obrázok zo schránky",insert,HeaderIcon.Image,PasteImage,()=>symbols.Count<20),
    new("paste","Vložiť zo schránky","Príkazy editora",HeaderIcon.Deposit,PasteElement,Default:Keys.Control|Keys.V),
    new("add-code","Pridať kód…",insert,HeaderIcon.Barcode,()=>ChooseBarcode(false),()=>symbols.Count<20),
    new("add-line","Pridať čiaru…",insert,HeaderIcon.Image,()=>EditShape(-2,true),()=>symbols.Count<20),
    new("add-rectangle","Pridať obdĺžnik…",insert,HeaderIcon.Image,()=>EditShape(-2,false),()=>symbols.Count<20),
    new("add-label-table",AddLabelTableTitle,insert,HeaderIcon.Table,()=>EditLabelTable(-2),()=>symbols.Count<20&&!LayoutVariantPreviewActive),
    new("blocks","Knižnica blokov…",insert,HeaderIcon.Library,ShowBlockLibrary,WorkspaceReady),
    new("left-panel","Ľavý panel",view,HeaderIcon.Panels,()=>SetStudioPanel(0,studioBody.ColumnStyles[0].Width==0)),
    new("focus-mode","Režim sústredenej práce",view,HeaderIcon.Panels,ToggleFocusMode,Default:Keys.F11),
    new("properties","Vlastnosti","Príkazy editora",HeaderIcon.Panels,FocusInspector,Default:Keys.F4),
    new("check","Kontrola",view,HeaderIcon.Check,FocusProblems,Default:Keys.F8),
    new("cut-contour","Obrys výseku…",view,HeaderIcon.Panels,EditCutContour),
    new("fit-canvas","Prispôsobiť",view,HeaderIcon.Zoom,()=>preview.ViewZoom=0,Default:Keys.Control|Keys.D0),
    new("scenarios","Testovacie scenáre…",view,HeaderIcon.Data,ManageScenarios),
    new("variants",LayoutVariantsTitle,view,HeaderIcon.Panels,ManageLayoutVariants),
    new("resize-label","Zmeniť rozmery etikety…",tools,HeaderIcon.Panels,ShowResizeLabel,Subgroup:layout),
    new("sheet","Samolepiace hárky",tools,HeaderIcon.Table,EditSheet,Subgroup:layout),
    new("management","Správa aplikácie…",tools,HeaderIcon.Tools,ShowApplicationManagement,Subgroup:maintenance),
    new("backups","Zálohy",tools,HeaderIcon.Save,()=>ShowManagementPage(1),WorkspaceReady,Subgroup:maintenance),
    new("preferences","Nastavenia",tools,HeaderIcon.Settings,StudioPreferences,Subgroup:help),
    new("shortcuts",ShortcutSettingsTitle,tools,HeaderIcon.Settings,ShowEditorShortcutSettings,WorkspaceReady,Subgroup:help),
    new("batch","Dávka","",HeaderIcon.Data,ShowBatch),
    new("pdf","PDF",export,HeaderIcon.Export,()=>Export("pdf"),OutputReady),
    new("docx","Word",export,HeaderIcon.Export,()=>Export("docx"),OutputReady),
    new("zpl","ZPL",export,HeaderIcon.Export,()=>Export("zpl"),OutputReady),
    new("svg","SVG",export,HeaderIcon.Export,()=>Export("svg"),OutputReady),
    new("print","Tlač…","",HeaderIcon.Print,PrintLabel,OutputReady,Keys.Control|Keys.P)
   };
  }

  EditorCommand FindEditorCommand(string id)=>EditorCommands.First(command=>command.Id==id);

  ToolStripMenuItem EditorMenuItem(string id){
   var command=FindEditorCommand(id);
   var item=FeatureItem(command.Title,command.Icon,()=>RunEditorCommand(command));
   item.Enabled=command.Enabled;
   item.ShortcutKeyDisplayString=CommandShortcutCaption(command);
   return item;
  }

  void RunEditorCommand(EditorCommand command){
   try{if(command.Enabled)command.Execute();}
   catch(Exception ex){Error(ex);}
  }

  bool TryRunCustomShortcut(Keys key){
   if(EditingText()||preview.IsDragging||preview.IsCroppingImage)return false;
   foreach(var binding in EditorShortcuts){
    if(binding.Value!=key)continue;
    RunEditorCommand(FindEditorCommand(binding.Key));
    return true;
   }
   return false;
  }
 }
}
