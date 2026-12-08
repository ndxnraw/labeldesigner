using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 sealed class CutContourGuides {
  (double Width,double Height,LabelCutShape Shape,double Radius,double Inset)? geometry;
  RectangleF lastPage;
  PointF[] outline,inner,screenOutline,screenInner;

  internal void Draw(Graphics graphics,RectangleF page,LabelSettings settings){
   var cut=settings?.CutContour;
   if(cut==null||page.Width<=0||page.Height<=0)return;
   var key=(settings.Width,settings.Height,cut.Shape,cut.CornerRadius,cut.SafeInset);
   if(geometry!=key){
    geometry=key;
    outline=cut.Outline(settings);
    inner=cut.SafeInset>0?cut.Outline(settings,safe:true):Array.Empty<PointF>();
    lastPage=RectangleF.Empty;
   }
   if(page!=lastPage){
    lastPage=page;
    screenOutline=ScreenPoints(outline,page,settings);
    screenInner=ScreenPoints(inner,page,settings);
   }

   var saved=graphics.Save();
   try{
    graphics.SmoothingMode=SmoothingMode.AntiAlias;
    graphics.SetClip(page,CombineMode.Intersect);
    var ink=StudioTheme.HighContrast?SystemColors.Highlight:Color.FromArgb(106,45,158);
    var contrast=ink.GetBrightness()>.5f?Color.Black:Color.White;
    Mark(graphics,screenOutline,ink,contrast,StudioTheme.HighContrast?2f:1.5f,false);
    Mark(graphics,screenInner,ink,contrast,1.25f,true);
   }finally{graphics.Restore(saved);}
  }

  static PointF[] ScreenPoints(PointF[] points,RectangleF page,LabelSettings settings){
   var result=new PointF[points.Length];
   float sx=(float)(page.Width/settings.Width),sy=(float)(page.Height/settings.Height);
   for(int i=0;i<points.Length;i++)result[i]=new PointF(page.X+points[i].X*sx,page.Y+points[i].Y*sy);
   return result;
  }

  static void Mark(Graphics graphics,PointF[] points,Color ink,Color contrast,float width,bool dashed){
   if(points.Length<3)return;
   using var edge=new Pen(ink,width);
   using var halo=new Pen(contrast,width+1.5f);
   if(dashed){
    edge.DashPattern=new[]{6f/edge.Width,4f/edge.Width};
    halo.DashPattern=new[]{6f/halo.Width,4f/halo.Width};
   }
   graphics.DrawPolygon(halo,points);
   graphics.DrawPolygon(edge,points);
  }
 }

 public partial class PreviewPanel {
  readonly CutContourGuides cutContourGuides=new();
  void DrawCutContour(Graphics graphics,Rectangle label)=>cutContourGuides.Draw(graphics,label,Settings);
 }

 public partial class MainForm {
  LabelCutContour labelCutContour;

  void EditCutContour(){
   if(!CanSwitchProjects())return;
   CommitInspectorIfFocused();
   CommitProjectNumber();
   var label=Read();
   var original=label.CutContour;
   decimal halfSide=(decimal)(Math.Min(label.Width,label.Height)/2);
   const string legend="Plná čiara označuje výsek. Prerušovaná čiara označuje bezpečný odstup.";
   using var window=FeatureForm("Obrys výseku…",640,400);
   window.Name="cutContourDialog";
   window.MinimumSize=new Size(500,350);
   window.MinimizeBox=false;
   var root=Rows();
   window.Controls.Add(root);
   var body=new TableLayoutPanel{ColumnCount=2,RowCount=1,Margin=Padding.Empty};
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
   body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   ManagementLayout.AddRow(root,body,SizeType.Percent);
   var viewport=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,0,8,0)};
   body.Controls.Add(viewport,0,0);
   var fields=ScrollRows(viewport);
   fields.Padding=Padding.Empty;

   var chooser=new ModernComboBox{Name="cutContourShape",DropDownStyle=ComboBoxStyle.DropDownList};
   foreach(string item in new[]{"Bez obrysu","Kruh","Ovál","Zaoblený obdĺžnik"})chooser.Items.Add(Loc.T(item));
   chooser.SelectedIndex=original==null?0:(int)original.Shape+1;
   StackField(fields,Loc.T("Tvar výseku"),chooser);
   var radiusFields=Stack();radiusFields.Padding=Padding.Empty;
   ManagementLayout.AddRow(fields,radiusFields);
   var radius=Number(radiusFields,"Polomer rohov (mm)",(decimal)(original?.CornerRadius??3),0,250,2);
   radius.Name="cutContourRadius";
   radius.Increment=.1m;
   var insetFields=Stack();insetFields.Padding=Padding.Empty;
   ManagementLayout.AddRow(fields,insetFields);
   var inset=Number(insetFields,"Bezpečný odstup (mm)",(decimal)(original?.SafeInset??0),0,250,2);
   inset.Name="cutContourSafeInset";
   inset.Increment=.1m;
   var circleNote=Description("Kruh sa vycentruje podľa kratšej strany etikety.");
   ManagementLayout.AddRow(fields,circleNote);
   var radiusNote=Description("");
   ManagementLayout.AddRow(fields,radiusNote);
   var guideNote=Description(legend);
   ManagementLayout.AddRow(fields,guideNote);
   var message=Description("");
   message.AccessibleRole=AccessibleRole.Alert;
   ManagementLayout.AddRow(fields,message);

   var sample=new CutContourSample(label){Dock=DockStyle.Fill,AccessibleName=Loc.T("Náhľad"),
    AccessibleDescription=Loc.T(legend),Name="cutContourPreview"};
   body.Controls.Add(sample,1,0);

   LabelCutContour result=null;
   var apply=Btn(Loc.T("Použiť"),delegate{
    var candidate=ReadContour();
    if(!Fits(candidate))return;
    try{candidate?.Validate();}
    catch(InvalidDataException ex){message.Text=ex.Message;return;}
    result=candidate;
    window.DialogResult=DialogResult.OK;
   });
   apply.Name="cutContourApply";
   var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
   cancel.Name="cutContourCancel";
   var footer=new UiMessageBox.ActionRow();
   footer.AddAction(apply);
   footer.AddAction(cancel);
   ManagementLayout.AddRow(root,footer);
   window.AcceptButton=apply;
   window.CancelButton=cancel;

   LabelCutContour ReadContour()=>chooser.SelectedIndex<=0?null:new LabelCutContour{
    Shape=(LabelCutShape)(chooser.SelectedIndex-1),CornerRadius=(double)radius.Value,SafeInset=(double)inset.Value
   };
   bool Fits(LabelCutContour candidate)=>candidate==null||candidate.SafeInset<(double)halfSide;
   void RefreshSelection(){
    var candidate=ReadContour();
    label.CutContour=candidate;
    bool rounded=candidate?.Shape==LabelCutShape.RoundedRectangle;
    radiusFields.Visible=rounded;
    insetFields.Visible=guideNote.Visible=candidate!=null;
    circleNote.Visible=candidate?.Shape==LabelCutShape.Circle;
    bool reducedRadius=rounded&&radius.Value>halfSide;
    radiusNote.Visible=reducedRadius;
    radiusNote.Text=reducedRadius?string.Format(Loc.T("Na tomto rozmere sa použije polomer {0:0.##} mm."),halfSide):"";
    bool valid=Fits(candidate);
    message.Text=valid?"":Loc.T("Bezpečný odstup musí byť menší než polovica kratšej strany etikety.");
    apply.Enabled=valid;
    sample.Invalidate();
   }
   chooser.SelectedIndexChanged+=delegate{RefreshSelection();};
   radius.ValueChanged+=delegate{RefreshSelection();};
   inset.ValueChanged+=delegate{RefreshSelection();};
   window.Shown+=delegate{chooser.Select();};
   RefreshSelection();
   ApplyColors(window);
   sample.BackColor=StudioTheme.Bg(dark);
   if(window.ShowDialog(this)!=DialogResult.OK){UpdatePreview();return;}
   if(original?.Shape==result?.Shape&&
      (result==null||original.CornerRadius==result.CornerRadius&&original.SafeInset==result.SafeInset))return;
   ChangeDocument(target=>target.CutContour=result);
  }

  sealed class CutContourSample : Control {
   readonly LabelSettings settings;
   readonly CutContourGuides guides=new();

   internal CutContourSample(LabelSettings settings){
    this.settings=settings;
    DoubleBuffered=true;
    ResizeRedraw=true;
    TabStop=false;
   }

   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);
    float scale=(float)Math.Min((Width-18)/settings.Width,(Height-18)/settings.Height);
    if(scale<=0)return;
    var size=new SizeF((float)settings.Width*scale,(float)settings.Height*scale);
    var page=new RectangleF((Width-size.Width)/2,(Height-size.Height)/2,size.Width,size.Height);
    e.Graphics.FillRectangle(Brushes.White,page);
    e.Graphics.DrawRectangle(Pens.SlateGray,page.X-1,page.Y-1,page.Width+2,page.Height+2);
    guides.Draw(e.Graphics,page,settings);
   }
  }
 }
}
