using System;using System.IO;using System.Collections.Generic;using System.Drawing.Printing;using System.Windows.Forms;
namespace EanEtikety {
public class PrinterProfile {
 public string Printer,Paper,Name;public int Width,Height;public bool Landscape,IgnoreDriverMargins;public double X,Y,ScaleX=1,ScaleY=1;
 public bool ZebraZpl;public double ZplDpi=300;public decimal? Darkness;
 public string DisplayName {get{return string.IsNullOrWhiteSpace(Name)?(Paper??"")+" ("+(Width*.254).ToString("0.##")+" × "+(Height*.254).ToString("0.##")+" mm)":Name;}}
 public PrinterProfile Copy(){return (PrinterProfile)MemberwiseClone();}
 public override string ToString(){return DisplayName;}
}
public class PrinterProfileStore {
 readonly string path;public List<PrinterProfile> Profiles=new List<PrinterProfile>();
 public PrinterProfileStore(string file){path=Path.GetFullPath(file);using(Lock())Profiles=Read();}
 IDisposable Lock(){return WorkspaceBackup.LockDirectory(Path.GetDirectoryName(path));}
 List<PrinterProfile> Read(){return File.Exists(path)?ProjectXml.Decode<List<PrinterProfile>>(File.ReadAllText(path)):new List<PrinterProfile>();}
 public List<PrinterProfile> ForPrinter(string name){return Profiles.FindAll(p=>string.Equals(p.Printer,name,StringComparison.OrdinalIgnoreCase));}
 public PrinterProfile Find(string name){return Profiles.FindLast(p=>string.Equals(p.Printer,name,StringComparison.OrdinalIgnoreCase));}
 public PrinterProfile Find(string printer,string name){return Profiles.Find(p=>string.Equals(p.Printer,printer,StringComparison.OrdinalIgnoreCase)&&string.Equals(p.DisplayName,name,StringComparison.OrdinalIgnoreCase));}
 internal PrinterProfile FindRuleMedia(BatchTemplateRule rule){
  var profile=Find(rule.Printer,rule.MediaProfile)??throw new InvalidDataException(
   string.Format(Loc.T("Profil média „{0}“ na tlačiarni „{1}“ chýba."),rule.MediaProfile,rule.Printer));
  return ValidatedCopy(profile);
 }
 internal static PrinterProfile ValidatedCopy(PrinterProfile value){
  if(value==null||string.IsNullOrWhiteSpace(value.Printer)||value.Width<1||value.Height<1||value.Width>20000||value.Height>20000)
   throw new ArgumentException(Loc.T("Neplatný profil média."));
  new PrintCalibration{X=value.X,Y=value.Y,ScaleX=value.ScaleX,ScaleY=value.ScaleY}.Validate();
  new ZebraSettings{Enabled=value.ZebraZpl,Dpi=value.ZplDpi,Darkness=value.Darkness}.Validate();
  var copy=value.Copy();copy.Name=copy.DisplayName.Trim();
  if(copy.Name.Length>120)throw new ArgumentException(Loc.T("Neplatný profil média."));
  return copy;
 }
 public void Save(PrinterProfile value){var copy=ValidatedCopy(value);using(Lock()){var next=Read();next.RemoveAll(p=>string.Equals(p.Printer,copy.Printer,StringComparison.OrdinalIgnoreCase)&&string.Equals(p.DisplayName,copy.Name,StringComparison.OrdinalIgnoreCase));next.Add(copy);ProjectXml.Save(path,next);Profiles=next;}}
 public void Delete(string printer,string name){using(Lock()){var next=Read();next.RemoveAll(p=>string.Equals(p.Printer,printer,StringComparison.OrdinalIgnoreCase)&&string.Equals(p.DisplayName,name,StringComparison.OrdinalIgnoreCase));ProjectXml.Save(path,next);Profiles=next;}}
}
public partial class PrintPanel {
 bool routedMedia;
 PrinterProfile routedProfile;
 internal void UseRoutedMedia(PrinterProfile profile){routedMedia=true;routedProfile=profile?.Copy();initialPrinterName=profile?.Printer;}
 static PaperSize DocumentPaper(double width,double height,bool landscape)=>new(Loc.T("Rozmery dokumentu"),
  (int)Math.Round((landscape?height:width)/.254),(int)Math.Round((landscape?width:height)/.254));
 PrinterProfileStore profiles;PrinterProfile requestedProfile;readonly ModernComboBox mediaProfiles=new ModernComboBox();readonly TextBox profileName=new TextBox();readonly CheckBox ignoreDriverMargins=new CheckBox();readonly NumericUpDown offsetX=new ClickWheelNumericUpDown(),offsetY=new ClickWheelNumericUpDown(),scaleX=new ClickWheelNumericUpDown(),scaleY=new ClickWheelNumericUpDown();ModernButton calibrationLaunch,saveMediaProfile,deleteMediaProfile;
 readonly Label mediaProfileLabel=new Label{AutoSize=true};
 TableLayoutPanel profileEditor;
 public void LoadProfiles(string path){
  try{profiles=new PrinterProfileStore(path);}
  catch(Exception ex){info.Text=Loc.T("Profil tlačiarne sa nepodarilo načítať")+": "+ex.Message;}
  UpdateMediaProfileVisibility();
 }
 void ProfileSelector(TableLayoutPanel fields){
  mediaProfileLabel.Text=Loc.T("Profil média");Add(fields,mediaProfileLabel);
  mediaProfiles.DropDownStyle=ComboBoxStyle.DropDownList;mediaProfiles.AccessibleName=mediaProfileLabel.Text;Add(fields,mediaProfiles);
  mediaProfiles.SelectedIndexChanged+=delegate{
   UpdateMediaProfileVisibility();
   if(updating||sending||mediaProfiles.SelectedItem is not PrinterProfile profile)return;
   InvalidatePreviewCache();requestedProfile=profile.Copy();if(routedMedia)routedProfile=profile.Copy();
   selectedPage=null;selectedPrinter=null;StartRequest(false,false);
  };
 }
 void RefreshProfiles(string printer,string name){
  mediaProfiles.Items.Clear();
  if(profiles!=null)foreach(var profile in profiles.ForPrinter(printer)){
   mediaProfiles.Items.Add(profile);
   if(string.Equals(profile.DisplayName,name,StringComparison.OrdinalIgnoreCase))mediaProfiles.SelectedItem=profile;
  }
  UpdateMediaProfileVisibility();
 }
 void UpdateMediaProfileVisibility(){
  mediaProfileLabel.Visible=mediaProfiles.Visible=mediaProfiles.Items.Count>0&&!calibrationTargetMode;
  profileEditor.Visible=profiles!=null&&!actualSizeSheet&&!calibrationTargetMode;
  deleteMediaProfile.Visible=mediaProfiles.SelectedItem is PrinterProfile;
 }
 void SaveMediaProfile(){if(calibrationTargetMode)return;try{if(profiles==null||selectedPrinter==null||selectedPage==null||busy||sending)throw new InvalidOperationException(Loc.T("Vybraná tlačiareň nie je dostupná."));var profile=CurrentMediaProfile();profiles.Save(profile);updating=true;try{RefreshProfiles(profile.Printer,profile.DisplayName);profileName.Text=profile.DisplayName;}finally{updating=false;}info.Text=Loc.T("Profil tlačiarne uložený");}catch(Exception ex){info.Text=ex.Message;}}
 void UseDocumentPaper(){if(selectedPage==null||busy||sending||calibrationTargetMode)return;double width=outputPlan==null?(snapshot.UsePaper||snapshot.Sheet?snapshot.PageWidth:snapshot.Width):outputPlan.Width,height=outputPlan==null?(snapshot.UsePaper||snapshot.Sheet?snapshot.PageHeight:snapshot.Height):outputPlan.Height;var size=DocumentPaper(width,height,selectedPage.Landscape);updating=true;try{papers.Items.Add(size);papers.SelectedItem=size;selectedPage.PaperSize=size;}finally{updating=false;}Schedule();}
 void ProfileControls(TableLayoutPanel extra,TableLayoutPanel media,TableLayoutPanel zebra){
  ZebraControls(zebra);
  foreach(var number in new[]{offsetX,offsetY}){number.Minimum=-100;number.Maximum=100;number.DecimalPlaces=2;number.Increment=.1m;number.ValueChanged+=delegate{if(!updating)Schedule();};}
  var offset=ManagementLayout.PairedFields(1);Add(extra,offset);
  ManagementLayout.AddPairedField(offset,0,0,"Korekcia X (mm)",offsetX);ManagementLayout.AddPairedField(offset,0,1,"Korekcia Y (mm)",offsetY);
  Explain(extra,"Posun X/Y v milimetroch: kladná hodnota posúva výtlačok doprava/nadol, záporná doľava/nahor. Rozmery etikety sa nemenia.",offsetX,offsetY);
  foreach(var number in new[]{scaleX,scaleY}){number.Minimum=80;number.Maximum=120;number.DecimalPlaces=2;number.Increment=.1m;number.Value=100;number.ValueChanged+=delegate{if(!updating)Schedule();};}
  var scale=ManagementLayout.PairedFields(1);Add(extra,scale);
  ManagementLayout.AddPairedField(scale,0,0,"Mierka X (%)",scaleX);ManagementLayout.AddPairedField(scale,0,1,"Mierka Y (%)",scaleY);
  Explain(extra,"Mierka X/Y: 100 % zachová rozmery; vyššia hodnota zväčší výtlačok v danom smere. Rozsah je 80–120 %. Upravujte podľa nameranej odchýlky tlače.",scaleX,scaleY);
  ignoreDriverMargins.Text=Loc.T("Ignorovať tlačiteľnú oblasť ovládača");ignoreDriverMargins.AutoSize=true;ignoreDriverMargins.MaximumSize=new System.Drawing.Size(270,0);ignoreDriverMargins.CheckedChanged+=delegate{if(!updating)Schedule();};Add(media,ignoreDriverMargins);Explain(media,"Použije rozmery dokumentu bez dodatočného orezania podľa hlásenia ovládača. Fyzické okraje tlačiarne tým nezmeníte; časť výtlačku môže chýbať.",ignoreDriverMargins);
  Add(media,Button(Loc.T("Použiť rozmery dokumentu"),UseDocumentPaper));
  profileEditor=PrintSettingsStack(Padding.Empty);Add(media,profileEditor);
  Add(profileEditor,new Label{Text=Loc.T("Názov profilu média"),AutoSize=true});profileName.MaxLength=120;profileName.AccessibleName=Loc.T("Názov profilu média");Add(profileEditor,profileName);
  saveMediaProfile=Button(Loc.T("Uložiť profil tlačiarne"),SaveMediaProfile);
  Add(profileEditor,saveMediaProfile);
  deleteMediaProfile=Button(Loc.T("Odstrániť profil média"),delegate{var profile=mediaProfiles.SelectedItem as PrinterProfile;if(profile==null||profiles==null||busy||sending)return;if(UiMessageBox.Show(this,Loc.T("Odstrániť profil média?")+"\r\n"+profile.DisplayName,Loc.T("Profil média"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;try{profiles.Delete(profile.Printer,profile.DisplayName);updating=true;try{RefreshProfiles(profile.Printer,null);profileName.Clear();}finally{updating=false;}}catch(Exception ex){info.Text=ex.Message;}});
  Add(profileEditor,deleteMediaProfile);UpdateMediaProfileVisibility();
  Add(extra,new Label{Text=Loc.T("Ak je výtlačok posunutý doprava alebo nadol, zadajte nameraný posun so záporným znamienkom. Mierku upravujte len podľa nameraného výtlačku. Automatické prispôsobenie vypnite vo vlastnostiach tlačiarne pred otvorením sprievodcu."),AutoSize=true,MaximumSize=new System.Drawing.Size(270,0)});
  calibrationLaunch=Button(Loc.T("Sprievodca kalibráciou…"),ShowCalibration);Add(extra,calibrationLaunch);
 }
 Action<Control> calibrationStyle;bool calibrationDark;
}
}
