using System;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  internal const string ImageCropInstructions="Výrez zmeníte ťahaním úchytov. Obrázok posuniete potiahnutím v ráme. Enter potvrdí, Esc zruší.";
  const string ImageCropTitle="Upraviť výrez…";
  const string ReplaceCanvasImageTitle="Nahradiť obrázok…";
  TableLayoutPanel imageInspectorActions;
  Button cropImageAction,replaceImageAction;

  void AddCanvasImageCropControls(TableLayoutPanel area){
   var row=new FlowLayoutPanel{
    Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty,Visible=false,
    AccessibleName=Loc.T(ImageCropTitle),Name="imageCropControls"
   };
   var instructions=new Label{AutoSize=true,UseMnemonic=false,Text=Loc.T(ImageCropInstructions),Margin=new Padding(8,4,8,2)};
   row.Controls.Add(instructions);
   row.SetFlowBreak(instructions,true);
   area.SizeChanged+=delegate{instructions.MaximumSize=new Size(Math.Max(1,area.ClientSize.Width-16),0);};
   row.Controls.Add(NamedEditorButton("imageCropApply","Použiť výrez",()=>preview.FinishImageCrop(true),HeaderIcon.Check));
   row.Controls.Add(NamedEditorButton("imageCropReset","Obnoviť výrez",preview.ResetImageCrop,HeaderIcon.Undo));
   row.Controls.Add(NamedEditorButton("imageCropCancel","Zrušiť",()=>preview.FinishImageCrop(false)));
   area.Controls.Add(row,0,2);
   preview.ImageCropModeChanged+=active=>row.Visible=active;
   preview.ImageCropRequested+=BeginImageCrop;
   preview.ImageCropApplied+=ApplyImageCrop;
  }

  void AddImageInspectorActions(TableLayoutPanel inspector){
   imageInspectorActions=Stack();
   imageInspectorActions.Padding=Padding.Empty;
   imageInspectorActions.Visible=false;
   cropImageAction=NamedEditorButton("cropImage",ImageCropTitle,()=>BeginImageCrop(preview.SelectedIndex),HeaderIcon.Image);
   replaceImageAction=NamedEditorButton("replaceImage",ReplaceCanvasImageTitle,()=>ReplaceImage(preview.SelectedIndex),HeaderIcon.Image);
   StackAdd(imageInspectorActions,cropImageAction);
   StackAdd(imageInspectorActions,replaceImageAction);
   StackAdd(inspector,imageInspectorActions);
  }

  bool IsAuthoredImage(int index)=>index<=-3&&-3-index<symbols.Count&&
   PreviewPanel.IsStaticImage(symbols[-3-index]);

  void SyncImageInspector(int index){
   imageInspectorActions.Visible=IsAuthoredImage(index);
   replaceImageAction.Enabled=CanReplaceImage(index);
   cropImageAction.Enabled=replaceImageAction.Enabled&&!preview.HiddenElements.Contains(index);
  }

  void BeginImageCrop(int index){
   if(!CanReplaceImage(index))return;
   try{
    CommitInspectorIfFocused();
    timer.Stop();
    UpdatePreview();
    if(preview.HiddenElements.Contains(index))return;
    preview.SelectElement(index);
    preview.StartImageCrop(index,symbols[-3-index].Image);
   }catch(Exception ex){Error(ex);}
  }

  void ApplyImageCrop(int index,ImageContent image){
   if(!CanReplaceImage(index))return;
   try{
    Assets.Validate(image);
    ChangeDocument(label=>label.Symbols[-3-index].Image=image);
    preview.SelectElement(index);
    preview.Focus();
   }catch(Exception ex){Error(ex);}
  }
 }
}
