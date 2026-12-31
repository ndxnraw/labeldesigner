using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace EanEtikety {
 public sealed class PrintStationPin {
  public string Template,Printer,MediaProfile;
  public bool UseDevice;
  internal string PaperCaption=>UseDevice?Loc.T("Rozmery dokumentu"):MediaProfile;

  public override string ToString()=>Template;
 }

 internal static class PrintStationSettings {
  const string FileName="print-station.xml";

  internal static List<PrintStationPin> Load(string workspaceDirectory){
   using var lease=WorkspaceBackup.LockDirectory(workspaceDirectory);
   string path=Path.Combine(workspaceDirectory,FileName);
   if(!File.Exists(path))return new();
   UpdateFiles.NoReparseParents(workspaceDirectory,path);
   var pins=ProjectXml.Decode<List<PrintStationPin>>(File.ReadAllText(path));
   Validate(pins);
   return pins;
  }

  internal static void Save(string workspaceDirectory,IEnumerable<PrintStationPin> pins){
   var snapshot=pins?.ToList();
   Validate(snapshot);
   using var lease=WorkspaceBackup.LockDirectory(workspaceDirectory);
   string path=Path.Combine(workspaceDirectory,FileName);
   UpdateFiles.NoReparseParents(workspaceDirectory,path);
   ProjectXml.Save(path,snapshot);
  }

  static void Validate(List<PrintStationPin> pins){
   if(pins==null)throw Invalid();
   var templates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var pin in pins){
    if(pin==null||!BatchTemplateRule.ValidTemplateName(pin.Template)||!ValidText(pin.Printer,512)||
       (pin.UseDevice?pin.MediaProfile!=null:!ValidText(pin.MediaProfile,120))||!templates.Add(pin.Template))throw Invalid();
   }
  }

  static bool ValidText(string value,int length){
   if(string.IsNullOrWhiteSpace(value)||value.Length>length||value!=value.Trim())return false;
   try{XmlConvert.VerifyXmlChars(value);return true;}
   catch(XmlException){return false;}
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatné nastavenia tlačového pracoviska."));
 }
}
