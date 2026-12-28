using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety;

public partial class MainForm {
 bool MovableSelection()=>preview.Settings!=null&&!LayoutVariantPreviewActive&&
  preview.Selection.Count!=0&&preview.Selection.TrueForAll(i=>preview.Element(i)!=null&&
   !Elements.Locked(preview.Settings,i)&&!preview.InVerticalStack(i)&&!preview.HiddenElements.Contains(i));

 bool CanvasCommandKey(Keys key){
  if(key==Keys.Escape&&preview.HasPendingCanvasOperation)return preview.CancelCanvasAction();
  // Do not remove or replace a selection while a gesture still owns it.
  if(preview.HasPendingCanvasOperation&&preview.Focused&&
     (key==Keys.Delete||key==(Keys.Control|Keys.V)||key==(Keys.Control|Keys.D)))return true;
  if(objectTools?.ContainsFocus==true){
   if(key==Keys.Escape){preview.Focus();return true;}
   if(key==Keys.Enter&&objectTools.Controls.Cast<Control>().FirstOrDefault(c=>c.Focused) is Button active){
    active.PerformClick();return true;
   }
   if(key is Keys.Left or Keys.Right){
    objectTools.SelectNextControl(objectTools.Controls.Cast<Control>().FirstOrDefault(c=>c.Focused),
     key==Keys.Right,true,true,true);
    return true;
   }
  }
  if(!preview.Focused||preview.HasPendingCanvasOperation||inlineText!=null)return false;
  if(key==Keys.Escape&&preview.Selection.Count>0){preview.SelectElement(-2);return true;}
  if(key==Keys.Tab&&objectTools?.Visible==true)
   return objectTools.SelectNextControl(null,true,true,true,false);
  if(key==Keys.F2){EditSelection();return true;}
  if(key==(Keys.Control|Keys.D)&&!EditorShortcuts.ContainsValue(key)){
   DuplicateSelection(2,2);
   return true;
  }
  if((key&Keys.Modifiers) is not (Keys.Shift or Keys.None))return false;
  var code=key&Keys.KeyCode;
  if(code is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down))return false;
  double step=(key&Keys.Shift)!=0?1:.1;
  if(MovableSelection()){
   var selection=preview.Selection.ToList();
   double dx=code==Keys.Left?-step:code==Keys.Right?step:0;
   double dy=code==Keys.Up?-step:code==Keys.Down?step:0;
   try{
    foreach(int i in selection){
     var e=ElementTransform.Get(preview.Settings,i);
     if(Math.Abs(e.X+dx)>500||Math.Abs(e.Y+dy)>500)return true;
    }
    ChangeDocument(s=>{
     foreach(int i in selection)TranslateOrigin(s,i,dx,dy);
    });
    preview.SelectMany(selection,true);
    preview.Focus();
   }catch(Exception ex){Error(ex);}
  }
  return preview.Selection.Count>0;
 }

 static void TranslateOrigin(LabelSettings label,int index,double dx,double dy){
  // Move only the authored origin. Never write a resolved width, font or
  // caption height back from the active scenario.
  if(index==-1){label.BarX+=dx;label.BarY+=dy;}
  else if(index>=0){label.Texts[index].X+=dx;label.Texts[index].Y+=dy;}
  else{label.Symbols[-3-index].X+=dx;label.Symbols[-3-index].Y+=dy;}
 }

 void DuplicateSelection(double dx,double dy){
  if(!MovableSelection())return;
  var selection=preview.Selection.ToList();
  var copies=new List<int>();
  try{
   ChangeDocument(label=>{
    int texts=selection.Count(i=>i>=0);
    if(label.Texts.Count+texts>50)
     throw new InvalidOperationException(Loc.T("Povolených je najviac 50 textových polí."));
    if(label.Symbols.Count+selection.Count-texts>20)
     throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));
    var source=ProjectXml.Clone(label.WithoutEditorReference().WithoutCatalog(keepLink:true));
    var all=Elements.Indices(source);
    // Keep references to unselected fields in the same project.
    var mapping=all.ToDictionary(i=>i);
    var groups=new Dictionary<string,string>();
    int layer=all.Max(i=>Elements.Layer(label,i));
    foreach(int i in selection){
     int index;
     if(i>=0){
      index=label.Texts.Count;
      label.Texts.Add(source.Texts[i]);
     }else{
      index=-3-label.Symbols.Count;
      label.Symbols.Add(i==-1?new SymbolItem{X=source.BarX,Y=source.BarY,Width=source.BarWidth,
       Height=ElementTransform.Get(source,-1).Height,Rotation=source.BarRotation,
       Code=BarcodeContent.From(source)}:source.Symbols[-3-i]);
     }
     mapping[i]=index;
     copies.Add(index);
     TranslateOrigin(label,index,dx,dy);
    }
    foreach(int i in selection.OrderBy(i=>Elements.Layer(source,i))){
     var meta=Elements.Meta(source,i);
     meta.Index=mapping[i];meta.SourceIndex=null;meta.Layer=++layer;
     if(!string.IsNullOrEmpty(meta.Group)){
      if(!groups.TryGetValue(meta.Group,out string id))groups[meta.Group]=id=Guid.NewGuid().ToString("N");
      meta.Group=id;
     }
     meta.Visibility=RemapPastedVisibility(meta.Visibility,mapping);
     meta.GroupVisibility=RemapPastedVisibility(meta.GroupVisibility,mapping);
     if(meta.TextStyleRules!=null)foreach(var rule in meta.TextStyleRules)
      rule.Condition=RemapPastedVisibility(rule.Condition,mapping);
     meta.Calculation=meta.Calculation?.Remap(mapping);
     if(i<=-3)RemapPastedImage(label.Symbols[-3-meta.Index],mapping);
     label.Metadata.Add(meta);
    }
    ValidatePaste(label);
   });
   preview.SelectMany(copies,true);
   preview.Focus();
  }catch(Exception ex){Error(ex);}
 }
}
