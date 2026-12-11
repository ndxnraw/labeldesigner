using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety {
 public partial class MainForm {
  const string LayoutVariantsTitle="Varianty rozloženia…";
  const string VariantGeometryHint="Náhľad variantu · rozmery a polohu upravíte v správe variantov.";
  List<LabelLayoutVariant> labelLayoutVariants=new();
  string activeLayoutVariantId;
  ModernButton canvasLayoutVariant;
  UiContextMenuStrip canvasLayoutMenu;
  bool LayoutVariantPreviewActive=>activeLayoutVariantId!=null;

  void AddLayoutVariantControls(FlowLayoutPanel controls){
   canvasLayoutMenu=new UiContextMenuStrip();
   canvasLayoutVariant=NamedEditorButton("canvasLayoutVariant","Varianty",ShowCanvasLayouts,HeaderIcon.Panels);
   canvasLayoutVariant.AccessibleRole=AccessibleRole.ButtonMenu;
   controls.Controls.Add(canvasLayoutVariant);
   RefreshCanvasLayout();
  }

  void ShowCanvasLayouts(){
   while(canvasLayoutMenu.Items.Count>0){
    var previous=canvasLayoutMenu.Items[0];
    canvasLayoutMenu.Items.RemoveAt(0);
    previous.Dispose();
   }
   if(labelLayoutVariants.Count>0){
    canvasLayoutMenu.Items.Add(CanvasChoice(Loc.T("Základné rozloženie"),null));
    foreach(var item in labelLayoutVariants)canvasLayoutMenu.Items.Add(CanvasChoice(item.ToString(),item.Id));
    canvasLayoutMenu.Items.Add(new ToolStripSeparator());
   }
   canvasLayoutMenu.Items.Add(Loc.T("Spravovať varianty…"),null,delegate{ManageLayoutVariants();});
   canvasLayoutMenu.Show(canvasLayoutVariant,Point.Empty,ToolStripDropDownDirection.AboveRight);

   ToolStripMenuItem CanvasChoice(string text,string id){
    var item=new ToolStripMenuItem(text){Checked=id==activeLayoutVariantId};
    item.Click+=delegate{SelectLayoutVariant(id);};
    return item;
   }
  }

  void RefreshCanvasLayout(){
   var selected=labelLayoutVariants.Find(item=>item.Id==activeLayoutVariantId);
   if(selected==null)activeLayoutVariantId=null;
   if(canvasLayoutVariant==null)return;
   canvasLayoutVariant.Text=Loc.T("Varianty");
   var caption=Loc.T(LayoutVariantsTitle);
   if(labelLayoutVariants.Count>0)caption+=" · "+(selected?.ToString()??Loc.T("Základné rozloženie"));
   canvasLayoutVariant.AccessibleName=caption;
   headerTips.SetToolTip(canvasLayoutVariant,caption);
  }

  void SelectLayoutVariant(string id){
   CommitInspectorIfFocused();
   activeLayoutVariantId=id;
   RefreshCanvasLayout();
   preview.HighlightedSafetyZone=null;
   timer.Stop();
   UpdatePreview();
  }

  LabelSettings ProjectEditorLayout(LabelSettings template)=>LayoutVariantPreviewActive?
   LabelLayoutVariant.Project(template,activeLayoutVariantId):template;

  sealed record VariantMediaChoice(string Printer,string Profile){
   public override string ToString()=>Printer==null?Loc.T("Rozmery dokumentu"):Printer+" · "+Profile;
  }

  void ManageLayoutVariants(){
   try{
    CommitInspectorIfFocused();
    var template=Read();
    using var window=FeatureForm(LayoutVariantsTitle,770,460);
    window.MinimumSize=new Size(650,390);
    var root=Rows();window.Controls.Add(root);
    ManagementLayout.AddRow(root,Description("Rozloženie a profil média sa ukladajú do tej istej šablóny. Obsah a štýly sú spoločné."));
    var list=new ListBox{Dock=DockStyle.Fill,Name="layoutVariants",AccessibleName=Loc.T(LayoutVariantsTitle),
     IntegralHeight=false,HorizontalScrollbar=true};
    ManagementLayout.AddRow(root,list,SizeType.Percent);
    var media=Description("");
    ManagementLayout.AddRow(root,media);
    var actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
    ManagementLayout.AddRow(root,actions);

    string chosen=activeLayoutVariantId;
    bool changed=false;
    ScenarioFinding finding=null;
    Button AddAction(string name,string title,Action action){
     var button=Btn(Loc.T(title),delegate{try{action();}catch(Exception ex){Error(ex);}});
     button.Name=name;
     actions.Controls.Add(button);
     return button;
    }
    Button add=null,edit=null,remove=null,check=null;
    add=AddAction("addLayoutVariant","Pridať variant zmenou rozmerov…",delegate{
     ShowResizeWizard(window,LabelLayoutVariant.Project(template,null),"Pridať variant…",(owner,resized)=>{
      int number=1;
      string name;
      do{name=string.Format(Loc.T("Variant {0}"),number++);}
      while(template.LayoutVariants.Exists(item=>string.Equals(item.Name,name,StringComparison.OrdinalIgnoreCase)));
      var seed=LabelLayoutVariant.Capture(resized,name);
      var result=EditLayoutVariant(owner,template,resized,seed);
      if(result==null)return false;
      template.LayoutVariants.Add(result);
      changed=true;
      RefreshList(result.Id);
      return true;
     });
    });
    edit=AddAction("editLayoutVariant","Upraviť",delegate{
     if(list.SelectedItem is not LabelLayoutVariant item)return;
     var geometry=LabelLayoutVariant.Project(template,item.Id);
     var result=EditLayoutVariant(window,template,geometry,item);
     if(result==null)return;
     template.LayoutVariants[template.LayoutVariants.IndexOf(item)]=result;
     changed=true;
     RefreshList(result.Id);
    });
    remove=AddAction("removeLayoutVariant","Odstrániť",delegate{
     if(list.SelectedItem is not LabelLayoutVariant item)return;
     template.LayoutVariants.Remove(item);
     if(chosen==item.Id)chosen=null;
     changed=true;
     RefreshList(null);
    });
    string SelectedId()=>(list.SelectedItem as LabelLayoutVariant)?.Id;
    void ShowSelection(){chosen=SelectedId();window.DialogResult=DialogResult.OK;}
    AddAction("showLayoutVariant","Zobraziť na plátne",ShowSelection);
    check=AddAction("checkLayoutVariantScenarios","Skontrolovať všetky scenáre",delegate{
     finding=ReviewScenarioLayouts(window,LabelLayoutVariant.Project(template,SelectedId()),list.SelectedItem.ToString());
     if(finding!=null)ShowSelection();
    });
    var apply=Btn(Loc.T("Použiť"),()=>window.DialogResult=DialogResult.OK);
    apply.Name="applyLayoutVariants";
    var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
    var footer=new UiMessageBox.ActionRow();footer.AddAction(apply);footer.AddAction(cancel);
    ManagementLayout.AddRow(root,footer);
    window.AcceptButton=apply;window.CancelButton=cancel;
    list.SelectedIndexChanged+=delegate{UpdateActions();};
    list.DoubleClick+=delegate{edit.PerformClick();};
    RefreshList(chosen);
    ApplyColors(window);
    if(window.ShowDialog(this)!=DialogResult.OK)return;
    if(changed)ChangeDocument(label=>label.LayoutVariants=template.LayoutVariants);
    if(chosen!=activeLayoutVariantId)SelectLayoutVariant(chosen);
    if(finding!=null)NavigateScenarioFinding(finding);

    void RefreshList(string id){
     list.BeginUpdate();
     try{
      list.Items.Clear();
      list.Items.Add(Loc.T("Základné rozloženie"));
      list.Items.AddRange(template.LayoutVariants.ToArray());
      list.SelectedIndex=template.LayoutVariants.FindIndex(item=>item.Id==id)+1;
     }finally{list.EndUpdate();}
     UpdateActions();
    }
    void UpdateActions(){
     var item=list.SelectedItem as LabelLayoutVariant;
     media.Text=LayoutVariantMediaCaption(item);
     add.Enabled=template.LayoutVariants.Count<LabelLayoutVariant.MaximumCount;
     edit.Enabled=remove.Enabled=item!=null;
     check.Enabled=template.Scenarios.Count>0;
    }
   }catch(Exception ex){Error(ex);}
  }

  LabelLayoutVariant EditLayoutVariant(Form owner,LabelSettings template,LabelSettings geometry,LabelLayoutVariant seed){
   using var window=FeatureForm("Upraviť variant rozloženia",860,585);
   window.MinimumSize=new Size(730,480);
   var root=Rows();window.Controls.Add(root);
   var fields=Stack();fields.Padding=Padding.Empty;
   var name=Input(fields,"Názov variantu",seed.Name);
   name.Name="layoutVariantName";name.MaxLength=80;
   var profile=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="layoutVariantMediaProfile",
    AccessibleName=Loc.T("Profil média")};
   StackField(fields,Loc.T("Profil média"),profile);
   profile.Items.Add(new VariantMediaChoice(null,null));
   var selectedMedia=new VariantMediaChoice(seed.Printer,seed.MediaProfile);
   foreach(var item in ReadLayoutVariantProfiles()){
    var choice=new VariantMediaChoice(item.Printer,item.DisplayName);
    profile.Items.Add(choice);
    if(string.Equals(choice.Printer,seed.Printer,StringComparison.OrdinalIgnoreCase)&&
       string.Equals(choice.Profile,seed.MediaProfile,StringComparison.OrdinalIgnoreCase))selectedMedia=choice;
   }
   if(!profile.Items.Contains(selectedMedia))profile.Items.Add(selectedMedia);
   profile.SelectedItem=selectedMedia;
   var width=new ClickWheelNumericUpDown{Name="layoutVariantWidth",Minimum=10,Maximum=500,DecimalPlaces=3,Value=(decimal)seed.Width};
   var height=new ClickWheelNumericUpDown{Name="layoutVariantHeight",Minimum=10,Maximum=500,DecimalPlaces=3,Value=(decimal)seed.Height};
   InspectorPair(fields,Loc.T("Šírka etikety (mm)"),width,Loc.T("Výška etikety (mm)"),height);
   ManagementLayout.AddRow(root,fields);

   const string geometryTitle="Prvky a zvislé skupiny";
   ManagementLayout.AddRow(root,Description(geometryTitle));
   var table=new DataGridView{Name="layoutVariantGeometry",AccessibleName=Loc.T(geometryTitle),
    AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,MultiSelect=false,
    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
   foreach(string key in new[]{"Prvok","X (mm)","Y (mm)","Šírka (mm)","Výška (mm)","Rotácia","Zvislý rozostup (mm)"}){
    var column=new DataGridViewTextBoxColumn{HeaderText=Loc.T(key),SortMode=DataGridViewColumnSortMode.NotSortable};
    column.DefaultCellStyle.Format="0.###";
    table.Columns.Add(column);
   }
   table.Columns[0].ReadOnly=true;
   table.Columns[0].FillWeight=230;
   table.Columns[6].Visible=geometry.VerticalStacks.Count>0;
   var displayed=LabelLayoutVariant.Capture(geometry,null);
   foreach(var item in displayed.Elements){
    int index=item.Index;
    string caption=VariantElementCaption(geometry,index);
    bool locked=Elements.Locked(geometry,index);
    if(locked)caption+=" · "+Loc.T("Zamknuté");
    var row=table.Rows[table.Rows.Add(caption,item.X,item.Y,item.Width,item.Height,item.Rotation,null)];
    row.Tag=item;
    bool inStack=VerticalStack.ForElement(geometry,index)!=null;
    row.Cells[1].ReadOnly=row.Cells[2].ReadOnly=locked||inStack;
    row.Cells[3].ReadOnly=row.Cells[4].ReadOnly=locked||!LabelLayoutVariant.CanResizeFrame(geometry,index);
    row.Cells[5].ReadOnly=locked;
    row.Cells[6].ReadOnly=true;
   }
   foreach(var frame in displayed.Stacks){
    var stack=geometry.VerticalStacks.Find(item=>item.Group==frame.Group);
    int first=stack.Order[0];
    string caption=Loc.T("Zvislá skupina")+" · "+VariantElementCaption(geometry,first);
    var row=table.Rows[table.Rows.Add(caption,frame.X,frame.Y,frame.Width,frame.Height,null,frame.Gap)];
    row.Tag=frame;
    row.Cells[5].ReadOnly=true;
   }
   ManagementLayout.AddRow(root,table,SizeType.Percent);
   var message=Description("");ManagementLayout.AddRow(root,message);
   LabelLayoutVariant accepted=null;
   var save=Btn(Loc.T("Použiť"),delegate{
    try{
     string value=name.Text.Trim();
     if(value.Length==0||value.IndexOfAny(new[]{'\r','\n','\t'})>=0||
        template.LayoutVariants.Exists(item=>item.Id!=seed.Id&&string.Equals(item.Name.Trim(),value,StringComparison.OrdinalIgnoreCase))){
      message.Text=Loc.T("Zadajte jedinečný názov variantu.");name.Focus();return;
     }
     if(!table.EndEdit())return;
     var next=seed.Copy();
     next.Name=value;next.Width=(double)width.Value;next.Height=(double)height.Value;
     var media=(VariantMediaChoice)profile.SelectedItem;
     next.Printer=media.Printer;next.MediaProfile=media.Profile;
     foreach(DataGridViewRow row in table.Rows){
      if(row.Tag is LayoutVariantElement element){
       var placement=ReadElement(row,element);
       if(placement==null)continue;
       next.Elements.RemoveAll(item=>item.Index==element.Index);
       next.Elements.Add(placement);
      }else if(row.Tag is LayoutVariantStack stack){
       var frame=ReadStack(row,stack);
       if(frame==null)continue;
       next.Stacks.RemoveAll(item=>item.Group==stack.Group);
       next.Stacks.Add(frame);
      }
     }
     var original=template.LayoutVariants;
     template.LayoutVariants=new List<LabelLayoutVariant>(original);
     try{
      template.LayoutVariants.RemoveAll(item=>item.Id==next.Id);
      template.LayoutVariants.Add(next);
      Engine.ValidateDraft(LabelLayoutVariant.Project(template,next.Id));
      Engine.ValidateDraft(template);
     }finally{template.LayoutVariants=original;}
     accepted=next;
     window.DialogResult=DialogResult.OK;
    }catch(Exception ex){message.Text=ex.Message;}
   });
   var cancel=Btn(Loc.T("Zrušiť"),()=>window.DialogResult=DialogResult.Cancel);
   var footer=new UiMessageBox.ActionRow();footer.AddAction(save);footer.AddAction(cancel);
   ManagementLayout.AddRow(root,footer);
   window.AcceptButton=save;window.CancelButton=cancel;
   ApplyColors(window);
   return window.ShowDialog(owner)==DialogResult.OK?accepted:null;

   double Metric(DataGridViewRow row,int column,double minimum,double maximum){
    if(double.TryParse(Convert.ToString(row.Cells[column].Value),NumberStyles.Float,CultureInfo.CurrentCulture,out double value)&&
       double.IsFinite(value)&&value>=minimum&&value<=maximum)return value;
    table.CurrentCell=row.Cells[column];table.Focus();
    throw new InvalidOperationException(string.Format(Loc.T("Zadajte platnú hodnotu pre {0}."),table.Columns[column].HeaderText));
   }
   LayoutVariantElement ReadElement(DataGridViewRow row,LayoutVariantElement previous){
    var item=previous.Copy();
    var shape=item.Index<=-3?geometry.Symbols[-3-item.Index].Shape:null;
    item.X=Metric(row,1,-500,500);item.Y=Metric(row,2,-500,500);
    item.Width=Metric(row,3,1,500);
    item.Height=Metric(row,4,shape?.IsLine==true?ShapeContent.MinimumLineThickness:1,500);
    item.Rotation=ElementTransform.Normalize(Metric(row,5,0,360));
    return item.X!=previous.X||item.Y!=previous.Y||item.Width!=previous.Width||
     item.Height!=previous.Height||item.Rotation!=previous.Rotation?item:null;
   }
   LayoutVariantStack ReadStack(DataGridViewRow row,LayoutVariantStack previous){
    var item=previous.Copy();
    item.X=Metric(row,1,0,500);item.Y=Metric(row,2,0,500);
    item.Width=Metric(row,3,1,500);item.Height=Metric(row,4,1,500);item.Gap=Metric(row,6,0,500);
    return item.X!=previous.X||item.Y!=previous.Y||item.Width!=previous.Width||item.Height!=previous.Height||item.Gap!=previous.Gap?item:null;
   }
  }

  static string VariantElementCaption(LabelSettings geometry,int index){
   if(index==-1)return QuickPrint.Name(geometry,index);
   if(index<=-3)return geometry.Symbols[-3-index].Name+" "+(-2-index);
   string text=geometry.Texts[index].Text.Replace('\r',' ').Replace('\n',' ').Trim();
   if(text.Length>60)text=text[..60]+"…";
   return QuickPrint.Name(geometry,index)+(text.Length==0?"":" · "+text);
  }
 }
}
