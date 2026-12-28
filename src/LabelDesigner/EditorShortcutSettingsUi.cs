using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace EanEtikety {
 public partial class MainForm {
  sealed class ShortcutCapture : TextBox {
   internal Action<Keys> CaptureKey;

   protected override bool ProcessCmdKey(ref Message message,Keys key){
    if(key is Keys.Tab or (Keys.Shift|Keys.Tab) or Keys.Enter or Keys.Escape)
     return base.ProcessCmdKey(ref message,key);
    if((key&Keys.KeyCode) is not (Keys.ControlKey or Keys.ShiftKey or Keys.Menu))
     CaptureKey?.Invoke(key);
    return true;
   }
  }

  sealed record ShortcutCommandRow(EditorCommand Command,string Caption) {
   public override string ToString()=>Caption;
  }

  internal void ShowEditorShortcutSettings(){
   string directory=workspace?.DirectoryPath;
   var saved=EditorShortcutBindings.Load(directory,EditorCommands);
   editorShortcuts=saved;
   var draft=new Dictionary<string,Keys>(saved,StringComparer.Ordinal);
   using var window=FeatureForm("Klávesové skratky",620,440);
   window.Name="editorShortcutSettings";
   window.MinimumSize=new Size(440,360);
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=5};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   for(int row=0;row<3;row++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   window.Controls.Add(layout);

   var guide=new Label{
    AutoSize=true,UseMnemonic=false,Margin=new Padding(0,0,0,8),
    Text=Loc.T("Vyberte príkaz a v poli Vlastná skratka stlačte kombináciu kláves.")
   };
   layout.Controls.Add(guide,0,0);
   var commands=new ListBox{
    Name="shortcutCommands",AccessibleName=Loc.T("Príkazy"),TabIndex=0,Margin=new Padding(0,0,0,8),
    Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true
   };
   var titles=EditorCommands.Select(command=>(Command:command,Title:Loc.T(command.Title))).ToArray();
   var repeated=new HashSet<string>(titles.GroupBy(item=>item.Title).Where(group=>group.Count()>1).Select(group=>group.Key));
   foreach(var item in titles.OrderBy(item=>item.Title,StringComparer.CurrentCultureIgnoreCase)){
    string label=repeated.Contains(item.Title)?item.Title+" ("+Loc.T(item.Command.Group)+")":item.Title;
    commands.Items.Add(new ShortcutCommandRow(item.Command,label));
   }
   layout.Controls.Add(commands,0,1);

   var fields=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=2,RowCount=2,TabIndex=1,Margin=Padding.Empty};
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   var defaultValue=new Label{AutoSize=true,UseMnemonic=false,Anchor=AnchorStyles.Left};
   var capture=new ShortcutCapture{
    Name="shortcutCapture",AccessibleName=Loc.T("Vlastná skratka"),AccessibleDescription=guide.Text,
    ReadOnly=true,Dock=DockStyle.Fill,TabIndex=0,ShortcutsEnabled=false
   };
   fields.Controls.Add(new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text=Loc.T("Predvolená skratka")},0,0);
   fields.Controls.Add(defaultValue,1,0);
   fields.Controls.Add(new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text=capture.AccessibleName},0,1);
   fields.Controls.Add(capture,1,1);
   layout.Controls.Add(fields,0,2);

   var feedback=new Label{
    Name="shortcutFeedback",AutoSize=true,UseMnemonic=false,Dock=DockStyle.Fill,
    LiveSetting=AutomationLiveSetting.Polite
   };
   layout.Controls.Add(feedback,0,3);
   void WrapLabels(){
    int width=Math.Max(1,window.ClientSize.Width-layout.Padding.Horizontal-6);
    guide.MaximumSize=feedback.MaximumSize=new Size(width,0);
   }
   window.ClientSizeChanged+=delegate{WrapLabels();};
   WrapLabels();

   var actions=new FlowLayoutPanel{
    Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,TabIndex=2,Margin=new Padding(0,4,0,0)
   };
   layout.Controls.Add(actions,0,4);
   EditorCommand Selected()=>(commands.SelectedItem as ShortcutCommandRow)?.Command;
   Button clear=null;
   clear=Btn(Loc.T("Odstrániť vlastnú skratku"),delegate{
    if(Selected() is { } command){
     capture.Focus();
     draft.Remove(command.Id);
     RefreshSelection();
    }
   });
   clear.Name="clearShortcut";
   var ok=Btn(Loc.T("Použiť"),delegate{
    if(!EditorShortcutBindings.SameBindings(draft,saved)){
     try{
      if(!EditorShortcutBindings.TrySave(directory,EditorCommands,saved,draft)){
       editorShortcuts=EditorShortcutBindings.Load(directory,EditorCommands);
       feedback.Text=Loc.T("Klávesové skratky sa zmenili v inom okne. Zatvorte a znova otvorte nastavenia skratiek.");
       return;
      }
      editorShortcuts=draft;
      RefreshCommandHints();
     }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
      feedback.Text=Loc.T("Klávesové skratky sa nepodarilo uložiť.")+" "+ex.Message;
      return;
     }
    }
    window.DialogResult=DialogResult.OK;
   });
   ok.Name="applyShortcuts";
   var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
   cancel.Name="cancelShortcuts";
   cancel.DialogResult=DialogResult.Cancel;
   actions.Controls.Add(clear);
   actions.Controls.Add(ok);
   actions.Controls.Add(cancel);
   window.AcceptButton=ok;
   window.CancelButton=cancel;

   void RefreshSelection(){
    var command=Selected();
    var key=Keys.None;
    clear.Enabled=command!=null&&draft.TryGetValue(command.Id,out key);
    capture.Enabled=command!=null;
    capture.Text=EditorShortcutBindings.Format(key);
    var shortcut=command==null?"":DefaultShortcutCaption(command,draft);
    defaultValue.Text=shortcut.Length==0?"—":shortcut;
    feedback.Text="";
   }
   capture.CaptureKey=key=>{
    var command=Selected();
    if(command==null)return;
    string problem=EditorShortcutBindings.Problem(command.Id,key,EditorCommands,draft);
    if(problem!=null){feedback.Text=problem;return;}
    draft[command.Id]=key;
    RefreshSelection();
   };
   commands.SelectedIndexChanged+=delegate{RefreshSelection();};
   if(commands.Items.Count>0)commands.SelectedIndex=0;
   else RefreshSelection();
   window.Shown+=delegate{commands.Focus();};
   ApplyColors(window);
   window.ShowDialog(this);
  }
 }
}
