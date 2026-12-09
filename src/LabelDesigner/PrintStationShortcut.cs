using System;
using System.IO;
using System.Runtime.InteropServices;

namespace EanEtikety {
 internal static class PrintStationShortcut {
  internal const string Argument="--print-station";

  internal static void Save(string path,string executable){
   if(!Path.IsPathFullyQualified(path)||!string.Equals(Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase)||
      Path.GetFileName(path).IndexOfAny(Path.GetInvalidFileNameChars())>=0)
    throw new ArgumentException(Loc.T("Vyberte súbor skratky Windows (.lnk)."),nameof(path));
   if(!Path.IsPathFullyQualified(executable)||!string.Equals(Path.GetExtension(executable),".exe",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException(Loc.T("Spustiteľný súbor aplikácie sa nepodarilo nájsť."),nameof(executable));
   if(!File.Exists(executable))throw new FileNotFoundException(Loc.T("Spustiteľný súbor aplikácie sa nepodarilo nájsť."),executable);

   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   dynamic shortcut=null;
   try{
    shortcut=shell.CreateShortcut(path);
    shortcut.TargetPath=executable;
    shortcut.WorkingDirectory=Path.GetDirectoryName(executable);
    shortcut.Arguments=Argument;
    shortcut.Save();
   }finally{
    if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
    Marshal.FinalReleaseComObject(shell);
   }
  }
 }
}
