using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  bool OpenImportedFile(string path)=>OpenImportedFileFrom(path,this);

  bool OpenImportedFileFrom(string path,Form owner) {
   if(!CanSwitchProjects())return false;
   path=Path.GetFullPath(path);
   string extension=Path.GetExtension(path).ToLowerInvariant();
   bool pdf=extension==".pdf";
   if(!pdf&&extension!=".xml"&&extension!=".zpl"&&extension!=".prn")
    throw new NotSupportedException(Loc.T("Nepodporovaný typ súboru. Otvorte projekt XML, ZPL/PRN alebo PDF."));
   if(!pdf&&FindOpenProject(path,includeSource:true) is { } existing){
    if(!ActivateProject(existing))return false;
    FinishWelcome();
    return true;
   }
   if(extension==".xml"){
    var settings=Engine.Load(path);
    if(Array.IndexOf(Dpis,settings.Dpi)<0)throw new NotSupportedException(Loc.T("Nepodporované DPI v súbore."));
    if(!OpenProjectDocument(settings,path,null,false))return false;
    DocumentOpened();
    return true;
   }

   LabelSettings project;
   if(pdf)project=ShowPdf(path,owner);
   else{
    // Keep the source stable while the preview offers a byte-for-byte copy.
    using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    string source=ZplImport.ReadFile(path);
    project=ZplImport.Project(source)??ShowZpl(path,source,owner);
   }
   if(project==null)return false;
   if(Array.IndexOf(Dpis,project.Dpi)<0)
    throw new NotSupportedException(Loc.T("Nepodporované DPI projektu v ZPL."));
   string name=Path.GetFileNameWithoutExtension(path),title=name;
   if(pdf){
    for(int number=2;openProjects.Exists(tab=>tab.Path==null&&tab.Title==title);number++)title=name+" "+number;
   }
   if(!OpenProjectDocument(project,null,title,true,path))return false;
   workspace?.Remember(path);
   status.Text=Loc.T(pdf?"Výrez PDF bol otvorený ako etiketa so zamknutou grafikou.":
    "ZPL/PRN bol otvorený ako editovateľná etiketa. Uložiť vytvorí nový súbor .ean.xml.");
   return true;
  }

  LabelSettings ShowZpl(string path,string source,Form owner) {
   using var dialog=FeatureForm("Import ZPL/PRN",1040,680);
   dialog.Text+=" — "+Path.GetFileName(path);
   dialog.MinimizeBox=false;
   dialog.MinimumSize=new Size(650,460);
   var area=Screen.FromControl(owner).WorkingArea;
   dialog.Size=new Size(Math.Min(dialog.Width,area.Width),Math.Min(dialog.Height,area.Height));

   var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),RowCount=4,ColumnCount=1};
   root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   root.RowStyles.Add(new RowStyle(SizeType.Absolute,Font.Height*4+10));
   root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   dialog.Controls.Add(root);

   string dpiName=Loc.T("DPI pôvodnej tlačiarne");
   string dpiHint=Loc.T("DPI sa zo ZPL spravidla nedá určiť. Zvoľte hodnotu pôvodnej tlačiarne.");
   var resolution=new ModernComboBox{
    Name="zplImportDpi",AccessibleName=dpiName,AccessibleDescription=dpiHint,
    Width=235,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0,4,0,4)
   };
   resolution.Items.AddRange(new object[]{"203 DPI",Loc.T("203,2 DPI (8 bodov/mm)"),"300 DPI",
    Loc.T("304,8 DPI (12 bodov/mm)"),"600 DPI",Loc.T("609,6 DPI (24 bodov/mm)")});
   resolution.SelectedIndex=Math.Max(0,dpi.SelectedIndex);
   var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink};
   toolbar.Controls.Add(new Label{Text=dpiName,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,0,8,0)});
   toolbar.Controls.Add(resolution);
   using var dpiTip=new UiToolTip();
   dpiTip.SetToolTip(resolution,dpiHint);
   root.Controls.Add(toolbar,0,0);

   var tabs=new ModernTabs{Dock=DockStyle.Fill,SingleTabStop=true};
   var comparison=tabs.AddPage(Loc.T("Náhľad"));
   comparison.AutoScroll=false;
   string sourceName=Loc.T("Zdrojový ZPL");
   var raw=tabs.AddPage(sourceName);
   raw.AutoScroll=false;
   raw.Controls.Add(new TextBox{
    Name="zplImportSource",AccessibleName=sourceName,Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,
    ScrollBars=ScrollBars.Both,WordWrap=false,Text=source
   });
   root.Controls.Add(tabs,0,1);

   var pair=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};
   pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   pair.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   pair.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   comparison.Controls.Add(pair);
   string originalName=Loc.T("Pôvodný náhľad"),convertedName=Loc.T("Náhľad projektu");
   var original=new PictureBox{Name="zplImportOriginal",AccessibleName=originalName,SizeMode=PictureBoxSizeMode.Zoom};
   var converted=new PictureBox{Name="zplImportConverted",AccessibleName=convertedName,SizeMode=PictureBoxSizeMode.Zoom};
   var originalPanel=new Panel{Dock=DockStyle.Fill};
   var convertedPanel=new Panel{Dock=DockStyle.Fill};
   pair.Controls.Add(new Label{Text=originalName,Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleCenter},0,0);
   pair.Controls.Add(new Label{Text=convertedName,Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleCenter},1,0);
   originalPanel.Controls.Add(original);
   convertedPanel.Controls.Add(converted);
   pair.Controls.Add(originalPanel,0,1);
   pair.Controls.Add(convertedPanel,1,1);
   void SizePreviews(object sender,EventArgs args) {
    int width=Math.Min(originalPanel.ClientSize.Width,convertedPanel.ClientSize.Width);
    int height=Math.Min(originalPanel.ClientSize.Height,convertedPanel.ClientSize.Height);
    original.SetBounds((originalPanel.ClientSize.Width-width)/2,0,width,height);
    converted.SetBounds((convertedPanel.ClientSize.Width-width)/2,0,width,height);
   }
   originalPanel.ClientSizeChanged+=SizePreviews;
   convertedPanel.ClientSizeChanged+=SizePreviews;

   var info=new TextBox{
    Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,
    Margin=new Padding(3,6,3,4),AccessibleName=Loc.T("Text hlásenia")
   };
   root.Controls.Add(info,0,2);

   ZplConversion conversion=null;
   Bitmap convertedBitmap=null,fallback=null;
   string previewDetails="";
   void Report(string message,bool warning) {
    info.Text=string.IsNullOrEmpty(message)?previewDetails:message+Environment.NewLine+previewDetails;
    info.Select(0,0);
    info.ForeColor=warning&&!StudioTheme.HighContrast?(dark?Color.LightSalmon:Color.Firebrick):dialog.ForeColor;
   }
   void ReleasePreviews() {
    original.Image=converted.Image=null;
    conversion?.Dispose();
    conversion=null;
    convertedBitmap?.Dispose();
    convertedBitmap=null;
    fallback?.Dispose();
    fallback=null;
   }
   string name=Path.GetFileNameWithoutExtension(path),extension=Path.GetExtension(path);
   void SaveNewFile(string filter,string defaultExtension,string fileName,Action<string> save,string confirmation) {
    try{
     using var picker=new SaveFileDialog{
      Filter=filter,DefaultExt=defaultExtension,SupportMultiDottedExtensions=true,FileName=fileName,OverwritePrompt=false
     };
     if(showExportSave(picker,dialog)!=DialogResult.OK)return;
     if(defaultExtension=="ean.xml"&&!picker.FileName.EndsWith(".ean.xml",StringComparison.OrdinalIgnoreCase))
      throw new IOException(Loc.T("Uložte projekt s príponou .ean.xml."));
     if(File.Exists(picker.FileName))throw new IOException(Loc.T("Vyberte nový názov súboru."));
     Atomic(picker.FileName,save,overwrite:false);
     Report(Loc.T(confirmation),conversion==null);
    }catch(Exception ex){Report(ex.Message,true);}
   }
   var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink};
   var edit=Btn(Loc.T("Otvoriť v editore"),()=>dialog.DialogResult=DialogResult.OK,HeaderIcon.Open);
   edit.Name="zplImportOpen";
   var saveProject=Btn(Loc.T("Uložiť nový projekt…"),()=>SaveNewFile(
    Loc.T("Nastavenie etikety (*.ean.xml)|*.ean.xml"),"ean.xml",name+".ean.xml",
    file=>Engine.Save(file,conversion.Project),"Projekt bol uložený."));
   saveProject.Name="zplImportSaveProject";
   var saveTemplate=Btn(Loc.T("Uložiť ako šablónu"),()=>{
    if(SaveLibraryTemplate(dialog,null,conversion.Project))Report(Loc.T("Šablóna bola uložená."),false);
   });
   saveTemplate.Name="zplImportSaveTemplate";
   string extensionPattern="*"+extension;
   var copySource=Btn(Loc.T("Uložiť kópiu zdroja…"),()=>SaveNewFile(
    extension[1..].ToUpperInvariant()+" ("+extensionPattern+")|"+extensionPattern,extension[1..],
    name+"-copy"+extension,file=>File.Copy(path,file),"Kópia zdroja bola uložená."));
   copySource.Name="zplImportCopySource";
   var close=Btn(Loc.T("Zavrieť"),()=>dialog.DialogResult=DialogResult.Cancel);
   close.Name="zplImportClose";
   actions.Controls.AddRange(new Control[]{edit,saveProject,saveTemplate,copySource,close});
   root.Controls.Add(actions,0,3);
   dialog.CancelButton=close;
   ApplyColors(dialog);
   originalPanel.BackColor=convertedPanel.BackColor=original.BackColor=converted.BackColor=StudioTheme.Bg(dark);
   edit.Enabled=saveProject.Enabled=saveTemplate.Enabled=false;

   double widthMm=N("Width"),heightMm=N("Height");
   void RefreshConversion() {
    dialog.UseWaitCursor=true;
    try{
     ReleasePreviews();
     double sourceDpi=Dpis[resolution.SelectedIndex];
     try{
      conversion=ZplImport.ConvertToProject(source,sourceDpi,widthMm,heightMm);
      conversion.Project.DarkMode=dark;
      convertedBitmap=Engine.Render(conversion.Project);
      original.Image=conversion.Original;
      converted.Image=convertedBitmap;
      previewDetails=conversion.Note;
     }catch(Exception ex){
      ReleasePreviews();
      previewDetails=Loc.T("Tento súbor sa nepodarilo previesť na editovateľný projekt.")+Environment.NewLine+ex.Message;
      try{
       fallback=ZplImport.Render(source,sourceDpi,widthMm,heightMm,out string note);
       original.Image=fallback;
       previewDetails+=Environment.NewLine+note;
      }catch(Exception){/* The raw-source tab and copy action remain available. */}
     }
     previewDetails+=Environment.NewLine+dpiHint;
     edit.Enabled=saveProject.Enabled=conversion!=null;
     saveTemplate.Enabled=conversion!=null&&workspace!=null;
     Report(null,conversion==null);
    }finally{dialog.UseWaitCursor=false;}
   }
   resolution.SelectedIndexChanged+=delegate{RefreshConversion();};
   dialog.Shown+=delegate{SizePreviews(null,EventArgs.Empty);RefreshConversion();resolution.Select();};
   try{return dialog.ShowDialog(owner)==DialogResult.OK?conversion?.Project:null;}
   finally{ReleasePreviews();}
  }
 }
}
