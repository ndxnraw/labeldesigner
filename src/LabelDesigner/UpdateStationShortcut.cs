using System;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public sealed partial class UpdateActivation {
  const string StationExecutableName="ND-LabelDesigner.exe";
  const string StationCapabilityFile="print-station.flag";
  string StationAnchorPath=>Path.Combine(Root,"print-station-anchor.xml");

  internal string StationRedirectTarget(string runningDirectory)=>RedirectTarget(runningDirectory,true);

  static bool SupportsPrintStation(UpdatePackage package)=>
   package.Files.Exists(file=>file.Path==StationCapabilityFile);

  internal string StationShortcutTarget(string executable){
   executable=Path.GetFullPath(executable);
   string directory=Path.GetDirectoryName(executable);
   string prefix=Path.TrimEndingDirectorySeparator(PackagesRoot)+Path.DirectorySeparatorChar;
   if(!directory.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return executable;

   if(!SamePath(Path.GetDirectoryName(directory),PackagesRoot)||
      !string.Equals(Path.GetFileName(executable),StationExecutableName,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException(Loc.T("Spustiteľný súbor aplikácie sa nepodarilo nájsť."));

   UpdateFiles.NoReparse(Root);
   using var lease=new FileStream(Path.Combine(Root,"activation.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
   string existing=ReadStationAnchor();
   if(StationPackageIsVerified(existing))return Path.Combine(existing,StationExecutableName);

   VerifyStationPackage(directory);
   if(File.Exists(StationAnchorPath))UpdateFiles.NoReparse(StationAnchorPath);
   ProjectXml.Save(StationAnchorPath,Path.GetFileName(directory));
   return executable;
  }

  string ReadStationAnchor(){
   if(!File.Exists(StationAnchorPath))return null;
   try{
    UpdateFiles.NoReparseParents(Root,StationAnchorPath);
    string id=UpdateFiles.ReadXml<string>(StationAnchorPath,1024);
    return UpdateFiles.Hex(id,64)?Path.Combine(PackagesRoot,id):null;
   }catch(Exception ex) when(InvalidStationAnchor(ex)){return null;}
  }

  void VerifyStationPackage(string directory){
   string id=Path.GetFileName(directory);
   if(!UpdateFiles.Hex(id,64))throw new InvalidDataException("Invalid print station package.");
   UpdateFiles.NoReparseParents(Root,Path.Combine(directory,"package-manifest.xml"));
   var package=Installed(directory);
   if(package.PackageId!=id||!SupportsPrintStation(package))
    throw new InvalidDataException("Invalid print station package identity.");
  }

  bool StationPackageIsVerified(string directory){
   if(directory==null)return false;
   try{
    VerifyStationPackage(directory);
    return true;
   }catch(Exception ex) when(InvalidStationAnchor(ex)){return false;}
  }

  static bool InvalidStationAnchor(Exception error)=>
   error is IOException or UnauthorizedAccessException or InvalidDataException or XmlException ||
   error is InvalidOperationException{InnerException:XmlException or InvalidDataException or FormatException or OverflowException};
 }
}
