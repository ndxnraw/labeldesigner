using System;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  void ShowLibrary() {
   if(workspace==null)return;
   using var library=FeatureForm("Šablóny a nedávne projekty",940,650);
   using var tips=new UiToolTip();
   using var management=new UiContextMenuStrip();
   var minimum=new Size(620,420);
   library.MinimumSize=minimum;
   var tabs=new ModernTabs{Dock=DockStyle.Fill,Padding=new Padding(8),CompactColumns=2,CompactTabTips=tips,Name="templateLibraryTabs",AccessibleName=library.Text};
   library.Controls.Add(tabs);
   var templates=LibraryPage(tabs.AddEditorPage(Loc.T("Šablóny"),HeaderIcon.Library));
   var projects=LibraryPage(tabs.AddEditorPage(Loc.T("Nedávne"),HeaderIcon.Open));
   var options=workspace.Options;
   var toolbar=new TableLayoutPanel{ColumnCount=4,RowCount=1,AutoSize=true,Dock=DockStyle.Top,Margin=Padding.Empty};
   toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   templates.Controls.Add(toolbar,0,0);
   var searchLabel=ManagementLayout.Description("Hľadať");
   searchLabel.Anchor=AnchorStyles.Left;
   searchLabel.Margin=new Padding(0,0,8,0);
   toolbar.Controls.Add(searchLabel,0,0);
   var search=new LibrarySearchBox{Name="templateSearch",
    AccessibleName=Loc.T("Hľadať šablónu"),Anchor=AnchorStyles.Left|AnchorStyles.Right,Margin=new Padding(0,0,10,0)};
   tips.SetToolTip(search,search.AccessibleName+" (Ctrl+F)");
   toolbar.Controls.Add(search,1,0);
   var list=new TemplateGallery(dark){TabIndex=1};
   var empty=ManagementLayout.Description("Žiadna zodpovedajúca šablóna.");
   empty.Name="libraryEmpty";
   empty.Dock=DockStyle.Fill;
   empty.TextAlign=ContentAlignment.MiddleCenter;
   var results=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,4,0,4),TabIndex=1};
   results.Controls.Add(list);
   results.Controls.Add(empty);
   templates.Controls.Add(results,0,1);
   var recent=new RecentProjectsList(options.Recent);
   projects.Controls.Add(recent,0,1);
   var noRecent=ManagementLayout.Description("Žiadne nedávne projekty.");
   noRecent.Visible=recent.Items.Count==0;
   projects.Controls.Add(noRecent,0,0);
   string SelectedTemplate()=>list.SelectedPath;
   bool IsPinned()=>SelectedTemplate() is string path&&options.FavoriteTemplates.Contains(Path.GetFileName(path)[..^8],StringComparer.OrdinalIgnoreCase);
   void Filter(){
    list.Filter(search.Text,options.FavoriteTemplates);
    empty.Visible=list.Items.Count==0;
    if(empty.Visible)empty.BringToFront();
    UpdateTemplateActions();
   }
   void RefreshTemplates(){
    list.Reload(workspace.TemplatesPath);
    Filter();
   }
   void TogglePin(string path){
    string name=Path.GetFileName(path)[..^8];
    var pins=options.FavoriteTemplates;
    options.FavoriteTemplates=pins.Where(n=>!string.Equals(n,name,StringComparison.OrdinalIgnoreCase)).ToList();
    if(options.FavoriteTemplates.Count==pins.Count)options.FavoriteTemplates.Add(name);
    try{workspace.SaveOptions();}
    catch(Exception ex){options.FavoriteTemplates=pins;Error(ex);return;}
   }
   void PinSelected(){
    if(SelectedTemplate() is not string path)return;
    TogglePin(path);
    Filter();
   }
   var pin=new ModernButton{Glyph=HeaderIcon.Favorite,AutoSize=true,FlatStyle=FlatStyle.Flat,MinimumSize=new Size(38,38)};
   pin.Name="pinTemplate";pin.IconOnly=true;
   toolbar.Controls.Add(pin,2,0);
   var mode=new ModernButton{Glyph=HeaderIcon.Rows,AutoSize=true,FlatStyle=FlatStyle.Flat,MinimumSize=new Size(38,38)};
   mode.Name="libraryView";
   toolbar.Controls.Add(mode,3,0);
   void FitSearch(){
    mode.IconOnly=toolbar.ClientSize.Width<searchLabel.PreferredWidth+pin.PreferredSize.Width+mode.CaptionWidth+Math.Max(180,search.Font.Height*6)+40;
   }
   toolbar.SizeChanged+=delegate{FitSearch();};
   mode.FontChanged+=delegate{FitSearch();};
   search.FontChanged+=delegate{FitSearch();};
   void ApplyMode(){
    mode.Text=mode.AccessibleName=Loc.T(options.CompactTemplates?"Galéria":"Zoznam");
    mode.Glyph=options.CompactTemplates?HeaderIcon.Tools:HeaderIcon.Rows;
    tips.SetToolTip(mode,mode.Text+" (Ctrl+L)");
    FitSearch();
    list.SetCompact(options.CompactTemplates);
   }
   void ToggleMode(){
    options.CompactTemplates=!options.CompactTemplates;
    try{workspace.SaveOptions();}
    catch(Exception ex){options.CompactTemplates=!options.CompactTemplates;Error(ex);return;}
    ApplyMode();
   }
   void QuickPrintSelected() {
    string path=SelectedTemplate();
    if(path==null)return;
    try{ShowQuickPrint(library,Engine.Load(path));}catch(Exception ex){Error(ex);}
   }
   void OpenTemplate() {
    string path=SelectedTemplate();
    if(path==null)return;
    try{
     if(OpenProjectDocument(Engine.Load(path),null,Path.GetFileName(path)[..^8],true))library.Close();
    }catch(Exception ex){Error(ex);}
   }
   void RemoveTemplate() {
    string path=SelectedTemplate();
    if(path==null||UiMessageBox.Show(library,Loc.T("Odstrániť šablónu?"),Loc.T("Šablóny"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    try{
     using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath))File.Delete(path);
     if(IsPinned())TogglePin(path);
     RefreshTemplates();
    }catch(Exception ex){Error(ex);}
   }
   void OpenRecent() {
    if(recent.SelectedItem is not string path)return;
    if(!File.Exists(path)){
     UiMessageBox.Show(library,Loc.T("Súbor sa nenašiel")+": "+path,Loc.T("Nedávne projekty"));
     workspace.Options.Recent.Remove(path);
     workspace.SaveOptions();
     recent.Items.Remove(path);
     noRecent.Visible=recent.Items.Count==0;
     return;
    }
    try{
     if(OpenImportedFileFrom(path,library))library.Close();
     else RefreshTemplates();
    }catch(Exception ex){Error(ex);}
   }

   var actions=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=false,Margin=Padding.Empty,TabIndex=2};
   templates.Controls.Add(actions,0,2);
   var quick=(ModernButton)Btn(Loc.T("Vyplniť a tlačiť…"),QuickPrintSelected,HeaderIcon.Print);

   quick.Name="openTemplateQuickPrint";
   quick.MinimumSize=new Size(38,38);
   list.ItemActivate+=delegate{quick.PerformClick();};
   var edit=(ModernButton)Btn(Loc.T("Upraviť šablónu"),OpenTemplate,HeaderIcon.Open);

   var manage=(ModernButton)Btn(Loc.T("Správa šablóny"),()=>{},HeaderIcon.Settings);
   manage.AccessibleRole=AccessibleRole.ButtonMenu;
   manage.Click+=delegate{management.Show(manage,0,manage.Height);};
   management.Renderer=new StudioFeatureRenderer(dark);
   management.ForeColor=StudioTheme.Text(dark);
   management.Items.Add(Loc.T("Upraviteľné polia šablóny…"),null,delegate{
    string path=SelectedTemplate();
    if(path==null)return;
    try{ConfigureLibraryQuickPrint(library,path);}catch(Exception ex){Error(ex);}
   });
   management.Items.Add(Loc.T(CatalogTitle),null,delegate{
    string path=SelectedTemplate();
    if(path==null)return;
    try{ConfigureLibraryProductCatalog(library,path);}catch(Exception ex){Error(ex);}
   });
   management.Items.Add(Loc.T(SharedCatalogLinkTitle),null,delegate{
    string path=SelectedTemplate();
    if(path==null)return;
    try{ConfigureLibrarySharedCatalog(library,path);}catch(Exception ex){Error(ex);}
   });
   management.Items.Add(Loc.T("Odstrániť šablónu"),null,delegate{RemoveTemplate();});
   var save=(ModernButton)Btn(Loc.T("Uložiť ako šablónu"),()=>SaveLibraryTemplate(library,RefreshTemplates),HeaderIcon.SaveAs);
   actions.Controls.AddRange(new Control[]{quick,edit,manage,save});
   bool fitting=false;
   void FitActions(){
    if(fitting||actions.Width<=0||!actions.Visible)return;
    fitting=true;
    try{FitEditorCommands(actions,[save,manage,edit,quick]);}
    finally{fitting=false;}
   }
   foreach(ModernButton button in actions.Controls){
    button.Padding=Padding.Empty;
    button.AccessibleName=button.Text;
    tips.SetToolTip(button,button.Text);
    button.FontChanged+=delegate{FitActions();};
   }
   actions.SizeChanged+=delegate{FitActions();};
   actions.VisibleChanged+=delegate{FitActions();};
   void UpdateTemplateActions(){
    bool selected=SelectedTemplate()!=null;
    quick.Enabled=edit.Enabled=selected&&!list.Broken;
    manage.Enabled=pin.Enabled=selected;
    pin.Text=pin.AccessibleName=Loc.T(IsPinned()?"Odopnúť šablónu":"Pripnúť šablónu");
    tips.SetToolTip(pin,pin.Text+" (Ctrl+D)");
    if(!StudioTheme.HighContrast)pin.ForeColor=IsPinned()?(dark?Color.Gold:Color.DarkGoldenrod):StudioTheme.Text(dark);
   }
   pin.Click+=delegate{PinSelected();};
   mode.Click+=delegate{ToggleMode();};
   list.SelectedIndexChanged+=delegate{UpdateTemplateActions();};
   list.PreviewChanged+=UpdateTemplateActions;
   search.TextChanged+=delegate{Filter();};
   bool LibraryKey(Keys key){
    if(key==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
    if(key==(Keys.Control|Keys.L)){ToggleMode();return true;}
    if(key==(Keys.Control|Keys.D)){PinSelected();return true;}
    if(key==Keys.Escape&&search.TextLength!=0){search.Clear();search.Focus();return true;}
    if(search.Focused&&key is Keys.Down or Keys.Enter){
     if(list.Items.Count>0){
      list.Focus();list.Items[0].Focused=list.Items[0].Selected=true;
      if(key==Keys.Enter)quick.PerformClick();
     }
     return true;
    }
    return false;
   }
   search.Command=list.Command=LibraryKey;
   library.KeyPreview=true;
   library.KeyDown+=delegate(object sender,KeyEventArgs e){
    if(tabs.SelectedIndex==0&&LibraryKey(e.KeyData))e.SuppressKeyPress=true;
    else if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;library.Close();}
   };

   var openRecent=Btn(Loc.T("Otvoriť nedávny projekt"),OpenRecent);
   openRecent.Name="openRecent";
   openRecent.Dock=DockStyle.Top;
   openRecent.Enabled=false;
   recent.SelectedIndexChanged+=delegate{openRecent.Enabled=recent.SelectedItem!=null;};
   recent.DoubleClick+=delegate{OpenRecent();};
   recent.KeyDown+=delegate(object sender,KeyEventArgs e){
    if(e.KeyData==Keys.Enter){e.SuppressKeyPress=true;OpenRecent();}
   };
   projects.Controls.Add(openRecent,0,2);

   try{
    using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath)){
     if(Directory.GetFiles(workspace.TemplatesPath,"*.ean.xml").Length==0){
      foreach(double width in new[]{60d,100d}){
       var settings=StartupLayout.Create(new StartupProfile{Width=width,Height=width==60?45:60});
       ProjectXml.Save(Path.Combine(workspace.TemplatesPath,"Etiketa "+width+".ean.xml"),settings);
      }
     }
    }
    ApplyColors(library);
    ApplyMode();
    RefreshTemplates();
    library.Shown+=delegate{
     // Initial automatic scaling can shrink a dialog moved to a lower-DPI screen.
     library.MinimumSize=minimum;
     FitActions();FitSearch();search.Focus();
    };
    if(!SystemInformation.HighContrast){
     quick.BackColor=StudioTheme.Accent;
     quick.ForeColor=Color.White;
     quick.FlatAppearance.BorderColor=StudioTheme.Accent;
    }
    library.ShowDialog(this);
    welcome?.RefreshRecent(options.Recent);
   }catch(Exception ex){Error(ex);}
  }

  static TableLayoutPanel LibraryPage(ScrollableControl page) {
   page.AutoScroll=false;
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(4)};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   page.Controls.Add(layout);
   return layout;
  }

  LabelSettings LoadLibraryTemplate(string name){
   if(workspace==null)throw new InvalidOperationException(Loc.T("Pracovné úložisko nie je dostupné."));
   if(!BatchTemplateRule.ValidTemplateName(name))throw new InvalidDataException(Loc.T("Neplatný názov"));
   var path=Path.Combine(workspace.TemplatesPath,name+".ean.xml");
   using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
   if(!File.Exists(path))throw new FileNotFoundException(Loc.T("Šablóna chýba v knižnici."));
   UpdateFiles.NoReparseParents(workspace.DirectoryPath,path);
   return Engine.Load(path);
  }

  void UpdateSavedTemplate(string path,Func<LabelSettings,bool> change){
   LabelSettings template;
   string hash;
   using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath)){
    hash=UpdateFiles.Hash(path);
    template=Engine.Load(path);
   }
   if(!change(template))return;
   using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath)){
    if(UpdateFiles.Hash(path)!=hash)throw new IOException(Loc.T("Šablóna sa medzitým zmenila. Otvorte ju znova."));
    Engine.Save(path,template);
   }
  }

  bool SaveLibraryTemplate(Form owner,Action refresh,LabelSettings variant=null) {
   using var dialog=FeatureForm("Názov šablóny",400,220);
   var stack=FeatureStack(dialog);
   var input=Input(stack,"Názov šablóny",Loc.T("Moja etiketa"));
   input.Name="libraryTemplateName";
   AddAccept(dialog,stack,delegate{
    if(string.IsNullOrWhiteSpace(input.Text)||input.Text.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
     throw new InvalidOperationException(Loc.T("Neplatný názov"));
    string path=Path.Combine(workspace.TemplatesPath,input.Text.Trim()+".ean.xml");
    var settings=variant??Read();
    using(WorkspaceBackup.LockDirectory(workspace.DirectoryPath)){
     if(File.Exists(path))throw new InvalidOperationException(Loc.T("Názov už existuje"));
     Engine.Save(path,settings);
    }
    refresh?.Invoke();
   });
   return dialog.ShowDialog(owner)==DialogResult.OK;
  }
 }
}
