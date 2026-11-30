using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EanEtikety {
 public sealed class SharedCatalogLibrary {
  internal const string Folder="Catalogs";
  internal const int MaxBytes=64_000_000;
  static readonly UTF8Encoding Utf8=new(false,true);
  readonly string workspace,directory;

  public SharedCatalogLibrary(string workspaceDirectory){
   workspace=Path.GetFullPath(workspaceDirectory);
   directory=Path.Combine(workspace,Folder);
  }

  string PathFor(string id){
   if(!TemplateInput.IsId(id))throw new InvalidDataException(Loc.T("Neplatný zdieľaný katalóg."));
   return Path.Combine(directory,id+".xml");
  }

  SharedCatalog Read(string id){
   string path=PathFor(id);
   var file=new FileInfo(path);
   if(!file.Exists)throw new InvalidDataException(Loc.T("Zdieľaný katalóg nie je dostupný v tomto pracovnom priestore."));
   UpdateFiles.NoReparseParents(workspace,path);
   if(file.Length>MaxBytes)throw TooLarge();
   return Decode(File.ReadAllText(path,Utf8),id);
  }

  internal static SharedCatalog Decode(string xml,string id){
   var catalog=ProjectXml.Decode<SharedCatalog>(xml);
   if(catalog==null||!string.Equals(catalog.Id,id,StringComparison.Ordinal))throw new InvalidDataException(Loc.T("Neplatný zdieľaný katalóg."));
   catalog.Validate();
   return catalog;
  }

  public List<SharedCatalog> List(){
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   var result=new List<SharedCatalog>();
   if(!Directory.Exists(directory))return result;
   UpdateFiles.NoReparse(directory);
   foreach(string file in Directory.EnumerateFiles(directory,"*.xml")){
    WorkContext.Check();
    result.Add(Read(Path.GetFileNameWithoutExtension(file)));
   }
   result.Sort((left,right)=>StringComparer.CurrentCultureIgnoreCase.Compare(left.Name,right.Name));
   return result;
  }

  public SharedCatalog Load(string id){
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   return Read(id);
  }

  public void Add(SharedCatalog catalog){
   catalog.Validate();
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   string path=PathFor(catalog.Id);
   if(File.Exists(path))throw Changed();
   Save(path,catalog);
  }

  public void Replace(SharedCatalog previous,SharedCatalog replacement){
   if(replacement.Id!=previous.Id||replacement.Revision==previous.Revision)throw Changed();
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   replacement.PrintRules=Current(previous).PrintRules?.Copy();
   replacement.Validate();
   Save(PathFor(replacement.Id),replacement);
  }

  public SharedCatalog SetPrintRules(SharedCatalog previous,CatalogPrintRules rules){
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   var updated=Current(previous).WithPrintRules(rules);
   Save(PathFor(updated.Id),updated);
   return updated;
  }

  SharedCatalog Current(SharedCatalog previous){
   var current=Read(previous.Id);
   if(current.Revision!=previous.Revision)throw Changed();
   return current;
  }

  internal void EnsureCurrent(SharedCatalog snapshot){
   using var lease=WorkspaceBackup.LockDirectory(workspace);
   Current(snapshot);
  }

  public LabelSettings Resolve(LabelSettings template)=>template.CatalogLink==null?
   template:Load(template.CatalogLink.CatalogId).Resolve(template);

  void Save(string path,SharedCatalog catalog){
   string xml=ProjectXml.Encode(catalog);
   if(Utf8.GetByteCount(xml)>MaxBytes)throw TooLarge();
   Directory.CreateDirectory(directory);
   UpdateFiles.NoReparseParents(workspace,path);
   AtomicOutput.Save(path,temp=>File.WriteAllText(temp,xml,Utf8));
  }

  static InvalidDataException TooLarge()=>new(Loc.T("Katalóg prekračuje limit veľkosti."));
  static IOException Changed()=>new(Loc.T("Zdieľaný katalóg sa medzitým zmenil. Otvorte náhľad znova."));
 }
}
