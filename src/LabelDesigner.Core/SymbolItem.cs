using System;
using System.Collections.Generic;
using System.Drawing;

namespace EanEtikety {
public class SymbolItem {
 public double Rotation {get;set;}
 public BarcodeContent Code {get;set;}
 public ImageContent Image {get;set;}
 public ImageMapping ImageMapping {get;set;}
 public MatrixContent Matrix {get;set;}
 public ShapeContent Shape {get;set;}
 public LabelTableContent Table {get;set;}
 public string Name=>Table!=null?Loc.T("Tabuľka"):ImageMapping!=null?Loc.T("Obrázok podľa údajov"):
  Image!=null?Loc.T("Obrázok"):Matrix!=null?Matrix.Type:Shape!=null?Loc.T(Shape.IsLine?"Čiara":"Obdĺžnik"):
  Code==null?Loc.T("Symbol Zálohované"):MoreBarcodes.Name(Code.Kind);
 public double X {get;set;}=3;
 public double Y {get;set;}=3;
 public double Width {get;set;}=16;
 public double Height {get;set;}=16*DepositArt.Aspect;

 internal SymbolItem WithoutDataDrivenImages(){
  var copy=(SymbolItem)MemberwiseClone();
  copy.ImageMapping=null;
  if(Image?.FitFrame==true)copy.Image=null;
  return copy;
 }
 public SymbolItem Copy(){
  var copy=(SymbolItem)MemberwiseClone();
  copy.Code=Code?.Copy();
  copy.Image=Image?.Copy();
  copy.ImageMapping=ImageMapping?.Copy();
  if(Matrix!=null)copy.Matrix=ProjectXml.Decode<MatrixContent>(ProjectXml.Encode(Matrix));
  copy.Shape=Shape?.Copy();
  copy.Table=Table?.Copy();
  return copy;
 }
}

}
