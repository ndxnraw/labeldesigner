using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public sealed class LayoutVariantElement {
  public int Index;
  public double X,Y,Width,Height,Rotation;
  public LayoutVariantElement Copy()=>(LayoutVariantElement)MemberwiseClone();
 }

 public sealed class LayoutVariantStack {
  public string Group;
  public double X,Y,Width,Height,Gap;
  public LayoutVariantStack Copy()=>(LayoutVariantStack)MemberwiseClone();
 }

 public sealed class LabelLayoutVariant {
  public const int MaximumCount=16;
  public string Id=Guid.NewGuid().ToString("N"),Name,Printer,MediaProfile;
  public double Width,Height;
  public List<LayoutVariantElement> Elements=new();
  public List<LayoutVariantStack> Stacks=new();
  public bool ShouldSerializeStacks()=>Stacks?.Count>0;

  public override string ToString()=>$"{Name} · {Width:0.###} × {Height:0.###} mm";

  public LabelLayoutVariant Copy()=>new(){
   Id=Id,Name=Name,Printer=Printer,MediaProfile=MediaProfile,Width=Width,Height=Height,
   Elements=Elements.ConvertAll(item=>item.Copy()),Stacks=Stacks.ConvertAll(item=>item.Copy())
  };

  public static LabelLayoutVariant Find(LabelSettings label,string id)=>
   id==null?null:label.LayoutVariants.Find(item=>item.Id==id);

  public static LabelLayoutVariant Capture(LabelSettings artwork,string name){
   var variant=new LabelLayoutVariant{Name=name?.Trim(),Width=artwork.Width,Height=artwork.Height};
   foreach(int index in EanEtikety.Elements.Indices(artwork)){
    var item=ElementTransform.Get(artwork,index);
    variant.Elements.Add(new LayoutVariantElement{
     Index=index,X=item.X,Y=item.Y,Width=item.Width,Height=index==-1?artwork.BarHeight:item.Height,Rotation=item.Rotation
    });
   }
   foreach(var stack in artwork.VerticalStacks)
    variant.Stacks.Add(new LayoutVariantStack{
     Group=stack.Group,X=stack.X,Y=stack.Y,Width=stack.Width,Height=stack.Height,Gap=stack.Gap
    });
   return variant;
  }

  public static bool CanResizeFrame(LabelSettings label,int index){
   if(index>=0)return true;
   if(index>-3)return false;
   var symbol=label.Symbols[-3-index];
   return symbol.Code==null&&symbol.Matrix==null;
  }

  public static LabelSettings Project(LabelSettings template,string id){
   if(id==null)return template.WithoutLayoutVariants();
   var variant=Find(template,id)??throw new InvalidDataException(Loc.T("Variant rozloženia už nie je dostupný."));
   var label=ProjectXml.Clone(template.WithoutLayoutVariants());
   label.Width=variant.Width;label.Height=variant.Height;
   if(!label.UsePaper&&!label.Sheet&&!label.Layout.Enabled){
    label.PageWidth=label.Width;label.PageHeight=label.Height;
   }
   foreach(var item in variant.Elements){
    if(item.Index>=0){
     var text=label.Texts[item.Index];
     text.X=item.X;text.Y=item.Y;text.Width=item.Width;text.Height=item.Height;
     text.Rotation=item.Rotation;text.AutoWidth=false;
    }else if(item.Index==-1){
     label.BarX=item.X;label.BarY=item.Y;label.BarRotation=item.Rotation;
    }else{
     var symbol=label.Symbols[-3-item.Index];
     symbol.X=item.X;symbol.Y=item.Y;symbol.Rotation=item.Rotation;
     if(CanResizeFrame(label,item.Index)){symbol.Width=item.Width;symbol.Height=item.Height;}
    }
   }
   foreach(var stack in label.VerticalStacks){
    var frame=variant.Stacks.Find(item=>item.Group==stack.Group);
    if(frame==null)continue;
    stack.X=frame.X;stack.Y=frame.Y;stack.Width=frame.Width;stack.Height=frame.Height;stack.Gap=frame.Gap;
   }
   return label;
  }

  internal static void Remap(LabelSettings label,Dictionary<int,int> indices){
   foreach(var variant in label.LayoutVariants){
    variant.Elements.RemoveAll(item=>!indices.ContainsKey(item.Index));
    foreach(var item in variant.Elements)item.Index=indices[item.Index];
    variant.Stacks.RemoveAll(item=>!label.VerticalStacks.Exists(stack=>stack.Group==item.Group));
   }
  }

  internal static void Validate(LabelSettings label){
   if(label.LayoutVariants==null||label.LayoutVariants.Count>MaximumCount)throw Invalid();
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var ids=new HashSet<string>(StringComparer.Ordinal);
   foreach(var variant in label.LayoutVariants){
    if(variant==null||!TemplateInput.IsId(variant.Id)||!ids.Add(variant.Id)||
       !ValidName(variant.Name,80)||!names.Add(variant.Name.Trim())||
       !Within(variant.Width,10,500)||!Within(variant.Height,10,500)||
       variant.Elements==null||variant.Elements.Count>71||variant.Stacks==null||variant.Stacks.Count>71||
       ((variant.Printer!=null||variant.MediaProfile!=null)&&(!ValidName(variant.Printer,260)||!ValidName(variant.MediaProfile,120))))
     throw Invalid();
    var seen=new HashSet<int>();
    foreach(var item in variant.Elements){
     if(item==null||!seen.Add(item.Index)||!ValidIndex(label,item.Index)||
        !Within(item.X,-500,500)||!Within(item.Y,-500,500)||!Within(item.Rotation,0,359.999999999)||
        !Within(item.Width,1,500)||!Within(item.Height,MinimumHeight(label,item.Index),500))throw Invalid();
    }
    var groups=new HashSet<string>(StringComparer.Ordinal);
    foreach(var stack in variant.Stacks)
     if(stack==null||!ValidName(stack.Group,200)||!groups.Add(stack.Group)||
        !Within(stack.X,0,500)||!Within(stack.Y,0,500)||!Within(stack.Width,1,500)||
        !Within(stack.Height,1,500)||!Within(stack.Gap,0,500))throw Invalid();
   }
  }

  static bool ValidIndex(LabelSettings label,int index)=>index==-1||
   (index>=0?index<(label.Texts?.Count??0):index<=-3&&-3-index<(label.Symbols?.Count??0));

  static double MinimumHeight(LabelSettings label,int index)=>
   index<=-3&&label.Symbols[-3-index]?.Shape?.IsLine==true?ShapeContent.MinimumLineThickness:1;

  static bool Within(double value,double minimum,double maximum)=>
   double.IsFinite(value)&&value>=minimum&&value<=maximum;

  static bool ValidName(string text,int maximum){
   if(string.IsNullOrWhiteSpace(text)||text.Length>maximum||text.IndexOfAny(new[]{'\r','\n','\t'})>=0)return false;
   XmlConvert.VerifyXmlChars(text);
   return true;
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatný variant rozloženia."));
 }
}
