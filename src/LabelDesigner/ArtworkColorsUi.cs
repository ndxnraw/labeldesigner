using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  const string TextColorColumn="textColorHex",ArtworkPaletteTitle="Paleta farieb šablóny…";
  List<string> artworkPalette=new();
  Button textArtworkColor;

  TextBox ArtworkColorField(TableLayoutPanel fields,string title,string name,string hex,bool usePalette=true){
   var row=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Margin=Padding.Empty};
   var input=new TextBox{Name=name,AccessibleName=Loc.T(title),AccessibleDescription="#RRGGBB",Text=hex,Width=90,
    CharacterCasing=CharacterCasing.Upper};
   var sample=new Panel{BorderStyle=BorderStyle.FixedSingle,Size=new Size(25,25),Margin=new Padding(5,4,8,2),
    AccessibleRole=AccessibleRole.Graphic,TabStop=false};
   void RefreshSample(){
    bool valid=LabelColors.TryNormalize(input.Text.Trim(),out var normalized);
    sample.BackColor=valid?LabelColors.Resolve(normalized,Color.Black):SystemColors.Control;
    sample.AccessibleName=valid?normalized:null;
   }
   input.TextChanged+=delegate{RefreshSample();};
   input.HandleCreated+=delegate{RefreshSample();};
   var pick=Btn(Loc.T("Vybrať farbu…"),delegate{
    using var colors=new ColorDialog{FullOpen=true,Color=LabelColors.TryNormalize(input.Text.Trim(),out var normalized)?
     LabelColors.Resolve(normalized,Color.Black):Color.Black};
    if(colors.ShowDialog(fields.FindForm())==DialogResult.OK)input.Text=LabelColors.Hex(colors.Color);
   });
   row.Controls.AddRange(new Control[]{input,sample,pick});
   StackField(fields,Loc.T(title),row);
   if(usePalette&&artworkPalette.Count>0){
    var picker=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name=name+"Palette"};
    picker.Items.AddRange(artworkPalette.ToArray());
    picker.SelectedIndexChanged+=delegate{if(picker.SelectedItem is string color)input.Text=color;};
    input.TextChanged+=delegate{
     if(picker.SelectedItem is string color&&!string.Equals(color,input.Text,StringComparison.OrdinalIgnoreCase))
      picker.SelectedIndex=-1;
    };
    StackField(fields,Loc.T("Farby z palety šablóny"),picker);
    picker.AccessibleName=Loc.T(title)+" · "+Loc.T("Farby z palety šablóny");
   }
   return input;
  }

  static string ArtworkColorValue(TextBox input,string defaultHex="#000000"){
   var hex=LabelColors.Normalize(input.Text.Trim());
   return hex==defaultHex?null:hex;
  }

  void EditTextArtworkColor(){
   if(preview.Selection.Count!=1)return;
   int index=preview.SelectedIndex;
   if(index<0||index>=grid.Rows.Count||elementMetadata.Exists(meta=>meta.Index==index&&meta.Locked))return;
   CommitInspectorIfFocused();
   string existing=grid.Rows[index].Cells[TextColorColumn].Value as string;
   using var dialog=FeatureForm("Farba textu",500,370);
   var fields=FeatureStack(dialog);
   var input=ArtworkColorField(fields,"Farba textu","textColorHex",existing??"#000000");
   AddAccept(dialog,fields,delegate{
    string color=ArtworkColorValue(input);
    if(!string.Equals(existing,color,StringComparison.OrdinalIgnoreCase))
     ChangeDocument(label=>label.Texts[index].ColorHex=color);
   });
   dialog.Shown+=delegate{input.Focus();input.SelectAll();};
   dialog.ShowDialog(this);
  }

  void ManageArtworkPalette(){
   CommitInspectorIfFocused();
   using var dialog=FeatureForm(ArtworkPaletteTitle,555,510);
   var fields=FeatureStack(dialog);
   var values=new List<string>(artworkPalette);
   var swatches=new ListBox{Name="paletteSwatches",Height=170,IntegralHeight=false,
    DrawMode=DrawMode.OwnerDrawFixed};
   swatches.Items.AddRange(values.ToArray());
   swatches.FontChanged+=delegate{swatches.ItemHeight=Math.Max(22,swatches.Font.Height+6);};
   swatches.DrawItem+=delegate(object sender,DrawItemEventArgs args){
    if(args.Index<0)return;
    args.DrawBackground();
    string hex=(string)swatches.Items[args.Index];
    int size=Math.Max(1,args.Bounds.Height-6);
    var sample=new Rectangle(args.Bounds.Left+5,args.Bounds.Top+3,size,size);
    using(var brush=new SolidBrush(LabelColors.Resolve(hex,Color.Black)))args.Graphics.FillRectangle(brush,sample);
    using(var pen=new Pen(args.ForeColor))args.Graphics.DrawRectangle(pen,sample);
    var textBounds=Rectangle.FromLTRB(sample.Right+8,args.Bounds.Top,args.Bounds.Right,args.Bounds.Bottom);
    TextRenderer.DrawText(args.Graphics,hex,args.Font,textBounds,args.ForeColor,
     TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    args.DrawFocusRectangle();
   };
   StackField(fields,Loc.T("Farby z palety šablóny"),swatches);
   var input=ArtworkColorField(fields,"Farba (#RRGGBB)","paletteColorHex","#000000",false);
   var add=Btn(Loc.T("Pridať farbu"),delegate{
    if(!LabelColors.TryNormalize(input.Text.Trim(),out var hex)||
       values.Contains(hex,StringComparer.OrdinalIgnoreCase)||values.Count>=LabelColors.MaximumPaletteColors)return;
    values.Add(hex);
    swatches.SelectedIndex=swatches.Items.Add(hex);
   });
   add.Name="addPaletteSwatch";
   var status=ManagementLayout.Description("");
   Button remove=null;
   remove=Btn(Loc.T("Odstrániť farbu z palety"),delegate{
    int index=swatches.SelectedIndex;
    if(index<0)return;
    values.RemoveAt(index);
    swatches.Items.RemoveAt(index);
    swatches.SelectedIndex=Math.Min(index,swatches.Items.Count-1);
    RefreshActions();
   });
   remove.Name="removePaletteSwatch";
   var actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
   actions.Controls.AddRange(new Control[]{add,remove});
   StackAdd(fields,actions);
   StackAdd(fields,status);
   void RefreshActions(){
    bool valid=LabelColors.TryNormalize(input.Text.Trim(),out var color);
    add.Enabled=valid&&!values.Contains(color,StringComparer.OrdinalIgnoreCase)&&values.Count<LabelColors.MaximumPaletteColors;
    remove.Enabled=swatches.SelectedIndex>=0;
    status.Text=string.Format(Loc.T("Farby v palete {0}/{1}"),values.Count,LabelColors.MaximumPaletteColors);
   }
   input.TextChanged+=delegate{RefreshActions();};
   swatches.SelectedIndexChanged+=delegate{RefreshActions();};
   RefreshActions();
   AddAccept(dialog,fields,delegate{
    if(!artworkPalette.SequenceEqual(values))ChangeDocument(label=>label.Palette=values);
   });
   dialog.ShowDialog(this);
  }
 }
}
