using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace EanEtikety {
 internal static class EditorShortcutBindings {
  internal const Keys SearchKey=Keys.Control|Keys.K;
  const string FileName="editor-shortcuts.xml";
  const int MaxFileBytes=65536;

  internal static string Format(Keys key){
   if(key==Keys.None)return "";
   Keys code=key&Keys.KeyCode;
   string main=code switch {
    >=Keys.D0 and <=Keys.D9=>((int)(code-Keys.D0)).ToString(CultureInfo.InvariantCulture),
    >=Keys.NumPad0 and <=Keys.NumPad9=>"Num "+((int)(code-Keys.NumPad0)).ToString(CultureInfo.InvariantCulture),
    Keys.Oemplus or Keys.Add=>"+",
    Keys.OemMinus or Keys.Subtract=>"-",
    Keys.OemOpenBrackets=>"[",
    Keys.OemCloseBrackets=>"]",
    Keys.PageUp=>"Page Up",
    Keys.PageDown=>"Page Down",
    _=>code.ToString()
   };
   return ((key&Keys.Control)!=0?"Ctrl+":"")+((key&Keys.Shift)!=0?"Shift+":"")+main;
  }

  static string ReservedPurpose(Keys key)=>key switch {
   SearchKey=>"Vyhľadať príkaz…",
   Keys.Control|Keys.O=>"Otvoriť",
   Keys.Control|Keys.S=>"Uložiť",
   Keys.Control|Keys.Shift|Keys.S=>"Uložiť ako",
   Keys.Control|Keys.P=>"Tlačiť",
   Keys.Control|Keys.Tab or Keys.Control|Keys.Shift|Keys.Tab=>"prepínanie projektov",
   Keys.Control|Keys.Oemplus or Keys.Control|Keys.Shift|Keys.Oemplus or Keys.Control|Keys.Add or
   Keys.Control|Keys.OemMinus or Keys.Control|Keys.Subtract or Keys.Control|Keys.D0 or Keys.Control|Keys.NumPad0
    =>"ovládanie priblíženia",
   Keys.Control|Keys.OemOpenBrackets or Keys.Control|Keys.OemCloseBrackets=>"otáčanie prvkov",
   Keys.F2 or Keys.F4 or Keys.F6 or Keys.Shift|Keys.F6 or Keys.F8 or Keys.Control|Keys.PageUp or Keys.Control|Keys.PageDown
    =>"navigáciu v editore",
   Keys.F10 or Keys.Shift|Keys.F10=>"systémové ponuky",
   Keys.Control|Keys.A or Keys.Control|Keys.B or Keys.Control|Keys.C or Keys.Control|Keys.I or
   Keys.Control|Keys.V or Keys.Control|Keys.X or Keys.Control|Keys.Y or Keys.Control|Keys.Z or Keys.Control|Keys.Shift|Keys.Z
    =>"úpravy textu",
   _=>null
  };

  static bool Supported(Keys key){
   Keys code=key&Keys.KeyCode,modifiers=key&Keys.Modifiers;
   if(code>=Keys.F1&&code<=Keys.F24)
    return modifiers is Keys.None or Keys.Control or Keys.Shift or (Keys.Control|Keys.Shift);
   return (modifiers is Keys.Control or (Keys.Control|Keys.Shift))&&
    (code is >=Keys.A and <=Keys.Z or >=Keys.D0 and <=Keys.D9 or >=Keys.NumPad0 and <=Keys.NumPad9);
  }

  internal static string Problem(string commandId,Keys key,IReadOnlyList<EditorCommand> commands,IReadOnlyDictionary<string,Keys> aliases){
   var occupied=commands.FirstOrDefault(command=>command.Default==key||
    (command.Id!=commandId&&aliases.TryGetValue(command.Id,out Keys alias)&&alias==key));
   if(occupied!=null)
    return string.Format(Loc.T("Skratku {0} už používa príkaz {1}."),Format(key),Loc.T(occupied.Title));
   string purpose=ReservedPurpose(key);
   if(purpose!=null)return string.Format(Loc.T("Skratka {0} je vyhradená pre {1}."),Format(key),Loc.T(purpose));
   if(!Supported(key))
    return Loc.T("Použite Ctrl alebo Ctrl+Shift s písmenom či číslicou, alebo funkčný kláves s voliteľným Ctrl a Shift.");
   return null;
  }

  internal static Dictionary<string,Keys> Load(string directory,IReadOnlyList<EditorCommand> commands){
   if(directory!=null){
    try{return Read(directory,commands);}
    catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return new Dictionary<string,Keys>(StringComparer.Ordinal);
  }

  static Dictionary<string,Keys> Read(string directory,IReadOnlyList<EditorCommand> commands){
   var result=new Dictionary<string,Keys>(StringComparer.Ordinal);
   try{
    using var file=new FileStream(Path.Combine(directory,FileName),FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
    if(file.Length>MaxFileBytes)return result;
    using var reader=XmlReader.Create(file,new XmlReaderSettings{
     DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxFileBytes
    });
    var root=XDocument.Load(reader).Root;
    if(root.Name!="shortcuts"||(string)root.Attribute("version")!="1")return result;
    var known=new HashSet<string>(commands.Select(command=>command.Id),StringComparer.Ordinal);
    foreach(var item in root.Elements("binding")){
     string id=(string)item.Attribute("command");
     if(!known.Contains(id)||result.ContainsKey(id)||
      !int.TryParse((string)item.Attribute("key"),NumberStyles.None,CultureInfo.InvariantCulture,out int value))continue;
     var key=(Keys)value;
     // Keep an existing F11 binding from before focus mode was introduced.
     bool legacy=key==Keys.F11&&id!="focus-mode"&&!result.ContainsValue(key);
     if(legacy||Problem(id,key,commands,result)==null)result.Add(id,key);
    }
   }catch(FileNotFoundException){}catch(XmlException){}
   return result;
  }

  internal static bool SameBindings(IReadOnlyDictionary<string,Keys> left,IReadOnlyDictionary<string,Keys> right)=>
   left.Count==right.Count&&left.All(pair=>right.TryGetValue(pair.Key,out Keys key)&&pair.Value==key);

  internal static bool TrySave(string directory,IReadOnlyList<EditorCommand> commands,
   IReadOnlyDictionary<string,Keys> original,IReadOnlyDictionary<string,Keys> aliases){
   if(directory==null)throw new IOException(Loc.T("Pracovné úložisko nie je dostupné."));
   using var lease=WorkspaceBackup.LockDirectory(directory);
   if(!SameBindings(Read(directory,commands),original))return false;
   var root=new XElement("shortcuts",new XAttribute("version",1),
    aliases.OrderBy(pair=>pair.Key,StringComparer.Ordinal).Select(pair=>
     new XElement("binding",new XAttribute("command",pair.Key),new XAttribute("key",(int)pair.Value))));
   AtomicOutput.Save(Path.Combine(directory,FileName),file=>root.Save(file));
   return true;
  }
 }

 public partial class MainForm {
  Dictionary<string,Keys> editorShortcuts;
  internal Dictionary<string,Keys> EditorShortcuts=>
   editorShortcuts??=EditorShortcutBindings.Load(workspace?.DirectoryPath,EditorCommands);

  static string DefaultShortcutCaption(EditorCommand command,Dictionary<string,Keys> aliases)=>
   command.Default==Keys.F11&&aliases.ContainsValue(Keys.F11)?"":EditorShortcutBindings.Format(command.Default);

  internal string CommandShortcutCaption(EditorCommand command){
   string primary=workspace==null?EditorShortcutBindings.Format(command.Default):DefaultShortcutCaption(command,EditorShortcuts);
   if(workspace==null||!EditorShortcuts.TryGetValue(command.Id,out Keys alias))return primary;
   string custom=EditorShortcutBindings.Format(alias);
   return primary.Length==0?custom:primary+" / "+custom;
  }
 }
}
