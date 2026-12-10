using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Xml;

namespace EanEtikety {
 public sealed class LabelTableCell {
  public string Text="",InputId;
  internal string SourceInputId;
  internal LabelTableCell Copy()=>(LabelTableCell)MemberwiseClone();
 }

 public sealed class LabelTableRow {
  public LabelTableCell Left=new(),Right=new();
  internal LabelTableRow Copy()=>new(){Left=Left.Copy(),Right=Right.Copy()};
 }

 public sealed class LabelTableContent {
  public const int MaximumRows=20;
  public double LeftColumnPercent=40,FontSize=10;
  public bool ShowDividers=true;
  public List<LabelTableRow> Rows=new();

  public LabelTableContent Copy()=>new(){
   LeftColumnPercent=LeftColumnPercent,FontSize=FontSize,ShowDividers=ShowDividers,Rows=Rows.ConvertAll(row=>row.Copy())
  };

  internal bool HasPrintableContent=>ShowDividers||Rows?.Exists(row=>
   !string.IsNullOrWhiteSpace(row?.Left?.Text)||!string.IsNullOrWhiteSpace(row?.Right?.Text))==true;

  internal void Validate(SymbolItem symbol){
   if(symbol.Code!=null||symbol.Image!=null||symbol.ImageMapping!=null||symbol.Matrix!=null||symbol.Shape!=null||
      !(LeftColumnPercent>=10&&LeftColumnPercent<=90)||!(FontSize>=4&&FontSize<=72)||
      Rows==null||Rows.Count<1||Rows.Count>MaximumRows)
    throw Invalid();
   foreach(var row in Rows){
    if(row==null)throw Invalid();
    ValidateCell(row.Left);
    ValidateCell(row.Right);
   }
  }

  static InvalidDataException Invalid()=>new(Loc.T("Neplatná dvojstĺpcová tabuľka."));

  static void ValidateCell(LabelTableCell cell){
   if(cell?.Text==null||cell.Text.Length>4000||cell.InputId!=null&&!TemplateInput.IsId(cell.InputId))
    throw Invalid();
   try{XmlConvert.VerifyXmlChars(cell.Text);}
   catch(XmlException exception){throw new InvalidDataException(Loc.T("Neplatná dvojstĺpcová tabuľka."),exception);}
  }

  internal static string DescribeCell(int row,int column,string message)=>
   string.Format(Loc.T("Tabuľka, riadok {0}, stĺpec {1} — {2}"),row+1,column+1,message);

  internal static IEnumerable<LabelIssue> Inspect(SymbolItem symbol,int index){
   foreach(var cell in Cells(symbol)){
    if(string.IsNullOrWhiteSpace(cell.Content.Text))continue;
    using var path=CellText(symbol.Table,cell,out bool fits);
    if(!fits)yield return new LabelIssue{
     Element=index,InputId=cell.Content.SourceInputId??cell.Content.InputId,
     Message=DescribeCell(cell.Row,cell.Column,Loc.T("Text sa nezmestí do bunky tabuľky."))
    };
   }
  }

  internal static void Add(VectorScene scene,SymbolItem symbol,int index){
   var table=symbol.Table;
   if(table.ShowDividers){
    var frame=Bounds(symbol);
    float split=ColumnSplit(frame,table);
    float rowHeight=frame.Height/table.Rows.Count;
    float width=Math.Min(.25f,Math.Min(Math.Min(split-frame.Left,frame.Right-split),rowHeight)/4);
    var rules=new GraphicsPath(FillMode.Winding);
    rules.AddRectangle(new RectangleF(frame.Left,frame.Top,frame.Width,width));
    rules.AddRectangle(new RectangleF(frame.Left,frame.Bottom-width,frame.Width,width));
    rules.AddRectangle(new RectangleF(frame.Left,frame.Top,width,frame.Height));
    rules.AddRectangle(new RectangleF(frame.Right-width,frame.Top,width,frame.Height));
    rules.AddRectangle(new RectangleF(split-width/2,frame.Top,width,frame.Height));
    for(int row=1;row<table.Rows.Count;row++){
     float y=frame.Top+row*rowHeight-width/2;
     rules.AddRectangle(new RectangleF(frame.Left,y,frame.Width,width));
    }
    scene.Shapes.Add(new ArtShape{Element=index,Path=rules,Clip=frame});
   }
   foreach(var cell in Cells(symbol)){
    if(string.IsNullOrWhiteSpace(cell.Content.Text))continue;
    scene.Shapes.Add(new ArtShape{Element=index,Clip=cell.Clip,Path=CellText(table,cell,out _)});
   }
  }

  static GraphicsPath CellText(LabelTableContent table,CellLayout cell,out bool fits)=>FixedTextLayout.Build(
   new TextItem{Text=cell.Content.Text,Size=table.FontSize,MinimumFitSize=table.FontSize,
    X=cell.Clip.X,Y=cell.Clip.Y,Width=cell.Clip.Width,Height=cell.Clip.Height},out _,out fits);

  readonly record struct CellLayout(int Row,int Column,LabelTableCell Content,RectangleF Clip);

  static IEnumerable<CellLayout> Cells(SymbolItem symbol){
   var table=symbol.Table;
   var frame=Bounds(symbol);
   float split=ColumnSplit(frame,table);
   for(int row=0;row<table.Rows.Count;row++){
    WorkContext.Check();
    float top=frame.Top+frame.Height*row/table.Rows.Count;
    float bottom=frame.Top+frame.Height*(row+1)/table.Rows.Count;
    var left=RectangleF.FromLTRB(frame.Left,top,split,bottom);
    var right=RectangleF.FromLTRB(split,top,frame.Right,bottom);
    yield return new CellLayout(row,0,table.Rows[row].Left,Pad(left));
    yield return new CellLayout(row,1,table.Rows[row].Right,Pad(right));
   }
  }

  static RectangleF Bounds(SymbolItem symbol)=>
   new((float)symbol.X,(float)symbol.Y,(float)symbol.Width,(float)symbol.Height);
  static float ColumnSplit(RectangleF frame,LabelTableContent table)=>frame.Left+(float)(frame.Width*table.LeftColumnPercent/100);
  static RectangleF Pad(RectangleF bounds){
   bounds.Inflate(-Math.Min(.7f,bounds.Width/4),-Math.Min(.7f,bounds.Height/4));
   return bounds;
  }
 }
}
