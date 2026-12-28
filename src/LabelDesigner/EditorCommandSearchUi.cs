using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 sealed class EditorCommandSearchDialog:Form {
  readonly List<string> pins;
  readonly IReadOnlyList<string> recent;
  readonly Func<EditorCommand,string> reason;
  readonly Action<List<string>> persist;
  readonly bool customize;
  readonly Button pin,earlier,later;
  readonly UiToolTip tips=new();
  readonly string[] defaults;
  static readonly CompareInfo Comparison=CultureInfo.InvariantCulture.CompareInfo;
  const CompareOptions MatchOptions=CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace;
  readonly SearchEntry[] commands;
  readonly TextBox query;
  readonly ListView results;
  readonly Label feedback;
  readonly ModernButton run;
  readonly ImageList icons;
  readonly List<Bitmap> iconSources=new();

  internal EditorCommand Chosen{get;private set;}
  internal bool ShowShortcutSettings{get;private set;}

  internal EditorCommandSearchDialog(string title,Font font,bool dark,IReadOnlyList<EditorCommand> commands,
    Func<EditorCommand,string> shortcut,bool shortcutSettingsAvailable,List<string> pinned,
    IReadOnlyList<string> recent,Func<EditorCommand,string> reason,Action<List<string>> persist,
    string[] defaults,bool customize){
   this.customize=customize;
   this.defaults=defaults;
   this.persist=persist;
   this.recent=recent;
   this.reason=reason;
   pins=new List<string>(pinned);
   Text=title;
   Font=font;
   ClientSize=new Size(795,530);
   MinimumSize=new Size(520,440);
   StartPosition=FormStartPosition.CenterParent;
   ShowInTaskbar=false;
   MinimizeBox=false;
   MaximizeBox=false;
   AutoScaleMode=AutoScaleMode.Dpi;
   this.commands=commands.Where(c=>customize?c.CanPin:c.Id!="search").Select(command=>new SearchEntry(command,Loc.T(command.Title),command.MenuPath,shortcut(command))).ToArray();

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
   results.Columns.Add(Loc.T("Stav"));
   results.SizeChanged+=delegate{SizeColumns();};
   AddRow(rows,results,SizeType.Percent);
   feedback=Description("");
   feedback.Name="commandSearchFeedback";
   rows.SizeChanged+=delegate{feedback.MaximumSize=new Size(Math.Max(1,rows.ClientSize.Width-rows.Padding.Horizontal),0);};
   AddRow(rows,feedback);

   var actions=new FlowLayoutPanel{AutoSize=true,Margin=Padding.Empty};
   Button Tool(string name,string title,HeaderIcon icon,string key,Action action){
    var button=Action(title,action,icon);
    button.Name=name;
    button.MinimumSize=new Size(38,38);
    button.AccessibleName=button.Text;
    button.IconOnly=name!="pinCommand";
    tips.SetToolTip(button,button.Text+" ("+key+")");
    actions.Controls.Add(button);
    return button;
   }
   pin=Tool("pinCommand","Pripnúť",HeaderIcon.Favorite,"Ctrl+Space",()=>ChangePins(0));
   pin.Enabled=false;
   earlier=Tool("earlierCommand","Vyššie",HeaderIcon.Up,"Ctrl+↑",()=>ChangePins(-1));
   later=Tool("laterCommand","Nižšie",HeaderIcon.Down,"Ctrl+↓",()=>ChangePins(1));
   if(customize){
    var reset=Action("Obnoviť predvolené",()=>SetPins(new List<string>(defaults),null));
    reset.Name="resetQuickTools";
    actions.Controls.Add(reset);
   }
   AddRow(rows,actions);
   actions.Visible=shortcutSettingsAvailable;

   var footer=new UiMessageBox.ActionRow();
   run=Action(customize?"Použiť":"Vykonať príkaz",()=>{if(customize)SaveChanges();else AcceptSelection();},HeaderIcon.Check);
   run.Name="commandSearchRun";
   var shortcuts=Action("Klávesové skratky…",delegate{ShowShortcutSettings=true;DialogResult=DialogResult.OK;},HeaderIcon.Settings);
   shortcuts.Name="commandSearchShortcuts";
   shortcuts.Enabled=shortcutSettingsAvailable;
   var close=Action(customize?"Zrušiť":"Zavrieť",()=>DialogResult=DialogResult.Cancel);
   close.DialogResult=DialogResult.Cancel;
   void FitAction(ModernButton button,string compact){
    string full=button.Text;
    string shortText=Loc.T(compact);
    button.AccessibleName=full;
    tips.SetToolTip(button,full);
    void Fit(){
     if(button.Width<=0)return;
     int width=TextRenderer.MeasureText(full,button.Font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
     button.Text=width+button.CaptionPadding<=button.Width?full:shortText;
     button.IconOnly=button.Glyph!=null&&button.CaptionWidth>button.Width;
    }
    button.SizeChanged+=delegate{Fit();};
    button.FontChanged+=delegate{Fit();};
    Shown+=delegate{Fit();};
   }
   FitAction(run,customize?"Použiť":"Spustiť");
   if(!customize)FitAction(shortcuts,"Skratky…");
   footer.AddAction(run);
   if(!customize)footer.AddAction(shortcuts);
   else shortcuts.Dispose();
   footer.AddAction(close);
   AddRow(rows,footer);
   AcceptButton=run;
   CancelButton=close;
   results.SelectedIndexChanged+=delegate{UpdateSelection();};
   results.ItemActivate+=delegate{AcceptSelection();};
   query.TextChanged+=delegate{RefreshMatches();};
   Shown+=delegate{SizeColumns();RefreshMatches();query.Focus();};
  }

  SearchEntry Selected=>results.SelectedItems.Count==1?(SearchEntry)results.SelectedItems[0].Tag:null;

  void SizeColumns(){
   int width=Math.Max(80,results.ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
   int badge=Math.Min(width/3,Math.Max(TextRenderer.MeasureText(Loc.T("Obľúbené"),Font).Width,TextRenderer.MeasureText(Loc.T("Nedávne"),Font).Width)+18);
   bool compact=width<Font.Height*27;
   int keyWidth=compact?0:Math.Min(width/4,TextRenderer.MeasureText("Ctrl+Shift+F12",Font).Width+12);
   int pathWidth=compact?0:(width-keyWidth-badge)*38/100;
   results.Columns[0].Width=width-keyWidth-badge-pathWidth;
   results.Columns[1].Width=pathWidth;
   results.Columns[2].Width=keyWidth;
   results.Columns[3].Width=badge;
  }

  void RefreshMatches(string keepId=null){
   string[] words=query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
   string phrase=string.Join(" ",words);
   int Priority(string id){
    int index=pins.IndexOf(id);
    if(index>=0)return index;
    for(int i=0;i<recent.Count;i++)if(recent[i]==id)return pins.Count+i;
    return int.MaxValue;
   }
   int Rank(SearchEntry item){
    if(words.Length==0||Comparison.IsPrefix(item.Title,phrase,MatchOptions))return 0;
    if(words.All(word=>item.Command.Keywords.Split(' ').Any(alias=>Comparison.Compare(alias,word,MatchOptions)==0)))return 1;
    return words.All(word=>Has(item.Title,word))?2:3;
   }
   var matches=commands.Where(item=>words.All(word=>Has(item.Title,word)||Has(item.Path,word)||
     Has(item.Shortcut,word)||Has(item.Command.Keywords,word)))
    .OrderBy(Rank)
    .ThenBy(item=>Priority(item.Command.Id));
   results.BeginUpdate();
   try{
    results.Items.Clear();
    foreach(var item in matches){
     string badge=pins.Contains(item.Command.Id)?Loc.T("Obľúbené"):recent.Contains(item.Command.Id)?Loc.T("Nedávne"):"";
     var row=new ListViewItem(new[]{item.Title,item.Path,item.Shortcut,badge},item.Command.Icon.ToString()){
      Name=item.Command.Id,
      Tag=item,ToolTipText=string.Join(" · ",new[]{item.Title,item.Path,item.Shortcut}.Where(text=>text.Length>0))
     };
     if(!customize&&!item.Command.Enabled){
      row.ForeColor=SystemColors.GrayText;
      row.ToolTipText+=Environment.NewLine+reason(item.Command);
     }
     results.Items.Add(row);
    }
   }finally{results.EndUpdate();}
   if(results.Items.Count>0)SelectResult(keepId==null?0:Math.Max(0,results.Items.IndexOfKey(keepId)));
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
   var item=Selected;
   int pos=item==null?-1:pins.IndexOf(item.Command.Id);
   pin.Enabled=persist!=null&&item?.Command.CanPin==true;
   pin.Text=pin.AccessibleName=Loc.T(pos>=0?"Odopnúť":"Pripnúť");
   tips.SetToolTip(pin,pin.Text+" (Ctrl+Space)");
   earlier.Enabled=pos>0;
   later.Enabled=pos>=0&&pos<pins.Count-1;
   run.Enabled=customize||item?.Command.Enabled==true;
   feedback.Text=item==null?Loc.T("Nenašli sa žiadne príkazy."):
    !customize&&!item.Command.Enabled?reason(item.Command):
    string.Join(" · ",new[]{item.Title,item.Path,item.Shortcut}.Where(s=>s.Length>0));
  }

  void ChangePins(int direction){
   var item=Selected;
   if(persist==null||item?.Command.CanPin!=true)return;
   string id=item.Command.Id;
   int pos=pins.IndexOf(id);
   var next=new List<string>(pins);
   if(direction==0){
    if(pos<0)next.Add(id);else next.RemoveAt(pos);
   }else{
    int target=pos+direction;
    if(pos<0||target<0||target>=pins.Count)return;
    next.RemoveAt(pos);
    next.Insert(target,id);
   }
   SetPins(next,id);
  }

  void SetPins(List<string> next,string keep){
   if(!customize&&!TrySave(next))return;
   pins.Clear();
   pins.AddRange(next);
   RefreshMatches(keep);
  }

  bool TrySave(List<string> next){
   try{persist(next);return true;}
   catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException){
    feedback.Text=ex.Message;
    return false;
   }
  }

  void SaveChanges(){
   if(TrySave(pins))DialogResult=DialogResult.OK;
  }

  void AcceptSelection(){
   if(customize){ChangePins(0);return;}
   var command=Selected?.Command;
   if(command?.Enabled!=true){UpdateSelection();return;}
   Chosen=command;
   DialogResult=DialogResult.OK;
  }

  protected override bool ProcessCmdKey(ref Message message,Keys key){
   if(key==(Keys.Control|Keys.Space)){ChangePins(0);return true;}
   if(key==(Keys.Control|Keys.Up)||key==(Keys.Control|Keys.Down)){ChangePins((key&Keys.KeyCode)==Keys.Up?-1:1);return true;}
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
    tips.Dispose();
    icons.Dispose();
    foreach(var image in iconSources)image.Dispose();
   }
   base.Dispose(disposing);
  }

  sealed record SearchEntry(EditorCommand Command,string Title,string Path,string Shortcut);
 }

 public partial class MainForm {
  void ShowEditorCommandSearch()=>OpenCommandWindow(false);
  void ShowQuickTools()=>OpenCommandWindow(true);

  void OpenCommandWindow(bool customize){
   if(preview.IsDragging||preview.IsCroppingImage)return;
   if(timer.Enabled){timer.Stop();UpdatePreview();}
   if(workspace!=null){
    var saved=ReadQuickTools();
    if(!saved.SequenceEqual(pinnedCommands)){pinnedCommands=saved;RebuildQuickTools();}
   }
   using var dialog=new EditorCommandSearchDialog(Loc.T(customize?QuickToolsTitle:SearchCommandsTitle),Font,dark,EditorCommands,
    CommandShortcutCaption,workspace!=null,pinnedCommands,recentCommands,UnavailableReason,
    workspace==null?null:SaveQuickTools,DefaultPins,customize);
   ApplyColors(dialog);
   dialog.Load+=delegate{
    // WinForms may have rescaled the dialog's logical size after the font changed.
    var screen=Screen.FromControl(this).WorkingArea;
    int width=Math.Min(screen.Width-40,Math.Max(780,dialog.Font.Height*24));
    int height=Math.Min(screen.Height-70,Math.Max(505,dialog.Font.Height*15));
    dialog.ClientSize=new Size(width,height);
    if(Bounds.IntersectsWith(screen))dialog.Location=new Point(
     Math.Max(screen.Left,Math.Min(Left+(Width-dialog.Width)/2,screen.Right-dialog.Width)),
     Math.Max(screen.Top,Math.Min(Top+(Height-dialog.Height)/2,screen.Bottom-dialog.Height)));
   };
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(dialog.ShowShortcutSettings)ShowEditorShortcutSettings();
   else if(dialog.Chosen is { } command)RunEditorCommand(command);
  }
 }
}
