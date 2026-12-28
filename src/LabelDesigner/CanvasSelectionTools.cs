using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety;

public partial class PreviewPanel {
 internal Rectangle WorkArea{
  get{
   var rect=ClientRectangle;
   if(Compact&&ShowRulers)rect=Rectangle.FromLTRB(RulerWidth,RulerHeight,rect.Right,rect.Bottom);
   return Rectangle.Inflate(rect,-4,-4);
  }
 }
}

public partial class MainForm {
 Panel objectTools;
 readonly Dictionary<string,ModernButton> canvasActions=new();
 readonly List<string> hiddenActions=new();
 UiContextMenuStrip actionMenu;
 bool positioningActions;

 static (string Title,HeaderIcon Icon) ActionInfo(string command)=>command switch{
  "duplicate"=>("Duplikovať",HeaderIcon.Duplicate),
  "lock"=>("Zamknúť",HeaderIcon.Lock),
  "unlock"=>("Odomknúť",HeaderIcon.Unlock),
  "group"=>("Zoskupiť",HeaderIcon.Group),
  "ungroup"=>("Rozoskupiť",HeaderIcon.Ungroup),
  "align"=>("Zarovnanie",HeaderIcon.Align),
  "spaceX"=>("Vodorovné rozostupy",HeaderIcon.SpaceX),
  "spaceY"=>("Zvislé rozostupy",HeaderIcon.SpaceY),
  "front"=>("Do popredia",HeaderIcon.Front),
  "back"=>("Do pozadia",HeaderIcon.Back),
  "delete"=>("Odstrániť prvok",HeaderIcon.Delete),
  "more"=>("Ďalšie možnosti",HeaderIcon.More),
  _=>throw new ArgumentOutOfRangeException(nameof(command))
 };

 void BuildSelectionTools(){
  objectTools=new Panel{Name="canvasSelectionTools",Visible=false,TabStop=false,
   AccessibleRole=AccessibleRole.ToolBar,BorderStyle=BorderStyle.FixedSingle};
  preview.Controls.Add(objectTools);
  actionMenu=new UiContextMenuStrip();
  objectTools.Disposed+=delegate{actionMenu.Dispose();};
  foreach(string command in new[]{"duplicate","lock","unlock","group","ungroup","align","spaceX","spaceY","front","back","delete","more"}){
   var button=new ModernButton{Name="object-"+command,FlatStyle=FlatStyle.Flat,
    Glyph=ActionInfo(command).Icon,IconOnly=true,TabIndex=canvasActions.Count,Visible=false,
    AccessibleRole=command is "align" or "more"?AccessibleRole.ButtonMenu:AccessibleRole.PushButton};
   button.Click+=delegate{RunSelectionAction(command);};
   objectTools.Controls.Add(button);
   canvasActions.Add(command,button);
  }
  preview.CopyDropped+=DuplicateSelection;
  preview.InteractionChanged+=PositionSelectionTools;
  preview.ImageCropModeChanged+=active=>{
   if(!active)LabelSelectionTools();
   PositionSelectionTools();
  };
  preview.Scroll+=delegate{PositionSelectionTools();};
  preview.ZoomChanged+=delegate{PositionSelectionTools();};
  preview.SizeChanged+=delegate{PositionSelectionTools();};
  preview.FontChanged+=delegate{PositionSelectionTools();};
  Shown+=delegate{LabelSelectionTools();PositionSelectionTools();};
  LabelSelectionTools();
 }

 void LabelSelectionTools(){
  if(objectTools==null)return;
  objectTools.AccessibleName=Loc.T("Nástroje výberu");
  if(!preview.IsCroppingImage)
   preview.AccessibleDescription=Loc.T("Šípky posunú výber o 0,1 mm, so Shift o 1 mm. Tab otvorí nástroje výberu.");
  foreach(var (name,button) in canvasActions){
   string title=Loc.T(ActionInfo(name).Title);
   button.AccessibleName=title;
   string key=name=="delete"?"  Del":name=="duplicate"&&workspace!=null&&!EditorShortcuts.ContainsValue(Keys.Control|Keys.D)?"  Ctrl+D":"";
   headerTips.SetToolTip(button,title+key);
  }
 }

 void RunSelectionAction(string command){
  if(preview.HasPendingCanvasOperation||inlineText!=null)return;
  if(command is "align" or "more"){
   PrepareFeatureMenu(actionMenu);
   actionMenu.Font=objectTools.Font;
   if(command=="align")AddAlignmentChoices(actionMenu.Items);
   else foreach(var name in hiddenActions){
    var info=ActionInfo(name);
    var item=FeatureItem(info.Title,info.Icon,name=="align"?null:()=>RunSelectionAction(name));
    if(name=="align")AddAlignmentChoices(item.DropDownItems);
    actionMenu.Items.Add(item);
   }
   var button=canvasActions[command];
   actionMenu.Show(button,new Point(0,button.Height));
   return;
  }
  try{
   preview.Focus();
   switch(command){
    case "duplicate":DuplicateSelection(2,2);break;
    case "delete":RemoveSelected();break;
    default:Arrange(command);break;
   }
  }catch(Exception ex){Error(ex);}
 }
 void AddAlignmentChoices(ToolStripItemCollection items){
  void Add(string name,string title){
   var item=FeatureItem(title,HeaderIcon.Align,()=>RunSelectionAction(name));
   item.Name="align-"+name;
   items.Add(item);
  }
  if(preview.Selection.Count>1){
   Add("left","Zarovnať vľavo");Add("centerX","Vodorovné stredy");Add("right","Zarovnať vpravo");
   Add("top","Zarovnať hore");Add("centerY","Zvislé stredy");Add("bottom","Zarovnať dole");
   items.Add(new ToolStripSeparator());
  }
  Add("labelX","Na stred etikety vodorovne");Add("labelY","Na stred etikety zvisle");
 }

 void PositionSelectionTools(){
  if(objectTools==null||objectTools.IsDisposed||preview.IsDisposed||positioningActions||Disposing)return;
  positioningActions=true;
  try{
   var selected=preview.Selection;
   var area=preview.WorkArea;
   int side=Math.Max(LogicalToDeviceUnits(33),objectTools.Font.Height+12);
   int height=side+8;
   if(preview.Settings==null||preview.Image==null||preview.HasPendingCanvasOperation||inlineText!=null||
      selected.Count==0||selected.Exists(i=>preview.HiddenElements.Contains(i)||preview.Element(i)==null)||
      area.Width<side+8||area.Height<height){
    objectTools.Hide();return;
   }
   var frame=preview.SelectionArea();
   if(!frame.IntersectsWith(area)){objectTools.Hide();return;}
   bool locked=selected.Exists(i=>Elements.Locked(preview.Settings,i));
   bool movable=MovableSelection();
   var actions=new List<string>();
   if(movable)actions.Add("duplicate");
   actions.Add(locked?"unlock":"lock");
   if(!locked){
    if(movable&&selected.Count>1)actions.Add(SelectedVisibilityGroup()==null?"group":"ungroup");
    if(movable)actions.Add("align");
    if(movable&&selected.Count>=3){actions.Add("spaceX");actions.Add("spaceY");}
    actions.Add("front");actions.Add("back");actions.Add("delete");
   }
   int count=Math.Max(1,(area.Width-5)/(side+3));
   hiddenActions.Clear();
   if(actions.Count>count){
    hiddenActions.AddRange(actions.Skip(count-1));
    actions.RemoveRange(count-1,actions.Count-count+1);
    actions.Add("more");
   }
   int width=actions.Count*(side+3)+5;
   int left=Math.Clamp(frame.Left+(frame.Width-width)/2,area.Left,area.Right-width);
   int gap=LogicalToDeviceUnits(13);
   int above=frame.Top-gap-height,below=frame.Bottom+gap;
   var rotation=preview.RotationHandle();
   if(!rotation.IsEmpty&&rotation.X>=left-gap&&rotation.X<=left+width+gap){
    if(rotation.Y<frame.Top)above=Math.Min(above,(int)rotation.Y-gap-height);
    else if(rotation.Y>frame.Bottom)below=Math.Max(below,(int)rotation.Y+gap);
   }
   var position=preview.ToolsPosition(area,frame,rotation,left,width,height,above,below,gap);
   objectTools.SuspendLayout();
   try{
    objectTools.SetBounds(position.X,position.Y,width,height);
    foreach(var (name,button) in canvasActions){
     int slot=actions.IndexOf(name);
     if(slot>=0)button.SetBounds(3+slot*(side+3),3,side,side);
     button.Visible=slot>=0;
    }
    objectTools.Show();
   }finally{objectTools.ResumeLayout(false);}
  }finally{positioningActions=false;}
 }
}
