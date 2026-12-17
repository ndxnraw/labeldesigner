using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
public sealed class Gs1EditorDialog:Form {
 readonly List<AiValue> values=new();
 readonly List<FieldView> fields=new();
 readonly ModernComboBox catalogue=new(){Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Name="gs1-catalog"};
 readonly TextBox search=new(){Name="gs1-search",Dock=DockStyle.Fill};
 readonly Label report=new(){Name="gs1-report",AutoEllipsis=true,Dock=DockStyle.Fill,UseMnemonic=false,
  AccessibleName=Loc.T("Údaje a kontrola GS1"),TextAlign=ContentAlignment.MiddleLeft};
 readonly Panel viewport=new(){Dock=DockStyle.Fill,AutoScroll=true};
 readonly TableLayoutPanel cards=new(){Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Margin=Padding.Empty};
 readonly PictureBox picture=new(){Dock=DockStyle.Fill,Name="gs1-preview",SizeMode=PictureBoxSizeMode.Zoom,AccessibleName=Loc.T("Náhľad")};
 readonly BatchPreview preview;
 readonly UiToolTip tips=new();
 readonly ModernButton apply;
 readonly List<Button> addButtons=new();
 readonly string matrixType,protectedAi,sample;
 Action<Control> themeStyler;
 sealed class FieldView {public AiValue Item;public TextBox Input;public Label Error;public string Hint;}
 public List<AiValue> Values=>CopyValues(values);
 static List<AiValue> CopyValues(List<AiValue> source)=>source?.Select(v=>new AiValue{AI=v?.AI??"",Data=v?.Data??""}).ToList()??new();
 public void UseTheme(Action<Control> styler){
  themeStyler=styler;
  themeStyler?.Invoke(this);
  ValidateFields();
 }

 ModernButton ActionButton(string name,string title,Action click,string caption=null){
  var b=new ModernButton{Name=name,Text=caption??Loc.T(title),AccessibleName=Loc.T(title),
   Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,Margin=new Padding(3)};
  tips.SetToolTip(b,b.AccessibleName);
  b.Click+=delegate{click();};
  return b;
 }
 static TableLayoutPanel Row(params int[] sizes){
  var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=sizes.Length,RowCount=1,Margin=Padding.Empty};
  foreach(int size in sizes)row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,size));
  return row;
 }

 public Gs1EditorDialog(List<AiValue> source):this(source,null,null,null){}
 internal Gs1EditorDialog(List<AiValue> source,string matrixType,string protectedAi,string sample){
  this.matrixType=matrixType;
  this.protectedAi=protectedAi;
  this.sample=sample;
  values.AddRange(CopyValues(source));
  Text=matrixType??Loc.T("GS1-128 – aplikačné identifikátory");
  Font=UiFonts.Default;
  AutoScaleMode=AutoScaleMode.Dpi;
  AutoScaleDimensions=new SizeF(96,96);
  Size=new Size(960,620);
  MinimumSize=new Size(760,540);
  StartPosition=FormStartPosition.CenterParent;
  ShowInTaskbar=false;
  var root=Row(100);
  root.Padding=new Padding(8);
  root.RowCount=5;
  for(int i=0;i<5;i++)root.RowStyles.Add(i==2?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,48));
  Controls.Add(root);
  var quick=Row(26,24,25,25);
  foreach(var (ai,shortName) in new[]{("01","GTIN"),("10","LOT"),("17","EXP"),("21","SN")}){
   var b=ActionButton("gs1-quick-"+ai,Gs1.Find(ai).ToString(),()=>AddIdentifier(ai),"("+ai+") "+shortName);
   quick.Controls.Add(b);
   addButtons.Add(b);
  }
  root.Controls.Add(quick,0,0);
  var filter=Row(27,51,22);
  search.AccessibleName=Loc.T("Vyhľadať identifikátor");
  search.PlaceholderText=Loc.T("Hľadať");
  catalogue.AccessibleName=Loc.T("Identifikátor GS1");
  filter.Controls.Add(search);
  filter.Controls.Add(catalogue);
  var add=ActionButton("gs1-add","Pridať",()=>{if(catalogue.SelectedItem is AiDefinition d)AddIdentifier(d.Code);});
  filter.Controls.Add(add);
  addButtons.Add(add);
  root.Controls.Add(filter,0,1);
  var split=Row(64,36);
  cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  viewport.Controls.Add(cards);
  split.Controls.Add(viewport);
  split.Controls.Add(picture);
  root.Controls.Add(split,0,2);
  root.Controls.Add(report,0,3);
  var footer=Row(36,32,32);
  apply=ActionButton("gs1-apply","Použiť",()=>{if(ValidateFields())DialogResult=DialogResult.OK;});
  var cancel=ActionButton("gs1-cancel","Zrušiť",()=>DialogResult=DialogResult.Cancel);
  footer.Controls.Add(cancel,1,0);
  footer.Controls.Add(apply,2,0);
  root.Controls.Add(footer,0,4);
  AcceptButton=apply;
  CancelButton=cancel;
  preview=new BatchPreview(picture,message=>report.Text=message);
  void Fit(){
   int h=Math.Max(46,Math.Max(search.Font.Height,catalogue.Font.Height)+21);
   root.RowStyles[0].Height=root.RowStyles[1].Height=root.RowStyles[4].Height=h;
   root.RowStyles[3].Height=report.Font.Height*2+10;
  }
  search.TextChanged+=delegate{FilterCatalogue();};
  search.FontChanged+=delegate{Fit();};
  Shown+=delegate{Fit();};
  Fit();
  FilterCatalogue();
  Rebuild(null);
 }
 void FilterCatalogue(){string selected=(catalogue.SelectedItem as AiDefinition)==null?"01":((AiDefinition)catalogue.SelectedItem).Code;catalogue.BeginUpdate();try{catalogue.Items.Clear();foreach(var d in Gs1.Catalog){string text=d.ToString();if(CultureInfo.CurrentCulture.CompareInfo.IndexOf(text,search.Text,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0){catalogue.Items.Add(d);if(d.Code==selected)catalogue.SelectedItem=d;}}if(catalogue.SelectedIndex<0&&catalogue.Items.Count>0)catalogue.SelectedIndex=0;}finally{catalogue.EndUpdate();}addButtons[addButtons.Count-1].Enabled=values.Count<20&&catalogue.SelectedItem!=null;}
 void AddIdentifier(string code){foreach(var field in fields)if(field.Item.AI==code){viewport.ScrollControlIntoView(field.Input);field.Input.Focus();return;}if(values.Count>=20)return;var item=new AiValue{AI=code,Data=""};values.Add(item);Rebuild(item);}
 void MoveField(AiValue item,int delta){int i=values.IndexOf(item),j=i+delta;if(i<0||j<0||j>=values.Count)return;values.RemoveAt(i);values.Insert(j,item);Rebuild(item);}
 static string Format(AiDefinition d){if(d==null)return Loc.T("Nepodporovaný GS1 identifikátor: ");string hint=(d.Variable?"1–":"")+d.Length+Loc.T(d.Numeric?" číslic":" znakov");if(d.Date)hint+=" · "+Loc.T("RRMMDD, napr. 271231. Deň 00 označuje koniec mesiaca.");else if(d.Checksum)hint+=" · "+Loc.T("Vrátane kontrolnej číslice.");return hint;}
 void Rebuild(AiValue focus){
  viewport.SuspendLayout();
  cards.SuspendLayout();
  try{
   foreach(var field in fields)tips.SetToolTip(field.Input,null);
   while(cards.Controls.Count>0)cards.Controls[0].Dispose();
   cards.RowStyles.Clear();
   cards.RowCount=0;
   fields.Clear();
   foreach(var item in values)AddRow(item);
  }finally{cards.ResumeLayout(true);viewport.ResumeLayout(true);}
  themeStyler?.Invoke(this);
  ValidateFields();
  var target=fields.Find(field=>field.Item==focus);
  if(target!=null){
   viewport.ScrollControlIntoView(target.Input);
   target.Input.Focus();
  }
 }
 void AddRow(AiValue item){
  var definition=Gs1.Catalog.FirstOrDefault(d=>d.Code==item.AI);
  string caption="("+item.AI+") "+(definition==null?Loc.T("Neplatné pole GS1."):Loc.AiName(definition.Name));
  string hint=Format(definition);
  var title=new Label{Text=caption,AutoEllipsis=true,Dock=DockStyle.Fill,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
  tips.SetToolTip(title,caption+" · "+hint);
  bool linked=item.AI==protectedAi;
  var input=new TextBox{Text=linked?sample:item.Data??"",ReadOnly=linked,Name="gs1-data-"+item.AI,
   MaxLength=2000,AccessibleName=caption,PlaceholderText=linked?Loc.T("Pomenovaný vstup"):hint,Dock=DockStyle.Fill};
  tips.SetToolTip(input,hint);
  var card=Row(100,0,0,0);
  card.AutoSize=true;
  card.Dock=DockStyle.Top;
  card.Margin=new Padding(0,0,3,6);
  card.RowCount=3;
  card.RowStyles.Add(new RowStyle(SizeType.Absolute,input.Font.Height+8));
  card.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(42,input.Font.Height+18)));
  card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  card.Controls.Add(title,0,0);
  card.SetColumnSpan(title,4);
  card.Controls.Add(input,0,1);
  var up=ActionButton("gs1-up-"+item.AI,"↑ Vyššie",()=>MoveField(item,-1),"↑");
  var down=ActionButton("gs1-down-"+item.AI,"↓ Nižšie",()=>MoveField(item,1),"↓");
  var remove=ActionButton("gs1-remove-"+item.AI,"Odstrániť",()=>{
   int index=values.IndexOf(item);
   values.Remove(item);
   Rebuild(values.Count==0?null:values[Math.Min(index,values.Count-1)]);
  },"×");
  up.Enabled=values.IndexOf(item)>0;
  down.Enabled=values.IndexOf(item)<values.Count-1;
  remove.Enabled=!linked;
  card.Controls.Add(up,1,1);
  card.Controls.Add(down,2,1);
  card.Controls.Add(remove,3,1);
  var error=new Label{Name="gs1-error-"+item.AI,UseMnemonic=false,AutoSize=true,Dock=DockStyle.Top};
  card.Controls.Add(error,0,2);
  card.SetColumnSpan(error,4);
  void Fit(){
   card.RowStyles[0].Height=title.Font.Height+8;
   card.RowStyles[1].Height=Math.Max(42,input.Font.Height+18);
   for(int i=1;i<=3;i++)card.ColumnStyles[i]=new ColumnStyle(SizeType.Absolute,Math.Max(42,input.Font.Height+18));
  }
  input.FontChanged+=delegate{Fit();};
  card.SizeChanged+=delegate{error.MaximumSize=new Size(Math.Max(80,card.ClientSize.Width-10),0);};
  Fit();
  fields.Add(new FieldView{Item=item,Input=input,Error=error,Hint=hint});
  input.TextChanged+=delegate{if(!linked){item.Data=input.Text;ValidateFields();}};
  cards.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  cards.Controls.Add(card,0,cards.RowCount++);
 }
 bool ValidateFields(){
  picture.BackColor=Color.White;
  preview.RequestImage(null);
  var resolved=Values;
  var bound=resolved.Find(a=>a.AI==protectedAi);
  bool pending=bound!=null&&string.IsNullOrEmpty(sample);
  if(bound!=null)bound.Data=sample;
  for(int i=0;i<fields.Count;i++){
   var field=fields[i];
   try{
    if(!pending||resolved[i]!=bound)Gs1.Payload(new List<AiValue>{resolved[i]},2000);
    field.Error.Text="";
   }catch(Exception ex){field.Error.Text=ex.Message;}
   field.Error.ForeColor=StudioTheme.HighContrast?SystemColors.WindowText:BackColor.GetBrightness()<.5f?Color.Salmon:Color.Firebrick;
   field.Error.Visible=field.Error.Text.Length>0;
   field.Input.AccessibleDescription=field.Hint+" "+field.Error.Text;
  }
  try{
   if(pending){
    report.Text=Loc.T("Náhľad bude dostupný po vyplnení vstupu.");
    apply.Enabled=fields.TrueForAll(f=>f.Error.Text.Length==0);
   }else{
    Gs1.Payload(resolved,matrixType==null?48:2000);
    var type=Array.Find(BarcodeCatalog.All,e=>matrixType==null?e.Gs1:e.MatrixType==matrixType);
    string human=BarcodeDraft.Human(resolved);
    if(matrixType!=null)Gs1.Parse(human);
    var draft=new BarcodeDraft(new LabelSettings{Dpi=600},null,type,human,resolved,60,24,false,12,null,null,DateTime.Today);
    preview.RequestImage(()=>BarcodeDraft.Render(draft.Artwork));
    report.Text=human+Environment.NewLine+string.Join(" ",Gs1.Warnings(resolved));
    apply.Enabled=true;
   }
  }catch(Exception ex){report.Text=ex.Message;apply.Enabled=false;}
  tips.SetToolTip(report,report.Text);
  foreach(var button in addButtons)button.Enabled=values.Count<20;
  if(catalogue.SelectedItem==null)addButtons[^1].Enabled=false;
  return apply.Enabled;
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keys){
  if(keys==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
  if(keys==Keys.Enter&&(search.Focused||catalogue.Focused)){addButtons[^1].PerformClick();return true;}
  return base.ProcessCmdKey(ref msg,keys);
 }
 protected override void Dispose(bool disposing){
  if(disposing){preview?.Dispose();tips.Dispose();}
  base.Dispose(disposing);
 }
}
}
