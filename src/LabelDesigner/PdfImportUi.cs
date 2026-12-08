using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  LabelSettings ShowPdf(string path,Form owner){
   if(!RunWork(owner,"open-pdf","Načítavam PDF…",()=>PdfLabelSource.Open(path),out var source))return null;
   using var dialog=FeatureForm("Import etikety z PDF",960,640);
   dialog.Name="pdfImportDialog";
   dialog.Text+=" — "+Path.GetFileName(path);
   dialog.MinimizeBox=false;
   dialog.MinimumSize=new Size(650,460);
   var area=Screen.FromControl(owner).WorkingArea;
   dialog.Size=new Size(Math.Min(dialog.Width,area.Width),Math.Min(dialog.Height,area.Height));

   const string cropHelp="Ťahaním po náhľade vyberte výrez. Polohu a rozmery môžete zadať aj v milimetroch.";
   var layout=Rows();
   dialog.Controls.Add(layout);
   var pageStrip=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
   var pageLabel=Description("Strana");
   pageLabel.Anchor=AnchorStyles.Left;
   var page=new ClickWheelNumericUpDown{
    Name="pdfImportPage",AccessibleName=pageLabel.Text,Minimum=1,Maximum=source.PageCount,Value=1,Width=85
   };
   var pageInfo=Description("");
   pageInfo.Anchor=AnchorStyles.Left;
   pageStrip.Controls.AddRange(new Control[]{pageLabel,page,pageInfo});
   ManagementLayout.AddRow(layout,pageStrip);

   var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,69));
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,31));
   body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   ManagementLayout.AddRow(layout,body,SizeType.Percent);
   var preview=new PdfCropPreview{
    Name="pdfImportPreview",Dock=DockStyle.Fill,AccessibleName=Loc.T("Náhľad PDF"),
    AccessibleDescription=Loc.T(cropHelp),TabStop=false
   };
   body.Controls.Add(preview,0,0);
   var viewport=new Panel{Dock=DockStyle.Fill};
   body.Controls.Add(viewport,1,0);
   var sidebar=ScrollRows(viewport);
   ManagementLayout.AddRow(sidebar,Description(cropHelp));
   NumericUpDown CropField(string name,string title){
    var label=Description(title);
    ManagementLayout.AddRow(sidebar,label);
    var field=new ClickWheelNumericUpDown{
     Name=name,AccessibleName=label.Text,DecimalPlaces=2,Increment=.5m,Minimum=0
    };
    ManagementLayout.AddRow(sidebar,field);
    return field;
   }
   var cropX=CropField("pdfImportCropX","Výrez X (mm)");
   var cropY=CropField("pdfImportCropY","Výrez Y (mm)");
   var cropWidth=CropField("pdfImportCropWidth","Šírka výrezu (mm)");
   var cropHeight=CropField("pdfImportCropHeight","Výška výrezu (mm)");
   var fields=new[]{cropX,cropY,cropWidth,cropHeight};
   var statusLabel=Description("");
   statusLabel.Name="pdfImportStatus";
   layout.SizeChanged+=delegate{
    statusLabel.MaximumSize=new Size(Math.Max(1,layout.ClientSize.Width-layout.Padding.Horizontal),0);
   };
   ManagementLayout.AddRow(layout,statusLabel);

   SizeF pageSize=SizeF.Empty;
   int displayedPage=-1,cachedPage=-1;
   RectangleF cachedCrop=RectangleF.Empty;
   bool settingFields=false,loading=false;
   LabelSettings cached=null,result=null;
   double projectDpi=Dpis[Math.Max(0,dpi.SelectedIndex)];
   var actions=new UiMessageBox.ActionRow();
   Button AddAction(string name,string title,Action action,HeaderIcon? icon=null){
    var button=Btn(Loc.T(title),action,icon);
    button.Name=name;
    actions.AddAction(button);
    return button;
   }
   var open=AddAction("pdfImportOpen","Otvoriť v editore",()=>OpenInEditor(),HeaderIcon.Open);
   var save=AddAction("pdfImportSaveProject","Uložiť nový projekt…",()=>SaveProject(),HeaderIcon.Save);
   var template=AddAction("pdfImportSaveTemplate","Uložiť ako šablónu",()=>SaveTemplate(),HeaderIcon.Library);
   var close=AddAction("pdfImportClose","Zavrieť",()=>dialog.DialogResult=DialogResult.Cancel);
   ManagementLayout.AddRow(layout,actions);
   dialog.CancelButton=close;
   var fullPage=new ModernButton{
    Name="pdfImportFullPage",Text=Loc.T("Celá strana ako výrez"),AutoSize=true,FlatStyle=FlatStyle.Flat,
    MinimumSize=new Size(0,38)
   };
   var resetRow=new FlowLayoutPanel{AutoSize=true};
   resetRow.Controls.Add(fullPage);
   ManagementLayout.AddRow(sidebar,resetRow);

   RectangleF ReadCrop()=>new((float)cropX.Value,(float)cropY.Value,(float)cropWidth.Value,(float)cropHeight.Value);
   bool TryCrop(out RectangleF crop){
    const float rounding=.0051f;
    crop=ReadCrop();
    if(displayedPage<0||crop.Right>pageSize.Width+rounding||crop.Bottom>pageSize.Height+rounding)return false;
    crop=RectangleF.Intersect(crop,new RectangleF(PointF.Empty,pageSize));
    return crop.Width>=10&&crop.Height>=10&&crop.Width<=500&&crop.Height<=500;
   }
   void RefreshSelection(){
    bool ready=displayedPage>=0&&!loading;
    foreach(var field in fields)field.Enabled=ready;
    fullPage.Enabled=ready;
    bool valid=TryCrop(out var crop);
    preview.SetCrop(crop);
    open.Enabled=save.Enabled=ready&&valid;
    template.Enabled=ready&&valid&&workspace!=null;
    statusLabel.Text=ready&&!valid?Loc.T("Výrez musí byť vnútri strany a jeho rozmery musia byť od 10 do 500 mm."):"";
   }
   void SetCrop(RectangleF crop){
    settingFields=true;
    try{
     cropX.Value=(decimal)crop.X;
     cropY.Value=(decimal)crop.Y;
     cropWidth.Value=(decimal)crop.Width;
     cropHeight.Value=(decimal)crop.Height;
    }finally{settingFields=false;}
    RefreshSelection();
   }
   void LoadPage(){
    if(loading)return;
    int number=(int)page.Value-1;
    if(number==displayedPage)return;
    loading=true;
    RefreshSelection();
    try{
     if(!RunWork(dialog,"pdf-page-preview","Načítavam stranu PDF…",()=>
      (Size:source.PageSizeMm(number),Image:source.RenderPreview(number)),out var output)){
      if(displayedPage<0)dialog.DialogResult=DialogResult.Cancel;
      return;
     }
     displayedPage=number;
     pageSize=output.Size;
     cached=null;
     preview.SetPage(output.Image,pageSize);
     pageInfo.Text=string.Format(Loc.T("Strana {0} z {1} · {2}"),number+1,source.PageCount,
      SheetMm(pageSize.Width,pageSize.Height));
     cropX.Maximum=cropWidth.Maximum=Math.Ceiling((decimal)pageSize.Width*100)/100;
     cropY.Maximum=cropHeight.Maximum=Math.Ceiling((decimal)pageSize.Height*100)/100;
     SetCrop(new RectangleF(PointF.Empty,pageSize));
    }catch(Exception error){ShowError(error);}
    finally{
     if(displayedPage>=0)page.Value=displayedPage+1;
     loading=false;
     RefreshSelection();
    }
   }
   LabelSettings Prepare(){
    if(loading||!TryCrop(out var crop))return null;
    int number=displayedPage;
    if(cached!=null&&cachedPage==number&&cachedCrop==crop)return cached;
    if(!RunWork(dialog,"prepare-pdf-label","Pripravujem výrez PDF…",()=>
     source.CreateLabel(number,crop,projectDpi),out var project))return null;
    project.DarkMode=dark;
    cached=project;
    cachedPage=number;
    cachedCrop=crop;
    return project;
   }
   void ShowError(Exception error){
    string id=error is BackgroundFailure background?background.DiagnosticId:DiagnosticLog.Write("pdf-import",error);
    UiMessageBox.Show(dialog,UiFailure.Describe(error,id),dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
   }
   void OpenInEditor(){
    try{
     result=Prepare();
     if(result!=null)dialog.DialogResult=DialogResult.OK;
    }catch(Exception error){ShowError(error);}
   }
   void SaveProject(){
    try{
     using var picker=new SaveFileDialog{
      Filter=Loc.T("Nastavenie etikety (*.ean.xml)|*.ean.xml"),DefaultExt="ean.xml",
      SupportMultiDottedExtensions=true,FileName=Path.GetFileNameWithoutExtension(path)+".ean.xml",OverwritePrompt=false
     };
     if(showExportSave(picker,dialog)!=DialogResult.OK)return;
     if(!picker.FileName.EndsWith(".ean.xml",StringComparison.OrdinalIgnoreCase))
      throw new IOException(Loc.T("Uložte projekt s príponou .ean.xml."));
     if(File.Exists(picker.FileName))throw new IOException(Loc.T("Vyberte nový názov súboru."));
     var project=Prepare();
     if(project==null)return;
     Atomic(picker.FileName,file=>Engine.Save(file,project),overwrite:false);
     statusLabel.Text=Loc.T("Projekt bol uložený.");
    }catch(Exception error){ShowError(error);}
   }
   void SaveTemplate(){
    try{
     var project=Prepare();
     if(project!=null&&SaveLibraryTemplate(dialog,null,project))statusLabel.Text=Loc.T("Šablóna bola uložená.");
    }catch(Exception error){ShowError(error);}
   }

   foreach(var field in fields)field.ValueChanged+=delegate{if(!settingFields&&!loading)RefreshSelection();};
   fullPage.Click+=delegate{SetCrop(new RectangleF(PointF.Empty,pageSize));};
   preview.CropSelected+=SetCrop;
   page.ValueChanged+=delegate{LoadPage();};
   dialog.Shown+=delegate{LoadPage();page.Select();};
   RefreshSelection();
   ApplyColors(dialog);
   preview.BackColor=StudioTheme.Bg(dark);
   return dialog.ShowDialog(owner)==DialogResult.OK?result:null;
  }

  sealed class PdfCropPreview : Panel {
   Bitmap image;
   SizeF sizeMm;
   RectangleF crop,dragCrop;
   PointF dragStart;
   bool dragging;
   internal event Action<RectangleF> CropSelected;

   internal PdfCropPreview(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Cross;}
   internal void SetPage(Bitmap bitmap,SizeF size){
    image?.Dispose();
    image=bitmap;
    sizeMm=size;
    Invalidate();
   }
   internal void SetCrop(RectangleF rectangle){crop=rectangle;Invalidate();}

   RectangleF Paper(){
    if(image==null||ClientSize.Width<=16||ClientSize.Height<=16)return RectangleF.Empty;
    float scale=Math.Min((ClientSize.Width-16)/sizeMm.Width,(ClientSize.Height-16)/sizeMm.Height);
    float width=sizeMm.Width*scale,height=sizeMm.Height*scale;
    return new RectangleF((ClientSize.Width-width)/2,(ClientSize.Height-height)/2,width,height);
   }
   PointF ToMm(Point location,RectangleF paper)=>new(
    Math.Clamp((location.X-paper.X)*sizeMm.Width/paper.Width,0,sizeMm.Width),
    Math.Clamp((location.Y-paper.Y)*sizeMm.Height/paper.Height,0,sizeMm.Height));
   void UpdateDrag(Point location){
    var paper=Paper();
    if(paper.IsEmpty)return;
    var end=ToMm(location,paper);
    dragCrop=RectangleF.FromLTRB(Math.Min(dragStart.X,end.X),Math.Min(dragStart.Y,end.Y),
     Math.Max(dragStart.X,end.X),Math.Max(dragStart.Y,end.Y));
    Invalidate();
   }
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);
    var paper=Paper();
    if(paper.IsEmpty)return;
    e.Graphics.DrawImage(image,paper);
    var selected=RectangleF.Intersect(dragging?dragCrop:crop,new RectangleF(PointF.Empty,sizeMm));
    if(selected.Width<=0||selected.Height<=0)return;
    float scale=paper.Width/sizeMm.Width;
    var frame=new RectangleF(paper.X+selected.X*scale,paper.Y+selected.Y*scale,selected.Width*scale,selected.Height*scale);
    using var outside=new Region(paper);
    outside.Exclude(frame);
    using var shade=new SolidBrush(Color.FromArgb(125,Color.Black));
    e.Graphics.FillRegion(shade,outside);
    using var edge=new Pen(StudioTheme.HighContrast?SystemColors.Highlight:Color.RoyalBlue,2);
    e.Graphics.DrawRectangle(edge,frame.X,frame.Y,frame.Width,frame.Height);
   }
   protected override void OnMouseDown(MouseEventArgs e){
    base.OnMouseDown(e);
    var paper=Paper();
    if(e.Button!=MouseButtons.Left||!paper.Contains(e.Location))return;
    dragStart=ToMm(e.Location,paper);
    dragCrop=RectangleF.Empty;
    Capture=dragging=true;
   }
   protected override void OnMouseMove(MouseEventArgs e){
    base.OnMouseMove(e);
    if(dragging)UpdateDrag(e.Location);
   }
   protected override void OnMouseUp(MouseEventArgs e){
    base.OnMouseUp(e);
    if(!dragging||e.Button!=MouseButtons.Left)return;
    UpdateDrag(e.Location);
    Capture=dragging=false;
    if(dragCrop.Width>0&&dragCrop.Height>0)CropSelected?.Invoke(dragCrop);
    Invalidate();
   }
   protected override void OnMouseCaptureChanged(EventArgs e){
    base.OnMouseCaptureChanged(e);
    if(Capture||!dragging)return;
    dragging=false;
    Invalidate();
   }
   protected override void Dispose(bool disposing){
    if(disposing)image?.Dispose();
    base.Dispose(disposing);
   }
  }
 }
}
