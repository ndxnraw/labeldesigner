using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace EanEtikety {
 public partial class MainForm {
  const string PrintStationSetupTitle="Nastavenie tlačového pracoviska…";

  sealed record PrintStationMediaChoice(PrinterProfile Profile) {
   public override string ToString()=>Profile.Printer+" · "+Profile.DisplayName;
  }

  sealed record PrintStationPinRow(PrintStationPin Pin) {
   public override string ToString()=>Pin.Template+" · "+Pin.Printer+" · "+Pin.PaperCaption;
  }

  void ConfigurePrintStation(){
   if(workspace==null)return;
   try{ShowPrintStationSetup();}
   catch(Exception ex){Error(ex);}
  }

  void ShowPrintStationSetup(){
   string directory=workspace.DirectoryPath;
   var original=PrintStationSettings.Load(directory);
   var draft=new List<PrintStationPin>(original);
   var templates=Directory.GetFiles(workspace.TemplatesPath,"*.ean.xml")
    .Select(path=>Path.GetFileName(path)[..^8]).Where(BatchTemplateRule.ValidTemplateName)
    .OrderBy(name=>name,StringComparer.CurrentCultureIgnoreCase).ToArray();
   var devices=PrintDevicePreference.Read(Path.Combine(directory,"print-settings.xml"));
   var profiles=devices.Select(device=>device.ForStation()).Concat(ReadLayoutVariantProfiles())
    .Select(profile=>new PrintStationMediaChoice(profile))
    .OrderBy(item=>item.ToString(),StringComparer.CurrentCultureIgnoreCase).ToArray();
   using var window=FeatureForm(PrintStationSetupTitle,700,460);
   window.Name="printStationSetup";
   window.MinimumSize=new Size(500,400);
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(14)};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   for(int row=0;row<4;row++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   window.Controls.Add(layout);

   var pins=new ListBox{
    Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false,Name="printStationSetupPins",
    AccessibleName=Loc.T("Pripnuté šablóny"),TabIndex=0
   };
   layout.Controls.Add(ManagementLayout.Description(pins.AccessibleName),0,0);
   layout.Controls.Add(pins,0,1);
   var fields=Stack();
   fields.Name="stationSetupPickers";
   fields.TabIndex=1;
   var templatePicker=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="printStationSetupTemplate",
    AccessibleName=Loc.T("Šablóna")};
   templatePicker.Items.AddRange(templates);
   var profilePicker=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="printStationSetupProfile",
    AccessibleName=Loc.T("Tlačiareň")};
   profilePicker.Items.AddRange(profiles);
   StackField(fields,templatePicker.AccessibleName,templatePicker);
   StackField(fields,profilePicker.AccessibleName,profilePicker);
   layout.Controls.Add(fields,0,2);

   var pinActions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,TabIndex=2};
   layout.Controls.Add(pinActions,0,3);
   var feedback=ManagementLayout.Description("");
   feedback.Name="printStationSetupFeedback";
   feedback.LiveSetting=AutomationLiveSetting.Polite;
   layout.Controls.Add(feedback,0,4);
   void WrapFeedback()=>feedback.MaximumSize=new Size(Math.Max(1,window.ClientSize.Width-layout.Padding.Horizontal-6),0);
   window.ClientSizeChanged+=delegate{WrapFeedback();};
   WrapFeedback();
   var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,TabIndex=3};
   layout.Controls.Add(actions,0,5);

   string instructions=templates.Length==0?Loc.T("Najprv uložte šablónu do knižnice."):
    profiles.Length==0?Loc.T("Najprv vyberte tlačiareň v náhľade tlače."):
    Loc.T("Vyberte šablónu a tlačiareň. Priradenie zmeníte opätovným pripnutím.");
   void RefreshPins(int index){
    pins.BeginUpdate();
    try{
     pins.Items.Clear();
     foreach(var value in draft)pins.Items.Add(new PrintStationPinRow(value));
     pins.SelectedIndex=index;
    }finally{pins.EndUpdate();}
   }
   var pin=Btn(Loc.T("Pripnúť šablónu"),delegate{
    if(templatePicker.SelectedItem is not string template||
       profilePicker.SelectedItem is not PrintStationMediaChoice choice)return;
    var entry=new PrintStationPin{
     Template=template,Printer=choice.Profile.Printer,UseDevice=choice.Profile.Device!=null,
     MediaProfile=choice.Profile.Device==null?choice.Profile.DisplayName:null
    };
    int index=draft.FindIndex(value=>SameStationName(value.Template,template));
    if(index<0){index=draft.Count;draft.Add(entry);}
    else draft[index]=entry;
    RefreshPins(index);
    feedback.Text=instructions;
   });
   pin.Name="pinStationTemplate";
   var unpin=Btn(Loc.T("Odopnúť šablónu"),delegate{
    int index=pins.SelectedIndex;
    if(index<0)return;
    draft.RemoveAt(index);
    RefreshPins(Math.Min(index,draft.Count-1));
    feedback.Text=instructions;
   });
   unpin.Name="unpinStationTemplate";
   pinActions.Controls.AddRange(new Control[]{pin,unpin});
   void UpdateChoices(){
    pin.Enabled=templatePicker.SelectedIndex>=0&&profilePicker.SelectedIndex>=0;
    unpin.Enabled=pins.SelectedIndex>=0;
   }
   templatePicker.SelectedIndexChanged+=delegate{UpdateChoices();};
   profilePicker.SelectedIndexChanged+=delegate{UpdateChoices();};
   pins.SelectedIndexChanged+=delegate{
    if(pins.SelectedItem is PrintStationPinRow row){
     templatePicker.SelectedIndex=Array.FindIndex(templates,name=>SameStationName(name,row.Pin.Template));
     profilePicker.SelectedIndex=Array.FindIndex(profiles,choice=>
      SameStationName(choice.Profile.Printer,row.Pin.Printer)&&
      (row.Pin.UseDevice?choice.Profile.Device!=null:choice.Profile.Device==null&&SameStationName(choice.Profile.DisplayName,row.Pin.MediaProfile)));
    }
    UpdateChoices();
   };

   var shortcut=Btn(Loc.T("Vytvoriť skratku…"),delegate{
    try{
     using var save=new SaveFileDialog{
      Title=Loc.T("Vytvoriť skratku…"),Filter=Loc.T("Skratka Windows (*.lnk)")+"|*.lnk",DefaultExt="lnk",
      FileName=Loc.T("Tlačové pracovisko")+".lnk",AddExtension=true,
      InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
     };
     if(save.ShowDialog(window)!=DialogResult.OK)return;
     string executable=UpdateActivation.Default().StationShortcutTarget(Application.ExecutablePath);
     PrintStationShortcut.Save(save.FileName,executable);
     feedback.Text=Loc.T("Skratka tlačového pracoviska bola vytvorená.");
    }catch(Exception ex){feedback.Text=ex.Message;}
   });
   shortcut.Name="createStationShortcut";
   var apply=Btn(Loc.T("Použiť"),delegate{
    try{
     if(!SameStationPins(original,draft)){
      using var lease=WorkspaceBackup.LockDirectory(directory);
      if(!SameStationPins(original,PrintStationSettings.Load(directory))){
       feedback.Text=Loc.T("Nastavenia tlačového pracoviska sa zmenili v inom okne. Zatvorte a znova otvorte nastavenia.");
       return;
      }
      PrintStationSettings.Save(directory,draft);
     }
     window.DialogResult=DialogResult.OK;
    }catch(Exception ex){feedback.Text=ex.Message;}
   });
   apply.Name="saveStationSetup";
   var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
   cancel.Name="cancelStationSetup";
   cancel.DialogResult=DialogResult.Cancel;
   actions.Controls.AddRange(new Control[]{apply,shortcut,cancel});
   window.AcceptButton=apply;
   window.CancelButton=cancel;
   if(templates.Length>0)templatePicker.SelectedIndex=0;
   if(profiles.Length>0)profilePicker.SelectedIndex=0;
   RefreshPins(original.Count>0?0:-1);
   UpdateChoices();
   feedback.Text=instructions;
   ApplyColors(window);
   window.ShowDialog(this);
  }

  static bool SameStationName(string first,string second)=>string.Equals(first,second,StringComparison.OrdinalIgnoreCase);

  static bool SameStationPins(IReadOnlyList<PrintStationPin> first,IReadOnlyList<PrintStationPin> second)=>
   first.Count==second.Count&&first.Zip(second).All(pair=>
    pair.First.Template==pair.Second.Template&&pair.First.Printer==pair.Second.Printer&&pair.First.UseDevice==pair.Second.UseDevice&&pair.First.MediaProfile==pair.Second.MediaProfile);
 }
}
