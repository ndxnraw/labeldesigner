using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 internal sealed record EditorCommand(string Id,string Title,string Group,HeaderIcon Icon,
  Action Execute,Func<bool> Available=null,Keys Default=Keys.None,string Subgroup=null,string Keywords=""){
  internal bool CanPin=>Id is not ("undo" or "redo" or "print" or "search" or "quick-tools");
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
   const string template="Šablóna",data="Dáta";
   const string layout="Rozloženie",maintenance="Kontrola a údržba",help="Nastavenia a pomoc";
   bool WorkspaceReady()=>workspace!=null;
   bool OutputReady()=>pdf.Enabled;
   return new EditorCommand[]{
    new("undo","Späť","Príkazy editora",HeaderIcon.Undo,()=>StepHistory(false),()=>history?.CanUndo==true,Keys.Control|Keys.Z),
    new("redo","Znova","Príkazy editora",HeaderIcon.Redo,()=>StepHistory(true),()=>history?.CanRedo==true,Keys.Control|Keys.Y),
    new("open","Otvoriť",project,HeaderIcon.Open,Open,Default:Keys.Control|Keys.O),
    new("save","Uložiť",project,HeaderIcon.Save,Save,Default:Keys.Control|Keys.S),
    new("save-as","Uložiť ako",project,HeaderIcon.SaveAs,SaveAs,Default:Keys.Control|Keys.Shift|Keys.S),
    new("save-all","Uložiť všetky",project,HeaderIcon.Save,SaveAllProjects,CanSwitchProjects),
    new("duplicate-project","Duplikovať etiketu",project,HeaderIcon.Duplicate,()=>DuplicateProject(activeProject),CanSwitchProjects,Subgroup:"Otvorené projekty"),
    new("home","Úvodná obrazovka",project,HeaderIcon.Previous,VisitHome,CanSwitchProjects,Subgroup:"Otvorené projekty"),
    new("close-all","Zatvoriť všetky karty",project,HeaderIcon.Panels,CloseAllTabs,CanSwitchProjects,Subgroup:"Otvorené projekty"),
    new("new-project",NewProjectTitle,project,HeaderIcon.NewProject,NewProjectTab,CanSwitchProjects,NewProjectKey),
    new("new-format",NewFormatTitle,project,HeaderIcon.Label,ShowNewLabelFormat,CanSwitchProjects,
     Keywords:"rozmery rolka hárok etiketa A4 size roll sheet dimensions"),
    new("close-project",CloseProjectTitle,project,HeaderIcon.Delete,CloseProjectTab,CanSwitchProjects,CloseProjectKey,Subgroup:"Otvorené projekty"),
    new("project-sheet",ProjectSheetCommandTitle,project,HeaderIcon.Table,ShowProjectSheet,CanSwitchProjects),
    new("templates","Šablóny a nedávne projekty",project,HeaderIcon.Library,ShowLibrary,WorkspaceReady),
    new("quick-fields","Upraviteľné polia šablóny…",template,HeaderIcon.AddText,ConfigureQuickPrintFields,Keywords:"rýchle vyplnenie quick fill"),
    new("inputs",TemplateInputsTitle,template,HeaderIcon.Data,()=>EditTemplateInputs(),Keywords:"premenné variables"),
    new("visibility",VisibilityTitle,template,HeaderIcon.Visibility,EditVisibility,CanEditVisibility,Keywords:"skryť podmienka hide"),
    new("conditional-style",ConditionalTextStylesTitle,template,HeaderIcon.Visibility,EditConditionalTextStyles,
     ()=>preview.SelectedIndex>=0&&preview.Selection.Count==1&&!elementMetadata.Exists(m=>m.Index==preview.SelectedIndex&&m.Locked)),
    new("catalog",CatalogTitle,data,HeaderIcon.Table,EditProductCatalog),
    new("catalog-link",SharedCatalogLinkTitle,data,HeaderIcon.Data,EditSharedCatalogLink,WorkspaceReady),
    new("catalog-session",CatalogSessionTitle,data,HeaderIcon.Print,ShowCatalogPrintSession,WorkspaceReady),
    new("catalog-print",CatalogQuickPrintTitle,data,HeaderIcon.Print,ShowCatalogQuickPrint,WorkspaceReady),
    new("print-station",PrintStationTitle,data,HeaderIcon.Print,ShowPrintStation,WorkspaceReady),
    new("print-station-setup",PrintStationSetupTitle,data,HeaderIcon.Settings,ConfigurePrintStation,WorkspaceReady),
    new("catalogs",SharedCatalogLibraryTitle,data,HeaderIcon.Library,ShowSharedCatalogLibrary,WorkspaceReady),
    new("text-styles",TextStylesTitle,template,HeaderIcon.AddText,ManageNamedTextStyles),
    new("font-portability",FontPortabilityTitle,template,HeaderIcon.Check,ManageLabelFonts),
    new("artwork-palette",ArtworkPaletteTitle,template,HeaderIcon.Image,ManageArtworkPalette),
    new("label-languages","Jazyky etikety…",template,HeaderIcon.Data,EditLabelLanguages),
    new("add-text","Pridať text",insert,HeaderIcon.AddText,AddText,()=>grid.Rows.Count<50),
    new("add-image","Vložiť obrázok",insert,HeaderIcon.Image,AddImage,()=>symbols.Count<20,Keywords:"logo fotka photo fotografia"),
    new("mapped-image",MappedImageTitle,insert,HeaderIcon.Image,()=>EditMappedImage(-2),()=>symbols.Count<20),
    new("restore-code","Obnoviť hlavný kód",insert,HeaderIcon.Barcode,AddBarcodeObject,()=>hideBarcode),
    new("deposit","Symbol Zálohované",insert,HeaderIcon.Deposit,()=>EditSymbol(-2),()=>symbols.Count<20),
    new("paste-image","Vložiť obrázok zo schránky",insert,HeaderIcon.Image,PasteImage,()=>symbols.Count<20),
    new("paste","Vložiť zo schránky","Príkazy editora",HeaderIcon.Deposit,PasteElement,Default:Keys.Control|Keys.V),
    new("add-code","Pridať kód…",insert,HeaderIcon.Barcode,()=>ChooseBarcode(false),()=>symbols.Count<20,Keywords:"EAN QR GS1 2D barcode čiarový matrix ITF"),
    new("add-line","Pridať čiaru…",insert,HeaderIcon.Image,()=>EditShape(-2,true),()=>symbols.Count<20),
    new("add-rectangle","Pridať obdĺžnik…",insert,HeaderIcon.Image,()=>EditShape(-2,false),()=>symbols.Count<20),
    new("add-label-table",AddLabelTableTitle,insert,HeaderIcon.Table,()=>EditLabelTable(-2),()=>symbols.Count<20&&!LayoutVariantPreviewActive),
    new("blocks","Knižnica blokov…",insert,HeaderIcon.Library,ShowBlockLibrary,WorkspaceReady),
    new("left-panel","Ľavý panel",view,HeaderIcon.Panels,()=>SetStudioPanel(0,studioBody.ColumnStyles[0].Width==0)),
    new("focus-mode","Režim sústredenej práce",view,HeaderIcon.Panels,ToggleFocusMode,Default:Keys.F11),
    new("toggle-properties","Panel vlastností",view,HeaderIcon.Panels,()=>SetStudioPanel(2,studioBody.ColumnStyles[2].Width==0)),
    new("reset-panels","Obnoviť rozloženie",view,HeaderIcon.Panels,ResetStudioPanels),
    new("toggle-table","Tabuľka",view,HeaderIcon.Table,ToggleStudioTable),
    new("rulers","Pravítka",view,HeaderIcon.Rows,()=>ToggleCanvasOption("canvasRulers")),
    new("snapping","Prichytávať pri presúvaní",view,HeaderIcon.Align,()=>ToggleCanvasOption("canvasSnapping"),Keywords:"snap rozostupy"),
    new("reference","Referenčný podklad…",view,HeaderIcon.Image,EditEditorReference,Keywords:"pozadie background"),
    new("reference-visible","Zobraziť referenčný podklad",view,HeaderIcon.Visibility,ToggleEditorReference,()=>editorReference!=null),
    new("safety","Bezpečné zóny…",view,HeaderIcon.Panels,()=>EditSafetyZones(null)),
    new("draw-zone","Vyznačiť voľnú zónu…",view,HeaderIcon.Panels,DrawSafetyZone,()=>!LayoutVariantPreviewActive),
    new("properties","Vlastnosti","Príkazy editora",HeaderIcon.Panels,FocusInspector,Default:Keys.F4),
    new("check","Kontrola",view,HeaderIcon.Check,FocusProblems,Default:Keys.F8),
    new("cut-contour","Obrys výseku…",view,HeaderIcon.Panels,EditCutContour),
    new("fit-canvas","Prispôsobiť",view,HeaderIcon.Zoom,()=>preview.ViewZoom=0,Default:Keys.Control|Keys.D0),
    new("scenarios","Testovacie scenáre…",template,HeaderIcon.Data,ManageScenarios),
    new("variants",LayoutVariantsTitle,template,HeaderIcon.Panels,ManageLayoutVariants),
    new("arrange","Rozloženie a výber",tools,HeaderIcon.Align,ShowArrange,Subgroup:layout),
    new("stack",StackTitle,tools,HeaderIcon.Panels,ConfigureStack,CanConfigureStack,Subgroup:layout),
    new("save-block","Uložiť výber ako blok…",tools,HeaderIcon.Save,SaveSelectionAsBlock,()=>preview.Selection.Count>0&&WorkspaceReady(),Subgroup:layout),
    new("resize-label","Zmeniť rozmery etikety…",tools,HeaderIcon.Panels,ShowResizeLabel,Subgroup:layout),
    new("sheet","Samolepiace hárky",tools,HeaderIcon.Table,EditSheet,Subgroup:layout),
    new("history","História tlače",tools,HeaderIcon.Print,ShowPrintHistory,WorkspaceReady,Subgroup:maintenance),
    new("autosave","Automatické ukladanie",tools,HeaderIcon.AutoSave,RecoveryPreferences,WorkspaceReady,Subgroup:maintenance),
    new("search",SearchCommandsTitle,"Príkazy editora",HeaderIcon.Search,ShowEditorCommandSearch,Default:EditorShortcutBindings.SearchKey),
    new("quick-tools",QuickToolsTitle,tools,HeaderIcon.Favorite,ShowQuickTools,WorkspaceReady,Subgroup:help,Keywords:"obľúbené lišta favorites toolbar"),
    new("guide","Návod",tools,HeaderIcon.Help,Help,Subgroup:help),
    new("about","O aplikácii",tools,HeaderIcon.About,()=>UiMessageBox.Show(this,
     "ND LabelDesigner — Pre-release\r\n\r\nCreated by Daniel Návojský (ndxnraw) using Codex | 2026",Loc.T("O aplikácii")),Subgroup:help),
    new("management","Správa aplikácie…",tools,HeaderIcon.Tools,ShowApplicationManagement,Subgroup:maintenance,Keywords:"aktualizácie diagnostika update diagnostics"),
    new("backups","Zálohy",tools,HeaderIcon.Save,()=>ShowManagementPage(1),WorkspaceReady,Subgroup:maintenance),
    new("preferences","Nastavenia",tools,HeaderIcon.Settings,StudioPreferences,Subgroup:help),
    new("shortcuts",ShortcutSettingsTitle,tools,HeaderIcon.Settings,ShowEditorShortcutSettings,WorkspaceReady,Subgroup:help),
    new("batch","Dávka",data,HeaderIcon.Table,ShowBatch,Keywords:"CSV XLSX Excel import dávková tlač"),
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
   item.Tag=command;
   RefreshCommandItem(item);
   return item;
  }

  void RefreshCommandItem(ToolStripMenuItem item){
   if(item.Tag is not EditorCommand command)return;
   item.Enabled=command.Enabled;
   item.ShortcutKeyDisplayString=CommandShortcutCaption(command);
   item.ToolTipText=item.Enabled?"":UnavailableReason(command);
   item.AccessibleDescription=item.ToolTipText;
  }

  string UnavailableReason(EditorCommand command)=>Loc.T(command.Id switch{
   "pdf" or "docx" or "svg" or "zpl" or "print"=>emptyDraft&&!labelIssues.Exists(i=>i.Blocking)?"Dokument neobsahuje nič na tlač.":"Skontrolujte chyby etikety pomocou F8.",
   "new-project" or "new-format" or "close-project" or "project-sheet" or "save-all" or "duplicate-project" or "home" or "close-all"=>"Najprv dokončite úpravu na plátne.",
   "undo" or "redo"=>"Nie je k dispozícii ďalší krok.",
   "reference-visible"=>"Najprv vložte referenčný podklad.",
   "restore-code"=>"Hlavný kód je už zobrazený.",
   "conditional-style"=>"Vyberte jeden odomknutý text.",
   "stack" or "draw-zone" or "add-label-table" when LayoutVariantPreviewActive=>"Prepnite na základné rozloženie.",
   "stack"=>"Vyberte aspoň dva prvky alebo zvislú skupinu.",
   "visibility" or "save-block"=>"Vyberte prvok alebo skupinu.",
   "add-text"=>"Najviac 50 textových polí.",
   "add-image" or "add-code" or "paste-image" or "mapped-image" or "add-label-table" or "add-line" or "add-rectangle" or "deposit"=>"Najviac 20 symbolov.",
   _ when workspace==null=>"Pracovné úložisko nie je dostupné.",
   _=>"Príkaz teraz nie je dostupný."
  });

  void RunEditorCommand(EditorCommand command){
   try{
    if(!command.Enabled){status.Text=UnavailableReason(command);return;}
    if(command.Id is not ("search" or "quick-tools"))RememberCommand(command.Id);
    command.Execute();
   }catch(Exception ex){Error(ex);}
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
