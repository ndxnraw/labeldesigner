using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string ProjectSheetTitle="Spoločný tlačový hárok";
  const string ProjectSheetSetupTitle="Rozloženie hárka…";
  const string ProjectSheetSlotHelp="Označte voľné políčka. Šrafovanie označuje neprístupné miesta.";
  const string ProjectSheetSummary="Etikety {0:N0} · Voľné políčka {1:N0}";

  void ShowProjectSheetDialog(IReadOnlyList<ProjectSheetSource> sources,LabelSettings format){
   IReadOnlyList<RectangleF> cells=Array.Empty<RectangleF>();
   var free=new HashSet<int>();
   string layoutError=null;
   bool settingSlots=false;
   OutputPlan plan=null;
   IReadOnlyDictionary<int,string> slotNames=null;
   using var dialog=FeatureForm(ProjectSheetTitle,950,660);
   dialog.Name="projectSheetDialog";
   dialog.MinimumSize=new Size(650,490);
   dialog.MinimizeBox=false;
   var area=Screen.FromControl(this).WorkingArea;
   dialog.ClientSize=new Size(Math.Min(dialog.ClientSize.Width,area.Width-24),Math.Min(dialog.ClientSize.Height,area.Height-60));

   var root=Rows();
   dialog.Controls.Add(root);
   var settings=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
   settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   var dimensions=Description("");
   dimensions.Dock=DockStyle.Fill;
   dimensions.TextAlign=ContentAlignment.MiddleLeft;
   settings.Controls.Add(dimensions,0,0);
   ManagementLayout.AddRow(root,settings);

   var columns=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
   columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,43));
   columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,57));
   ManagementLayout.AddRow(root,columns,SizeType.Percent);
   var left=Rows();
   left.Padding=Padding.Empty;
   columns.Controls.Add(left,0,0);

   var projects=Description("Otvorené etikety");
   ManagementLayout.AddRow(left,projects);
   var grid=new DataGridView{
    Name="projectSheetSources",AccessibleName=projects.Text,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
    AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,StandardTab=true,
    ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,
    AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,EditMode=DataGridViewEditMode.EditOnKeystrokeOrF2
   };
   grid.Columns.Add(new DataGridViewCheckBoxColumn{
    Name="selected",HeaderText=Loc.T("Zahrnúť"),AutoSizeMode=DataGridViewAutoSizeColumnMode.ColumnHeader
   });
   grid.Columns.Add(new DataGridViewTextBoxColumn{
    Name="project",HeaderText=Loc.T("Etiketa"),AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,
    MinimumWidth=68,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable
   });
   grid.Columns.Add(new DataGridViewTextBoxColumn{
    Name="quantity",HeaderText=Loc.T("Počet"),AutoSizeMode=DataGridViewAutoSizeColumnMode.ColumnHeader,
    MinimumWidth=54,MaxInputLength=5,SortMode=DataGridViewColumnSortMode.NotSortable,
    DefaultCellStyle=new DataGridViewCellStyle{Alignment=DataGridViewContentAlignment.MiddleRight}
   });
   foreach(var source in sources){
    int row=grid.Rows.Add(source.Quantity>0,source.Name,Math.Max(1,source.Quantity));
    grid.Rows[row].Cells["project"].ToolTipText=source.Name+" · "+SheetMm(source.Label.Width,source.Label.Height);
   }
   ManagementLayout.AddRow(left,grid,SizeType.Percent);

   var slotsLabel=Description(ProjectSheetSlotHelp);
   left.SizeChanged+=delegate{slotsLabel.MaximumSize=new Size(Math.Max(1,left.ClientSize.Width),0);};
   ManagementLayout.AddRow(left,slotsLabel);
   var slots=new CheckedListBox{
    Name="projectSheetSlots",AccessibleName=Loc.T("Voľné políčka hárka"),AccessibleDescription=slotsLabel.Text,
    CheckOnClick=true,IntegralHeight=false,MultiColumn=true,HorizontalScrollbar=true,ColumnWidth=68
   };
   slots.FontChanged+=delegate{slots.ColumnWidth=Math.Max(68,TextRenderer.MeasureText("10000",slots.Font).Width+32);};
   ManagementLayout.AddRow(left,slots,SizeType.Percent);

   var right=Rows();
   right.Padding=new Padding(8,0,0,0);
   columns.Controls.Add(right,1,0);
   var previewLabel=Description("Náhľad hárka");
   ManagementLayout.AddRow(right,previewLabel);
   var sheet=new ProjectSheetPage{
    Name="projectSheetPage",AccessibleName=previewLabel.Text,AccessibleDescription=slotsLabel.Text,
    TabStop=false,Margin=Padding.Empty
   };
   ManagementLayout.AddRow(right,sheet,SizeType.Percent);
   var slotDetails=new Label{AutoEllipsis=true,Height=Font.Height+4,Name="projectSheetSlotDetails",UseMnemonic=false};
   slotDetails.FontChanged+=delegate{slotDetails.Height=slotDetails.Font.Height+4;};
   ManagementLayout.AddRow(right,slotDetails);

   var statusLabel=Description("");
   statusLabel.Name="projectSheetStatus";
   root.SizeChanged+=delegate{statusLabel.MaximumSize=new Size(Math.Max(1,root.ClientSize.Width-root.Padding.Horizontal),0);};
   ManagementLayout.AddRow(root,statusLabel);
   var print=Btn(Loc.T("Tlačiť"),()=>TrySheetAction(()=>PrintProjectSheet(dialog,format,plan)),HeaderIcon.Print);
   print.Name="projectSheetPrint";
   var pdf=Btn(Loc.T("Exportovať PDF…"),()=>TrySheetAction(()=>ExportProjectSheet(dialog,plan)),HeaderIcon.Export);
   pdf.Name="projectSheetPdf";
   var preview=Btn(Loc.T("Pripraviť náhľad"),Prepare,HeaderIcon.Visibility);
   preview.Name="projectSheetPreview";
   var close=Btn(Loc.T("Zavrieť"),dialog.Close);
   var actions=new UiMessageBox.ActionRow();
   foreach(var action in new[]{preview,print,pdf,close})actions.AddAction(action);
   ManagementLayout.AddRow(root,actions);
   dialog.CancelButton=close;
   var setup=Btn(Loc.T(ProjectSheetSetupTitle),ChangeLayout,HeaderIcon.Settings);
   setup.Name="projectSheetSetup";
   settings.Controls.Add(setup,1,0);
   settings.SizeChanged+=delegate{dimensions.MaximumSize=new Size(Math.Max(1,settings.ClientSize.Width-setup.Width-setup.Margin.Horizontal),0);};

   grid.CurrentCellDirtyStateChanged+=delegate{
    if(grid.CurrentCell is DataGridViewCheckBoxCell&&grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
   };
   grid.CellBeginEdit+=delegate{DiscardPreview();};
   grid.CellValueChanged+=delegate{Update();};
   grid.CellEndEdit+=delegate{Update();};
   slots.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){
    if(settingSlots)return;
    if(e.NewValue==CheckState.Checked)free.Add(e.Index+1);
    else free.Remove(e.Index+1);
    Update();
   };
   slots.SelectedIndexChanged+=delegate{
    sheet.Highlight(slots.SelectedIndex);
    DescribeSlot();
   };
   sheet.SlotPressed+=index=>{
    slots.SelectedIndex=index;
    if(plan==null)slots.SetItemChecked(index,!slots.GetItemChecked(index));
    slots.Focus();
   };

   void TrySheetAction(Action action){
    try{action();}
    catch(Exception ex){
     string id=ex is BackgroundFailure failure?failure.DiagnosticId:DiagnosticLog.Write("project-sheet",ex);
     UiMessageBox.Show(dialog,UiFailure.Describe(ex,id),dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
    }
   }

   void ChangeLayout(){
    if(!grid.EndEdit())return;
    var changed=EditProjectSheetLayout(dialog,format);
    if(changed==null)return;
    var oldCells=cells;
    var oldFree=free.ToArray();
    format=changed;
    ReloadCells(0,oldCells,oldFree);
   }

   void ReloadCells(int firstFree,IReadOnlyList<RectangleF> previous=null,int[] previousFree=null){
    dimensions.Text=string.Format(Loc.T("Hárok {0} · Etiketa {1}"),
     SheetMm(format.PageWidth,format.PageHeight),SheetMm(format.Width,format.Height));
    try{
     cells=OutputPlan.ProjectSheetCells(format);
     layoutError=null;
    }catch(InvalidDataException ex){cells=Array.Empty<RectangleF>();layoutError=ex.Message;}

    settingSlots=true;
    slots.BeginUpdate();
    try{
     slots.Items.Clear();
     free.Clear();
     // When a used sheet's geometry changes, require explicit selection of its free cells.
     var oldFree=previous!=null&&previous.Count!=previousFree.Length
      ?previousFree.Select(slot=>previous[slot-1]).ToHashSet():null;
     for(int i=0;i<cells.Count;i++){
      bool available=oldFree!=null?oldFree.Contains(cells[i]):i>=firstFree;
      if(available)free.Add(i+1);
      slots.Items.Add((i+1).ToString(CultureInfo.CurrentCulture),available);
     }
    }finally{slots.EndUpdate();settingSlots=false;}
    sheet.SetLayout(format.PageWidth,format.PageHeight,cells,free);
    Update();
   }

   void DiscardPreview(){
    plan=null;
    slotNames=null;
    sheet.SetPreview(null,null);
    DescribeSlot();
    print.Enabled=pdf.Enabled=false;
   }

   void DescribeSlot(){
    int number=slots.SelectedIndex+1;
    string label=null;
    if(number>0){
     if(slotNames==null||!slotNames.TryGetValue(number,out label))
      label=Loc.T(free.Contains(number)?"Voľné políčko":"Preskočené políčko");
     slotDetails.Text=string.Format(Loc.T("Políčko {0} · {1}"),number,label);
    }else slotDetails.Text="";
   }

   List<ProjectSheetSource> ReadSelection(out long quantity,out string error){
    var selected=new List<ProjectSheetSource>();
    quantity=0;
    error=null;
    for(int i=0;i<sources.Count;i++){
     var row=grid.Rows[i];
     row.ErrorText="";
     if(row.Cells["selected"].Value is not true)continue;
     var source=sources[i];
     if(!int.TryParse(Convert.ToString(row.Cells["quantity"].Value),out int amount)||amount<1||amount>OutputPlan.MaxLabels)
      row.ErrorText=Loc.T("Neplatný počet etikiet");
     else{
      quantity+=amount;
      if(Math.Abs(source.Label.Width-format.Width)>.001||Math.Abs(source.Label.Height-format.Height)>.001)
       row.ErrorText=Loc.T("Etiketa má iné rozmery ako políčko hárka.");
      else selected.Add(source with{Quantity=amount});
     }
     if(row.ErrorText.Length>0)error??=source.Name+" — "+row.ErrorText;
    }
    return selected;
   }

   void Update(){
    DiscardPreview();
    var selected=ReadSelection(out long quantity,out string error);
    error=layoutError??error;
    if(error==null&&selected.Count==0)error=Loc.T("Vyberte aspoň jednu etiketu.");
    if(error==null&&quantity>free.Count)error=Loc.T("Na hárku nie je dosť voľných políčok.");
    statusLabel.Text=string.Format(Loc.T(ProjectSheetSummary),quantity,free.Count)
     +(error==null?"":Environment.NewLine+error);
    preview.Enabled=error==null;
   }

   void Prepare(){
    if(!grid.EndEdit())return;
    var selected=ReadSelection(out long quantity,out var error);
    if(error!=null||layoutError!=null||selected.Count==0||quantity>free.Count)return;
    TrySheetAction(()=>{
     var prepared=PrepareProjectSheet(dialog,format,selected,free.ToArray());
     if(prepared is not { } output)return;
     plan=output.Plan;
     sheet.SetPreview(output.Preview,plan);
     slotNames=plan.Placements.ToDictionary(placement=>placement.Slot,placement=>selected[placement.Record-1].Name);
     DescribeSlot();
     print.Enabled=pdf.Enabled=true;
    });
   }

   ReloadCells(format.Layout.FirstSlot);
   ApplyColors(dialog);
   dialog.Shown+=delegate{grid.Focus();};
   dialog.ShowDialog(this);
  }

  static string SheetMm(double width,double height)=>
   width.ToString("0.##",CultureInfo.CurrentCulture)+" × "+height.ToString("0.##",CultureInfo.CurrentCulture)+" mm";

  LabelSettings EditProjectSheetLayout(Form owner,LabelSettings format){
   using var dialog=FeatureForm("Rozloženie hárka",500,600);
   dialog.Name="projectSheetLayout";
   dialog.MinimizeBox=dialog.MaximizeBox=false;
   var root=Rows();
   dialog.Controls.Add(root);
   var content=new Panel();
   ManagementLayout.AddRow(root,content,SizeType.Percent);
   var scroll=ScrollRows(content);
   var fields=new TableLayoutPanel{ColumnCount=2,RowCount=5,AutoSize=true,Dock=DockStyle.Top};
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   ManagementLayout.AddRow(scroll,fields);

   NumericUpDown Field(string caption,string name,decimal value,int min,int max,int decimals,int column,int row){
    var stack=Stack();
    stack.Padding=new Padding(0,0,12,4);
    var field=Number(stack,caption,value,min,max,decimals);
    field.Name="projectSheet"+name;
    field.AccessibleName=Loc.T(caption);
    var label=(Label)stack.GetControlFromPosition(0,0);
    stack.SizeChanged+=delegate{label.MaximumSize=new Size(Math.Max(1,stack.ClientSize.Width-stack.Padding.Horizontal),0);};
    fields.Controls.Add(stack,column,row);
    return field;
   }

   var l=format.Layout;
   var width=Field("Šírka papiera (mm)","Width",(decimal)format.PageWidth,10,500,2,0,0);
   var height=Field("Výška papiera (mm)","Height",(decimal)format.PageHeight,10,500,2,1,0);
   var cols=Field("Stĺpce","Columns",l.Columns,1,100,0,0,1);
   var rows=Field("Riadky","Rows",l.Rows,1,100,0,1,1);
   var left=Field("Ľavý okraj (mm)","Left",(decimal)l.Left,0,1000,2,0,2);
   var right=Field("Pravý okraj (mm)","Right",(decimal)l.Right,0,1000,2,1,2);
   var top=Field("Horný okraj (mm)","Top",(decimal)l.Top,0,1000,2,0,3);
   var bottom=Field("Dolný okraj (mm)","Bottom",(decimal)l.Bottom,0,1000,2,1,3);
   var gapX=Field("Vodorovná medzera (mm)","GapX",(decimal)l.HorizontalGap,0,1000,2,0,4);
   var gapY=Field("Zvislá medzera (mm)","GapY",(decimal)l.VerticalGap,0,1000,2,1,4);

   LabelSettings changed=null;
   var apply=Btn(Loc.T("Použiť"),delegate{
    var candidate=new LabelSettings{
     Width=format.Width,Height=format.Height,Dpi=format.Dpi,DarkMode=format.DarkMode,HideBarcode=true,
     UsePaper=true,PaperPreset="Custom",PageWidth=(double)width.Value,PageHeight=(double)height.Value,
     Layout=new SheetLayout{
      Enabled=true,Columns=(int)cols.Value,Rows=(int)rows.Value,Left=(double)left.Value,Right=(double)right.Value,
      Top=(double)top.Value,Bottom=(double)bottom.Value,HorizontalGap=(double)gapX.Value,VerticalGap=(double)gapY.Value
     }
    };
    try{
     OutputPlan.ProjectSheetCells(candidate);
     changed=candidate;
     dialog.DialogResult=DialogResult.OK;
    }catch(InvalidDataException ex){UiMessageBox.Show(dialog,ex.Message,dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   });
   var cancel=Btn(Loc.T("Zrušiť"),()=>dialog.DialogResult=DialogResult.Cancel);
   var actions=new UiMessageBox.ActionRow();
   actions.AddAction(apply);
   actions.AddAction(cancel);
   ManagementLayout.AddRow(root,actions);
   dialog.AcceptButton=apply;
   dialog.CancelButton=cancel;
   ApplyColors(dialog);
   return dialog.ShowDialog(owner)==DialogResult.OK?changed:null;
  }

  sealed class ProjectSheetPage : Panel {
   double width,height;
   IReadOnlyList<RectangleF> cells=Array.Empty<RectangleF>();
   IReadOnlySet<int> free=new HashSet<int>();
   HashSet<int> filled=new();
   Bitmap image;
   int highlighted=-1;

   internal ProjectSheetPage(){DoubleBuffered=true;ResizeRedraw=true;}
   internal event Action<int> SlotPressed;

   internal void SetLayout(double width,double height,IReadOnlyList<RectangleF> cells,IReadOnlySet<int> free){
    this.width=width;
    this.height=height;
    this.cells=cells;
    this.free=free;
    highlighted=-1;
    Invalidate();
   }

   internal void SetPreview(Bitmap bitmap,OutputPlan plan){
    image?.Dispose();
    image=bitmap;
    filled=plan?.Placements.Select(placement=>placement.Slot).ToHashSet()??new HashSet<int>();
    Invalidate();
   }

   internal void Highlight(int index){highlighted=index;Invalidate();}

   RectangleF Paper(){
    if(cells.Count==0||ClientSize.Width<=16||ClientSize.Height<=16)return RectangleF.Empty;
    float scale=(float)Math.Min((ClientSize.Width-16)/width,(ClientSize.Height-16)/height);
    float w=(float)width*scale,h=(float)height*scale;
    return new RectangleF((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
   }

   RectangleF Cell(RectangleF paper,int index){
    var cell=cells[index];
    float x=paper.Width/(float)width,y=paper.Height/(float)height;
    return new RectangleF(paper.X+cell.X*x,paper.Y+cell.Y*y,cell.Width*x,cell.Height*y);
   }

   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);
    var paper=Paper();
    if(paper.IsEmpty)return;
    var graphics=e.Graphics;
    graphics.FillRectangle(Brushes.White,paper);
    if(image!=null)graphics.DrawImage(image,paper);
    using var hatch=new HatchBrush(HatchStyle.ForwardDiagonal,Color.Gray,Color.WhiteSmoke);
    using var open=new Pen(Color.DimGray){DashStyle=DashStyle.Dash};
    using var edge=new Pen(Color.DimGray);
    using var focus=new Pen(StudioTheme.HighContrast?SystemColors.Highlight:Color.RoyalBlue,2);
    graphics.DrawRectangle(edge,paper.X,paper.Y,paper.Width,paper.Height);
    for(int i=0;i<cells.Count;i++){
     var bounds=Cell(paper,i);
     bool available=free.Contains(i+1);
     bool containsLabel=filled.Contains(i+1);
     if(!available)graphics.FillRectangle(hatch,bounds);
     graphics.DrawRectangle(i==highlighted?focus:available&&!containsLabel?open:edge,bounds.X,bounds.Y,bounds.Width,bounds.Height);
     if(!containsLabel&&bounds.Width>=Font.Height*2&&bounds.Height>=Font.Height+2){
      string number=(i+1).ToString(CultureInfo.CurrentCulture);
      TextRenderer.DrawText(graphics,number,Font,Rectangle.Round(bounds),Color.Black,Color.White,
       TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
     }
    }
   }

   protected override void OnMouseDown(MouseEventArgs e){
    base.OnMouseDown(e);
    if(e.Button!=MouseButtons.Left)return;
    var paper=Paper();
    if(!paper.Contains(e.Location))return;
    for(int i=0;i<cells.Count;i++){
     if(!Cell(paper,i).Contains(e.Location))continue;
     SlotPressed?.Invoke(i);
     break;
    }
   }

   protected override void Dispose(bool disposing){
    if(disposing){
     image?.Dispose();
     image=null;
    }
    base.Dispose(disposing);
   }
  }
 }
}
