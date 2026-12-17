using System;using System.IO;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
public partial class MainForm {
 ImageContent ChooseImageFile(string title){
  using var file=new OpenFileDialog{Title=Loc.T(title),Filter="PNG / JPEG / SVG|*.png;*.jpg;*.jpeg;*.svg"};
  return file.ShowDialog(this)==DialogResult.OK?Assets.Import(file.FileName):null;
 }
 void AddImage(){
  var image=ChooseImageFile("Vložiť obrázok");
  if(image!=null)AddImageContent(image);
 }
 void AddImageContent(ImageContent image){
  int index=-3-symbols.Count;
  ChangeDocument(s=>{
   if(s.Symbols.Count>=20)throw new InvalidOperationException(Loc.T("Najviac 20 symbolov."));
   double width=Math.Min(30,s.Width-6);
   double height=width*image.PixelHeight/Math.Max(1d,image.PixelWidth);
   if(height>s.Height-6){width*=Math.Max(1,s.Height-6)/height;height=Math.Max(1,s.Height-6);}
   if(width<1||height<1)throw new InvalidOperationException(Loc.T("Obrázok má príliš extrémny pomer strán."));
   s.Symbols.Add(new SymbolItem{Image=image,Width=width,Height=height});
  });
  preview.SelectElement(index);
 }
 bool CanReplaceImage(int index)=>IsAuthoredImage(index)&&!elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked);
 void ReplaceImage(int index){
  if(!CanReplaceImage(index))return;
  try{
   var replacement=ChooseImageFile("Nahradiť obrázok");
   if(replacement!=null)ReplaceImageContent(index,replacement);
  }catch(Exception ex){Error(ex);}
 }
 void ReplaceImageContent(int index,ImageContent replacement){
  if(!CanReplaceImage(index))return;
  var image=replacement.Copy();
  image.CropX=image.CropY=0;
  image.CropWidth=image.CropHeight=1;
  image.KeepAspect=image.FitFrame=true;
  Assets.Validate(image);
  ChangeDocument(s=>s.Symbols[-3-index].Image=image);
  preview.SelectElement(index);
 }
 void AddMatrix()=>OpenCodeEditor(-2,"2D");
 void EditAsset(int index,bool matrix){
  if(matrix){OpenCodeEditor(index);return;}
  if(index>-3||-3-index>=symbols.Count)return;
  var symbol=symbols[-3-index].Copy();
  using var f=FeatureForm("Obrázok",480,590);
  var p=FeatureStack(f);
  var x=Number(p,"Výrez X (%)",(decimal)symbol.Image.CropX*100,0,99,2);
  var y=Number(p,"Výrez Y (%)",(decimal)symbol.Image.CropY*100,0,99,2);
  var w=Number(p,"Šírka výrezu (%)",(decimal)symbol.Image.CropWidth*100,1,100,2);
  var h=Number(p,"Výška výrezu (%)",(decimal)symbol.Image.CropHeight*100,1,100,2);
  var keep=Check(p,"Zachovať pomer strán",symbol.Image.KeepAspect);
  keep.Enabled=!symbol.Image.FitFrame;
  AddAccept(f,p,delegate{
   symbol.Image.KeepAspect=keep.Checked;
   symbol.Image.CropX=(double)x.Value/100;
   symbol.Image.CropY=(double)y.Value/100;
   symbol.Image.CropWidth=(double)w.Value/100;
   symbol.Image.CropHeight=(double)h.Value/100;
   Assets.Validate(symbol.Image);
   if(keep.Checked&&!symbol.Image.FitFrame)
    symbol.Height=symbol.Width*symbol.Image.PixelHeight*symbol.Image.CropHeight/(symbol.Image.PixelWidth*symbol.Image.CropWidth);
   ChangeDocument(s=>s.Symbols[-3-index]=symbol);
   preview.SelectElement(index);
  });
  f.ShowDialog(this);
 }
}
}
