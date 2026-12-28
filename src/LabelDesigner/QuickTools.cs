using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  const string QuickToolsTitle="Prispôsobiť rýchle nástroje…";
  const string QuickToolsFile="editor-quick-tools.txt";
  static readonly string[] DefaultPins={"open","save","add-text","add-code","add-image","new-project","batch"};
  readonly List<string> recentCommands=new();
  readonly List<ModernButton> quickButtons=new();
  List<string> pinnedCommands=new();
  ModernButton quickMore,searchButton;
  int quickVisible;

  void RememberCommand(string id){
   recentCommands.Remove(id);
   recentCommands.Insert(0,id);
   if(recentCommands.Count>6)recentCommands.RemoveAt(6);
  }

  List<string> ReadQuickTools(){
   if(workspace!=null){
    try{
     var path=Path.Combine(workspace.DirectoryPath,QuickToolsFile);
     using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
     if(stream.Length<=8192){
      using var reader=new StreamReader(stream);
      if(reader.ReadLine()=="quick-tools-1"){
       var ids=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
       var known=EditorCommands.Where(c=>c.CanPin).Select(c=>c.Id).ToHashSet(StringComparer.Ordinal);
       var valid=ids.Where(known.Contains).Distinct().ToList();
       if(ids.Length==0||valid.Count>0)return valid;
      }
     }
    }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
   }
   return new List<string>(DefaultPins);
  }

  void SaveQuickTools(List<string> pins){
   var folder=workspace.DirectoryPath;
   using(var lease=WorkspaceBackup.LockDirectory(folder)){
    if(!ReadQuickTools().SequenceEqual(pinnedCommands))
     throw new IOException(Loc.T("Lišta sa zmenila v inom okne. Otvorte nastavenia lišty znova."));
    AtomicOutput.Save(Path.Combine(folder,QuickToolsFile),path=>File.WriteAllLines(path,pins.Prepend("quick-tools-1")));
   }
   pinnedCommands=new List<string>(pins);
   RebuildQuickTools();
  }

  void BuildQuickTools(){
   quickMenu=new UiContextMenuStrip();
   quickMore=NamedEditorButton("quickMore","Ďalšie možnosti",OpenQuickMenu,HeaderIcon.More);
   quickMore.IconOnly=true;
   quickMore.AccessibleRole=AccessibleRole.ButtonMenu;
   AddEditorCommand(quickMore);
   searchButton=NamedEditorButton("searchCommand",SearchCommandsTitle,ShowEditorCommandSearch,HeaderIcon.Search);
   searchButton.IconOnly=true;
   AddEditorCommand(searchButton);
   searchButton.Margin=new Padding(0,2,12,2);
   undoButton.Margin=new Padding(8,2,4,2);
  }

  void LoadQuickTools(){
   pinnedCommands=ReadQuickTools();
   RebuildQuickTools();
  }

  void RebuildQuickTools(){
   var row=headerCommands;
   // Removing a live WinForms button can raise DPI and font events before disposal completes.
   layingOutHeader=true;
   row.SuspendLayout();
   try{
    foreach(var previous in quickButtons){
     headerTips.SetToolTip(previous,null);
     row.Controls.Remove(previous);
     previous.Dispose();
    }
    quickButtons.Clear();
    int index=row.Controls.GetChildIndex(quickMore);
    foreach(var id in pinnedCommands){
     var command=FindEditorCommand(id);
     var button=NamedEditorButton("quick-"+id,command.Title,()=>RunEditorCommand(command),command.Icon);
     button.Tag=command;
     button.IconOnly=true;
     button.Font=Font;
     AddEditorCommand(button);
     row.Controls.SetChildIndex(button,index++);
     quickButtons.Add(button);
     ApplyColors(button);
    }
    for(int i=0;i<row.Controls.Count;i++)row.Controls[i].TabIndex=i;
    RefreshCommandHints();
    SyncQuickTools();
   }finally{layingOutHeader=false;row.ResumeLayout(true);}
   UpdateToolbarLayout();
  }

  void RefreshCommandHints(){
   if(quickMore==null)return;
   foreach(ModernButton button in headerCommands.Controls.OfType<ModernButton>()){
    var command=button.Tag as EditorCommand;
    if(button==searchButton)command=FindEditorCommand("search");
    if(button==printPrimary)command=FindEditorCommand("print");
    string key=command==null?"":CommandShortcutCaption(command);
    string name=command==null?button.Text:Loc.T(command.Title);
    string hint=name+(key.Length>0?" ("+key+")":"");
    button.AccessibleName=name;
    button.AccessibleDescription=hint;
    headerTips.SetToolTip(button,hint);
   }
  }

  void SyncQuickTools(){
   foreach(var button in quickButtons){
    var command=(EditorCommand)button.Tag;
    bool enabled=command.Enabled;
    button.Enabled=enabled;
    button.AccessibleDescription=enabled?headerTips.GetToolTip(button):UnavailableReason(command);
   }
  }

  void OpenQuickMenu(){
   PrepareFeatureMenu(quickMenu);
   foreach(string id in pinnedCommands.Skip(quickVisible))quickMenu.Items.Add(EditorMenuItem(id));
   if(quickMenu.Items.Count>0)quickMenu.Items.Add(new ToolStripSeparator());
   quickMenu.Items.Add(EditorMenuItem("quick-tools"));
   quickMenu.Font=quickMore.Font;
   quickMenu.Show(quickMore,new Point(0,quickMore.Height));
   if(keyboardHeaderFocus)quickMenu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i=>i.Enabled)?.Select();
  }

  // Reserve space for every menu and the overflow button before placing optional tools.
  void FitHeader(){
   var row=headerCommands;
   int remaining=row.ClientSize.Width-row.Padding.Horizontal;
   foreach(Control item in row.Controls){
    if(item.Tag is EditorCommand)continue;
    int gap=item.Name=="exportCommand"?item.Margin.Right:item.Margin.Horizontal;
    remaining-=gap+(item is ModernButton b?
     (b==quickMore||b==searchButton?b.IconPreferredSize.Width:Math.Max(b.MinimumSize.Width,b.CaptionWidth)):item.Width);
   }
   row.SuspendLayout();
   try{
    int target=quickButtons.Take(3).Sum(b=>b.IconPreferredSize.Width+b.Margin.Horizontal);
    foreach(var item in compactHeaderCommands){
     bool compact=remaining<target;
     item.IconOnly=compact;
     if(compact)remaining+=Math.Max(item.MinimumSize.Width,item.CaptionWidth)-item.IconPreferredSize.Width;
    }
    quickVisible=0;
    bool show=true;
    foreach(var item in quickButtons){
     int width=item.IconPreferredSize.Width+item.Margin.Horizontal;
     show=show&&remaining>=width;
     if(show){quickVisible++;remaining-=width;}
     if(!show&&item.Focused)quickMore.Focus();
     item.Visible=show;
    }
    var export=row.Controls["exportCommand"];
    export.Margin=new Padding(Math.Max(0,remaining-1),2,4,2);
   }finally{row.ResumeLayout(true);}
  }

  bool HeaderKey(Keys key){
   if(headerCommands?.ContainsFocus!=true)return false;
   if(key==Keys.Escape){preview.Focus();return true;}
   var current=headerCommands.Controls.OfType<Button>().FirstOrDefault(b=>b.Focused);
   if(current==null)return false;
   keyboardHeaderFocus=true;
   if((key==Keys.Down&&current.AccessibleRole==AccessibleRole.ButtonMenu)||key==Keys.Enter){
    current.PerformClick();
    return true;
   }
   if(key is Keys.Left or Keys.Right)
    return headerCommands.SelectNextControl(current,key==Keys.Right,true,false,true);
   return false;
  }
 }
}
