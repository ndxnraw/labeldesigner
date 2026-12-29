using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  const string NewProjectTitle="Nový projekt";
  const string CloseProjectTitle="Zatvoriť aktívny projekt";
  const Keys NextProjectKey=Keys.Control|Keys.Tab;
  const Keys PreviousProjectKey=Keys.Control|Keys.Shift|Keys.Tab;
  const Keys NewProjectKey=Keys.Control|Keys.N;
  const Keys CloseProjectKey=Keys.Control|Keys.W;

  sealed class OpenProjectTab(LabelSettings document,string path,string title,bool scratch) {
   public LabelSettings Document=document;
   public string Path=path,Title=title,SourcePath,Saved,Scenario,Variant,LastPaste;
   public Point Scroll;
   public double Zoom;
   public int PasteCount;
   public int[] Selection=document.HideBarcode?[]:[-1];
   public bool Dirty,Scratch=scratch;
   public EditHistory History;
   public WorkspaceRecovery Recovery;
  }

  readonly List<OpenProjectTab> openProjects=new();
  OpenProjectTab activeProject;
  LabelSettings newProjectDefaults;
  ProjectTabStrip projectTabs;
  bool switchingProject;
  int newProjectNumber;

  void BuildProjectTabs() {
   projectTabs=new ProjectTabStrip{Dock=DockStyle.Fill,Margin=Padding.Empty};
   studio.RowStyles[1].Height=ProjectTabStrip.LogicalHeight;
   studio.Controls.Add(projectTabs,0,1);
   projectTabs.FontChanged+=delegate{UpdateToolbarLayout();};
   projectTabs.TabRequested+=index=>RunProjectAction(()=>ActivateProject(openProjects[index]));
   projectTabs.AddRequested+=NewProjectTab;
   projectTabs.FormatRequested+=()=>RunEditorCommand(FindEditorCommand("new-format"));
   projectTabs.CloseRequested+=CloseProjectTab;
  }

  void InitializeProjectTabs(LabelSettings starter) {
   newProjectDefaults=starter;
   activeProject=new OpenProjectTab(starter,settingsPath,NewProjectCaption(),true){History=history,Saved=savedDocument};
   openProjects.Add(activeProject);
   RefreshProjectTabs();
  }

  string NewProjectCaption() {
   string title=Loc.T("Nová etiketa");
   string candidate;
   do{
    int sequence=++newProjectNumber;
    candidate=sequence==1?title:title+" "+sequence;
   }while(openProjects.Exists(tab=>tab.Title==candidate));
   return candidate;
  }

  static string DocumentCaption(string path,string title) {
   if(path==null)return title??Loc.T("Nová etiketa");
   return Path.GetFileName(path);
  }

  string ActiveProjectTitle()=>DocumentCaption(settingsPath,activeProject?.Title);

  string ActiveProjectFileStem()=>ProjectFileStem(ActiveProjectTitle(),settingsPath);

  static string ProjectFileStem(string name,string path) {
   if(name.EndsWith(".ean.xml",StringComparison.OrdinalIgnoreCase))return name[..^8];
   return path==null?name:Path.GetFileNameWithoutExtension(name);
  }

  void RefreshProjectTabs() {
   if(projectTabs==null||activeProject==null||switchingProject)return;
   var captions=openProjects.Select(tab=>{
    bool active=tab==activeProject;
    string path=active?settingsPath:tab.Path;
    return new ProjectTabCaption(DocumentCaption(path,tab.Title),path??tab.SourcePath,active?dirty:tab.Dirty);
   }).ToArray();
   projectTabs.RefreshTabs(captions,openProjects.IndexOf(activeProject),dark);
  }

  bool CanSwitchProjects()=>!switchingProject&&!preview.HasPendingCanvasOperation;

  void CommitProjectNumber() {
   var focused=FocusedEditorControl();
   if((focused as NumericUpDown??focused?.Parent as NumericUpDown) is { } number&&number.ContainsFocus)
    _=number.Value; // The numeric editor validates typed text when Value is read.
  }

  void CaptureActiveProject() {
   if(activeProject==null)return;
   CommitInspectorIfFocused();
   CommitProjectNumber();
   var document=Read();
   activeProject.Document=document;
   activeProject.Path=settingsPath;
   activeProject.Dirty=dirty;
   activeProject.Saved=savedDocument;
   activeProject.Scenario=activeScenarioId;
   activeProject.Variant=activeLayoutVariantId;
   activeProject.Zoom=preview.ViewZoom;
   var position=preview.AutoScrollPosition;
   activeProject.Scroll=new Point(-position.X,-position.Y);
   activeProject.Selection=preview.Selection.ToArray();
   activeProject.LastPaste=lastPaste;
   activeProject.PasteCount=pasteCount;
   history.Record(document);
   RefreshHistory();
  }

  void DisplayProject(OpenProjectTab tab) {
   timer.Stop();
   switchingProject=true;
   historyApplying=true;
   try {
    settingsPath=tab.Path;
    history=tab.History??new EditHistory();
    savedDocument=tab.Saved;
    activeScenarioId=tab.Scenario;
    activeLayoutVariantId=tab.Variant;
    lastPaste=tab.LastPaste;
    pasteCount=tab.PasteCount;
    Apply(tab.Document);
    if(tab.History==null){
     // Keep history and the saved baseline in the same form the editor reads.
     tab.Document=Read();
     history.Reset(tab.Document);
     tab.History=history;
     tab.Saved=tab.Dirty?null:ProjectXml.Encode(tab.Document);
     savedDocument=tab.Saved;
    }
    preview.ViewZoom=tab.Zoom;
    preview.LabelRectangle();
    preview.AutoScrollPosition=tab.Scroll;
    preview.SelectMany(tab.Selection,true);
    dirty=tab.Dirty;
    activeProject=tab;
   }finally{
    switchingProject=false;
    historyApplying=false;
   }
   UpdateWindowTitle();
   RefreshHistory();
  }

  bool ActivateProject(OpenProjectTab tab) {
   if(tab==activeProject)return true;
   if(!CanSwitchProjects())return false;
   var previous=activeProject;
   CaptureActiveProject();
   try{DisplayProject(tab);}
   catch{DisplayProject(previous);throw;}
   return true;
  }

  bool OpenProjectDocument(LabelSettings document,string path,string title,bool changed,string source=null,bool useStarter=true) {
   if(!CanSwitchProjects())return false;
   var previous=activeProject;
   bool replace=useStarter&&previous.Scratch;
   var tab=new OpenProjectTab(document,path,title,false){Dirty=changed,SourcePath=source};
   openProjects.Add(tab);
   try{
    if(!ActivateProject(tab)){openProjects.Remove(tab);return false;}
   }catch{
    openProjects.Remove(tab);
    RefreshProjectTabs();
    throw;
   }
   if(replace&&!previous.Dirty&&previous.Path==null&&!previous.History.CanUndo&&!previous.History.CanRedo){
    openProjects.Remove(previous);
    ReleaseRecovery(previous,true);
   }
   RefreshProjectTabs();
   FinishWelcome();
   return true;
  }

  OpenProjectTab FindOpenProject(string path,bool includeSource=false)=>openProjects.Find(tab=>{
   string opened=tab==activeProject?settingsPath:tab.Path;
   return string.Equals(opened,path,StringComparison.OrdinalIgnoreCase)||
    includeSource&&string.Equals(tab.SourcePath,path,StringComparison.OrdinalIgnoreCase);
  });

  void CheckProjectSavePath(string path,OpenProjectTab project) {
   if(FindOpenProject(path) is { } other&&other!=project)
    throw new IOException(Loc.T("Tento súbor je otvorený v inej karte."));
  }

  void RunProjectAction(Action action) {
   try{action();}catch(Exception ex){Error(ex);}
  }

  void NewProjectTab()=>RunProjectAction(()=>{
   var document=ProjectXml.Clone(newProjectDefaults);
   document.DarkMode=dark;
   if(OpenProjectDocument(document,null,NewProjectCaption(),false,useStarter:false))preview.Focus();
  });

  void CycleProjectTab(int offset)=>RunProjectAction(()=>{
   if(openProjects.Count<2)return;
   int index=(openProjects.IndexOf(activeProject)+offset+openProjects.Count)%openProjects.Count;
   if(ActivateProject(openProjects[index]))preview.Focus();
  });

  void CloseProjectTab()=>RunProjectAction(()=>{
   if(!CanSwitchProjects())return;
   if(!CanDiscard())return;
   var closed=activeProject;
   int index=openProjects.IndexOf(closed);
   if(openProjects.Count==1){
    var document=ProjectXml.Clone(newProjectDefaults);
    document.DarkMode=dark;
    var blank=new OpenProjectTab(document,null,NewProjectCaption(),true);
    openProjects.Add(blank);
    DisplayProject(blank);
   }else DisplayProject(openProjects[index==openProjects.Count-1?index-1:index+1]);
   openProjects.Remove(closed);
   ReleaseRecovery(closed,true);
   RefreshProjectTabs();
   preview.Focus();
  });

  bool ConfirmCloseProjects() {
   if(openProjects.Count<=1)return CanDiscard();
   if(!CanSwitchProjects())return false;
   try{
    if(!CanDiscard())return false;
    foreach(var tab in openProjects){
     if(tab==activeProject||!tab.Dirty)continue;
     string caption=DocumentCaption(tab.Path,tab.Title);
     var answer=AskSaveProject(this,caption);
     if(answer==DialogResult.Cancel)return false;
     if(answer!=DialogResult.Yes)continue;
     string path=tab.Path??ChooseProjectSavePath(this,ProjectFileStem(caption,tab.Path));
     if(path==null)return false;
     path=Path.GetFullPath(path);
     CheckProjectSavePath(path,tab);
     Engine.Save(path,tab.Document);
     tab.Path=path;
     tab.Saved=ProjectXml.Encode(tab.Document);
     tab.Dirty=false;
     ReleaseRecovery(tab,true);
     workspace?.Remember(path);
    }
    return true;
   }catch(Exception ex){Error(ex);return false;}
   finally{RefreshProjectTabs();}
  }

  bool ProcessProjectKey(Keys key) {
   if(key==NextProjectKey||key==PreviousProjectKey){CycleProjectTab(key==NextProjectKey?1:-1);return true;}
   if(key==NewProjectKey){if(CanSwitchProjects()){RememberCommand("new-project");NewProjectTab();}return true;}
   if(key==CloseProjectKey){RememberCommand("close-project");CloseProjectTab();return true;}
   return false;
  }
 }
}
