using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety {
 public partial class MainForm {
  List<int> quickPrintFields=new List<int>();
  sealed class QuickPrintPreview:IDisposable {
   public QuickPrintDraft Draft;
   public string LayoutVariantId;
   public PrinterProfile MediaProfile;
   public Bitmap Image;
   public string Failure;
   public void Dispose(){if(Image!=null)Image.Dispose();}
  }
  sealed record QuickPrintSelection(Dictionary<int,string> Fields,Dictionary<string,string> NamedFields,
   string Language,string QuantityText,int Quantity,QuickPrintDraft Draft,string Failure,string LayoutVariantId,PrinterProfile MediaProfile);
  const string QuickPrintQuantityError="Celé číslo od 1 do 10 000.";

  static string MissingLayoutVariantProfile(LabelLayoutVariant variant,PrinterProfile profile)=>
   variant?.MediaProfile==null||profile!=null?null:
    string.Format(Loc.T("Profil média „{0}“ na tlačiarni „{1}“ chýba."),variant.MediaProfile,variant.Printer);

  List<int> ChooseQuickPrintFields(Form owner,LabelSettings template) {
   var available=QuickPrint.Editable(template);
   var selected=new HashSet<int>(QuickPrint.Selected(template));
   using(var dialog=FeatureForm("Upraviteľné polia šablóny…",610,455)){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};
    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    dialog.Controls.Add(layout);
    layout.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(460,0),Text=Loc.T("Označte údaje, ktoré sa budú meniť pri rýchlej tlači.")},0,0);
    var choices=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,Name="quickPrintFieldChoices",
     AccessibleName=dialog.Text,IntegralHeight=false};
    foreach(int index in available){
     string value=(QuickPrint.Value(template,index)??"").Replace("\r"," ").Replace("\n"," ");
     if(value.Length>42)value=value.Substring(0,42)+"…";
     choices.Items.Add(QuickPrint.Name(template,index)+(value.Length>0?" · "+value:""),selected.Contains(index));
    }
    layout.Controls.Add(choices,0,1);
    var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
    var save=Btn(Loc.T("Použiť"),()=>dialog.DialogResult=DialogResult.OK);
    var cancel=Btn(Loc.T("Zrušiť"),dialog.Close);
    actions.Controls.Add(save);actions.Controls.Add(cancel);
    layout.Controls.Add(actions,0,2);
    dialog.AcceptButton=save;dialog.CancelButton=cancel;
    ApplyColors(dialog);
    return dialog.ShowDialog(owner)==DialogResult.OK?choices.CheckedIndices.Cast<int>().Select(position=>available[position]).ToList():null;
   }
  }

  void ConfigureQuickPrintFields() {
   CommitInspectorIfFocused();
   var fields=ChooseQuickPrintFields(this,Read());
   if(fields!=null&&!quickPrintFields.SequenceEqual(fields))ChangeDocument(label=>label.QuickPrintFields=fields);
  }

  void ConfigureLibraryQuickPrint(Form owner,string path) {
   UpdateSavedTemplate(path,template=>{
    var fields=ChooseQuickPrintFields(owner,template);
    if(fields==null||QuickPrint.Selected(template).SequenceEqual(fields))return false;
    template.QuickPrintFields=fields;
    return true;
   });
  }

  static Bitmap QuickPrintImage(QuickPrintDraft draft) {
   const int dimension=840;
   var label=draft.Label;
   double scale=dimension/Math.Max(label.Width,label.Height);
   var bitmap=new Bitmap(Math.Max(1,(int)Math.Round(label.Width*scale)),Math.Max(1,(int)Math.Round(label.Height*scale)));
   try{
    var issues=draft.Issues.FindAll(issue=>issue.Element<0||issue.Message!=Loc.T("Text sa nezmestí do poľa"));
    using(var graphics=Graphics.FromImage(bitmap))using(var scene=PreviewValidation.Build(label,issues)){
     graphics.Clear(Color.White);
     scene.Draw(graphics,new RectangleF(0,0,bitmap.Width,bitmap.Height),false);
    }
    return bitmap;
   }catch{bitmap.Dispose();throw;}
  }

  void ShowQuickPrint(Form owner,LabelSettings template) {
   if(template.CatalogLink!=null){
    if(!RunWork(owner,"resolve-shared-catalog","Načítavam zdieľaný katalóg…",()=>ResolveSharedCatalog(template),out var resolved))return;
    template=resolved;
   }
   RunQuickPrint(owner,template,null);
  }

  QuickPrintSelection RunQuickPrint(Form owner,LabelSettings template,CatalogQuickPrintJob catalogJob,
      DateTime? sessionInstant=null,QuickPrintSelection previous=null,LabelIssue focusIssue=null,PrinterProfile stationMedia=null) {
   var instant=sessionInstant??DateTime.Now;
   bool editingList=sessionInstant.HasValue;
   QuickPrintSelection accepted=null;
   using(var dialog=FeatureForm("Rýchle vyplnenie a tlač…",945,650))
   using(var changes=new Timer{Interval=180}){
    var minimum=new Size(640,415);
    dialog.MinimumSize=minimum;
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Padding=new Padding(10)};
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
    layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    dialog.Controls.Add(layout);
    var scroll=new Panel{Name="quickPrintFields",Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(0,0,6,0),TabIndex=0};
    var fields=Stack();scroll.Controls.Add(fields);layout.Controls.Add(scroll,0,0);
    var editors=new Dictionary<int,TextBox>();
    var namedEditors=new Dictionary<string,TextBox>(StringComparer.Ordinal);
    var catalogSamples=catalogJob?.Values??new Dictionary<string,TemplateInputValue>(StringComparer.Ordinal);
    EventHandler schedulePreview=null;
    if(catalogJob==null)AddProductCatalogPicker(fields,dialog,template,namedEditors,catalogSamples,()=>schedulePreview?.Invoke(dialog,EventArgs.Empty));
    var layoutVariant=template.LayoutVariants.Count>0?
     CreateLayoutVariantPicker(template,previous?.LayoutVariantId,"quickPrintLayoutVariant"):null;
    if(layoutVariant!=null){StackField(fields,Loc.T("Variant rozloženia"),layoutVariant);FitInspectorCombo(layoutVariant);}
    Label mediaDescription=null;
    if(catalogJob!=null||layoutVariant!=null||stationMedia!=null){
     mediaDescription=ManagementLayout.Description("");
     mediaDescription.Name=stationMedia!=null?"quickPrintStationMedia":
      catalogJob==null?"quickPrintLayoutMedia":"quickPrintCatalogRoute";
     mediaDescription.MaximumSize=new Size(315,0);
     scroll.ClientSizeChanged+=delegate{
      mediaDescription.MaximumSize=new Size(Math.Max(1,scroll.ClientSize.Width-scroll.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth),0);
     };
     StackAdd(fields,mediaDescription);
    }
    void ShowMedia(LabelLayoutVariant variant,PrinterProfile profile,bool resolved){
     if(mediaDescription==null)return;
     var printer=profile?.Printer??(!resolved?variant?.Printer:null);
     var media=profile?.DisplayName??(!resolved?variant?.MediaProfile:null)??
      Loc.T(variant==null&&catalogJob==null?"Nastavenia tlače":"Rozmery dokumentu");
     var mediaLine=(profile?.Device!=null?"":Loc.T("Profil média")+" · ")+(catalogJob==null&&printer!=null?printer+" · "+media:media);
     var details=catalogJob==null?mediaLine:string.Join(Environment.NewLine,
      catalogJob.CatalogName+" · "+catalogJob.Item,Loc.T("Šablóna")+" · "+catalogJob.TemplateName,
      Loc.T("Tlačiareň")+" · "+(printer??Loc.T("Predvolená tlačiareň Windows")),mediaLine);
     var warning=resolved&&stationMedia==null?MissingLayoutVariantProfile(variant,profile):null;
     mediaDescription.Text=warning==null?details:details+Environment.NewLine+warning;
    }
    var initialVariant=LabelLayoutVariant.Find(template,SelectedLayoutVariant(layoutVariant));
    ShowMedia(initialVariant,stationMedia??(initialVariant==null?catalogJob?.Profile:null),false);
    ComboBox labelLanguage=null;
    if(template.Languages!=null){
     var codes=template.Languages.Codes;
     int selected=codes.FindIndex(code=>LabelLanguages.SameCode(code,previous?.Language??template.Languages.Selected));
     labelLanguage=new ModernComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Name="quickPrintLabelLanguage"};
     labelLanguage.Items.AddRange(codes.ToArray());
     labelLanguage.SelectedIndex=Math.Max(0,selected);
     StackField(fields,Loc.T("Jazyk etikety"),labelLanguage);
     FitInspectorCombo(labelLanguage);
    }
    var errors=new Dictionary<int,Label>();
    var namedErrors=new Dictionary<string,Label>(StringComparer.Ordinal);
    void AddInput(TemplateInput input,TableLayoutPanel target){
     string value=catalogSamples.TryGetValue(input.Id,out var sample)?sample.Value:input.DefaultValue;
     if(previous?.NamedFields.TryGetValue(input.Id,out string edited)==true)value=edited;
     var editor=Input(target,TemplateInputCaption(input),value);
     editor.Name="quickPrintInput"+input.Id;editor.MaxLength=4000;
     if(input.Kind==TemplateInputKind.Text){editor.Multiline=true;editor.AcceptsReturn=true;SizeQuickText(editor);}
     var hint=new Label{AutoSize=true,MaximumSize=new Size(330,0),Visible=false,Name="quickPrintInputError"+input.Id};
     StackAdd(target,hint);
     namedEditors.Add(input.Id,editor);namedErrors.Add(input.Id,hint);
    }
    foreach(var input in template.Inputs.Where(input=>input.Required))AddInput(input,fields);
    foreach(int index in QuickPrint.InputFields(template)){
     bool aiLines=QuickPrint.UsesAiLines(template,index);
     bool multiline=aiLines||index>=0;
     string value=previous?.Fields.GetValueOrDefault(index)??QuickPrint.Value(template,index)??"";
     var editor=new TextBox{Text=value,Name="quickPrintValue"+index,MaxLength=4000,
      Multiline=multiline,AcceptsReturn=multiline};
     SizeQuickText(editor);
     StackField(fields,QuickPrint.Name(template,index),editor);
     if(aiLines)StackAdd(fields,new Label{AutoSize=true,MaximumSize=new Size(330,0),Text=Loc.T("Zadajte každý identifikátor na samostatný riadok vo formáte (AI)hodnota.")});
     var hint=new Label{AutoSize=true,MaximumSize=new Size(330,0),Visible=false,Name="quickPrintError"+index};
     StackAdd(fields,hint);
     editors.Add(index,editor);errors.Add(index,hint);
    }
    InspectorSection optional=null;
    if(template.Inputs.Exists(input=>!input.Required)){
     optional=AddInspectorSection(fields,"quickPrintOptional","Voliteľné údaje",editors.Count+namedEditors.Count==0);
     foreach(var input in template.Inputs.Where(input=>!input.Required))AddInput(input,optional.Body);
    }
    if(editors.Count==0&&namedEditors.Count==0&&labelLanguage==null)StackAdd(fields,ManagementLayout.Description("Šablóna nemá vybrané upraviteľné polia."));
    CompactInspector(fields);
    var quantity=new TextBox{Name="quickPrintQuantity",Text=previous?.QuantityText??
     (template.Layout.Enabled?template.Layout.Count:template.Copies).ToString(CultureInfo.InvariantCulture)};
    var quantityError=new Label{Name="quickPrintQuantityError",Visible=false};
    Func<int> count=delegate{
     int parsed;
     return int.TryParse(quantity.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out parsed)&&
      parsed>=1&&parsed<=OutputPlan.MaxLabels?parsed:0;
    };
    var picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Name="quickPrintPreview",
     AccessibleName=Loc.T("Náhľad etikety")};
    layout.Controls.Add(picture,1,0);
    var status=new Label{Name="quickPrintStatus"};
    QuickPrintDraft draft=null;
    bool previewReady=false,evaluated=false;
    string previewFailure=null;
    string evaluatedVariantId=null;
    PrinterProfile evaluatedMediaProfile=null;
    string SelectedLanguage()=>labelLanguage==null?null:template.Languages.Codes[labelLanguage.SelectedIndex];
    void FocusIssue(LabelIssue issue){
     if(issue==null)return;
     string id=issue.InputId??NamedInputBinding.ForField(template,issue.Element)?.InputId;
     if(id!=null&&namedEditors.TryGetValue(id,out var input)){
      if(optional?.Body.Contains(input)==true)optional.Expand();
      input.Focus();
     }
     else if(editors.TryGetValue(issue.Element,out var field))field.Focus();
    }
    var deliveryGate=new object();
    QuickPrintPreview pending=null;
    bool closed=false;
    int revision=0;
    var proceed=(ModernButton)Btn(Loc.T(editingList?(previous==null?"Pridať do zoznamu":"Uložiť položku"):"Pokračovať na tlač…"),delegate{
     int requested=count();
     if(editingList){
      if(!evaluated)return;
      accepted=new QuickPrintSelection(editors.ToDictionary(item=>item.Key,item=>item.Value.Text),
       namedEditors.ToDictionary(item=>item.Key,item=>item.Value.Text,StringComparer.Ordinal),SelectedLanguage(),quantity.Text,requested,
       draft,previewFailure,evaluatedVariantId,evaluatedMediaProfile);
      dialog.DialogResult=DialogResult.OK;
      return;
     }
     if(!previewReady||draft==null||!draft.CanPrint||requested==0)return;
     try{
      var plan=draft.CreatePlan(requested);
      using(var print=CreateJobPrintWindow(draft.Label,plan,FocusIssue,
          routedMedia:catalogJob!=null||evaluatedVariantId!=null,mediaProfile:evaluatedMediaProfile,
          stationMedia:stationMedia,issueOwner:dialog)){
       ((PrintPanel)print.Controls[0]).LimitToSingleRun();
       print.ShowDialog(dialog);
      }
     }catch(Exception ex){status.Text=ex.Message;}
    },editingList?HeaderIcon.Check:HeaderIcon.Print);
    proceed.Name=editingList?"saveCatalogSessionItem":"quickPrintContinue";
    proceed.Enabled=false;
    var close=(ModernButton)Btn(Loc.T("Zavrieť"),dialog.Close);
    var footer=QuickPrintFooter(quantity,quantityError,status,proceed,close,
     Loc.T(editingList?(previous==null?"Pridať":"Uložiť"):"Pokračovať"));
    layout.Controls.Add(footer,0,1);layout.SetColumnSpan(footer,2);
    dialog.AcceptButton=proceed;dialog.CancelButton=close;
    Action updateContinue=delegate{
     bool valid=count()>0;
     quantityError.Text=valid?"":Loc.T(QuickPrintQuantityError);
     quantityError.Visible=!valid;
     proceed.Enabled=editingList?evaluated:valid&&previewReady&&draft!=null&&draft.CanPrint;
    };
    quantity.TextChanged+=delegate{updateContinue();};
    Action clearImage=delegate{
     var oldImage=picture.Image;
     picture.Image=null;
     oldImage?.Dispose();
    };
    Action<QuickPrintPreview> apply=preview=>{
     clearImage();
     foreach(var error in errors.Values){error.Text="";error.Visible=false;}
     foreach(var error in namedErrors.Values){error.Text="";error.Visible=false;}
      draft=preview.Draft;
      previewFailure=preview.Failure;
      evaluatedVariantId=preview.LayoutVariantId;
      evaluatedMediaProfile=preview.MediaProfile;
      ShowMedia(LabelLayoutVariant.Find(template,evaluatedVariantId),evaluatedMediaProfile,true);
      evaluated=true;
      if(draft==null){status.Text=preview.Failure;updateContinue();return;}
      foreach(var issue in draft.Issues){
       Label error;
       if(issue.InputId!=null&&namedErrors.TryGetValue(issue.InputId,out error)){
        if(issue.Blocking&&optional?.Body.Contains(error)==true)optional.Expand();
        if(error.Text.Length==0||issue.Element!=-2){
         error.Text=error.Text.Length==0?issue.Message:error.Text+Environment.NewLine+issue.Message;
         error.Visible=true;
        }
        continue;
       }
       if(!errors.TryGetValue(Elements.SourceIndex(draft.Label,issue.Element),out error)||(!issue.Blocking&&error.Text.Length>0))continue;
       error.Text=issue.Message;
       error.Visible=true;
      }
      var general=draft.Issues.Find(issue=>issue.Blocking&&
       (issue.InputId==null||!namedErrors.ContainsKey(issue.InputId))&&!errors.ContainsKey(Elements.SourceIndex(draft.Label,issue.Element)));
      status.Text=general!=null?general.Message:!draft.CanPrint?Loc.T("Opravte údaje pred tlačou."):
       draft.Issues.Count>0?Loc.T("Upozornenia skontrolujte v tlačovom náhľade."):Loc.T("Náhľad etikety");
      picture.Image=preview.Image;
      preview.Image=null;
      previewReady=picture.Image!=null;
      if(preview.Failure!=null)status.Text=preview.Failure;
      updateContinue();
    };
    Action refresh=delegate{
     changes.Stop();
     evaluated=previewReady=false;
     updateContinue();
     status.Text=Loc.T("Pripravujem náhľad…");
     var values=editors.ToDictionary(item=>item.Key,item=>item.Value.Text);
     var named=namedEditors.ToDictionary(item=>item.Key,item=>
      catalogSamples.TryGetValue(item.Key,out var sample)&&sample.Value==item.Value.Text?sample:new TemplateInputValue(item.Value.Text),
      StringComparer.Ordinal);
     string selectedLanguage=SelectedLanguage();
     string selectedVariantId=SelectedLayoutVariant(layoutVariant);
     var selectedVariant=LabelLayoutVariant.Find(template,selectedVariantId);
     int ticket;
     lock(deliveryGate){ticket=revision;}
     PrintWorker.Queue(dialog,delegate{
      var result=new QuickPrintPreview{LayoutVariantId=selectedVariantId};
      try{
       result.MediaProfile=stationMedia??(selectedVariant==null?catalogJob?.Profile:FindLayoutVariantProfile(selectedVariant));
       var format=LabelLayoutVariant.Project(template,selectedVariantId);
       if(selectedVariant!=null)OutputPlan.ValidateLayout(format);
       result.Draft=QuickPrint.Prepare(format,values,instant,selectedLanguage,named);
       result.Image=QuickPrintImage(result.Draft);
      }catch(Exception ex){result.Failure=ex.Message;}
      lock(deliveryGate){
       if(closed||revision!=ticket){result.Dispose();return;}
       if(pending!=null)pending.Dispose();
       pending=result;
      }
      try{
       dialog.BeginInvoke((Action)delegate{
        lock(deliveryGate){
         if(pending!=result)return;
         pending=null;
         if(closed||revision!=ticket){result.Dispose();return;}
        }
        using(result)apply(result);
       });
      }catch(InvalidOperationException){
       lock(deliveryGate){if(pending==result){pending=null;result.Dispose();}}
      }
     });
    };
    changes.Tick+=delegate{refresh();};
    schedulePreview=delegate{
     lock(deliveryGate){revision++;}
     evaluated=previewReady=false;
     updateContinue();
     status.Text=Loc.T("Pripravujem náhľad…");
     changes.Stop();changes.Start();
    };
    foreach(var editor in editors.Values)editor.TextChanged+=schedulePreview;
    foreach(var editor in namedEditors.Values)editor.TextChanged+=schedulePreview;
    if(labelLanguage!=null)labelLanguage.SelectedIndexChanged+=schedulePreview;
    if(layoutVariant!=null)layoutVariant.SelectedIndexChanged+=delegate{
     clearImage();
     var variant=LabelLayoutVariant.Find(template,SelectedLayoutVariant(layoutVariant));
     ShowMedia(variant,stationMedia??(variant==null?catalogJob?.Profile:null),false);
     schedulePreview(dialog,EventArgs.Empty);
    };
    ApplyColors(dialog);
    if(!StudioTheme.HighContrast){
     proceed.BackColor=StudioTheme.Accent;
     proceed.ForeColor=Color.White;
     var warning=dark?Color.FromArgb(255,195,119):Color.FromArgb(149,66,8);
     foreach(var error in namedErrors.Values.Concat(errors.Values).Append(quantityError))error.ForeColor=warning;
    }
    dialog.Shown+=delegate{
     dialog.MinimumSize=minimum;
     refresh();
     if(focusIssue!=null)FocusIssue(focusIssue);
     else if(previous?.Quantity==0)quantity.Focus();
    };
    try{return dialog.ShowDialog(owner)==DialogResult.OK?accepted:null;}finally{
     changes.Stop();
     lock(deliveryGate){closed=true;if(pending!=null){pending.Dispose();pending=null;}}
     PrintWorker.Cancel(dialog);
     clearImage();
    }
   }
  }
 }
}
