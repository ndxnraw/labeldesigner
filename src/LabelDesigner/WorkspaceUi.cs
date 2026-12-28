using System;using System.IO;using System.Collections.Generic;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public partial class MainForm {
 EditHistory history;WorkspaceStore workspace;readonly Timer recoveryTimer=new Timer();bool historyApplying,historyReading;string savedDocument;HeaderActionButton undoButton,redoButton;UiContextMenuStrip featureMenu;
 BatchSetup batchSetup=new BatchSetup();List<ElementMeta> elementMetadata=new List<ElementMeta>();List<VariableField> variables=new List<VariableField>();SheetLayout sheetLayout=new SheetLayout();bool hideBarcode;
 void InitializeWorkspace(){datePreviewTimer.Tick+=delegate{RefreshDatePreview();};datePreviewTimer.Start();var starter=Read();history=new EditHistory();history.Reset(starter);savedDocument=ProjectXml.Encode(starter);try{workspace=new WorkspaceStore(startupPath);}catch(Exception ex){status.Text=ex.Message;}
  InitializeProjectTabs(starter);
  LoadQuickTools();
  Shown+=delegate{OfferRecovery();};
  FormClosed+=delegate{foreach(var tab in openProjects)ReleaseRecovery(tab,true);};
  Disposed+=delegate{
   timer.Dispose();datePreviewTimer.Dispose();recoveryTimer.Dispose();
   foreach(var tab in openProjects)ReleaseRecovery(tab,false);
   workspace?.Dispose();featureMenu.Dispose();
  };
  recoveryTimer.Tick+=delegate{AutoSave();};RestartRecovery();RefreshHistory();ApplyTheme();UpdateToolbarLayout();
 }
 void RestartRecovery(){recoveryTimer.Stop();if(workspace!=null&&workspace.Options.AutoSave){recoveryTimer.Interval=workspace.Options.IntervalSeconds*1000;recoveryTimer.Start();}}
 void AutoSave(){
  if(workspace==null||switchingProject)return;
  foreach(var tab in openProjects){
   bool active=tab==activeProject;
   if(active&&!CanSwitchProjects())continue;
   try{
    if(active?dirty:tab.Dirty)
     SaveProjectRecovery(tab,active?Read():tab.Document,active?settingsPath:tab.Path);
    else ReleaseRecovery(tab,true);
   }catch(Exception ex){ReportRecoveryFailure(ex.Message);}
  }
 }
 void SaveProjectRecovery(OpenProjectTab tab,LabelSettings document,string path){
  tab.Recovery??=workspace.CreateRecovery();
  tab.Recovery.Save(document,path,tab.Title);
 }
 void ReleaseRecovery(OpenProjectTab tab,bool clean){
  var recovery=tab.Recovery;
  if(recovery==null)return;
  tab.Recovery=null;
  try{if(clean)recovery.Clean();}
  catch(Exception ex){ReportRecoveryFailure(ex.Message);}
  finally{recovery.Dispose();}
 }
 void ReportRecoveryFailure(string message)=>status.Text=Loc.T("Obnovovaciu kópiu sa nepodarilo uložiť")+": "+message;
 void CommitInspectorIfFocused(){if(inlineText!=null)FinishTextEditing(true);if(inspectText!=null&&inspectText.ContainsFocus)FinishTextEditing(true);}
 void OfferRecovery(){
  if(workspace==null)return;
  workspace.RecoverProjects((recovery,document)=>{
   string title=DocumentCaption(document.OriginalPath,document.Title);
   var answer=UiMessageBox.Show(this,Loc.T("Obnoviť rozpracovaný projekt?")+"\r\n"+title+"\r\n"+
    document.SavedUtc.ToLocalTime(),Loc.T("Obnova práce"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
   try{
    if(answer==DialogResult.No){recovery.Clean();return false;}
    if(answer!=DialogResult.Yes)return false;
    string original=string.IsNullOrEmpty(document.OriginalPath)?null:Path.GetFullPath(document.OriginalPath);
    if(original!=null&&FindOpenProject(original)!=null)original=null;
    if(!OpenProjectDocument(document.Label,original,title,true))return false;
    activeProject.Recovery=recovery;
    return true;
   }catch(Exception ex){ReportRecoveryFailure(ex.Message);return false;}
  },error=>status.Text=Loc.T("Obnovovaciu kópiu sa nepodarilo načítať")+": "+error);
 }
 void TrackHistory(){if(textEditBefore!=null||history==null||historyApplying||historyReading||loading||preview.IsDragging||preview.Restoring)return;historyReading=true;try{history.Record(Read());RefreshHistory();}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}finally{historyReading=false;}}
 void RefreshHistory(){if(undoButton!=null){undoButton.Enabled=history.CanUndo;redoButton.Enabled=history.CanRedo;}}
 void ResetHistory(bool saved){if(history==null)return;history.Reset(Read());savedDocument=saved?ProjectXml.Encode(Read()):null;RefreshHistory();}
 void StepHistory(bool redo){if(preview.IsDragging)return;CommitInspectorIfFocused();timer.Stop();TrackHistory();var s=redo?history.Redo():history.Undo();if(s==null)return;historyApplying=true;try{Apply(s);dirty=ProjectXml.Encode(Read())!=savedDocument;if(!dirty&&activeProject!=null)ReleaseRecovery(activeProject,true);UpdateWindowTitle();}finally{historyApplying=false;}RefreshHistory();}
 void DocumentSaved(){
  if(history==null)return;
  TrackHistory();
  savedDocument=ProjectXml.Encode(Read());
  if(activeProject!=null)ReleaseRecovery(activeProject,true);
  workspace?.Remember(settingsPath);
 }
 void DocumentOpened(){
  ResetHistory(true);
  if(settingsPath!=null)workspace?.Remember(settingsPath);
 }
 void ChangeDocument(Action<LabelSettings> action){CommitInspectorIfFocused();TrackHistory();var s=Read();action(s);int selected=preview.SelectedIndex;Apply(s);dirty=true;preview.SelectElement(Elements.Indices(s).Contains(selected)?selected:-2);UpdateWindowTitle();TrackHistory();}
 Form FeatureForm(string title,int width,int height){var f=new Form{Text=Loc.T(title),Font=Font,ClientSize=new Size(width,height),MinimumSize=new Size(Math.Min(width,420),Math.Min(height,320)),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.Dpi};return f;}
 TableLayoutPanel FeatureStack(Form form){var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(14)};form.Controls.Add(scroll);var stack=Stack();scroll.Controls.Add(stack);return stack;}
 NumericUpDown Number(TableLayoutPanel stack,string name,decimal value,decimal min,decimal max,int decimals){var c=new ClickWheelNumericUpDown{Minimum=min,Maximum=max,DecimalPlaces=decimals,Value=Math.Min(max,Math.Max(min,value))};StackField(stack,Loc.T(name),c);return c;}
 TextBox Input(TableLayoutPanel stack,string name,string value){var c=new TextBox{Text=value??""};StackField(stack,Loc.T(name),c);return c;}
 CheckBox Check(TableLayoutPanel stack,string name,bool value){var c=new CheckBox{Text=Loc.T(name),Checked=value,AutoSize=true};StackAdd(stack,c);return c;}
 ComboBox Choice(TableLayoutPanel stack,string name,string[] choices,int selected){var c=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList};foreach(string x in choices)c.Items.Add(Loc.T(x));c.SelectedIndex=Math.Max(0,selected);StackField(stack,Loc.T(name),c);return c;}
 void AddAccept(Form f,TableLayoutPanel stack,Action action){var ok=Btn(Loc.T("Použiť"),delegate{try{action();f.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}});var cancel=Btn(Loc.T("Zrušiť"),delegate{f.DialogResult=DialogResult.Cancel;});var row=new FlowLayoutPanel{AutoSize=true};row.Controls.Add(ok);row.Controls.Add(cancel);StackAdd(stack,row);f.AcceptButton=ok;f.CancelButton=cancel;ApplyColors(f);}
 void BuildFeatureMenu(){GroupedFeatureMenu();}
 void RecoveryPreferences(){if(workspace==null)return;using(var f=FeatureForm("Automatické ukladanie",420,270)){var p=FeatureStack(f);var enabled=Check(p,"Automatické ukladanie",workspace.Options.AutoSave);var interval=Number(p,"Interval (sekundy)",workspace.Options.IntervalSeconds,10,3600,0);AddAccept(f,p,delegate{workspace.Options.AutoSave=enabled.Checked;workspace.Options.IntervalSeconds=(int)interval.Value;workspace.SaveOptions();RestartRecovery();});f.ShowDialog(this);}}
}
}
