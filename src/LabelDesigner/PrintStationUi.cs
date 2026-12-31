using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string PrintStationTitle="Tlačové pracovisko";
  string stationStartupError;

  void InitializePrintStationHost(){
   Font=UiFonts.Default;
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   try{
    var profile=StartupStore.Load(startupPath);
    Loc.Language=profile.Language;
    dark=profile.DarkMode;
   }catch(Exception ex){stationStartupError=ex.Message;}
   try{workspace=new WorkspaceStore(startupPath);}
   catch(Exception ex){stationStartupError=ex.Message;}
   Disposed+=delegate{
    workspace?.Dispose();
    timer.Dispose();
    recoveryTimer.Dispose();
    datePreviewTimer.Dispose();
   };
  }

  void ShowPrintStation(){
   using var window=CreatePrintStationWindow();
   window.StartPosition=FormStartPosition.CenterParent;
   window.ShowInTaskbar=false;
   window.ShowDialog(this);
  }

  internal Form CreatePrintStationWindow(){
   var window=FeatureForm(PrintStationTitle,710,470);
   window.Name="printStation";
   window.Icon=Icon;
   window.ShowInTaskbar=true;
   window.StartPosition=FormStartPosition.CenterScreen;
   window.MinimumSize=new Size(460,360);
   var root=Rows();
   window.Controls.Add(root);
   var heading=Description(Loc.T("Pripnuté šablóny"));
   heading.Font=UiFonts.Get(14,FontStyle.Bold);
   ManagementLayout.AddRow(root,heading);
   var templates=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true,
    Name="printStationTemplates",AccessibleName=heading.Text};
   ManagementLayout.AddRow(root,templates,SizeType.Percent);
   var status=Description("");
   status.Name="printStationStatus";
   status.LiveSetting=AutomationLiveSetting.Polite;
   ManagementLayout.AddRow(root,status);
   void WrapStatus()=>status.MaximumSize=new Size(Math.Max(1,window.ClientSize.Width-root.Padding.Horizontal-6),0);
   window.ClientSizeChanged+=delegate{WrapStatus();};
   WrapStatus();
   Button launch=null;
   launch=Btn(Loc.T("Vyplniť a tlačiť…"),delegate{
    if(templates.SelectedItem is not PrintStationPin pin)return;
    try{
     if(!RunWork(window,"load-print-station-template","Načítavam šablóny…",()=>LoadPrintStationJob(pin),out var job))return;
     ShowSelection();
     RunQuickPrint(window,job.Template,null,stationMedia:job.Media);
    }catch(Exception ex){
     LoadPins();
     status.Text=ex.Message;
    }
   },HeaderIcon.Print);
   launch.Name="openPrintStationJob";
   var reload=Btn(Loc.T("Obnoviť"),LoadPins);
   reload.Name="reloadPrintStation";
   var close=Btn(Loc.T("Zavrieť"),window.Close);
   close.DialogResult=DialogResult.Cancel;
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(launch);actions.AddAction(reload);actions.AddAction(close);
   ManagementLayout.AddRow(root,actions);
   window.AcceptButton=launch;window.CancelButton=close;
   templates.SelectedIndexChanged+=delegate{ShowSelection();};
   templates.MouseDoubleClick+=delegate(object sender,MouseEventArgs args){
    if(templates.IndexFromPoint(args.Location)>=0)launch.PerformClick();
   };
   window.Shown+=delegate{if(launch.Enabled)templates.Focus();else reload.Focus();};
   ApplyColors(window);
   LoadPins();
   return window;

   void ShowSelection(){
    var selected=templates.SelectedItem as PrintStationPin;
    launch.Enabled=selected!=null;
    status.Text=selected==null?Loc.T("Pripnite šablóny v nastavení tlačového pracoviska v editore."):
     selected.Printer+" · "+selected.PaperCaption;
   }
   void LoadPins(){
    var old=(templates.SelectedItem as PrintStationPin)?.Template;
    templates.Items.Clear();
    ShowSelection();
    try{
     if(workspace==null)throw new IOException(Loc.T("Pracovné úložisko nie je dostupné."));
     var pins=PrintStationSettings.Load(workspace.DirectoryPath);
     templates.Items.AddRange(pins.ToArray());
     if(pins.Count>0)templates.SelectedIndex=Math.Max(0,pins.FindIndex(pin=>SameStationName(pin.Template,old)));
     else if(stationStartupError!=null)status.Text+=Environment.NewLine+stationStartupError;
    }catch(Exception ex){status.Text=ex.Message;}
   }
  }

  (LabelSettings Template,PrinterProfile Media) LoadPrintStationJob(PrintStationPin pin){
   using var lease=WorkspaceBackup.LockDirectory(workspace.DirectoryPath);
   var current=PrintStationSettings.Load(workspace.DirectoryPath).Find(value=>SameStationName(value.Template,pin.Template));
   if(current==null||!SameStationName(current.Printer,pin.Printer)||current.UseDevice!=pin.UseDevice||!SameStationName(current.MediaProfile,pin.MediaProfile))
    throw new IOException(Loc.T("Pripnutie šablóny sa zmenilo. Vyberte ju znova."));
   if(current.UseDevice){
    var device=PrintDevicePreference.Read(Path.Combine(workspace.DirectoryPath,"print-settings.xml"))
     .FindLast(value=>value.Matches(current.Printer));
    if(device==null)throw new InvalidDataException(Loc.T("Nastavenia pripnutej tlačiarne chýbajú.")+" "+current.Printer);
    return (ResolveSharedCatalog(LoadLibraryTemplate(current.Template)),device.ForStation());
   }
   var profile=new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Find(current.Printer,current.MediaProfile);
   if(profile==null)throw new InvalidDataException(string.Format(
    Loc.T("Profil média „{0}“ na tlačiarni „{1}“ chýba."),current.MediaProfile,current.Printer));
   var template=LoadLibraryTemplate(current.Template);
   return (ResolveSharedCatalog(template),PrinterProfileStore.ValidatedCopy(profile));
  }
 }
}
