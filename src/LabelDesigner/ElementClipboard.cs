using System;
using System.Drawing;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Windows.Forms;
namespace EanEtikety {
public partial class MainForm {
 const string ElementClipboardFormat="ND.LabelDesigner.Element.v1";
 string lastPaste;int pasteCount;
 Control FocusedEditorControl(){Control control=ActiveControl;while(control is ContainerControl parent&&parent.ActiveControl!=null)control=parent.ActiveControl;return control;}
 bool EditingText(){Control c=FocusedEditorControl();return c is TextBoxBase||c is ComboBox||c is UpDownBase||(c!=null&&(c.Parent is UpDownBase||c.Parent is ComboBox))||((c==grid||grid.ContainsFocus)&&grid.IsCurrentCellInEditMode);}
 string CopyElementData(){if(SelectedElements().Count>1||SelectedVisibilityGroup()!=null)return CopyGroupData();var s=Read();int i=preview.SelectedIndex;var meta=s.Metadata.Find(m=>m.Index==i);var e=new ElementTransfer{SourceIndex=i,Visibility=meta?.Visibility,Translations=meta?.Translations,DataFormat=meta?.DataFormat,Calculation=meta?.Calculation,InputBinding=meta?.InputBinding};if(i>=0&&i<s.Texts.Count)e.Text=s.Texts[i];else if(i<=-3&&-3-i<s.Symbols.Count)e.Symbol=s.Symbols[-3-i];else if(i==-1)e.Symbol=new SymbolItem{X=s.BarX,Y=s.BarY,Width=s.BarWidth,Height=ElementTransform.Get(s,-1).Height,Code=BarcodeContent.From(s),Rotation=s.BarRotation};else return null;e.Inputs=s.Inputs.FindAll(input=>input.IsReferencedBy(meta)||input.IsReferencedByTable(e.Symbol));return ElementTransfer.Encode(e);}
 void CopyElement(){try{var xml=CopyElementData();if(xml==null)return;var data=new DataObject();data.SetData(ElementClipboardFormat,false,xml);Clipboard.SetDataObject(data,true,3,30);lastPaste=null;pasteCount=0;}catch(System.Runtime.InteropServices.ExternalException){Error(new Exception(Loc.T("Schránka je dočasne nedostupná. Skúste to znova.")));}catch(Exception ex){Error(ex);}}
 void PasteElement()=>PasteClipboard(false);
 void PasteImage()=>PasteClipboard(true);
 void PasteClipboard(bool imageOnly){
  try{PasteClipboardData(Clipboard.GetDataObject(),imageOnly);}
  catch(System.Runtime.InteropServices.ExternalException){Error(new Exception(Loc.T("Schránka je dočasne nedostupná. Skúste to znova.")));}
  catch(Exception ex){Error(ex);}
 }
 void PasteClipboardData(IDataObject data,bool imageOnly){
  if(!imageOnly&&data?.GetDataPresent(ElementClipboardFormat,false)==true){
   PasteElementData(data.GetData(ElementClipboardFormat,false) as string);
   return;
  }
  var image=ReadClipboardImage(data);
  if(image!=null)AddImageContent(image);
  else if(imageOnly)throw new InvalidDataException(Loc.T("V schránke nie je obrázok."));
 }
 static ImageContent ReadClipboardImage(IDataObject data){
  if(data==null)return null;
  // The registered PNG format can retain alpha lost in the Windows bitmap conversion.
  try{
   var png=data.GetData("PNG",false);
   if(png is byte[] bytes){
    using var buffer=new MemoryStream(bytes,false);
    return Assets.ImportRaster(buffer);
   }
   if(png is Stream stream)return Assets.ImportRaster(stream);
  }catch(Exception ex) when(ex is ArgumentException or InvalidDataException or NotSupportedException or System.Runtime.InteropServices.ExternalException){
   var alternative=ReadBitmap();
   if(alternative==null)throw;
   return alternative;
  }
  return ReadBitmap();

  ImageContent ReadBitmap()=>data.GetData(DataFormats.Bitmap) is Image bitmap?Assets.ImportRaster(bitmap):null;
 }
 static VisibilityRule RemapPastedVisibility(VisibilityRule rule,Dictionary<int,int> indices){
  if(rule==null)return null;
  var copy=rule.Copy();
  if(copy.InputId==null&&string.IsNullOrEmpty(copy.Variable))copy.Field=indices.TryGetValue(copy.Field,out int index)?index:-2;
  return copy;
 }
 static void RemapPastedImage(SymbolItem symbol,Dictionary<int,int> indices){
  var mapping=symbol?.ImageMapping;
  if(mapping!=null&&string.IsNullOrEmpty(mapping.Variable))mapping.Field=indices.TryGetValue(mapping.Field,out int index)?index:-2;
 }
 static void ValidatePaste(LabelSettings s){
  if(JobPreparation.HasDynamicArtwork(s))Engine.ValidateDraft(s);else Engine.Validate(s);
 }
 void PasteElementData(string xml){if(xml!=null&&xml.Contains("<ElementGroup")){PasteGroupData(xml);return;}var e=ElementTransfer.Decode(xml);var s=Read();int count=xml==lastPaste?pasteCount+1:1;double offset=Math.Min(40,count*2);int index;
  if(e.Text!=null){if(s.Texts.Count>=50)throw new InvalidOperationException(Loc.T("Povolených je najviac 50 textových polí."));e.Text.X=Math.Min(500,e.Text.X+offset);e.Text.Y=Math.Min(500,e.Text.Y+offset);index=s.Texts.Count;s.Texts.Add(e.Text);}else{if(s.Symbols.Count>=20)throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));e.Symbol.X=Math.Min(500,e.Symbol.X+offset);e.Symbol.Y=Math.Min(500,e.Symbol.Y+offset);index=-3-s.Symbols.Count;s.Symbols.Add(e.Symbol);}
  if(e.Visibility!=null)Elements.Meta(s,index).Visibility=RemapPastedVisibility(e.Visibility,new Dictionary<int,int>{{e.SourceIndex,index}});
  if(e.Text!=null&&e.Translations?.Count>0)Elements.Meta(s,index).Translations=e.Translations;
  if(e.Text!=null&&e.DataFormat!=null)Elements.Meta(s,index).DataFormat=e.DataFormat;
  if(e.Text!=null&&e.Calculation!=null)Elements.Meta(s,index).Calculation=e.Calculation.Remap(new Dictionary<int,int>{{e.SourceIndex,index}});
  RemapPastedImage(e.Symbol,new Dictionary<int,int>{{e.SourceIndex,index}});
  if(e.InputBinding!=null)Elements.Meta(s,index).InputBinding=e.InputBinding;
  TemplateInput.MergeReferenced(e.Inputs,s);ValidatePaste(s);Apply(s);Changed(this,EventArgs.Empty);timer.Stop();preview.SelectElement(index);preview.Focus();lastPaste=xml;pasteCount=count;
 }
}
}
