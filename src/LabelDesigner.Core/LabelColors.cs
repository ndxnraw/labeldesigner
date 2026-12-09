using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace EanEtikety {
 public static class LabelColors {
  public const int MaximumPaletteColors=32;

  public static bool TryNormalize(string value,out string normalized) {
   if(TryRgb(value,out int rgb)){
    normalized="#"+rgb.ToString("X6",CultureInfo.InvariantCulture);
    return true;
   }
   normalized=null;
   return false;
  }

  public static string Normalize(string value)=>
   TryNormalize(value,out string normalized)?normalized:throw InvalidColor();

  public static Color Resolve(string value,Color fallback)=>
   value==null?fallback:TryRgb(value,out int rgb)?Color.FromArgb(unchecked((int)0xFF000000)|rgb):throw InvalidColor();

  public static string Hex(Color color)=>"#"+(color.ToArgb()&0xFFFFFF).ToString("X6",CultureInfo.InvariantCulture);

  static bool TryRgb(string value,out int rgb){
   rgb=0;
   return value?.Length==7&&value[0]=='#'&&
    int.TryParse(value.AsSpan(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb);
  }

  internal static void ValidateOptional(string value){
   if(value!=null&&!TryRgb(value,out _))throw InvalidColor();
  }

  internal static void ValidatePalette(List<string> palette){
   if(palette==null||palette.Count>MaximumPaletteColors)throw InvalidPalette();
   if(palette.Count==0)return;
   var colors=new HashSet<int>();
   foreach(string value in palette)
    if(!TryRgb(value,out int rgb)||!colors.Add(rgb))throw InvalidPalette();
  }

  static InvalidDataException InvalidColor()=>new(Loc.T("Farba musí mať formát #RRGGBB."));
  static InvalidDataException InvalidPalette()=>new(Loc.T("Neplatná paleta farieb."));
 }
}
