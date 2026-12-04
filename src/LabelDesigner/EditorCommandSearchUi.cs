using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 sealed class EditorCommandSearchDialog:Form {
  const string Unavailable="Príkaz teraz nie je dostupný.";
  static readonly CompareInfo Comparison=CultureInfo.InvariantCulture.CompareInfo;
  const CompareOptions MatchOptions=CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace;
  readonly SearchEntry[] commands;
  readonly TextBox query;
  readonly ListView results;
  readonly Label feedback;
  readonly Button run;
  readonly ImageList icons;
  readonly List<Bitmap> iconSources=new();

  internal EditorCommand Chosen{get;private set;}
  internal bool ShowShortcutSettings{get;private set;}

  internal EditorCommandSearchDialog(string title,Font font,bool dark,IReadOnlyList<EditorCommand> commands,
    Func<EditorCommand,string> shortcut,bool shortcutSettingsAvailable){
   Text=title;
   Font=font;
   ClientSize=new Size(715,450);
   MinimumSize=new Size(500,325);
   StartPosition=FormStartPosition.CenterParent;
   ShowInTaskbar=false;
   MinimizeBox=false;
   MaximizeBox=false;
   AutoScaleMode=AutoScaleMode.Dpi;
   this.commands=commands.Select(command=>new SearchEntry(command,Loc.T(command.Title),command.MenuPath,shortcut(command))).ToArray();

   var rows=Rows();
   Controls.Add(rows);
   query=new TextBox{
    Name="commandSearchQuery",AccessibleName=Loc.T("Hľadať príkaz"),
    PlaceholderText=Loc.T("Hľadať príkaz"),MaxLength=150
   };
   AddRow(rows,query);
   int iconSize=Math.Max(18,font.Height);
   icons=new ImageList{ColorDepth=ColorDepth.Depth32Bit,ImageSize=new Size(iconSize,iconSize)};
   foreach(var icon in commands.Select(command=>command.Icon).Distinct()){
    var bitmap=HeaderActionButton.MenuImage(icon,StudioTheme.Text(dark),iconSize);
    iconSources.Add(bitmap);
    icons.Images.Add(icon.ToString(),bitmap);
   }
   results=new ListView{
    Name="commandSearchResults",AccessibleName=Loc.T("Výsledky vyhľadávania príkazov"),
    View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,
    HeaderStyle=ColumnHeaderStyle.Nonclickable,SmallImageList=icons,ShowItemToolTips=true
   };
   results.Columns.Add(Loc.T("Príkaz"));
   results.Columns.Add(Loc.T("Ponuka"));
   results.Columns.Add(Loc.T("Skratka"));
   results.SizeChanged+=delegate{SizeColumns();};
   AddRow(rows,results,SizeType.Percent);
   feedback=Description("");
   feedback.Name="commandSearchFeedback";
   rows.SizeChanged+=delegate{feedback.MaximumSize=new Size(Math.Max(1,rows.ClientSize.Width-rows.Padding.Horizontal),0);};
   AddRow(rows,feedback);

   var footer=new UiMessageBox.ActionRow();
   run=Action("Vykonať príkaz",AcceptSelection,HeaderIcon.Check);
   run.Name="commandSearchRun";
   var shortcuts=Action("Klávesové skratky…",delegate{ShowShortcutSettings=true;DialogResult=DialogResult.OK;},HeaderIcon.Settings);
   shortcuts.Name="commandSearchShortcuts";
   shortcuts.Enabled=shortcutSettingsAvailable;
   var close=Action("Zavrieť",()=>DialogResult=DialogResult.Cancel);
   close.DialogResult=DialogResult.Cancel;
   footer.AddAction(run);
   footer.AddAction(shortcuts);
   footer.AddAction(close);
   AddRow(rows,footer);
   AcceptButton=run;
   CancelButton=close;
   results.SelectedIndexChanged+=delegate{UpdateSelection();};
   results.ItemActivate+=delegate{AcceptSelection();};
   query.TextChanged+=delegate{RefreshMatches();};
   Shown+=delegate{RefreshMatches();query.Focus();};
  }

  SearchEntry Selected=>results.SelectedItems.Count==1?(SearchEntry)results.SelectedItems[0].Tag:null;

  void SizeColumns(){
   int width=Math.Max(80,results.ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
   int keyWidth=Math.Min(width/3,Math.Max(width/6,TextRenderer.MeasureText("Ctrl+Shift+F12",results.Font).Width+12));
   results.Columns[0].Width=(width-keyWidth)*57/100;
   results.Columns[1].Width=width-keyWidth-results.Columns[0].Width;
   results.Columns[2].Width=keyWidth;
  }

  void RefreshMatches(){
   string[] words=query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
   string phrase=string.Join(" ",words);
   var matches=commands.Where(item=>words.All(word=>Has(item.Title,word)||Has(item.Path,word)||Has(item.Shortcut,word)))
    .OrderBy(item=>words.Length==0||Comparison.IsPrefix(item.Title,phrase,MatchOptions)?0:
     words.All(word=>Has(item.Title,word))?1:2);
   results.BeginUpdate();
   try{
    results.Items.Clear();
    foreach(var item in matches){
     var row=new ListViewItem(new[]{item.Title,item.Path,item.Shortcut},item.Command.Icon.ToString()){
      Tag=item,ToolTipText=string.Join(" · ",new[]{item.Title,item.Path,item.Shortcut}.Where(text=>text.Length>0))
     };
     if(!item.Command.Enabled){
      row.ForeColor=SystemColors.GrayText;
      row.ToolTipText+=Environment.NewLine+Loc.T(Unavailable);
     }
     results.Items.Add(row);
    }
    if(results.Items.Count>0)SelectResult(0);
   }finally{results.EndUpdate();}
   UpdateSelection();
  }

  static bool Has(string text,string word)=>Comparison.IndexOf(text,word,MatchOptions)>=0;

  void SelectResult(int index){
   var row=results.Items[index];
   row.Selected=true;
   row.Focused=true;
   row.EnsureVisible();
  }

  void UpdateSelection(){
   run.Enabled=Selected?.Command.Enabled==true;
   feedback.Text=results.Items.Count==0?Loc.T("Nenašli sa žiadne príkazy."):
    Selected is { } item&&!item.Command.Enabled?Loc.T(Unavailable):"";
   feedback.Visible=feedback.Text.Length>0;
  }

  void AcceptSelection(){
   var command=Selected?.Command;
   if(command?.Enabled!=true){UpdateSelection();return;}
   Chosen=command;
   DialogResult=DialogResult.OK;
  }

  protected override bool ProcessCmdKey(ref Message message,Keys key){
   if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
   if(key==Keys.Enter&&(query.ContainsFocus||results.ContainsFocus)){AcceptSelection();return true;}
   if(query.ContainsFocus&&(key==Keys.Up||key==Keys.Down)){
    if(results.Items.Count>0){
     int start=results.SelectedIndices.Count==0?0:results.SelectedIndices[0];
     SelectResult(Math.Clamp(start+(key==Keys.Down?1:-1),0,results.Items.Count-1));
    }
    return true;
   }
   return base.ProcessCmdKey(ref message,key);
  }

  protected override void Dispose(bool disposing){
   if(disposing){
    results.SmallImageList=null;
    icons.Dispose();
    foreach(var image in iconSources)image.Dispose();
   }
   base.Dispose(disposing);
  }

  sealed record SearchEntry(EditorCommand Command,string Title,string Path,string Shortcut);
 }

 public partial class MainForm {
  void ShowEditorCommandSearch(){
   if(preview.IsDragging||preview.IsCroppingImage)return;
   if(timer.Enabled){timer.Stop();UpdatePreview();}
   using var dialog=new EditorCommandSearchDialog(Loc.T(SearchCommandsTitle),Font,dark,EditorCommands,
    CommandShortcutCaption,workspace!=null);
   ApplyColors(dialog);
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(dialog.ShowShortcutSettings)ShowEditorShortcutSettings();
   else if(dialog.Chosen is { } command)RunEditorCommand(command);
  }
 }
}
