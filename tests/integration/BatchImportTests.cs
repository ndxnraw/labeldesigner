using System;using System.IO;using System.IO.Compression;using System.Collections.Generic;using System.Drawing;using System.Linq;using System.Windows.Forms;using EanEtikety;
class BatchImportTests {
 static void TableInputs(string dir){
  var template=new LabelSettings{Width=60,Height=40,HideBarcode=true};
  var batch=new TemplateInput{Name="Batch",DefaultValue="000123",Required=true};
  template.Inputs.Add(batch);
  template.Symbols.Add(new SymbolItem{
   X=4,Y=5,Width=40,Height=8,Table=new LabelTableContent{
    LeftColumnPercent=40,Rows=new(){new LabelTableRow{
     Left=new LabelTableCell{Text="LOT"},Right=new LabelTableCell{InputId=batch.Id}
    }}
   }
  });
  var table=template.Symbols[0].Table;
  Check(batch.IsReferenced(template),"a table keeps its referenced input definition");
  var instant=new DateTime(2026,12,9,10,30,0);
  QuickPrintDraft Print(string value)=>QuickPrint.Prepare(template,null,instant,null,
   new Dictionary<string,TemplateInputValue>{{batch.Id,new(value)}});
  var editor=QuickPrint.PrepareEditor(template,instant);
  Check(editor.CanPrint&&editor.Label.Symbols[0].Table.Rows[0].Right.Text=="000123",
   "the canvas resolves the input default");
  var quick=Print("000007");
  Check(quick.CanPrint&&quick.Label.Symbols[0].Table.Rows[0].Right.Text=="000007"&&
   quick.Label.Symbols[0].Table.Rows[0].Right.InputId==null&&table.Rows[0].Right.InputId==batch.Id,
   "quick print preserves leading zeros and does not change the authored binding");
  Check(!Print("").CanPrint,"a missing required table input prevents printing");
  var longText=new string('W',70);
  string detail=string.Format(Loc.T("Tabuľka, riadok {0}, stĺpec {1} — {2}"),1,2,
   Loc.T("Text sa nezmestí do bunky tabuľky."));
  var bindings=new List<ColumnBinding>{new(){Target=TemplateInput.Target(batch.Id),Column=1}};
  var shifted=ProjectXml.Clone(template);
  shifted.Symbols.Insert(0,new SymbolItem{X=2,Y=2,Width=2,Height=2,Shape=new ShapeContent()});
  Elements.Meta(shifted,-3).Visibility=new VisibilityRule{InputId=batch.Id,Mode=VisibilityMode.EqualsValue,Value="does not match"};
  var csv=BatchData.CsvText("Notes;Value\r\n\"Notes on\r\ntwo lines\";000007\r\nNext;"+longText,';');
  var records=BatchProcessing.Prepare(shifted,csv,true,bindings,-1,1,instant);
  Check(records[0].Label.Symbols.Single().Table.Rows[0].Right.Text=="000007","table data survives hidden-symbol compaction");
  var csvIssue=records[1].Issues.Single(issue=>issue.Message==detail);
  Check(csvIssue.Row==4&&csvIssue.Column==1&&!csvIssue.Blocking,
   "CSV overflow identifies the original physical line and mapped input column after compaction");
  var plan=OutputPlan.Create(records,shifted,instant);
  Check(PreflightReport.Inspect(plan).Issues.Single(issue=>issue.Message==detail).Record==4,
   "preflight carries the original source row for overflowing cells");
  string path=Path.Combine(dir,"table-inputs.xlsx");
  using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Tables' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Notes</t></is></c><c r='B1' t='inlineStr'><is><t>Value</t></is></c></row><row r='6'><c r='B6' t='inlineStr'><is><t>"+longText+"</t></is></c></row></sheetData></worksheet>");
  }
  var sheet=BatchData.Xlsx(path).Single();
  var sheetRecords=BatchProcessing.Prepare(template,sheet,true,bindings,-1,1,instant);
  var xlsxIssue=sheetRecords.SelectMany(record=>record.Issues).Single(issue=>issue.Message==detail);
  Check(xlsxIssue.Row==6&&xlsxIssue.Column==1,"XLSX overflow identifies the worksheet row and mapped column");
  var different=ProjectXml.Clone(template);
  different.Inputs.Clear();
  var broken=QuickPrint.PrepareEditor(different,instant);
  string missing=string.Format(Loc.T("Tabuľka, riadok {0}, stĺpec {1} — {2}"),1,2,
   Loc.T("Pomenovaný vstup už nie je dostupný."));
  Check(!broken.CanPrint&&broken.Issues.Single(issue=>issue.Message==missing).Element==-3,
   "missing definitions name the affected visible table cell");
  var block=LabelBlock.Capture(template,new[]{-3},"Table");
  var destination=new LabelSettings{HideBarcode=true};
  block.Insert(destination);
  Check(destination.Inputs.Single().Id==batch.Id&&destination.Symbols[0].Table.Rows[0].Right.InputId==batch.Id,
   "reusable blocks retain inputs used only by table cells");
 }
 static void CatalogSessionPlans(){
  var template=LabelSettings.Default();template.Kind=128;
  var lot=new TemplateInput{Name="Lot",Required=true};
  template.Inputs.Add(lot);
  Elements.Meta(template,0).InputBinding=new NamedInputBinding{InputId=lot.Id};
  var instant=new DateTime(2026,12,1,11,45,0);
  QuickPrintDraft Draft(string value)=>QuickPrint.Prepare(template,null,instant,null,
   new Dictionary<string,TemplateInputValue>{{lot.Id,new TemplateInputValue(value)}});
  BatchRecord Row(int id,int count,string value,string mediaSnapshot){
   var draft=Draft(value);
   var media=new BatchTemplateFormat("Carton","Zebra","Blue",draft.Label){MediaSnapshot=mediaSnapshot};
   return draft.CreateRecord(count,id,media);
  }
  var jobs=BatchProcessing.PlanByMedia(new(){Row(4,2,"A","v1"),Row(7,3,"B","v1"),Row(8,1,"C","v2")});
  Check(jobs.Count==2&&jobs[0].Plan.Placements.Count==5&&jobs[1].Plan.Placements.Count==1&&
   jobs[0].Plan.Placements[0].Record==4&&jobs[0].Plan.Placements[2].Record==7&&
   jobs[0].Plan.Placements[0].Label.Texts[0].Text=="A"&&jobs[0].Plan.Placements[2].Label.Texts[0].Text=="B"&&
   jobs[0].Plan.PreparedAt==instant,"manual entries keep per-item quantities and data, and different snapshots of one media profile are separated");
  bool invalid=false;
  try{Row(10,1,"","v1");}catch(InvalidOperationException){invalid=true;}
  Check(invalid,"incomplete catalog entries cannot enter output planning");
 }

 static void CatalogFirstQuickPrint(string dir){
  var source=BatchData.CsvText("SKU;Name;Kind;Barcode\r\n000123;Červená etiketa;kartón;000007\r\n123;Iná etiketa;neznámy;000099",';');
  var catalog=SharedCatalog.Import(source,true,0,1,"Product stock","stock.csv").Catalog;
  var library=new SharedCatalogLibrary(Path.Combine(dir,"quick-from-catalog"));
  library.Add(catalog);
  var options=new CatalogPrintRules{SourceTemplate="Control",PresetName="Orders",Column="name:Kind"};
  var saved=library.SetPrintRules(catalog,options);
  var before=library.Load(catalog.Id);
  Check(saved.Revision!=catalog.Revision&&before.PrintRules.PresetName=="Orders","catalog stores a durable reference to a preset");
  var preset=new BatchPreset{Name="Orders",Header=true,Bindings=new(){new(){Target=BatchTemplateRule.Target,Column=1,HeaderName="Delivery"}},
   TemplateRules=new(){new(){Value="KARTÓN",Template="Carton",Printer="Zebra",MediaProfile="Blue roll"}}};
  var item=before.Find("000123")[0];
  Check(item.Code=="000123"&&before.Find("cervena")[0].Code=="000123"&&
   before.PrintRules.SelectRule(before,item,preset)?.MediaProfile=="Blue roll"&&
   before.PrintRules.SelectRule(before,before.Find("123")[0],preset)==null,"search keeps exact leading zeros and name matching, and rules select the existing template and media");
  var template=LabelSettings.Default();template.Kind=128;
  var barcode=new TemplateInput{Name="Barcode",Required=true};
  var lot=new TemplateInput{Name="Lot",Required=true};
  template.Inputs.AddRange(new[]{barcode,lot});
  template.CatalogLink=new SharedCatalogLink{CatalogId=before.Id,Bindings=new(){new(){InputId=barcode.Id,Column="name:Barcode"}}};
  Elements.Meta(template,-1).InputBinding=new NamedInputBinding{InputId=barcode.Id};
  Elements.Meta(template,0).InputBinding=new NamedInputBinding{InputId=lot.Id};
  var values=before.InputValues(template,item);
  var instant=new DateTime(2026,11,30);
  Check(values[barcode.Id].Value=="000007"&&!QuickPrint.Prepare(template,null,instant,null,values).CanPrint,
   "the selected item's mapped code is prefilled and a missing required field blocks printing");
  values.Add(lot.Id,new TemplateInputValue("LOT-8"));
  var draft=QuickPrint.Prepare(template,null,instant,null,values);
  Check(draft.CanPrint&&draft.Label.Texts[0].Text=="LOT-8"&&Engine.Caption(draft.Label)=="000007"&&draft.CreatePlan(4).Placements.Count==4,
   "valid required fields enable the exact requested quantity using the selected catalog data");
  var replacement=SharedCatalog.Import(BatchData.CsvText("Barcode;SKU;Kind;Name\r\n000011;000123;KARTÓN;Nová etiketa",';'),
   true,1,3,"Product stock","new.csv",catalog.Id).Catalog;
  library.Replace(before,replacement);
  var after=library.Load(catalog.Id);
  Check(after.PrintRules.Column=="name:Kind"&&after.PrintRules.SelectRule(after,after.Entries[0],preset).Template=="Carton"&&
   before.InputValues(template,item)[barcode.Id].Value=="000007"&&after.InputValues(template,after.Entries[0])[barcode.Id].Value=="000011",
   "refresh retains the rule column by header, and open jobs keep the selected snapshot");
  CatalogFirstQuickPrintUi(dir,catalog,preset,template,barcode.Id,lot.Id);
 }

 static void CatalogFirstQuickPrintUi(string dir,SharedCatalog catalog,BatchPreset preset,LabelSettings template,string barcode,string lot){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  TField Field<TField>(object control,string name)=>(TField)control.GetType().GetField(name,members).GetValue(control);
  object Call(object control,string name,params object[] args)=>control.GetType().GetMethod(name,members).Invoke(control,args);
  TControl Control<TControl>(Form form,string name) where TControl:Control=>(TControl)form.Controls.Find(name,true)[0];
  Form Find(string name){foreach(Form form in Application.OpenForms)if(form.Controls.Find(name,true).Length==1)return form;return null;}
  using var main=new MainForm(Path.Combine(dir,"catalog-first-ui.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();
  var workspace=Field<WorkspaceStore>(main,"workspace");
  var library=new SharedCatalogLibrary(workspace.DirectoryPath);
  library.Add(catalog);
  foreach(var rule in preset.TemplateRules)rule.Printer="Microsoft Print to PDF";
  var control=LabelSettings.Default();control.Batch.Presets.Add(preset);
  Engine.Save(Path.Combine(workspace.TemplatesPath,"Control.ean.xml"),control);
  Engine.Save(Path.Combine(workspace.TemplatesPath,"Carton.ean.xml"),template);
  var incompatible=ProjectXml.Clone(template);
  incompatible.UsePaper=true;incompatible.PageWidth=50;
  Engine.Save(Path.Combine(workspace.TemplatesPath,"Too small.ean.xml"),incompatible);
  new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Save(new PrinterProfile{
   Printer="Microsoft Print to PDF",Name="Blue roll",Paper="Blue stock",Width=236,Height=177,X=.3
  });
  int phase=0;
  bool mappingRequired=false;
  using var timer=new Timer{Interval=80};
  EventHandler editRules=delegate{
   var rules=Find("catalogPrintRuleColumn");
   var libraryDialog=Find("editCatalogPrintRules");
   if(phase==0&&libraryDialog!=null){phase=1;Control<Button>(libraryDialog,"editCatalogPrintRules").PerformClick();}
   else if(phase==1&&rules!=null){
    var apply=Control<Button>(rules,"saveCatalogPrintRules");
    mappingRequired=!apply.Enabled&&Control<ComboBox>(rules,"catalogPrintPreset").SelectedIndex==0;
    Control<ComboBox>(rules,"catalogPrintRuleColumn").SelectedIndex=2;
    phase=2;apply.PerformClick();
   }else if(phase==2&&libraryDialog!=null&&library.Load(catalog.Id).PrintRules!=null){
    phase=3;timer.Stop();libraryDialog.DialogResult=DialogResult.Cancel;
   }
  };
  timer.Tick+=editRules;timer.Start();Call(main,"ShowSharedCatalogLibrary");timer.Stop();timer.Tick-=editRules;
  Check(phase==3&&mappingRequired&&library.Load(catalog.Id).PrintRules.Column=="name:Kind","real catalog library dialog saves an explicitly selected rule column");
  bool stale=false;
  try{Call(main,"ResolveCatalogPrint",catalog,catalog.Entries[0]);}
  catch(System.Reflection.TargetInvocationException failure)when(failure.InnerException is IOException){stale=true;}
  Check(stale,"stale picker results are rejected before resolving current rules or printing");

  void RunPicker(bool manual){
   phase=0;
   Exception failure=null;
   var expires=DateTime.UtcNow.AddSeconds(50);
   EventHandler verify=delegate{
    try{
     if(DateTime.UtcNow>=expires)throw new Exception("catalog-first UI did not complete the expected step "+phase);
     var picker=Find("quickPrintSharedCatalog");
     var fallback=Find("catalogPrintManualTemplate");
     var quick=Find("quickPrintCatalogRoute");
     if(phase==0&&picker!=null){
      Control<TextBox>(picker,"catalogSearch").Text=manual?"123":"cervena";
      phase=manual?1:2;
      Control<Button>(picker,"useCatalogItem").PerformClick();
     }else if(phase==1&&fallback!=null){
      var choice=Control<ComboBox>(fallback,"catalogPrintManualTemplate");
      Check(choice.Items.Count==1&&Equals(choice.Items[0],"Carton")&&choice.SelectedIndex==-1,
       "unmatched items require an explicit choice from templates linked to the selected catalog");
      phase=2;choice.SelectedIndex=0;Control<Button>(fallback,"confirmCatalogPrintTemplate").PerformClick();
     }else if(phase==2&&quick!=null&&Control<PictureBox>(quick,"quickPrintPreview").Image!=null){
      var route=Control<Label>(quick,"quickPrintCatalogRoute").Text;
      var proceed=Control<Button>(quick,"quickPrintContinue");
      Check(route.Contains("Carton")&&route.Contains(manual?"123":"000123")&&
       route.Contains(manual?Loc.T("Rozmery dokumentu"):"Blue roll")&&
       Control<TextBox>(quick,"quickPrintInput"+barcode).Text==(manual?"000099":"000007")&&!proceed.Enabled,
       "catalog selection prefills the exact item, displays routed media and blocks submission with missing required input");
      if(manual){phase=5;timer.Stop();quick.DialogResult=DialogResult.Cancel;return;}
      var quantity=Control<TextBox>(quick,"quickPrintQuantity");
      quantity.Text="0";
      Control<TextBox>(quick,"quickPrintInput"+lot).Text="LOT-A";
      phase=3;
     }else if(phase==3&&quick!=null&&Control<PictureBox>(quick,"quickPrintPreview").Image!=null&&
        Control<Label>(quick,"quickPrintInputError"+lot).Text==""){
      var proceed=Control<Button>(quick,"quickPrintContinue");
      Check(!proceed.Enabled,"invalid quantity prevents leaving the editor even with valid label data");
      Control<TextBox>(quick,"quickPrintQuantity").Text="4";
      phase=4;proceed.PerformClick();
     }else if(phase==4){
      foreach(Form form in Application.OpenForms){
       if(form.Controls.Count!=1||form.Controls[0] is not PrintPanel panel)continue;
       var plan=Field<OutputPlan>(panel,"outputPlan");
       var media=Field<PrinterProfile>(panel,"routedProfile");
       Check(plan.Placements.Count==4&&plan.Placements[0].Label.Texts[0].Text=="LOT-A"&&
        Engine.Caption(plan.Placements[0].Label)=="000007"&&media.DisplayName=="Blue roll"&&media.X==.3,
        "handoff opens the real print panel with exact count, resolved label and saved media calibration");
       phase=5;timer.Stop();form.DialogResult=DialogResult.Cancel;
       if(quick!=null)quick.DialogResult=DialogResult.Cancel;
       break;
      }
     }
    }catch(Exception ex){
     failure=ex;timer.Stop();
     var forms=new List<Form>();foreach(Form form in Application.OpenForms)forms.Add(form);
     foreach(Form form in forms)if(form!=main)form.DialogResult=DialogResult.Cancel;
    }
   };
   timer.Tick+=verify;timer.Start();Call(main,"ShowCatalogQuickPrint");timer.Stop();timer.Tick-=verify;
   if(failure!=null)throw failure;
   Check(phase==5,"catalog-first quick print completed the requested UI path");
  }
  RunPicker(false);
  RunPicker(true);
  CatalogSessionUi(main,lot);
  main.Close();
 }

 static void CatalogSessionUi(MainForm main,string lot){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  object Call(object owner,string name,params object[] args)=>owner.GetType().GetMethod(name,members).Invoke(owner,args);
  T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,members).GetValue(owner);
  T Control<T>(Form form,string name) where T:System.Windows.Forms.Control=>(T)form.Controls.Find(name,true)[0];
  Form Find(string name){foreach(Form form in Application.OpenForms)if(form.Controls.Find(name,true).Length==1)return form;return null;}
  int step=0;
  bool repaired=false;
  var expires=DateTime.UtcNow.AddSeconds(100);
  Exception failure=null;
  using var timer=new Timer{Interval=80};
  timer.Tick+=delegate{
   try{
    if(DateTime.UtcNow>expires)throw new Exception("catalog session timed out at step "+step);
    var session=Find("catalogSessionRows");
    if(session==null)return;
    var rows=Control<DataGridView>(session,"catalogSessionRows");
    var add=Control<Button>(session,"addCatalogSessionItem");
    var edit=Control<Button>(session,"editCatalogSessionItem");
    var print=Control<Button>(session,"printCatalogSession");
    var picker=Find("quickPrintSharedCatalog");
    var editor=Find("saveCatalogSessionItem");
    var chooser=Find("catalogPrintManualTemplate");
    var groups=Find("catalogSessionMediaJobs");
    bool saveReady=editor!=null&&Control<Button>(editor,"saveCatalogSessionItem").Enabled;
    void Pick(string code,int next){
     Control<TextBox>(picker,"catalogSearch").Text=code;
     step=next;Control<Button>(picker,"useCatalogItem").PerformClick();
    }
    void Fill(string value,string quantity,int next){
     Control<TextBox>(editor,"quickPrintInput"+lot).Text=value;
     Control<TextBox>(editor,"quickPrintQuantity").Text=quantity;
     step=next;
    }
    void Save(int next){step=next;Control<Button>(editor,"saveCatalogSessionItem").PerformClick();}
    if(step==0){step=1;add.PerformClick();}
    else if(step==1&&picker!=null)Pick("000123",2);
    else if(step==2&&saveReady){Control<TextBox>(editor,"quickPrintQuantity").Text="0";Save(3);}
    else if(step==3&&rows.RowCount==1&&Control<PictureBox>(session,"catalogSessionPreview").Image!=null){
     Check(!print.Enabled&&Equals(rows.Rows[0].Cells[5].Value,Loc.T("Chyba"))&&
      Control<TextBox>(session,"catalogSessionIssues").Text.Contains("Lot"),
      "session lists a missing required value and invalid count alongside a selectable label preview");
     step=4;edit.PerformClick();
    }else if(step==4&&saveReady){
     Check(Control<TextBox>(editor,"quickPrintQuantity").Text=="0","review opens the same row and restores its unfinished quantity");
     Fill("LOT-A","2",5);
    }else if(step==5&&saveReady)Save(6);
    else if(step==6&&print.Enabled){step=7;add.PerformClick();}
    else if(step==7&&picker!=null)Pick("000123",8);
    else if(step==8&&saveReady)Fill("LOT-B","3",9);
    else if(step==9&&saveReady)Save(10);
    else if(step==10&&rows.RowCount==2){step=11;add.PerformClick();}
    else if(step==11&&picker!=null)Pick("123",12);
    else if(step==12&&chooser!=null){
     Control<ComboBox>(chooser,"catalogPrintManualTemplate").SelectedIndex=0;
     step=13;Control<Button>(chooser,"confirmCatalogPrintTemplate").PerformClick();
    }else if(step==13&&saveReady)Fill("LOT-C","1",14);
    else if(step==14&&saveReady)Save(15);
    else if(step==15&&rows.RowCount==3&&print.Enabled){step=16;print.PerformClick();}
    else if(step==16&&groups!=null&&Control<Button>(groups,"openCatalogMediaJob").Enabled){
     var media=Control<DataGridView>(groups,"catalogSessionMediaJobs");
     Check(media.Rows.Count==2&&Equals(media.Rows[0].Cells[4].Value,5)&&Equals(media.Rows[1].Cells[4].Value,1),
      "real review groups repeated product rows, keeps independent quantities and separates document media");
     step=17;Control<Button>(groups,"openCatalogMediaJob").PerformClick();
    }else if(step==17){
     foreach(Form form in Application.OpenForms){
      if(form.Controls.Count!=1||form.Controls[0] is not PrintPanel panel)continue;
      if(!repaired&&Field<bool>(panel,"busy"))break;
      var plan=Field<OutputPlan>(panel,"outputPlan");
      Check(plan.Placements.Count==5&&plan.Placements[0].Label.Texts[0].Text=="LOT-A"&&
       plan.Placements[2].Label.Texts[0].Text=="LOT-B"&&plan.Placements[0].Record!=plan.Placements[2].Record,
       "existing print panel gets both edits of the same SKU as distinct row identities");
      if(!repaired){
       step=171;
       Call(panel,"GoToRepair",new LabelIssue{Record=plan.Placements[2].Record,Element=0,Message="Fixture issue"});
       break;
      }
      panel.GetType().GetField("sending",members).SetValue(panel,true);
      form.Close();
      Check(form.Visible,"session print window stays open while a submission is being resolved");
      panel.GetType().GetField("sending",members).SetValue(panel,false);
      var type=typeof(PrintPanel).Assembly.GetType("EanEtikety.PrintResult",true);
      using var result=(IDisposable)Activator.CreateInstance(type,true);
      type.GetField("Sent").SetValue(result,true);
      type.GetField("HistoryWarning").SetValue(result,"Print archive fixture warning");
      step=175;Call(panel,"ApplyResult",result);
      break;
     }
    }else if(step==171&&saveReady){
     var input=Control<TextBox>(editor,"quickPrintInput"+lot);
     Check(input.Text=="LOT-B"&&input.Focused,"a print issue linked only by source element opens and focuses the right named input in the right row");
     repaired=true;step=172;editor.DialogResult=DialogResult.Cancel;
    }else if(step==172&&groups==null&&editor==null&&print.Enabled){step=16;print.PerformClick();
    }else if(step==175){
     foreach(Form form in Application.OpenForms){
      if(form.Text!=Loc.T("Tlačiť"))continue;
      bool shown=false;
      foreach(System.Windows.Forms.Control control in form.Controls)
       if(control is TextBox&&control.Text=="Print archive fixture warning")shown=true;
      Check(shown,"a submitted group shows its archive warning after closing the print preview");
      step=18;form.DialogResult=DialogResult.OK;break;
     }
    }else if(step==18&&groups!=null){
     var media=Control<DataGridView>(groups,"catalogSessionMediaJobs");
     media.CurrentCell=media.Rows[0].Cells[0];
     Check(Equals(media.Rows[0].Cells["status"].Value,Loc.T("Odoslané"))&&!Control<Button>(groups,"openCatalogMediaJob").Enabled,
      "accepted groups are marked and cannot be submitted again from the selector");
     step=19;groups.DialogResult=DialogResult.Cancel;
    }else if(step==19&&groups==null&&print.Enabled&&Equals(rows.Rows[0].Cells[5].Value,Loc.T("Odoslané"))){
     Check(Equals(rows.Rows[1].Cells[5].Value,Loc.T("Odoslané")),"session preserves separate submitted and pending rows");
     step=20;print.PerformClick();
    }else if(step==20&&groups!=null){
     var media=Control<DataGridView>(groups,"catalogSessionMediaJobs");
     Check(media.Rows.Count==1&&Equals(media.Rows[0].Cells[4].Value,1),"reopening print includes only the pending group");
     step=21;groups.DialogResult=DialogResult.Cancel;
    }else if(step==21&&groups==null){step=22;timer.Stop();session.DialogResult=DialogResult.Cancel;}
   }catch(Exception error){
    failure=error;timer.Stop();
    var forms=new List<Form>();foreach(Form form in Application.OpenForms)forms.Add(form);
    foreach(Form form in forms)if(form!=main)form.DialogResult=DialogResult.Cancel;
   }
  };
  timer.Start();Call(main,"ShowCatalogPrintSession");timer.Stop();
  if(failure!=null)throw failure;
  Check(step==22,"multi-item catalog session completed all keyboard-accessible actions");
 }

 static void RoutedBatch(string dir){
  var table=BatchData.CsvText("Kind;SKU;Qty;Note\r\nretail;000123;2;\"two\r\nlines\"\r\ncarton;000123;3;Pallet\r\nshelf;000123;1;Shelf\r\nother-roll;000123;1;Roll\r\nUNKNOWN;000123;1;Bad\r\n;000123;1;Blank",';');
  var setup=new BatchSetup{QuantityColumn=2,TemplateRules=new(){
   new(){Value="Retail",Template="Retail"},new(){Value="carton",Template="Carton"},
   new(){Value="shelf",Template="Shelf"},new(){Value="other-roll",Template="Shelf",Printer="Zebra",MediaProfile="Blue stock"}
  },Bindings=new(){new(){Target=BatchTemplateRule.Target,Column=0},new(){Target=ProductCatalog.BatchTarget,Column=1}}};
  var models=new Dictionary<string,LabelSettings>(StringComparer.OrdinalIgnoreCase);
  foreach(string name in new[]{"Retail","Carton","Shelf"}){
   var model=LabelSettings.Default();
   model.Width=name=="Carton"?90:60;model.Kind=128;
   var input=new TemplateInput{Name="SKU",Required=true};model.Inputs.Add(input);
   Elements.Meta(model,-1).InputBinding=new NamedInputBinding{InputId=input.Id};
   model.Texts[0].Text=name;
   var data=BatchData.CsvText("SKU;Code\r\n000123;000001",';');
   model.Catalog=ProductCatalog.Import(data,true,0,-1,new Dictionary<string,int>{{input.Id,1}},model,"stock.csv").Catalog;
   models.Add(name,model);
  }
  var carton=models["Carton"];
  carton.Batch.Presets.Add(new BatchPreset{Name="Carton columns",Header=true,
   Bindings=new(){new(){Target="text:0",Column=3,HeaderName="Note"}}});
  carton.Batch.ActivePresetName="Carton columns";
  var host=LabelSettings.Default();
  host.Batch=setup.Copy();
  host.Batch.Presets.Add(BatchPresets.Capture("Routed",setup,table,false));
  string file=Path.Combine(dir,"batch-template-rules.ean.xml");
  Engine.Save(file,host);
  var stored=Engine.Load(file).Batch.Presets[0];
  var reordered=BatchData.CsvText("SKU;Qty;Note;Kind\r\n000123;1;OK;RETAIL",';');
  Check(stored.TemplateRules.Count==4&&BatchPresets.Resolve(stored,reordered,4).Columns[BatchTemplateRule.Target]==3&&
   stored.TemplateRules[3].MediaProfile=="Blue stock", "routed preset preserves rules and resolves the template column by heading");
  var now=new DateTime(2026,11,30);
  var records=BatchProcessing.PrepareRouted(table,setup,rule=>models[rule.Template],now);
  Check(records.Count==6&&records[0].Template.Name=="Retail"&&records[0].Row==2&&
   records[1].Template.Name=="Carton"&&records[1].Row==4&&records[1].Count==3&&
   Engine.Caption(records[1].Label)=="000001"&&records[1].Label.Texts[0].Text=="Pallet",
   "row routing uses physical CSV lines, destination mappings and the exact catalog code");
  Check(records[4].Row==7&&records[4].Issues.Exists(issue=>issue.Column==0&&issue.Blocking&&issue.Message.Contains("UNKNOWN"))&&
   records[5].Row==8&&records[5].Label==null,"unknown and blank template values block only their own source rows");
  var groups=BatchProcessing.PlanByMedia(records.GetRange(0,4));
  Check(groups.Count==3&&groups[0].Templates.Count==2&&groups[0].Plan.Placements.Count==3&&
   groups[0].Plan.Placements[2].Record==5&&groups[1].Plan.Width==90&&groups[1].Plan.Placements.Count==3&&
   groups[2].Media.MediaProfile=="Blue stock"&&groups[2].Plan.Placements.Count==1,
   "output groups combine compatible templates, split size and explicit media, and retain source rows and quantities");
  var missing=BatchProcessing.PrepareRouted(reordered,new BatchSetup{TemplateRules=setup.TemplateRules,
   Bindings=new(){new(){Target=BatchTemplateRule.Target,Column=3}}},rule=>throw new InvalidDataException("Missing local template"),now);
  Check(missing.Count==1&&missing[0].Issues.Exists(issue=>issue.Row==2&&issue.Column==3&&issue.Message.Contains("Retail")),
   "missing template is reported against the source row");
  Elements.Remove(host,new List<int>{0});
  Check(BatchTemplateRule.Column(host.Batch)==0&&host.Batch.Presets[0].TemplateRules.Count==4&&
   BatchPresets.Resolve(host.Batch.Presets[0],reordered,4).Columns.ContainsKey(BatchTemplateRule.Target),
   "editing label elements does not remove the template selection column or rules");
  RoutedBatchUi(dir,setup,models);
 }

 static void RoutedBatchUi(string dir,BatchSetup setup,Dictionary<string,LabelSettings> models){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  object Call(object control,string name,params object[] args)=>control.GetType().GetMethod(name,members).Invoke(control,args);
  TField Field<TField>(object control,string name)=>(TField)control.GetType().GetField(name,members).GetValue(control);
  string path=Path.Combine(dir,"routed.xlsx");
  using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Orders' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='A1' t='inlineStr'><is><t>Kind</t></is></c><c r='B1' t='inlineStr'><is><t>SKU</t></is></c><c r='C1' t='inlineStr'><is><t>Qty</t></is></c><c r='D1' t='inlineStr'><is><t>Note</t></is></c></row>"+
    "<row r='4'><c r='A4' t='inlineStr'><is><t>RETAIL</t></is></c><c r='B4' s='1'><v>123</v></c><c r='C4'><v>2</v></c></row>"+
    "<row r='7'><c r='A7' t='inlineStr'><is><t>carton</t></is></c><c r='B7' s='1'><v>123</v></c><c r='C7'><v>3</v></c><c r='D7' t='inlineStr'><is><t>Pallet</t></is></c></row>"+
    "<row r='10'><c r='A10' t='inlineStr'><is><t>other-roll</t></is></c><c r='B10' s='1'><v>123</v></c><c r='C10'><v>1</v></c></row>"+
    "<row r='15'><c r='A15' t='e'><v>#N/A</v></c><c r='B15' s='1'><v>123</v></c><c r='C15'><v>1</v></c></row>"+
    "</sheetData></worksheet>");
  }
  var tables=BatchData.Xlsx(path);
  using var main=new MainForm(Path.Combine(dir,"routed-ui.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();
  var workspace=Field<WorkspaceStore>(main,"workspace");
  var catalog=SharedCatalog.Import(BatchData.CsvText("SKU;Code;Other\r\n000123;000001;000002",';'),true,0,-1,"Stock","stock.csv").Catalog;
  new SharedCatalogLibrary(workspace.DirectoryPath).Add(catalog);
  foreach(var item in models){
   var label=ProjectXml.Clone(item.Value);label.Catalog=null;
   label.CatalogLink=new SharedCatalogLink{CatalogId=catalog.Id,Bindings=new(){
    new(){InputId=label.Inputs[0].Id,Column=item.Key=="Carton"?"name:Other":"name:Code"}
   }};
   Engine.Save(Path.Combine(workspace.TemplatesPath,item.Key+".ean.xml"),label);
  }
  var profile=new PrinterProfile{Printer="Zebra",Paper="Blue",Name="Blue stock",Width=236,Height=177};
  new PrinterProfileStore(Path.Combine(workspace.DirectoryPath,"printers.xml")).Save(profile);
  var host=LabelSettings.Default();host.Batch=setup.Copy();
  host.Batch.Presets.Add(BatchPresets.Capture("Routed",host.Batch,tables[0],true));
  host.Batch.ActivePresetName="Routed";
  Call(main,"Apply",host);
  var type=typeof(MainForm).GetNestedType("BatchWindow",System.Reflection.BindingFlags.NonPublic);
  using var window=(IDisposable)Activator.CreateInstance(type,main);
  var dialog=Field<Form>(window,"window");
  dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-20000,-20000);dialog.Show(main);
  Call(window,"InstallTables",tables);
  using var editorTimer=new Timer{Interval=80};
  bool sawRules=false;
  editorTimer.Tick+=delegate{
   foreach(Form form in Application.OpenForms){
    if(form.Controls.Find("batchTemplateRuleGrid",true) is not [DataGridView rules])continue;
    editorTimer.Stop();
    sawRules=rules.Rows.Count==4&&Equals(rules.Rows[0].Cells[1].Value,"Retail");
    rules.Rows[0].Cells[1].Value="Shelf";
    ((Button)form.Controls.Find("applyBatchTemplateRules",true)[0]).PerformClick();
    break;
   }
  };
  editorTimer.Start();Call(window,"EditTemplateRules");editorTimer.Stop();
  Check(sawRules,"the rules dialog displays the active preset and accepts a template change");
  Field<ModernTabs>(window,"batchSteps").SelectedIndex=1;
  var sampleImage=Field<PictureBox>(window,"samplePicture");
  var sampleClock=System.Diagnostics.Stopwatch.StartNew();
  while(sampleImage.Image==null&&sampleClock.ElapsedMilliseconds<8000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  Check(sampleImage.Image!=null&&Field<Label>(window,"sampleRow").Text.Contains("4"),
   "mapping shows the routed first XLSX row with its original source position");
  Call(window,"Prepare");
  var records=Field<List<BatchRecord>>(window,"batch");
  var grid=Field<DataGridView>(window,"records");
  var preview=Field<PictureBox>(window,"view");
  var print=Field<Button>(window,"printSelected");
  Check(records.Count==4&&records[0].Row==4&&records[0].Template.Name=="Shelf"&&records[0].CatalogCode=="000123"&&
   records[1].Row==7&&Engine.Caption(records[1].Label)=="000002"&&records[3].Row==15&&
   records[3].Issues.Exists(issue=>issue.Column==0&&issue.Message.Contains("#N/A"))&&grid.Columns["template"].Visible&&!print.Enabled,
   "the batch window routes sparse XLSX rows, uses distinct mappings in a shared catalog, and blocks selected errors");
  Check(!Field<ToolStripMenuItem>(window,"compareButton").Enabled,"mixed routing does not offer incomplete reference comparisons");
  Call(window,"NavigateRecord",7);
  var clock=System.Diagnostics.Stopwatch.StartNew();
  while(preview.Image==null&&clock.ElapsedMilliseconds<15000){Application.DoEvents();System.Threading.Thread.Sleep(8);}
  Check(preview.Image!=null&&Field<Label>(window,"previewCaption").Text.Contains("Carton"),
   "the real review window navigates to the selected row's destination template preview");
  Call(window,"SetIncluded",(Predicate<BatchRecord>)(record=>record.Error==null));
  Check(print.Enabled,"valid rows can be printed after excluding the worksheet error");
  using var timer=new Timer{Interval=80};
  bool sawJobs=false;
  timer.Tick+=delegate{
   foreach(Form form in Application.OpenForms){
    if(form.Controls.Find("batchMediaJobs",true) is not [DataGridView groups])continue;
    timer.Stop();
    sawJobs=groups.Rows.Count==3&&Equals(groups.Rows[0].Cells[4].Value,2)&&
     Equals(groups.Rows[1].Cells[4].Value,3)&&Equals(groups.Rows[2].Cells[2].Value,"Blue stock");
    form.DialogResult=DialogResult.Cancel;
    break;
   }
  };
  timer.Start();Call(window,"Print");timer.Stop();
  Check(sawJobs,"the standard print action shows one independently selectable job per size or explicit media profile");
  dialog.Close();Call(main,"Apply",host);main.Close();
 }

 static void SharedCatalogPatch(string dir){
  var source=BatchData.CsvText("SKU;Name;Barcode;Price\r\n000123;Old name;000010;1\r\n123;Short code;000020;2\r\n000456;Absent;000030;3",';');
  var catalog=SharedCatalog.Import(source,true,0,1,"Stock","stock.csv").Catalog.WithPrintRules(
   new CatalogPrintRules{SourceTemplate="Carton",PresetName="Routing",Column="name:Price"});
  var table=BatchData.CsvText("New price;New name;SKU;New price\r\n4;New name;000123;777\r\n ; ;123;888",';');
  var columns=new Dictionary<int,int>{{1,1},{3,0}};
  var result=catalog.Patch(table,true,2,columns);
  var after=result.Catalog;
  Check(result.Issues.Count==0&&after.Id==catalog.Id&&after.Revision!=catalog.Revision&&
   after.SourceName==catalog.SourceName&&after.Columns.SequenceEqual(catalog.Columns)&&after.PrintRules.Column=="name:Price"&&
   after.Entries.Count==3&&after.Entries[0].Code=="000123"&&after.Entries[0].ValueAt(2).Value=="000010"&&
   after.Entries[0].ValueAt(3).Value=="4"&&after.Entries[1].Name=="Short code"&&after.Entries[1].ValueAt(3).Value=="2"&&
   after.Entries[2].Name=="Absent"&&catalog.Entries[0].Name=="Old name"&&after.Find("New name")[0].Code=="000123",
   "a CSV patch pairs by the whole code and updates only selected nonblank data without changing the saved schema");
  var diff=SharedCatalog.Compare(catalog,after);
  Check(diff.Added==0&&diff.Removed==0&&diff.Changed==1&&
   diff.Items[0].Columns.SequenceEqual(new[]{"name:Name","name:Price"})&&diff.Items[0].Before.Name=="Old name",
   "a partial update compares old and new values only in modified columns");
  Check(SharedCatalog.Compare(after,after.Patch(table,true,2,columns).Catalog).Changed==0,
   "reapplying unchanged values produces an empty preview");
  var errors=BatchData.CsvText("SKU;Name\r\n000123;\"two\r\nlines\"\r\n ; \r\n000123;Duplicate\r\n999;Unknown\r\n;No code",';');
  var invalid=catalog.Patch(errors,true,0,new Dictionary<int,int>{{1,1}});
  Check(invalid.Catalog==null&&invalid.Issues.Select(issue=>(issue.Row,issue.Column)).SequenceEqual(new[]{(2,0),(5,0),(6,0),(7,0)})&&
   invalid.Issues.All(issue=>issue.Blocking),
   "duplicate, unknown and missing codes identify the original CSV lines and invalidate the entire patch");

  string xlsx=Path.Combine(dir,"catalog-patch.xlsx");
  using(var zip=ZipFile.Open(xlsx,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Updates' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='A1' t='inlineStr'><is><t>SKU</t></is></c><c r='B1' t='inlineStr'><is><t>Amount</t></is></c><c r='C1' t='inlineStr'><is><t>Check</t></is></c></row>"+
    "<row r='8'><c r='A8' s='1'><v>123</v></c><c r='B8'><v>4</v></c><c r='C8' t='e'><v>#N/A</v></c></row>"+
    "<row r='19'><c r='A19'><v>123</v></c><c r='B19'><v>5</v></c></row>"+
    "</sheetData></worksheet>");
  }
  var workbook=BatchData.Xlsx(xlsx)[0];
  var badExcel=after.Patch(workbook,true,0,new Dictionary<int,int>{{3,2}});
  Check(badExcel.Catalog==null&&badExcel.Issues.Count==1&&badExcel.Issues[0].Row==8&&
   badExcel.Issues[0].Column==2&&badExcel.Issues[0].Message.Contains("#N/A"),
   "a selected XLSX error is reported with the original worksheet row and column");
  var excel=after.Patch(workbook,true,0,new Dictionary<int,int>{{3,1}}).Catalog;
  File.Delete(xlsx);
  var library=new SharedCatalogLibrary(Path.Combine(dir,"partial-catalog"));
  library.Add(catalog);
  library.Replace(catalog,excel);
  var label=LabelSettings.Default();
  var amount=new TemplateInput{Name="Amount"};
  label.Inputs.Add(amount);
  label.CatalogLink=new SharedCatalogLink{CatalogId=catalog.Id,Bindings=new(){new(){InputId=amount.Id,Column="name:Price"}}};
  var saved=library.Load(catalog.Id);
  var mapped=saved.InputValues(label,saved.Find("000123")[0])[amount.Id];
  Check(saved.PrintRules.PresetName=="Routing"&&mapped.Value=="4"&&mapped.Kind==TextInputKind.WorksheetNumber&&
   saved.Find("123")[0].ValueAt(3).Value=="5"&&saved.Entries[0].Row==2&&
   library.Resolve(label).Catalog.Find("000123")[0].ValueAt(0)==mapped,
   "quick and batch print read the saved patch without the XLSX file and distinguish padded and unpadded codes");
  var multiLine=BatchData.CsvText("SKU;Name\r\n000123;\"first\r\nsecond\"",';');
  var nameMapping=new Dictionary<int,int>{{1,1}};
  library.Replace(saved,saved.Patch(multiLine,true,0,nameMapping).Catalog);
  var reloaded=library.Load(catalog.Id);
  Check(reloaded.Find("000123")[0].Name=="first\nsecond"&&
   ReferenceEquals(reloaded,reloaded.Patch(multiLine,true,0,nameMapping).Catalog),
   "a saved multiline CSV value does not appear changed when applied a second time");
  SharedCatalogPatchWinForms(dir,catalog,table);
 }

 static void SharedCatalogPatchWinForms(string dir,SharedCatalog catalog,DataTableSource source){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  using var main=new MainForm(Path.Combine(dir,"partial-catalog-ui.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();
  object Call(string method,params object[] args)=>typeof(MainForm).GetMethod(method,members).Invoke(main,args);
  Control Find(Form dialog,string name)=>dialog.Controls.Find(name,true)[0];
  void Interact(string control,Action<Form> act,Action show){
   bool inspected=false;
   Exception failure=null;
   using var timer=new Timer{Interval=80};
   var expires=DateTime.UtcNow.AddSeconds(35);
   timer.Tick+=delegate{
    var dialogs=Application.OpenForms.Cast<Form>().Where(form=>form!=main).ToArray();
    try{
     if(DateTime.UtcNow>=expires)throw new TimeoutException(control);
     if(inspected)return;
     var dialog=Array.Find(dialogs,form=>form.Controls.Find(control,true).Length==1);
     if(dialog==null)return;
     inspected=true;
     act(dialog);
    }catch(Exception ex){
     failure=ex;
     timer.Stop();
     foreach(var dialog in dialogs.Reverse())dialog.DialogResult=DialogResult.Cancel;
    }
   };
   timer.Start();
   show();
   timer.Stop();
   if(failure!=null)throw failure;
   Check(inspected,"partial catalog update opens "+control);
  }
  SharedCatalog candidate=null;
  Interact("sharedCatalogPatchMapping",dialog=>{
   var grid=(DataGridView)Find(dialog,"sharedCatalogPatchMapping");
   var options=(DataGridViewComboBoxColumn)grid.Columns[1];
   var preview=(Button)Find(dialog,"previewSharedCatalogPatch");
   var code=(ComboBox)Find(dialog,"sharedCatalogPatchCode");
   Check(code.SelectedIndex==3&&grid.Rows.Count==3&&!preview.Enabled&&
    grid.Rows.Cast<DataGridViewRow>().All(row=>Equals(row.Cells[1].Value,options.Items[0])),
    "the actual mapping dialog matches the key header but requires explicit selection of editable destinations");
   grid.Rows[0].Cells[1].Value=options.Items[2];
   grid.Rows[2].Cells[1].Value=options.Items[1];
   preview.PerformClick();
  },()=>candidate=(SharedCatalog)Call("ReadSharedCatalogPatch",main,catalog,new List<DataTableSource>{source},true));
  Check(candidate?.Entries[0].Name=="New name"&&candidate.Entries[0].ValueAt(3).Value=="4",
   "the dialog applies its selected source-to-destination mappings");
  bool accepted=true;
  Interact("sharedCatalogChanges",dialog=>{
   var grid=(DataGridView)Find(dialog,"sharedCatalogChanges");
   grid.CurrentCell=grid[0,0];
   var details=Find(dialog,"sharedCatalogChangedValues").Text;
   Check(grid.RowCount==1&&Equals(grid["code",0].Value,"000123")&&Equals(grid["fields",0].Value,"Name, Price")&&
    details.Contains("Old name → New name")&&details.Contains("1 → 4")&&
    Find(dialog,"confirmSharedCatalogUpdate").Enabled,"the actual preview shows the full code and original and replacement values");
   dialog.DialogResult=DialogResult.Cancel;
  },()=>accepted=(bool)Call("ConfirmSharedCatalogUpdate",main,catalog,candidate,LabelSettings.Default(),true));
  Check(!accepted&&catalog.Entries[0].Name=="Old name","cancelling the partial preview leaves the original catalog intact");
  Interact("sharedCatalogChanges",dialog=>{
   Check(!Find(dialog,"confirmSharedCatalogUpdate").Enabled,"an empty partial preview cannot request a save");
   dialog.DialogResult=DialogResult.Cancel;
  },()=>Call("ConfirmSharedCatalogUpdate",main,catalog,catalog,LabelSettings.Default(),true));
 }

 static void SharedCatalogJobs(string dir){
  var table=BatchData.CsvText("SKU;Name;Barcode;Notes\r\n000123;Red label;000042;Short\r\n123;Other label;000987;Long\r\n000999;Old label;000777;Old",';');
  var first=SharedCatalog.Import(table,true,0,1,"Stock","stock.csv").Catalog;
  var library=new SharedCatalogLibrary(Path.Combine(dir,"shared-catalogs"));
  library.Add(first);
  LabelSettings Template(string field,string column){
   var result=LabelSettings.Default();
   result.Width=85;result.Kind=128;result.BarWidth=55;result.BarX=5;
   var barcode=new TemplateInput{Name="Barcode",Required=true,DefaultValue="DEFAULT"};
   var text=new TemplateInput{Name=field,Required=true,DefaultValue="Default text"};
   result.Inputs.AddRange(new[]{barcode,text});
   Elements.Meta(result,-1).InputBinding=new NamedInputBinding{InputId=barcode.Id};
   Elements.Meta(result,0).InputBinding=new NamedInputBinding{InputId=text.Id};
   result.CatalogLink=new SharedCatalogLink{CatalogId=first.Id,Bindings=new(){
    new(){InputId=barcode.Id,Column="name:Barcode"},new(){InputId=text.Id,Column=column}
   }};
   return result;
  }
  var label=Template("Product name","name:Name");
  var carton=Template("Description","name:Notes");
  string templateFile=Path.Combine(dir,"shared-label.ean.xml");
  Engine.Save(templateFile,label);
  label=Engine.Load(templateFile);
  Check(label.Catalog==null&&label.CatalogLink.CatalogId==first.Id&&library.List().Count==1,
   "templates store a durable shared catalog link and the two templates need only one library entry");
  var preparedLabel=library.Resolve(label);
  var preparedCarton=library.Resolve(carton);
  var today=new DateTime(2026,11,30);
  var firstItem=preparedLabel.Catalog.Entries[0];
  var quick=QuickPrint.Prepare(preparedLabel,null,today,null,preparedLabel.Catalog.ValuesFor(firstItem));
  Check(quick.CanPrint&&Engine.Caption(quick.CreatePlan(2).Placements[0].Label)=="000042"&&
   quick.Label.Texts[0].Text=="Red label"&&quick.Label.CatalogLink==null,
   "quick print uses the linked catalog and preserves padded barcodes without carrying the link into output");
  var batch=BatchData.CsvText("SKU;Qty\r\n000123;3\r\n123;2\r\n00012;1",';');
  var mapping=new List<ColumnBinding>{new(){Target=ProductCatalog.BatchTarget,Column=0}};
  var records=BatchProcessing.Prepare(preparedCarton,batch,true,mapping,1,0,today);
  Check(records[0].Label.Texts[0].Text=="Short"&&records[0].Count==3&&Engine.Caption(records[0].Label)=="000042"&&
   records[1].Label.Texts[0].Text=="Long"&&Engine.Caption(records[1].Label)=="000987"&&records[2].Label==null&&records[2].Row==4,
   "the second template's mapping is independent and the batch uses exact shared keys and source rows");

  var source=BatchData.CsvText("Name;SKU;Barcode;Notes\r\nChanged label;000123;000123;Short\r\nOther label;123;000987;Long\r\nNew label;001001;000001;New",';');
  var candidate=SharedCatalog.Import(source,true,1,0,first.Name,"updated.csv",first.Id).Catalog;
  var diff=SharedCatalog.Compare(first,candidate);
  Check(diff.Added==1&&diff.Changed==1&&diff.Removed==1&&diff.RemovedColumns.Count==0&&library.Load(first.Id).Revision==first.Revision,
   "preview compares item and column identities without updating the local catalog");
  library.Replace(first,candidate);
  var current=library.Resolve(label);
  var result=QuickPrint.Prepare(current,null,today,null,current.Catalog.ValuesFor(current.Catalog.Entries[0]));
  Check(result.CanPrint&&result.Label.Texts[0].Text=="Changed label"&&Engine.Caption(result.Label)=="000123"&&
   QuickPrint.Prepare(preparedLabel,null,today,null,preparedLabel.Catalog.ValuesFor(firstItem)).Label.Texts[0].Text=="Red label",
   "a confirmed update reaches all subsequent jobs while the open job keeps its original dataset");
  records=BatchProcessing.Prepare(library.Resolve(carton),batch,true,mapping,1,0,today);
  Check(records[0].Label.Texts[0].Text=="Short"&&Engine.Caption(records[0].Label)=="000123",
   "the second template immediately uses the same updated library entry after confirmation");
  string original=Path.Combine(dir,"shared-catalogs"),restored=Path.Combine(dir,"catalog-restored"),backup=Path.Combine(dir,"catalog-backup.zip");
  var templatesPath=Directory.CreateDirectory(Path.Combine(original,"Templates")).FullName;
  Engine.Save(Path.Combine(templatesPath,"Label.ean.xml"),label);
  Engine.Save(Path.Combine(templatesPath,"Carton.ean.xml"),carton);
  new WorkspaceBackup(original).Export(backup,true,false);
  var restore=new WorkspaceBackup(restored);
  var plan=restore.Open(backup).Preview(false);
  Check(plan.Items.Count==3&&plan.Items.Exists(item=>item.SharedCatalog&&item.Name==candidate.Name)&&restore.Restore(plan).Applied==3,
   "a template backup previews and restores its shared catalog once");
  var restoredLibrary=new SharedCatalogLibrary(restored);
  var restoredCarton=restoredLibrary.Resolve(Engine.Load(Path.Combine(restored,"Templates","Carton.ean.xml")));
  Check(restoredLibrary.Load(first.Id).Revision==candidate.Revision&&
   Engine.Caption(BatchProcessing.Prepare(restoredCarton,batch,true,mapping,1,0,today)[0].Label)=="000123"&&
   restore.Open(backup).Preview(false).Items.TrueForAll(item=>item.Action==WorkspaceRestoreAction.Keep),
   "a restored template retains its catalog ID and can prepare a batch in a fresh workspace");
  string xlsx=Path.Combine(dir,"shared-stock.xlsx");
  using(var zip=ZipFile.Open(xlsx,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Stock' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='A1' t='inlineStr'><is><t>SKU</t></is></c><c r='B1' t='inlineStr'><is><t>Name</t></is></c><c r='C1' t='inlineStr'><is><t>Barcode</t></is></c><c r='D1' t='inlineStr'><is><t>Notes</t></is></c></row>"+
    "<row r='6'><c r='A6' s='1'><v>123</v></c><c r='B6' t='inlineStr'><is><t>From Excel</t></is></c><c r='C6' s='1'><v>42</v></c><c r='D6' t='e'><v>#N/A</v></c></row>"+
    "</sheetData></worksheet>");
  }
  var excel=SharedCatalog.Import(BatchData.Xlsx(xlsx)[0],true,0,1,first.Name,"shared-stock.xlsx",first.Id).Catalog;
  library.Replace(candidate,excel);
  File.Delete(xlsx);
  var ready=library.Resolve(label);
  var excelRecords=BatchProcessing.Prepare(ready,batch,true,mapping,1,0,today);
  var badExcel=BatchProcessing.Prepare(library.Resolve(carton),batch,true,mapping,1,0,today);
  Check(excel.Entries[0].Row==6&&excel.Entries[0].Code=="000123"&&Engine.Caption(excelRecords[0].Label)=="000042"&&
   badExcel[0].Label==null&&badExcel[0].Issues.Exists(issue=>issue.Message.Contains("#N/A")),
   "XLSX import preserves padded keys, typed values and mapped errors after the source file has been removed");
  var missingTable=BatchData.CsvText("SKU;Name;Barcode\r\n000123;New label;000321",';');
  var missing=SharedCatalog.Import(missingTable,true,0,1,first.Name,"reduced.csv",first.Id).Catalog;
  Check(SharedCatalog.Compare(candidate,missing).RemovedColumns.Contains("Notes")&&missing.MissingColumns(carton.CatalogLink).Contains("Notes"),
   "preview identifies a removed source column and the affected template mapping");
  bool stale=false;
  try{library.Replace(first,missing);}catch(IOException){stale=true;}
  Check(stale&&library.Load(first.Id).Revision==excel.Revision,"a stale preview cannot overwrite a confirmed update");
  library.Replace(excel,missing);
  bool unresolved=false;
  try{library.Resolve(carton);}catch(InvalidDataException ex){unresolved=ex.Message.Contains("Notes");}
  Check(unresolved,"a missing mapped column blocks resolution and is identified by name");
  var duplicate=SharedCatalog.Import(BatchData.CsvText("SKU;Name\r\n000123;\"two\r\nlines\"\r\n000123;duplicate",';'),
   true,0,1,"Copy","invalid.csv");
  Check(duplicate.Catalog==null&&duplicate.Issues.Exists(issue=>issue.Row==2)&&duplicate.Issues.Exists(issue=>issue.Row==4),
   "shared catalog import blocks duplicates and retains physical CSV source lines");
  SharedCatalogWinForms(dir,candidate,missing,label,carton,batch);
 }

 static void SharedCatalogWinForms(string dir,SharedCatalog catalog,SharedCatalog reduced,LabelSettings label,LabelSettings carton,DataTableSource source){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  object Call(object control,string name,params object[] args)=>control.GetType().GetMethod(name,members).Invoke(control,args);
  TField Field<TField>(object control,string name)=>(TField)control.GetType().GetField(name,members).GetValue(control);
  using var main=new MainForm(Path.Combine(dir,"shared-ui.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();
  var workspace=Field<WorkspaceStore>(main,"workspace");
  var library=new SharedCatalogLibrary(workspace.DirectoryPath);
  library.Add(catalog);
  Engine.Save(Path.Combine(workspace.TemplatesPath,"Carton.ean.xml"),carton);
  var invalid=ProjectXml.Encode(carton).Replace("<Width>85</Width>","<Width>9</Width>",StringComparison.Ordinal);
  File.WriteAllText(Path.Combine(workspace.TemplatesPath,"Broken.ean.xml"),invalid);
  bool inspected=false;
  using var timer=new Timer{Interval=80};
  bool csvNameVisible=false;
  EventHandler checkImport=delegate{
   foreach(Form dialog in Application.OpenForms){
    var names=dialog.Controls.Find("sharedCatalogName",true);
    if(names.Length!=1)continue;
    timer.Stop();
    csvNameVisible=names[0].Visible&&names[0].Enabled;
    names[0].Text="New stock name";
    ((ComboBox)dialog.Controls.Find("sharedCatalogCodeColumn",true)[0]).SelectedIndex=1;
    ((Button)dialog.Controls.Find("previewSharedCatalogChanges",true)[0]).PerformClick();
    break;
   }
  };
  timer.Tick+=checkImport;timer.Start();
  var fromCsv=(SharedCatalog)Call(main,"ReadSharedCatalog",main,new List<DataTableSource>{source},true,"stock.csv",null);
  timer.Stop();timer.Tick-=checkImport;
  Check(csvNameVisible&&fromCsv?.Name=="New stock name"&&fromCsv.Entries[0].Code=="000123",
   "the CSV import dialog keeps the editable name and takes the selected item key");
  var withUnmapped=ProjectXml.Clone(label);
  withUnmapped.Inputs.Add(new TemplateInput{Name="Notes",DefaultValue="Fixed"});
  bool unmapped=false;
  EventHandler checkMapping=delegate{
   foreach(Form dialog in Application.OpenForms){
    var controls=dialog.Controls.Find("sharedCatalogTemplateMapping",true);
    if(controls.Length!=1)continue;
    timer.Stop();
    var grid=(DataGridView)controls[0];
    var choices=(DataGridViewComboBoxColumn)grid.Columns[1];
    unmapped=Equals(grid.Rows[2].Cells[1].Value,choices.Items[0])&&!Equals(grid.Rows[1].Cells[1].Value,choices.Items[0]);
    ((Button)dialog.Controls.Find("saveSharedCatalogLink",true)[0]).PerformClick();
    break;
   }
  };
  timer.Tick+=checkMapping;timer.Start();
  var edit=typeof(MainForm).GetMethod("EditSharedCatalogLink",members,null,new[]{typeof(Form),typeof(LabelSettings)},null);
  bool linkChanged=(bool)edit.Invoke(main,new object[]{main,withUnmapped});
  timer.Stop();timer.Tick-=checkMapping;
  Check(unmapped&&!linkChanged&&withUnmapped.CatalogLink.Bindings.Count==2,
   "reopening a mapping keeps explicitly unmapped inputs even when the catalog has a matching header");
  EventHandler checkPreview=delegate{
   foreach(Form dialog in Application.OpenForms){
    var controls=dialog.Controls.Find("sharedCatalogSchemaChanges",true);
    if(controls.Length!=1)continue;
    timer.Stop();
    inspected=controls[0].Text.Contains("Carton")&&controls[0].Text.Contains("Notes");
    dialog.DialogResult=DialogResult.Cancel;
    break;
   }
  };
  timer.Tick+=checkPreview;timer.Start();
  var accepted=(bool)Call(main,"ConfirmSharedCatalogUpdate",main,catalog,reduced,label,false);
  timer.Stop();timer.Tick-=checkPreview;
  Check(inspected&&!accepted&&library.Load(catalog.Id).Revision==catalog.Revision,
   "the real preview identifies an affected saved template and cancellation keeps the saved catalog");
  Exception failure=null;
  int phase=0;
  var expires=DateTime.UtcNow.AddSeconds(35);
  Form Find(string name){
   foreach(Form form in Application.OpenForms)if(form.Controls.Find(name,true).Length==1)return form;
   return null;
  }
  EventHandler checkQuick=delegate{
   var quick=Find("quickPrintCatalog");
   var picker=Find("catalogSearch");
   try{
    if(DateTime.UtcNow>=expires)throw new Exception("shared quick print did not present its rendered preview");
    if(quick==null)return;
    if(phase==0){phase=1;((Button)quick.Controls.Find("quickPrintCatalog",true)[0]).PerformClick();}
    else if(phase==1&&picker!=null){
     picker.Controls.Find("catalogSearch",true)[0].Text="000123";
     phase=2;
     ((Button)picker.Controls.Find("useCatalogItem",true)[0]).PerformClick();
    }else if(phase==2&&quick.Controls.Find("quickPrintContinue",true)[0].Enabled&&
       ((PictureBox)quick.Controls.Find("quickPrintPreview",true)[0]).Image!=null){
     Check(quick.Controls.Find("quickPrintInput"+label.Inputs[0].Id,true)[0].Text=="000123"&&
      quick.Controls.Find("quickPrintInput"+label.Inputs[1].Id,true)[0].Text=="Changed label",
      "quick print opens the shared catalog from the workspace and previews the selected values");
     phase=3;timer.Stop();quick.DialogResult=DialogResult.Cancel;
    }
   }catch(Exception ex){
    failure=ex;timer.Stop();
    if(picker!=null)picker.DialogResult=DialogResult.Cancel;
    if(quick!=null)quick.DialogResult=DialogResult.Cancel;
   }
  };
  timer.Tick+=checkQuick;timer.Start();Call(main,"ShowQuickPrint",main,label);timer.Stop();timer.Tick-=checkQuick;
  if(failure!=null)throw failure;
  Check(phase==3,"shared quick print completed");
  carton.Batch.Bindings=new(){new(){Target=ProductCatalog.BatchTarget,Column=0,HeaderName="SKU"}};
  carton.Batch.QuantityColumn=1;
  Call(main,"Apply",carton);
  Check(((LabelSettings)Call(main,"Read")).CatalogLink.CatalogId==catalog.Id,"editor round trips a shared link");
  var windowType=typeof(MainForm).GetNestedType("BatchWindow",System.Reflection.BindingFlags.NonPublic);
  using var window=(IDisposable)Activator.CreateInstance(windowType,main);
  var dialogForm=Field<Form>(window,"window");
  dialogForm.StartPosition=FormStartPosition.Manual;dialogForm.Location=new Point(-20000,-20000);dialogForm.Show(main);
  Call(window,"InstallTables",new List<DataTableSource>{source});
  Call(window,"Prepare");
  var preview=Field<PictureBox>(window,"view");
  var clock=System.Diagnostics.Stopwatch.StartNew();
  while(preview.Image==null&&clock.ElapsedMilliseconds<20000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
  var records=Field<List<BatchRecord>>(window,"batch");
  Check(preview.Image!=null&&records.Count==3&&records[0].Label.Texts[0].Text=="Short"&&
   Engine.Caption(records[0].Label)=="000123"&&records[0].Count==3&&records[2].Row==4&&records[2].Label==null,
   "batch preview resolves the other template from the same shared library and retains row diagnostics");
  dialogForm.Close();Call(main,"Apply",carton);main.Close();
 }

 static void CatalogBatch(string dir){
  var template=LabelSettings.Default();
  template.Width=100;template.Height=58;template.Kind=128;template.BarX=5;template.BarWidth=60;
  var code=new TemplateInput{Name="Barcode",Required=true,DefaultValue="DEFAULT"};
  var name=new TemplateInput{Name="Name",DefaultValue="Default name"};
  var lot=new TemplateInput{Name="Lot",Required=true,DefaultValue="DEFAULT-LOT"};
  template.Inputs.AddRange(new[]{code,name,lot});
  template.Texts.Add(new TextItem{X=3,Y=40,Width=70,Height=7,Text="Lot"});
  Elements.Meta(template,-1).InputBinding=new(){InputId=code.Id};
  Elements.Meta(template,0).InputBinding=new(){InputId=name.Id};
  Elements.Meta(template,1).InputBinding=new(){InputId=lot.Id};
  var table=BatchData.CsvText("SKU;Code;Name;Lot\r\n000123;000042;First item;Stock lot\r\n123;000987;Second item;Second lot",';');
  var imported=ProductCatalog.Import(table,true,0,2,new Dictionary<string,int>{{code.Id,1},{name.Id,2},{lot.Id,3}},
   template,"catalog.csv");
  template.Catalog=imported.Catalog;
  var instant=new DateTime(2026,11,30);
  var bindings=new List<ColumnBinding>{
   new(){Target=ProductCatalog.BatchTarget,Column=0},new(){Target=TemplateInput.Target(lot.Id),Column=2}
  };
  var csv=BatchData.CsvText("SKU;Qty;Lot;Notes\r\n000123;24;LOT-25;\"two\r\nlines\"\r\n"+
   "123;1;LOT-26;\r\n00012;2;LOT-27;\r\n;1;LOT-28;\r\n000123;3;;\r\n000123;2;LOT-29;",';');
  var rows=BatchProcessing.Prepare(template,csv,true,bindings,1,0,instant);
  Check(rows[0].Label!=null&&rows[0].PreviewLabel.Texts[0].Text=="First item"&&
   Engine.Caption(rows[0].Label)=="000042"&&rows[0].Label.Texts[1].Text=="LOT-25"&&rows[0].Count==24,
   "catalog batch lookup supplies linked artwork while the mapped lot and quantity come from the source row");
  Check(rows[1].Row==4&&Engine.Caption(rows[1].Label)=="000987","catalog codes with and without leading zeros remain distinct");
  Check(rows[2].Row==5&&rows[2].Label==null&&rows[2].PreviewLabel==null&&
   rows[2].Issues.Exists(issue=>issue.Blocking&&issue.Row==5&&issue.Column==0&&issue.Message.Contains("00012")),
   "an unknown partial code is blocked with the exact physical CSV line and lookup column");
  Check(rows[3].Row==6&&rows[3].Label==null&&rows[3].Issues.Exists(issue=>issue.Blocking&&issue.Row==6&&issue.Column==0),
   "a missing catalog code reports the physical CSV line and lookup column");
  Check(rows[4].Row==7&&rows[4].Label==null&&rows[4].Issues.Exists(issue=>issue.Blocking&&issue.Row==7&&issue.Column==2),
   "an explicitly mapped blank required input is validated from the batch and does not fall back to the catalog value");
  Check(rows[5].Row==8&&rows[5].Label!=null&&rows[5].Label.Texts[1].Text=="LOT-29","the same catalog code can occur in successive independent batch records");
  Check(OutputPlan.Create(new(){rows[0],rows[1],rows[5]},template,instant).Placements.Count==27&&rows[0].Label.Catalog==null,
   "only the selected, resolved labels and requested quantities enter the output plan");
  var catalogOnly=BatchProcessing.Prepare(template,csv,true,new(){bindings[0]},1,0,instant);
  Check(catalogOnly[0].Label.Texts[1].Text=="Stock lot","unmapped inputs keep their catalog values");
  var noCatalog=ProjectXml.Clone(template);noCatalog.Catalog=null;
  Check(BatchProcessing.Prepare(noCatalog,csv,true,bindings,1,0,instant)[0] is {Label:null,Error:not null},
   "a lookup mapped without a catalog cannot turn into printing template defaults");
  var ordinary=BatchProcessing.Prepare(template,csv,true,new(){bindings[1]},1,0,instant);
  Check(ordinary[0].Label!=null&&Engine.Caption(ordinary[0].Label)=="DEFAULT","ordinary batches remain available without selecting a catalog code column");
  var single=BatchData.Record(template,new[]{"000123","1","SINGLE"},bindings,1,0,12,instant);
  var rejected=BatchData.Record(template,new[]{"00012","1","SINGLE"},bindings,1,0,13,instant);
  Check(single.Label!=null&&Engine.Caption(single.Label)=="000042"&&
   rejected.Label==null&&rejected.Issues.Exists(issue=>issue.Row==13&&issue.Column==0&&issue.Blocking),
   "the public record preparer uses the same exact catalog lookup and cannot emit defaults for an unknown item");

  template.Batch.Bindings=bindings;
  template.Batch.QuantityColumn=1;
  var preset=BatchPresets.Capture("Stock run",template.Batch,csv,false);
  template.Batch.Presets.Add(preset);template.Batch.ActivePresetName=preset.Name;
  string project=Path.Combine(dir,"catalog-batch.ean.xml");
  Engine.Save(project,template);
  template=Engine.Load(project);
  preset=template.Batch.Presets[0];
  Check(preset.Bindings.Exists(binding=>binding.Target==ProductCatalog.BatchTarget&&binding.HeaderName=="SKU"),
   "the catalog key mapping survives project and preset round trips");
  var edited=ProjectXml.Clone(template);Elements.Remove(edited,new(){0});
  Check(edited.Batch.Presets[0].Bindings.Exists(binding=>binding.Target==ProductCatalog.BatchTarget)&&
   edited.Batch.Bindings.Exists(binding=>binding.Target==ProductCatalog.BatchTarget),"layout edits keep the independent catalog mapping");
  var withoutHeader=BatchData.CsvText("Lot;Quantity;Item\r\nNEW;2;000123",';');
  Check(BatchPresets.Resolve(preset,withoutHeader,3).Problems.ContainsKey(ProductCatalog.BatchTarget),
   "a missing catalog key header in a saved preset is reported before the batch is prepared");
  var spaced=BatchData.CsvText("SKU;Qty;Lot;Order\r\n000123;1;L;Order 1\r\n ;; ;\r\n123;1;L;Order 2",';');
  var comparisonMapping=template.Batch.Copy();
  comparisonMapping.UniqueColumn=3;
  var comparison=BatchComparison.Compare(spaced,spaced,comparisonMapping,true,3,3);
  var reference=BatchReferences.Capture(spaced,comparisonMapping,3,"orders.csv",null,DateTime.UtcNow);
  var compared=BatchReferences.Compare(spaced,comparisonMapping,reference);
  Check(comparison.Issues.Count==0&&comparison.Unchanged==2&&reference.RowCount==2&&
   compared.Issues.Count==0&&compared.Unchanged==2&&BatchReferences.Open(reference).SourceRow(1)==4,
   "blank catalog rows are skipped consistently in preparation, comparison and saved batch references");

  string xlsx=Path.Combine(dir,"catalog-batch.xlsx");
  using(var zip=ZipFile.Open(xlsx,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Stock' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf/><xf numFmtId='164'/></cellXfs></styleSheet>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData>"+
    "<row r='1'><c r='A1' t='inlineStr'><is><t>Lot</t></is></c><c r='B1' t='inlineStr'><is><t>Qty</t></is></c><c r='C1' t='inlineStr'><is><t>SKU</t></is></c></row>"+
    "<row r='3'><c r='A3' t='inlineStr'><is><t>X-3</t></is></c><c r='B3'><v>2</v></c><c r='C3' s='1'><v>123</v></c></row>"+
    "<row r='5'><c r='A5' t='inlineStr'><is><t>X-5</t></is></c><c r='B5'><v>1</v></c><c r='C5' t='inlineStr'><is><t>123</t></is></c></row>"+
    "<row r='8'><c r='A8' t='inlineStr'><is><t>X-8</t></is></c><c r='B8'><v>1</v></c><c r='C8' t='e'><v>#N/A</v></c></row>"+
    "</sheetData></worksheet>");
  }
  var sheet=BatchData.Xlsx(xlsx)[0];
  var mapped=BatchPresets.Resolve(preset,sheet,3);
  Check(mapped.Problems.Count==0&&mapped.Columns[ProductCatalog.BatchTarget]==2,"saved preset remaps the catalog key by header after Excel columns are reordered");
  var sheetBindings=new List<ColumnBinding>{
   new(){Target=ProductCatalog.BatchTarget,Column=mapped.Columns[ProductCatalog.BatchTarget]},
   new(){Target=TemplateInput.Target(lot.Id),Column=mapped.Columns[TemplateInput.Target(lot.Id)]}
  };
  var worksheet=BatchProcessing.Prepare(template,sheet,true,sheetBindings,mapped.Columns["quantity"],0,instant);
  Check(worksheet.Count==3&&worksheet[0].Row==3&&Engine.Caption(worksheet[0].Label)=="000042"&&
   worksheet[0].Count==2&&worksheet[0].Label.Texts[1].Text=="X-3"&&worksheet[1].Row==5&&Engine.Caption(worksheet[1].Label)=="000987",
   "padded numeric and literal Excel keys preserve zeros and sparse worksheet row numbers");
  Check(worksheet[2].Row==8&&worksheet[2].Label==null&&worksheet[2].Issues.Exists(issue=>
   issue.Blocking&&issue.Row==8&&issue.Column==2&&issue.Message.Contains("#N/A")),
   "an Excel error in the lookup column is reported at its original workbook cell");
  CatalogBatchDialog(dir,template,sheet);
 }

 static void CatalogBatchDialog(string dir,LabelSettings template,DataTableSource sheet){
  const System.Reflection.BindingFlags members=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  object Call(object control,string name,params object[] args)=>control.GetType().GetMethod(name,members).Invoke(control,args);
  using var main=new MainForm(Path.Combine(dir,"catalog-batch-ui.xml"));
  main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-20000,-20000);main.Show();
  Call(main,"Apply",template);
  var windowType=typeof(MainForm).GetNestedType("BatchWindow",System.Reflection.BindingFlags.NonPublic);
  using var window=(IDisposable)Activator.CreateInstance(windowType,main);
  var batchForm=(Form)windowType.GetField("window",members).GetValue(window);
  batchForm.StartPosition=FormStartPosition.Manual;batchForm.Location=new Point(-20000,-20000);
  batchForm.Show(main);
  Call(window,"InstallTables",new List<DataTableSource>{sheet});
  var mapping=(DataGridView)windowType.GetField("mapping",members).GetValue(window);
  var targets=(List<string>)windowType.GetField("targets",members).GetValue(window);
  int lookup=targets.IndexOf(ProductCatalog.BatchTarget);
  Check(lookup>=0&&Convert.ToString(mapping.Rows[lookup].Cells["column"].Value).Contains("SKU"),
   "the real batch mapping restores the catalog key field from the active preset");
  Check((bool)Call(window,"CanPrepare"),"catalog setup can be prepared");
  Call(window,"Prepare");
  var preview=(PictureBox)windowType.GetField("view",members).GetValue(window);
  var caption=(Label)windowType.GetField("previewCaption",members).GetValue(window);
  var records=(DataGridView)windowType.GetField("records",members).GetValue(window);
  var clock=System.Diagnostics.Stopwatch.StartNew();
  while(preview.Image==null&&clock.ElapsedMilliseconds<20000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
  Check(records.RowCount==3&&preview.Image!=null&&caption.Text.Contains("3")&&caption.Text.Contains("000123"),
   "the review step shows the rendered catalog label and the original row and catalog key");
  Check(!((Button)windowType.GetField("printSelected",members).GetValue(window)).Enabled,
   "an included unresolved catalog row blocks the normal print action");
  bool inspected=false;
  Exception failure=null;
  using var timer=new Timer{Interval=80};
  timer.Tick+=delegate{
   foreach(Form dialog in Application.OpenForms){
    if(dialog.Controls.Find("batchIssues",true) is not {Length:1} controls)continue;
    timer.Stop();
    try{
     var issues=(DataGridView)controls[0];
     Check(issues.RowCount==1&&(int)issues.Rows[0].Cells["source"].Value==8&&(int)issues.Rows[0].Cells["column"].Value==3,
      "catalog lookup errors appear in the real issue list with the original row and column");
     issues.CurrentCell=issues.Rows[0].Cells["source"];
     inspected=true;
     dialog.AcceptButton.PerformClick();
    }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
    break;
   }
  };
  timer.Start();Call(window,"ShowIssues");timer.Stop();
  if(failure!=null)throw failure;
  Check(inspected&&(int)records.CurrentRow.Cells["row"].Value==8&&preview.Image==null,
   "jumping from a lookup error selects the original unresolved record without presenting an unrelated label");
  Call(window,"ActivatePreset",new object[]{null});
  var reordered=BatchData.CsvText("SKU;Qty;Lot\r\n000123;2;NEW",';');
  Call(window,"InstallTables",new List<DataTableSource>{reordered});
  lookup=targets.IndexOf(ProductCatalog.BatchTarget);
  Check((bool)Call(window,"CanPrepare")&&Convert.ToString(mapping.Rows[lookup].Cells["column"].Value)=="1: SKU",
   "a remembered manual lookup follows its header even when the catalog column moves");
  var unrelated=BatchData.CsvText("Other code;Qty;Lot\r\n000123;2;NEW",';');
  Call(window,"InstallTables",new List<DataTableSource>{unrelated});
  lookup=targets.IndexOf(ProductCatalog.BatchTarget);
  Check(lookup>=0&&mapping.Rows[lookup].Cells["column"].Value==null&&!(bool)Call(window,"CanPrepare"),
   "a remembered manual lookup requires an explicit correction when the selected header is gone");
  var choices=(DataGridViewComboBoxColumn)mapping.Columns["column"];
  mapping.Rows[lookup].Cells["column"].Value=choices.Items[0];
  Check((bool)Call(window,"CanPrepare"),"the operator can explicitly turn off a stale manual catalog lookup");
  batchForm.Close();
  Call(main,"Apply",template);
  main.Close();
 }

 static void FormattedFields(string dir){
  var template=LabelSettings.Default();template.Kind=128;template.Ean="000123";
  template.Texts[0].Text="1,5";template.Texts[0].AutoWidth=false;
  template.Texts.Add(new TextItem{X=2,Y=34,Width=44,Height=8,Text="03/04/2026"});
  var weight=new LabelDataFormat{Kind=TextDataKind.Number,DecimalInput=TextDecimalInput.Comma,Decimals=2,Unit="kg"};
  var date=new LabelDataFormat{Kind=TextDataKind.Date,DateInput=TextDateOrder.DayMonthSlash,DateOutput=TextDateDisplay.DayMonthDot};
  Elements.Meta(template,0).DataFormat=weight;Elements.Meta(template,1).DataFormat=date;
  template.Languages=new LabelLanguages{Codes=new(){"SK","EN"},Selected="SK"};
  template.QuickPrintFields.Add(0);
  string path=Path.Combine(dir,"formatted.ean.xml");
  Engine.Save(path,template);
  template=Engine.Load(path);
  var bindings=new List<ColumnBinding>{
   new(){Target="code",Column=0},new(){Target="text:0",Column=1},new(){Target="text:1",Column=2},
   new(){Target=LabelLanguages.BatchTarget,Column=3}
  };
  var today=new DateTime(2026,11,26);
  var csv=BatchData.CsvText("Code;Weight;Date;Language;Note\r\n000123;1,5;03/04/2026;SK;\"two\r\nlines\"\r\n000124;bad;31/04/2026;EN;\r\n000125;1,5;03/04/2026;EN;",';');
  var records=BatchProcessing.Prepare(template,csv,true,bindings,-1,0,today);
  Check(records[0].Label.Ean=="000123"&&records[0].Label.Texts[0].Text=="1,50 kg"&&records[0].Label.Texts[1].Text=="03. 04. 2026","CSV formatting is explicit and a barcode retains its leading zeros");
  Check(records[1].Label==null&&records[1].Row==4&&records[1].Issues.Exists(i=>i.Row==4&&i.Column==1&&i.Blocking)&&
   records[1].Issues.Exists(i=>i.Row==4&&i.Column==2&&i.Blocking),"invalid number and date report the physical CSV row and each source column");
  Check(records[2].Label.Texts[0].Text=="1.50 kg"&&JobPreparation.Resolve(records[2].Label,today).Texts[0].Text=="1.50 kg",
   "row language formats decimals and frozen output does not format twice");
  var dateFormat=LabelDataFormat.ForField(template,1);
  dateFormat.DateInput=TextDateOrder.MonthDaySlash;
  Check(QuickPrint.PrepareEditor(template,today).Label.Texts[1].Text=="04. 03. 2026","ambiguous date follows the explicitly selected month-first order");
  dateFormat.DateInput=TextDateOrder.DayMonthSlash;
  string zpl=Path.Combine(dir,"formatted-label.zpl");
  Engine.Zpl(zpl,template);
  var exported=ZplImport.Project(File.ReadAllText(zpl));
  Check(exported.Ean=="000123"&&exported.Texts[0].Text=="1,50 kg"&&LabelDataFormat.ForField(exported,0)==null,
   "direct ZPL export preserves code zeros and stores resolved formatting once");
  var quick=QuickPrint.Prepare(template,new Dictionary<int,string>{{0,"2,75"}},today,"EN");
  Check(quick.CanPrint&&quick.Label.Texts[0].Text=="2.75 kg"&&quick.Label.Ean=="000123","quick print uses the same numeric formatter");
  Check(!QuickPrint.Prepare(template,new Dictionary<int,string>{{0,"1.234"}},today,"SK").CanPrint,"wrong decimal separator is rejected rather than guessed");
  var ruled=ProjectXml.Clone(template);
  Elements.Meta(ruled,1).Visibility=new VisibilityRule{Field=0,Mode=VisibilityMode.EqualsValue,Value="1,5"};
  Check(QuickPrint.PrepareEditor(ruled,today).Label.Texts.Count==2,"visibility compares the source value before adding a unit");
  string xlsx=Path.Combine(dir,"formatted-input.xlsx");
  using(var zip=ZipFile.Open(xlsx,ZipArchiveMode.Create)){
   Entry(zip,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Data' r:id='r1'/></sheets></workbook>");
   Entry(zip,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/></Relationships>");
   Entry(zip,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf numFmtId='0'/><xf numFmtId='164'/><xf numFmtId='14'/></cellXfs></styleSheet>");
   Entry(zip,"xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Code</t></is></c></row>"+
    "<row r='4'><c r='A4' s='1'><v>123</v></c><c r='B4'><v>1.5</v></c><c r='C4' s='2'><v>45292</v></c><c r='D4' t='inlineStr'><is><t>EN</t></is></c></row>"+
    "<row r='6'><c r='A6' s='1'><v>124</v></c><c r='B6' t='inlineStr'><is><t>1.5</t></is></c><c r='C6' s='2'><v>45292</v></c><c r='D6' t='inlineStr'><is><t>SK</t></is></c></row></sheetData></worksheet>");
  }
  var table=BatchData.Xlsx(xlsx)[0];
  var worksheet=BatchProcessing.Prepare(template,table,true,bindings,-1,0,today);
  var typed=worksheet.Find(row=>row.Row==4);
  Check(typed.Label.Ean=="000123"&&typed.Label.Texts[0].Text=="1.50 kg"&&typed.Label.Texts[1].Text=="01. 01. 2024",
   "native XLSX numbers and dates use their canonical storage independently of text input rules");
  var bad=worksheet.Find(row=>row.Row==6);
  Check(bad.Label==null&&bad.Issues.Exists(i=>i.Row==6&&i.Column==1&&i.Blocking),"XLSX text cells still follow the declared decimal separator with an exact worksheet row");
  FormattingDialogs(dir,template,bindings,csv,table);
 }
 static void FormattingDialogs(string dir,LabelSettings template,List<ColumnBinding> bindings,DataTableSource csv,DataTableSource table){
  const System.Reflection.BindingFlags privateInstance=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,privateInstance).Invoke(target,args);
  using var owner=new MainForm(Path.Combine(dir,"data-format-ui.xml"));
  owner.StartPosition=FormStartPosition.Manual;owner.Location=new Point(-20000,-20000);owner.Show();
  template.Batch.Bindings=bindings;
  Call(owner,"Apply",template);
  ((PreviewPanel)typeof(MainForm).GetField("preview",privateInstance).GetValue(owner)).SelectElement(0);
  void Modal(string controlName,Action invoke,Action<Form> inspect){
   Exception failure=null;bool opened=false;
   using var timer=new Timer{Interval=75};
   timer.Tick+=delegate{
    foreach(Form dialog in Application.OpenForms){
     if(dialog==owner)continue;
     timer.Stop();
     try{
      Check(dialog.Controls.Find(controlName,true).Length==1,"expected formatting dialog opens");
      opened=true;inspect(dialog);
     }catch(Exception ex){failure=ex;dialog.DialogResult=DialogResult.Cancel;}
     break;
    }
   };
   timer.Start();invoke();
   if(failure!=null)throw failure;
   Check(opened,"dialog was inspected");
  }
  Modal("dataFormatKind",()=>Call(owner,"EditTextDataFormat"),dialog=>{
   ((TextBox)dialog.Controls.Find("dataFormatUnit",true)[0]).Text="g";
   ((TextBox)dialog.Controls.Find("dataFormatSample",true)[0]).Text="3,25";
   Check(dialog.Controls.Find("dataFormatResult",true)[0].Text=="→ 3,25 g","the formatting dialog updates the displayed value");
   dialog.AcceptButton.PerformClick();
  });
  Check(LabelDataFormat.ForField((LabelSettings)Call(owner,"Read"),0).Unit=="g","the editor saves the selected unit in the template");
  Call(owner,"Apply",template);
  var windowType=typeof(MainForm).GetNestedType("BatchWindow",System.Reflection.BindingFlags.NonPublic);
  using var batchWindow=(IDisposable)Activator.CreateInstance(windowType,owner);
  void Sample(DataTableSource source,int numberRow,int errorRow,string expected){
   Call(batchWindow,"InstallTables",new List<DataTableSource>{source});
   Modal("batchSample",()=>Call(batchWindow,"ReviewSample",source,false),dialog=>{
    var grid=(DataGridView)dialog.Controls.Find("batchSample",true)[0];
    bool foundOutput=false,foundError=false;
    foreach(DataGridViewRow row in grid.Rows){
     int line=(int)row.Cells["source"].Value;
     string weight=(string)row.Cells["value2"].Value;
     if(line==numberRow)foundOutput=weight.Contains(expected)&&Convert.ToString(row.Cells["value1"].Value)=="000123";
     if(line==errorRow)foundError=weight.Contains("→ "+Loc.T("Chyba")+" — "+Loc.T("Zadajte číslo s desatinnou čiarkou."));
    }
    Check(foundOutput&&foundError,"mapping preview preserves the source code and shows formatted output and errors on the source row");
    dialog.DialogResult=DialogResult.Cancel;
   });
  }
  Sample(csv,2,4,"→ 1,50 kg");
  Sample(table,4,6,"→ 1.50 kg");
  Call(owner,"Apply",LabelSettings.Default());owner.Close();
 }
 static void SavedReferences(string dir){
  var source=BatchData.CsvText("SKU;Name;Qty;Private\r\n001;\"First\r\nlabel\";2;unused secret\r\n002;Old;1;other secret",';');
  var mapping=new BatchSetup{Header=true,QuantityColumn=2,UniqueColumn=0,Bindings=new List<ColumnBinding>{
   new ColumnBinding{Target="text:0",Column=1}}};
  var preset=BatchPresets.Capture("Supplier",mapping,source,false);
  BatchReferences.EnsurePresetMapping(source,mapping,preset);
  preset.Reference=BatchReferences.Capture(source,mapping,0,"source.csv",null,DateTime.UtcNow);
  var project=LabelSettings.Default();
  project.Batch.Presets.Add(preset);
  project.Batch.Presets.Add(new BatchPreset{Name="Other"});
  string projectPath=Path.Combine(dir,"saved-reference.ean.xml");
  Engine.Save(projectPath,project);
  var saved=Engine.Load(projectPath).Batch.Presets;
  var reference=saved[0].Reference;
  Check(reference.RowCount==2&&reference.SourceName=="source.csv"&&saved[1].Reference==null,"one optional reference round-trips per preset");
  var table=BatchReferences.Open(reference);
  Check(table.Rows[0].Length==3&&Array.IndexOf(table.Rows[0],"unused secret")<0,"only identifier and mapped values are saved");
  var output=JobPreparation.Resolve(project,DateTime.Today);
  Check(output.Batch.Presets[0].Reference==null&&project.Batch.Presets[0].Reference!=null,"output snapshot excludes reference without changing the project");
  string zpl=Path.Combine(dir,"saved-reference.zpl");
  Engine.Zpl(zpl,project);
  var imported=ZplImport.Project(File.ReadAllText(zpl));
  Check(imported!=null&&imported.Batch.Presets[0].Name=="Supplier"&&imported.Batch.Presets[0].Reference==null,
   "editable ZPL metadata keeps ordinary presets without reference values");
  var current=BatchData.CsvText("Qty;sku;NAME\n3;002;New\n2;001;\"First\nlabel\"",';');
  mapping.QuantityColumn=0;mapping.UniqueColumn=1;mapping.Bindings[0].Column=2;
  var comparison=BatchReferences.Compare(current,mapping,reference);
  Check(comparison.Changed==1&&comparison.Unchanged==1&&comparison.Rows[0].ReferenceRow==4&&comparison.Rows[0].Values.Count==2,
   "stored reference compares reorganized columns and retains original CSV rows");
  BatchReferences.EnsurePresetMapping(current,mapping,saved[0]);
  var setupCopy=project.Batch.Copy();
  Check(setupCopy.Presets[0].Reference.PackedRows!=preset.Reference.PackedRows&&
   setupCopy.Presets[0].Reference.Fields[0]!=preset.Reference.Fields[0],"editor copies keep independent reference state");
  mapping.UniqueColumn=0;
  bool invalid=false;
  try{BatchReferences.Compare(current,mapping,reference);}catch(InvalidDataException){invalid=true;}
  Check(invalid,"changing the configured identifier makes the reference incompatible");
  invalid=false;
  try{BatchReferences.EnsurePresetMapping(current,mapping,saved[0]);}catch(InvalidDataException){invalid=true;}
  Check(invalid,"temporary overrides cannot save a reference under a different preset mapping");
  invalid=false;
  try{BatchReferences.Capture(BatchData.CsvText("ID\n01\n01",';'),new BatchSetup(),0,"bad.csv",null,DateTime.UtcNow);}
  catch(InvalidDataException){invalid=true;}
  Check(invalid,"duplicate identifiers cannot replace a reference");
  var sparse=new DataTableSource{Rows=new List<string[]>{new[]{"ID","Text"},new string[0],new[]{"0007","Alfa"}}};
  var sparseMapping=new BatchSetup{Bindings=new List<ColumnBinding>{new ColumnBinding{Target="text:0",Column=1}}};
  var worksheet=BatchReferences.Capture(sparse,sparseMapping,0,"workbook.xlsx","Products",DateTime.UtcNow);
  var reopened=BatchReferences.Open(worksheet);
  Check(worksheet.SheetName=="Products"&&worksheet.RowCount==1&&reopened.SourceRow(0)==3&&reopened.Rows[0][0]=="0007",
   "saved worksheet skips gaps and preserves row, sheet and leading zeros");
  BatchReferences.Replace(project.Batch,preset,null);
  Engine.Save(projectPath,project);
  Check(Engine.Load(projectPath).Batch.Presets[0].Reference==null,"deletion persists when saving the project");
 }
 static void Comparison(){
  var setup=new BatchSetup{Header=true,QuantityColumn=2,Bindings=new List<ColumnBinding>{
   new ColumnBinding{Target="text:0",Column=1},new ColumnBinding{Target="code",Column=3}}};
  var current=BatchData.CsvText("SKU;Name;Qty;EAN\r\n01;Same; 02 ;0001\r\n02;\"New\r\nlabel\";3;0002\r\n03;Added;1;0003",';');
  var reference=BatchData.CsvText("ean;qty;name;sku\n0002;1;Old;02\n0001;2;Same;01\n0004;1;Removed;04",';');
  var report=BatchComparison.Compare(current,reference,setup,true,0,3);
  Check(report.Issues.Count==0&&report.Unchanged==1&&report.Rows.Count==3,"reordered columns and rows match and numeric counts compare by value");
  var changed=report.Rows[0];
  Check(changed.Kind==BatchDifferenceKind.Changed&&changed.Id=="02"&&changed.CurrentRow==3&&changed.ReferenceRow==2&&
   changed.Values.Count==2&&changed.Values[0].Before=="Old"&&changed.Values[0].After=="New\r\nlabel","changed fields retain values and original rows");
  Check(report.Rows[1].Kind==BatchDifferenceKind.Added&&report.Rows[1].CurrentRow==5&&report.Rows[1].ReferenceRow==0&&
   report.Rows[2].Kind==BatchDifferenceKind.Removed&&report.Rows[2].CurrentRow==0&&report.Rows[2].ReferenceRow==4,"added and removed rows keep their own source location");
  var bad=BatchData.CsvText("SKU;Name;Qty;EAN\n01;A;1;X\n01;B;2;Y\n;C;1;Z",';');
  var blocked=BatchComparison.Compare(current,bad,setup,true,0,0);
  Check(blocked.Rows.Count==0&&blocked.Issues.Count==3&&blocked.Issues[0].ReferenceRow==2&&
   blocked.Issues[1].ReferenceRow==3&&blocked.Issues[2].ReferenceRow==4,"all duplicate and missing keys reported without partial claims");
  var badCurrent=BatchComparison.Compare(bad,reference,setup,true,0,3);
  Check(badCurrent.Rows.Count==0&&badCurrent.Issues[2].CurrentRow==4,"invalid current rows retain a preview link");
  var positional=BatchComparison.Compare(BatchData.CsvText("001;A\n1;B",';'),
   BatchData.CsvText("1;B\n001;A",';'),new BatchSetup{Header=false},false,0,0);
  Check(positional.Unchanged==2&&positional.Rows.Count==0,"leading zeros remain significant for positional identifiers");
  var renamed=BatchComparison.Compare(BatchData.CsvText("SKU;Name\n001;A",';'),BatchData.CsvText("ID;name\n001;A",';'),
   new BatchSetup{Bindings=new List<ColumnBinding>{new ColumnBinding{Target="code",Column=0},new ColumnBinding{Target="text:0",Column=1}}},true,0,0);
  Check(renamed.Unchanged==1,"manually paired identifier columns can differ in name even when used as label data");
  var duplicateHeading=BatchData.CsvText("ean;qty;name;sku;NAME\n0001;2;Same;01;Other",';');
  bool ambiguous=false;
  try{BatchComparison.Compare(current,duplicateHeading,setup,true,0,3);}catch(InvalidDataException){ambiguous=true;}
  Check(ambiguous,"duplicate mapped headings cannot silently choose one field");
  WorkContext stop=null;
  stop=new WorkContext(progress=>stop.Cancel());
  bool cancelled=false;
  using(stop.Enter())try{BatchComparison.Compare(current,reference,setup,true,0,3);}catch(OperationCanceledException){cancelled=true;}
  Check(cancelled,"comparison honours background cancellation");
  var headerless=new BatchSetup{Header=false,Bindings=new List<ColumnBinding>{new ColumnBinding{Target="text:0",Column=1}}};
  ambiguous=false;
  try{
   BatchComparison.Compare(BatchData.CsvText("A;New",';'),BatchData.CsvText("Old;A",';'),headerless,false,0,1);
  }catch(InvalidDataException){ambiguous=true;}
  Check(ambiguous,"positional comparison cannot compare a label field with the chosen reference identifier");
  ambiguous=false;
  try{
   BatchComparison.Compare(BatchData.CsvText("SKU;Name\nA;New",';'),BatchData.CsvText("DisplayName;Name\nOld;A",';'),
    new BatchSetup{Bindings=headerless.Bindings},true,0,1);
  }catch(InvalidDataException){ambiguous=true;}
  Check(ambiguous,"heading-based comparison also rejects a field mapped to the reference identifier");
  var xlsx=new DataTableSource{Rows=new List<string[]>{new[]{"SKU","Name","Qty","EAN"},new string[0],new[]{"02","New\nlabel","3","0002"}}};
  var sparse=BatchComparison.Compare(current,xlsx,setup,true,0,0);
  Check(sparse.Issues.Count==0&&sparse.Unchanged==1&&sparse.Added==2&&sparse.Removed==0,
   "sparse worksheet gaps are ignored and line endings in label text do not create a difference");
 }
 static void QuickTemplate(string dir){
  var label=LabelSettings.Default();
  label.QuickPrintFields.Add(0);
  label.QuickPrintFields.Add(-1);
  var input=new Dictionary<int,string>{{0,"Šarža 24"},{-1,"8580000000016"}};
  var path=Path.Combine(dir,"quick-template.ean.xml");
  Engine.Save(path,label);
  var saved=Engine.Load(path);
  string before=ProjectXml.Encode(saved);
  var draft=QuickPrint.Prepare(saved,input,DateTime.Today);
  Check(draft.CanPrint&&draft.Label.Texts[0].Text=="Šarža 24"&&draft.Label.Texts[0].Width==saved.Texts[0].Width&&
   draft.Label.Texts[0].Size==saved.Texts[0].Size,"quick print applies content and preserves template geometry and font");
  var output=draft.CreatePlan(20);
  Check(output.Placements.Count==20&&output.Placements[19].Label.Texts[0].Text=="Šarža 24"&&
   ProjectXml.Encode(saved)==before,"quantity is placed in output without changing the template");
  input[-1]="8580000000010";
  Check(QuickPrint.Prepare(saved,input,DateTime.Today).Issues.Exists(issue=>issue.Element==-1&&issue.Blocking),
   "wrong EAN check digit is attached to its field");
  input[-1]="8580000000016";
  input[0]=new string('W',500);
  Check(QuickPrint.Prepare(saved,input,DateTime.Today).Issues.Exists(issue=>issue.Element==0&&issue.Blocking),
   "text that will be clipped blocks printing at the affected field");
  input[0]="LOT-{A}";
  Check(QuickPrint.Prepare(saved,input,DateTime.Today).Label.Texts[0].Text=="LOT-{A}",
   "values typed in the form are literal");
  saved.Symbols.Add(new SymbolItem{X=39,Y=2,Width=16,Height=16,Matrix=new MatrixContent{Type="QR",Data="original"}});
  input[-3]="unauthorized change";
  Check(QuickPrint.Prepare(saved,input,DateTime.Today).Label.Symbols[0].Matrix.Data=="original",
   "only selected fields can change");
  saved.QuickPrintFields.Add(-3);
  input[-3]="LOT-24";
  Check(QuickPrint.Prepare(saved,input,DateTime.Today).Label.Symbols[0].Matrix.Data=="LOT-24","a selected matrix payload can be filled");
  saved.Texts.Add(new TextItem{Text="Second"});
  saved.QuickPrintFields.Add(1);
  Elements.Remove(saved,new List<int>{0});
  Check(saved.QuickPrintFields.Count==3&&saved.QuickPrintFields.Contains(0)&&saved.QuickPrintFields.Contains(-1)&&saved.QuickPrintFields.Contains(-3),
   "deleting an element remaps selected fields");
  var narrow=LabelSettings.Default();
  narrow.Texts[0].Width=1;narrow.Texts[0].Height=20;narrow.Texts[0].Size=24;
  narrow.QuickPrintFields.Add(0);
  Check(QuickPrint.Prepare(narrow,new Dictionary<int,string>{{0,"W"}},DateTime.Today).Issues.Exists(issue=>issue.Element==0&&issue.Blocking),
   "a single wide character is rejected even when it fits vertically");
  var gs1=LabelSettings.Default();
  gs1.Kind=128;gs1.Gs1Mode=true;
  gs1.ApplicationIdentifiers.Add(new AiValue{AI="10",Data="original"});
  gs1.QuickPrintFields.Add(-1);
  var filled=QuickPrint.Prepare(gs1,new Dictionary<int,string>{{-1,"(10)LOT(A)\r\n(17)261231"}},DateTime.Today);
  Check(filled.CanPrint&&filled.Label.ApplicationIdentifiers[0].Data=="LOT(A)"&&filled.Label.ApplicationIdentifiers[1].Data=="261231",
   "GS1 uses one AI per line and preserves parentheses within the payload");
 }
 static void PortableBatchBackup(string dir){
  var source=new PrintHistoryStore(Path.Combine(dir,"src-print"));
  var target=new PrintHistoryStore(Path.Combine(dir,"dst-print"));
  var backup=new WorkspaceBackup(Path.Combine(dir,"src-work"),source);
  var restore=new WorkspaceBackup(Path.Combine(dir,"dst-work"),target);
  var label=LabelSettings.Default();
  var plan=OutputPlan.Create(new List<BatchRecord>{new BatchRecord{Row=12,Count=3,Label=label}},label);
  var original=new PrintHistoryEntry{StartedUtc=DateTime.UtcNow,Labels=3,Pages=1,Repetitions=1,Status=PrintHistoryStatus.Submitted};
  source.Record(original,null,plan);
  var reprint=new PrintHistoryEntry{StartedUtc=DateTime.UtcNow,Labels=3,Pages=1,Repetitions=1,Status=PrintHistoryStatus.Submitted,
   RecoverySourceId=original.Id,RecoveredCopy=1};
  source.Record(reprint,null,plan);
  Action<PrintHistoryStore,string,int> confirm=(store,id,count)=>{
   var result=store.OpenBatchResult(id);
   result.Rows[0].Confirmed=count;
   Check(store.SaveBatchResult(id,result)!=null,"test confirms useable labels");
  };
  confirm(source,original.Id,1);confirm(source,reprint.Id,1);
  source.Remove(reprint.Id);
  var closure=source.CloseBatch(original.Id,source.OpenBatchOutcome(original.Id).Version,"Missing output",false);
  string zip=Path.Combine(dir,"batches.zip");
  backup.Export(zip,false,false,true);
  var preview=restore.Open(zip).Preview(false);
  Check(target.ListPrintBatches().Count==0&&preview.Items.Count==1&&preview.Items[0].BatchId==original.Id&&
   preview.Items[0].Action==WorkspaceRestoreAction.Add,"ZIP preview exposes original identity and leaves target untouched");
  var restored=restore.Restore(preview);
  var imported=target.OpenPrintBatch(original.Id);
  Check(restored.Applied==1&&imported.Attempts.Count==2&&imported.Outcome.BatchClosed&&imported.Outcome.RemainingTotal==1&&
   imported.Outcome.Reprinted(12)==1&&target.List().Count==0,"clean restore preserves counts and closure without submitting jobs");
  var csv=Path.Combine(dir,"restored.csv");
  target.ExportBatchClosure(original.Id,closure.ClosureId,csv);
  Check(File.ReadAllText(csv).Contains("12,3,1,1,1,"+original.Id+","+closure.ClosureId+","),"restored CSV preserves original batch and closure IDs");
  var useBackup=new HashSet<string>{original.Id};
  Check(restore.Restore(restore.Open(zip).Preview(true,null,useBackup)).Applied==0,"repeat import remains idempotent even when explicit replacement is enabled");
  target.ReopenBatch(original.Id,closure.ClosureId);
  confirm(target,reprint.Id,0);
  var localClosure=target.CloseBatch(original.Id,target.OpenBatchOutcome(original.Id).Version,"Local balance",false);
  var collision=restore.Open(zip);
  var kept=collision.Preview(false);
  Check(kept.Items[0].BatchConflict&&kept.Items[0].Action==WorkspaceRestoreAction.Keep&&restore.Restore(kept).Applied==0&&
   target.OpenPrintBatch(original.Id).Outcome.RemainingTotal==2,"conflicting local closure and count remain until explicitly replaced");
  var replacement=collision.Preview(false,null,useBackup);
  restored=restore.Restore(replacement);
  Check(restored.Applied==1&&target.OpenPrintBatch(original.Id).Outcome.RemainingTotal==1&&
   target.ReadBatchClosure(original.Id,closure.ClosureId).Reason=="Missing output"&&target.ListBatchClosures().FindAll(item=>!item.IsOpen).Count==1,
   "accepting conflicts restores selected counts and the active closure without double counting");
  Check(restore.Open(restored.BackupPath).Preview(false).Items[0].BatchConflict&&localClosure.ClosureId!=closure.ClosureId,
   "pre-restore ZIP retains the local state");
  var oldRevision=target.OpenBatchResult(reprint.Id).Revision;
  var restoreLocal=restore.Open(restored.BackupPath).Preview(false,null,useBackup);
  restore.Restore(restoreLocal);
  var returned=target.OpenBatchResult(reprint.Id);
  Check(returned.ConfirmedTotal==0&&returned.Revision!=oldRevision,"restoring an older result creates a new edit revision");
  var active=target.ListBatchClosures().Find(item=>!item.IsOpen);
  target.ReopenBatch(active.EntryId,active.ClosureId);
  confirm(target,reprint.Id,1);
  var reopenConflict=restore.Open(zip).Preview(false);
  Check(reopenConflict.Items[0].BatchConflict&&reopenConflict.Items[0].Action==WorkspaceRestoreAction.Keep,
   "an incoming active closure requires a decision for an existing open batch");
  var stale=restore.Open(zip).Preview(false,null,useBackup);
  confirm(target,reprint.Id,2);
  bool rejected=false;
  try{restore.Restore(stale);}catch(IOException){rejected=true;}
  Check(rejected&&target.OpenBatchOutcome(original.Id).Reprinted(12)==2,"stale batch preview cannot overwrite a later confirmation");

  string templates=Path.Combine(dir,"src-work","Templates");
  Directory.CreateDirectory(templates);
  Engine.Save(Path.Combine(templates,"Rollback.ean.xml"),label);
  string mixedZip=Path.Combine(dir,"mixed-batches.zip");
  backup.Export(mixedZip,true,false,true);
  source.ReopenBatch(original.Id,closure.ClosureId);
  confirm(source,original.Id,0);
  string mixedRoot=Path.Combine(dir,"mixed-work");
  var mixed=new WorkspaceBackup(mixedRoot,source);
  var mixedPlan=mixed.Open(mixedZip).Preview(false,null,useBackup);
  string liveSidecar=Path.Combine(dir,"src-print",original.Id+".result.xml");
  rejected=false;
  using(var hold=File.Open(liveSidecar,FileMode.Open,FileAccess.Read,FileShare.Read)){
   try{mixed.Restore(mixedPlan);}catch(IOException){rejected=true;}catch(UnauthorizedAccessException){rejected=true;}
  }
  Check(rejected&&!File.Exists(Path.Combine(mixedRoot,"Templates","Rollback.ean.xml"))&&
   source.OpenBatchResult(original.Id).ConfirmedTotal==0,"a failed print result write rolls back earlier workspace changes");
  restored=mixed.Restore(mixed.Open(mixedZip).Preview(false,null,useBackup));
  Check(restored.Applied==2&&source.List().Find(item=>item.Id==original.Id).ManualConfirmed==1&&source.OpenBatchOutcome(original.Id).BatchClosed,
   "batch replacement updates a live result without duplicating the attempt");

  var pending=new PrintHistoryEntry{StartedUtc=DateTime.UtcNow,Labels=3,Pages=1,Repetitions=1,Status=PrintHistoryStatus.Submitted};
  source.Record(pending,null,plan);
  string pendingZip=Path.Combine(dir,"pending-batches.zip");
  backup.Export(pendingZip,false,false,true);
  confirm(source,pending.Id,2);
  Check(mixed.Restore(mixed.Open(pendingZip).Preview(false,null,new HashSet<string>{pending.Id})).Applied==0&&
   source.OpenBatchResult(pending.Id).ConfirmedTotal==2,"an older pending backup does not clear a known confirmation");
 }
 static void PortableBackup(string dir){
  string source=Path.Combine(dir,"backup-source"),target=Path.Combine(dir,"backup-target");
  string library=Path.Combine(source,"Templates");
  Directory.CreateDirectory(library);Directory.CreateDirectory(target);
  var label=LabelSettings.Default();
  label.Batch.Presets.Add(new BatchPreset{Name="Supplier",Bindings=new List<ColumnBinding>{new ColumnBinding{Target="code",Column=0,HeaderName="Item"}}});
  label.Batch.ActivePresetName="Supplier";
  Engine.Save(Path.Combine(library,"Shipping.ean.xml"),label);
  var printers=new PrinterProfileStore(Path.Combine(source,"printers.xml"));
  printers.Save(new PrinterProfile{Printer="Source Zebra",Name="40 × 30",Paper="Roll",Width=157,Height=118,X=-1.25,ScaleY=1.04,ZebraZpl=true,ZplDpi=203,Darkness=16});
  printers.Save(new PrinterProfile{Printer="Source Zebra",Name="100 × 150",Paper="Roll",Width=394,Height=591,X=2,ScaleX=.97});
  File.WriteAllText(Path.Combine(source,"secret.csv"),"not included");
  string zip=Path.Combine(dir,"workspace.zip");
  new WorkspaceBackup(source).Export(zip,true,true);
  var service=new WorkspaceBackup(target);
  var review=service.Open(zip);
  var staleStore=new PrinterProfileStore(Path.Combine(target,"printers.xml"));
  Check(!Directory.Exists(Path.Combine(target,"Templates"))&&review.SourcePrinters.Count==1,"reading portable backup is nonmutating");
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"Source Zebra","Local Zebra"}};
  var plan=review.Preview(false,map);
  Check(plan.Items.Count==3&&plan.Items.TrueForAll(item=>item.Action==WorkspaceRestoreAction.Add),"restore preview shows added template and both media");
  var result=service.Restore(plan);
  var loaded=Engine.Load(Path.Combine(target,"Templates","Shipping.ean.xml"));
  var roll=new PrinterProfileStore(Path.Combine(target,"printers.xml"));
  Check(loaded.Batch.ActivePresetName=="Supplier"&&loaded.Batch.Presets[0].Bindings[0].HeaderName=="Item","portable template retains its named batch preset");
  Check(roll.ForPrinter("Local Zebra").Count==2&&roll.Find("Local Zebra","40 × 30").Darkness==16&&roll.Find("Local Zebra","40 × 30").ScaleY==1.04&&roll.Find("Local Zebra","100 × 150").ScaleX==.97,"printer mapping preserves independent calibration and Zebra darkness");
  Check(result.Applied==3&&Path.GetDirectoryName(result.BackupPath)==target+".backups"&&File.Exists(result.BackupPath)&&
   !File.Exists(Path.Combine(target,"secret.csv")),"successful restore saves an independent checkpoint and transfers only allowed data");
  plan=service.Open(zip).Preview(false,map);
  Check(plan.Items.TrueForAll(item=>item.Action==WorkspaceRestoreAction.Keep)&&service.Restore(plan).Applied==0,"name conflicts default to keeping local items");
  string local=Path.Combine(target,"Templates","Shipping.ean.xml");
  label.Texts[0].Text="local edit";Engine.Save(local,label);
  plan=service.Open(zip).Preview(true,map);
  result=service.Restore(plan);
  Check(Engine.Load(local).Texts[0].Text!="local edit"&&service.Open(result.BackupPath).Preview(true).Items.Count==3,"explicit replacement and a readable pre-restore ZIP");
  plan=service.Open(zip).Preview(true,map);
  label.Texts[0].Text="changed after preview";Engine.Save(local,label);
  bool rejected=false;
  try{service.Restore(plan);}catch(IOException){rejected=true;}
  Check(rejected&&Engine.Load(local).Texts[0].Text=="changed after preview","stale preview cannot overwrite recent local edits");
  string corrupt=Path.Combine(dir,"invalid-workspace.zip");File.Copy(zip,corrupt);
  using(var archive=ZipFile.Open(corrupt,ZipArchiveMode.Update)){Entry(archive,"../accidental.txt","extra");}
  rejected=false;try{service.Open(corrupt);}catch(InvalidDataException){rejected=true;}
  Check(rejected&&!File.Exists(Path.Combine(dir,"accidental.txt")),"unexpected entries are rejected without extraction");
  string tampered=Path.Combine(dir,"tampered.zip");File.Copy(zip,tampered);
  using(var archive=ZipFile.Open(tampered,ZipArchiveMode.Update)){
   var entry=archive.GetEntry("Templates/Shipping.ean.xml");
   using(var stream=entry.Open()){stream.Position=0;stream.WriteByte(33);}
  }
  rejected=false;try{service.Open(tampered);}catch(InvalidDataException){rejected=true;}
  Check(rejected,"same-length payload tampering fails the ZIP inventory checksum");
  File.WriteAllText(local,"<broken");
  result=service.Restore(service.Open(zip).Preview(true,map));
  var checkpoint=service.Open(result.BackupPath).Preview(true);
  Check(checkpoint.Items.Exists(item=>item.Name=="Shipping.ean.xml"&&item.Action==WorkspaceRestoreAction.Invalid)&&
   checkpoint.Items.Exists(item=>item.TargetPrinter=="Local Zebra"&&item.Action==WorkspaceRestoreAction.Replace),
   "checkpoint can reopen after replacing a damaged template, with other entries eligible");
  staleStore.Save(new PrinterProfile{Printer="Another",Name="Roll",Width=100,Height=200});
  Check(new PrinterProfileStore(Path.Combine(target,"printers.xml")).ForPrinter("Local Zebra").Count==2,"saving from an earlier profile store retains restored media");
  string rollback=Path.Combine(dir,"rollback-work");
  string blocked=Path.Combine(rollback,"printers.xml");
  Directory.CreateDirectory(blocked);
  var failing=new WorkspaceBackup(rollback);
  rejected=false;try{failing.Open(zip);}catch(IOException){rejected=true;}
  Check(rejected&&!Directory.Exists(rollback+".backups"),"directory blocking profiles is detected in preview");
  Directory.Delete(blocked);
  new PrinterProfileStore(blocked).Save(new PrinterProfile{Printer="Existing",Name="Roll",Width=200,Height=100});
  plan=failing.Open(zip).Preview(false);
  rejected=false;
  using(var hold=File.Open(blocked,FileMode.Open,FileAccess.Read,FileShare.Read)){
   try{failing.Restore(plan);}catch(IOException){rejected=true;}catch(UnauthorizedAccessException){rejected=true;}
  }
  Check(rejected&&!File.Exists(Path.Combine(rollback,"Templates","Shipping.ean.xml"))&&
   Directory.GetFiles(rollback+".backups","*.zip").Length==1,"later write failure rolls back earlier additions and retains checkpoint");
  string templatesOnly=Path.Combine(dir,"templates.zip");
  new WorkspaceBackup(source).Export(templatesOnly,true,false);
  using(var archive=ZipFile.OpenRead(templatesOnly))Check(archive.GetEntry("printers.xml")==null,"template-only export excludes media profiles");
  var stop=new WorkContext();stop.Cancel();
  byte[] stable=File.ReadAllBytes(templatesOnly);
  rejected=false;using(stop.Enter()){
   try{new WorkspaceBackup(source).Export(templatesOnly,true,true);}catch(OperationCanceledException){rejected=true;}
  }
  Check(rejected&&UpdateFiles.Digest(stable)==UpdateFiles.Hash(templatesOnly),"cancelled export preserves an existing ZIP");
 }
 static void Presets(){
  var source=BatchData.CsvText("Item;Case;Qty;Serial\r\n590123412345;858000000001;2;001",';');
  var setup=new BatchSetup{QuantityColumn=2,UniqueColumn=3};
  setup.Bindings.Add(new ColumnBinding{Target="code",Column=0});
  setup.Bindings.Add(new ColumnBinding{Target="text:1",Column=1});
  var preset=BatchPresets.Capture("Supplier",setup,source,false);
  setup.Presets.Add(preset);setup.ActivePresetName=preset.Name;
  setup=ProjectXml.Decode<BatchSetup>(ProjectXml.Encode(setup));
  preset=setup.Presets[0];
  Check(preset.Name==setup.ActivePresetName&&preset.Header&&preset.Bindings.Count==4,"preset, quantity and duplicate column persist");
  var reordered=BatchData.CsvText("Case;Serial;QTY; ITEM \r\n858000000001;008;3;590123412345",';');
  var mapping=BatchPresets.Resolve(preset,reordered,4);
  Check(mapping.Problems.Count==0&&mapping.Columns["code"]==3&&mapping.Columns["quantity"]==2&&mapping.Columns["unique"]==1,"headers match across reordering, case and edge spaces");
  var label=LabelSettings.Default();
  var records=BatchProcessing.Prepare(label,reordered,true,new List<ColumnBinding>{new ColumnBinding{Target="code",Column=mapping.Columns["code"]}},mapping.Columns["quantity"],1,DateTime.Today);
  Check(records[0].Label.Ean=="590123412345"&&records[0].Count==3,"column swap between valid codes uses intended value");
  var changed=BatchData.CsvText("ITEM;item;Case;Serial\n1;2;3;4",';');
  mapping=BatchPresets.Resolve(preset,changed,4);
  Check(mapping.Problems.ContainsKey("code")&&mapping.Problems.ContainsKey("quantity")&&!mapping.Columns.ContainsKey("code")&&!mapping.Columns.ContainsKey("quantity"),"duplicate and missing headers cannot fall back to positions");
  var positional=new BatchSetup{Header=false,Separator='\t',CodePage=1250};
  positional.Bindings.Add(new ColumnBinding{Target="code",Column=1});
  var rows=BatchData.CsvText("\"one\none\"\t00023\nsecond\t00024\nthird\t00025\nfourth\t00026\nfifth\t00027\nsixth\t00028",'\t');
  var positions=BatchPresets.Capture("Positions",positional,rows,false);
  Check(!positions.Header&&positions.Separator=='\t'&&positions.CodePage==1250&&BatchPresets.Resolve(positions,rows,2).Columns["code"]==1,"headerless preset retains CSV settings and position");
  Check(BatchPresets.Resolve(positions,rows,1).Problems.ContainsKey("code"),"out-of-range positions are blocked");
  var multiline=BatchData.CsvText("\"Item\r\nCode\";Case;Qty;Serial\r\n1;2;3;4",';');
  var multilinePreset=BatchPresets.Capture("Multiline",setup,multiline,false);
  multilinePreset=ProjectXml.Decode<BatchPreset>(ProjectXml.Encode(multilinePreset));
  Check(BatchPresets.Resolve(multilinePreset,multiline,4).Columns["code"]==0,"quoted multiline header resolves after project XML round trip");
  var sample=BatchPresets.Sample(rows,false,new[]{1,0});
  Check(sample.Count==5&&sample[0].Row==1&&sample[1].Row==3&&sample[0].Values[0]=="00023"&&sample[0].Values[1]=="one\none","first five samples preserve original physical lines and input values");
  label.Texts.Add(new TextItem{Text="Second"});label.Batch=setup;
  Elements.Remove(label,new List<int>{0});
  Check(label.Batch.Presets[0].Bindings.Exists(b=>b.Target=="text:0")&&label.Batch.Presets[0].Bindings.Exists(b=>b.Target=="unique"),"deletion remaps surviving preset fields and keeps special bindings");
 }
 static void CsvValidation(){
  var source=BatchData.CsvText("Code;Qty;Description;Id\r\n590123412345;1;\"First\r\nlabel\";007\r\n5901234123450;bad;Next;008\n;1;Missing;007\r590123412345;1;;7",';');
  var template=LabelSettings.Default();
  template.Batch.UniqueColumn=3;
  var mappings=new List<ColumnBinding>{new ColumnBinding{Target="code",Column=0},
   new ColumnBinding{Target="text:0",Column=2}};
  var batch=BatchProcessing.Prepare(template,source,true,mappings,1,1,DateTime.Today);
  Check(batch.Count==4&&batch[0].Row==2&&batch[1].Row==4&&batch[2].Row==5&&batch[3].Row==6,"physical CSV line numbers through CRLF, LF, CR and embedded line breaks");
  Check(batch[0].Label.Texts[0].Text=="First\r\nlabel","quoted multiline data preserved");
  Check(batch[1].Issues.Count==2&&batch[1].Issues.Exists(issue=>issue.Column==0)&&batch[1].Issues.Exists(issue=>issue.Column==1),"collect code and quantity errors with source columns");
  Check(batch[1].Error!=null&&batch[1].Label==null&&batch[1].PreviewLabel.HideBarcode&&batch[1].PreviewLabel.Texts[0].Text=="Next","partial preview preserves usable data and omits an invalid code");
  using(var scene=VectorArt.Build(batch[1].PreviewLabel))Check(scene.Shapes.Count>0,"partial preview is renderable");
  Check(batch[2].Error!=null&&batch[2].Issues.Exists(issue=>issue.Blocking&&issue.Column==0),"missing mapped code reported");
  Check(batch[0].Error==null&&batch[0].Issues.Exists(issue=>!issue.Blocking&&issue.Column==3),"explicit duplicate column flags first occurrence without blocking");
  Check(batch[2].Issues.Exists(issue=>!issue.Blocking&&issue.Column==3)&&batch[3].Issues.Count==0,"duplicate warning on later occurrence, optional empty text and leading zeros preserved");
  Check(ProjectXml.Clone(template).Batch.UniqueColumn==3&&ProjectXml.Decode<BatchSetup>("<BatchSetup />").UniqueColumn==-1,"unique column persists and old projects default to disabled");
  var shortRow=BatchProcessing.Prepare(template,BatchData.CsvText("590123412345;1",';'),false,mappings,1,1,DateTime.Today)[0];
  Check(shortRow.Row==1&&shortRow.Error!=null&&shortRow.Issues.Exists(issue=>issue.Column==2)&&!shortRow.PreviewLabel.HideBarcode,"missing field differs from explicitly empty text");
  var plan=OutputPlan.Create(new List<BatchRecord>{batch[0],batch[3]},template);
  Check(plan.Placements[0].Record==2&&plan.Placements[1].Record==6,"excluded invalid rows never renumber printed records");
  bool rejected=false;try{OutputPlan.Create(batch,template);}catch(InvalidDataException){rejected=true;}
  Check(rejected,"print plan rejects selected invalid records");
  template.Batch.UniqueColumn=-1;
  Check(!BatchProcessing.Prepare(template,source,true,mappings,1,1,DateTime.Today)[0].Issues.Exists(issue=>!issue.Blocking),"uniqueness check is opt-in");
  var sparse=new DataTableSource{Rows=new List<string[]>{new[]{"590123412345","1"}}};
  Check(BatchProcessing.Prepare(template,sparse,false,mappings,1,1,DateTime.Today)[0].Error==null,"sparse XLSX-style rows keep existing optional empty text behavior");
  template.Symbols.Add(new SymbolItem{Width=24,Height=24,Matrix=new MatrixContent{Type="QR",Data="original"}});
  template.Symbols.Add(new SymbolItem{Width=24,Height=24,Matrix=new MatrixContent{Type="Data Matrix",Data="kept"}});
  Elements.Meta(template,-3).Layer=80;
  Elements.Meta(template,-4).Layer=3;
  mappings.Add(new ColumnBinding{Target="symbol:0",Column=3});
  var invalidMatrix=BatchProcessing.Prepare(template,BatchData.CsvText("590123412345;1;Valid text;",';'),false,mappings,1,1,DateTime.Today)[0];
  Check(invalidMatrix.Issues.Count==1&&invalidMatrix.Issues[0].Column==3&&invalidMatrix.PreviewLabel.Symbols.Count==1&&
   invalidMatrix.PreviewLabel.Symbols[0].Matrix.Data=="kept"&&!invalidMatrix.PreviewLabel.HideBarcode&&
   Elements.Layer(invalidMatrix.PreviewLabel,-3)==3,"invalid matrix is omitted while valid artwork keeps its layers");
  var invalidText=BatchProcessing.Prepare(template,BatchData.CsvText("590123412345;1;bad\u0001text;QR",';'),false,mappings,1,1,DateTime.Today)[0];
  Check(invalidText.Label==null&&invalidText.Issues.Exists(issue=>issue.Blocking&&issue.Column==2)&&
   invalidText.PreviewLabel.Texts[0].Text=="","unprintable XML text gets a mapped row error and a safe preview");
  try{BatchData.CsvText("Heading\r\n\"Multiline\r\nfield\"\r\n\"unclosed",';');throw new Exception("invalid CSV accepted");}
  catch(InvalidDataException ex){Check(ex.Message.Contains("4"),"CSV syntax error cites the source line");}
 }
 static int count;static void Check(bool b,string message){count++;if(!b)throw new Exception(message);}static void Entry(ZipArchive z,string name,string content){using(var w=new StreamWriter(z.CreateEntry(name).Open()))w.Write(content);}
 [STAThread]static void Main(string[] args){string dir=args[0];Directory.CreateDirectory(dir);try{TableInputs(dir);CatalogSessionPlans();CatalogFirstQuickPrint(dir);RoutedBatch(dir);SharedCatalogPatch(dir);SharedCatalogJobs(dir);CatalogBatch(dir);FormattedFields(dir);SavedReferences(dir);Comparison();PortableBackup(dir);PortableBatchBackup(dir);QuickTemplate(dir);Presets();CsvValidation();string file=Path.Combine(dir,"source.xlsx");using(var fs=File.Create(file))using(var z=new ZipArchive(fs,ZipArchiveMode.Create)){
 Entry(z,"xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Products' r:id='r1'/><sheet name='Other' r:id='r2'/></sheets></workbook>");Entry(z,"xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='r1' Target='worksheets/sheet1.xml'/><Relationship Id='r2' Target='worksheets/sheet2.xml'/></Relationships>");Entry(z,"xl/styles.xml","<styleSheet><numFmts><numFmt numFmtId='164' formatCode='000000'/></numFmts><cellXfs><xf numFmtId='0'/><xf numFmtId='164'/><xf numFmtId='14'/></cellXfs></styleSheet>");Entry(z,"xl/sharedStrings.xml","<sst><si><t>Žltý čaj</t></si></sst>");Entry(z,"xl/worksheets/sheet1.xml","<worksheet><sheetData><row r='1'><c r='A1' s='1'><v>123</v></c><c r='B1' t='s'><v>0</v></c><c r='C1' s='2'><v>45292</v></c><c r='D1'><f>1+1</f><v>2</v></c><c r='E1'><f>1+1</f></c></row><row r='3'><c r='A3' t='inlineStr'><is><t>000045</t></is></c></row></sheetData></worksheet>");Entry(z,"xl/worksheets/sheet2.xml","<worksheet><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>Other sheet</t></is></c></row></sheetData></worksheet>");}
 var tables=BatchData.Xlsx(file);Check(tables.Count==2&&tables[1].Name=="Other","sheet selection");Check(tables[0].Rows[0][0]=="000123"&&tables[0].Rows[2][0]=="000045","formatted and text leading zeros");Check(tables[0].Rows[0][1]=="Žltý čaj","shared strings unicode");Check(tables[0].Rows[0][2]=="2024-01-01","Excel numeric date");Check(tables[0].Rows[0][3]=="2"&&tables[0].Rows[0][4].StartsWith("!ERROR"),"formula cached result versus error");Check(tables[0].Rows[1].Length==0,"sparse row number retained");
 var persisted=LabelSettings.Default();persisted.Texts.Add(new TextItem{Text="Second"});persisted.Batch.Bindings.Add(new ColumnBinding{Target="text:1",Column=3});persisted=ProjectXml.Clone(persisted);Check(persisted.Batch.Bindings[0].Column==3,"batch mapping project roundtrip");Elements.Remove(persisted,new List<int>{0});Check(persisted.Batch.Bindings[0].Target=="text:0","mapping follows surviving element after deletion");var label=LabelSettings.Default();label.Kind=128;var mappings=new List<ColumnBinding>{new ColumnBinding{Target="code",Column=0},new ColumnBinding{Target="text:0",Column=1}};var record=BatchData.Record(label,tables[0].Rows[0],mappings,3,0,1,DateTime.Today);Check(record.Error==null&&record.Count==2&&record.Label.Ean=="000123","mapped record quantity");mappings[1].Column=4;Check(BatchData.Record(label,tables[0].Rows[0],mappings,3,0,1,DateTime.Today).Error!=null,"formula error blocks mapped row");
 var profileFile=Path.Combine(dir,"printers.xml");var profiles=new PrinterProfileStore(profileFile);profiles.Save(new PrinterProfile{Printer="Printer A",Paper="A4",Width=827,Height=1169,X=-1.25,Y=2.5});profiles.Save(new PrinterProfile{Printer="Printer B",Paper="Custom",Width=200,Height=300,Landscape=true});profiles=new PrinterProfileStore(profileFile);Check(profiles.Find("Printer A").X==-1.25&&profiles.Find("Printer B").Landscape,"independent persistent printer profiles");
 label=LabelSettings.Default();label.Symbols.Add(new SymbolItem{X=1,Y=1,Width=24,Height=24,Matrix=new MatrixContent{Type="QR",Data="test"}});label.Texts[0].X=2;label.Texts[0].Y=1;label.Texts[0].Width=20;label.Texts[0].Height=1;Check(LabelChecks.Inspect(label).Exists(i=>i.Message==Loc.T("Prvok zasahuje do voľného priestoru kódu")&&i.Element==0),"top QR quiet zone checked");label.Symbols[0].Rotation=90;Check(LabelChecks.Inspect(label).Exists(i=>i.Message==Loc.T("Prvok zasahuje do voľného priestoru kódu")),"rotated quiet zone checked");
 label=LabelSettings.Default();label.UsePaper=true;label.PageWidth=210;label.PageHeight=297;label.Layout.Enabled=true;label.Layout.Count=18;label.Layout.FirstSlot=14;var plan=OutputPlan.Create(label);JobOutput.Export(Path.Combine(dir,"sheets.zip"),"svg",plan,203);using(var z=ZipFile.OpenRead(Path.Combine(dir,"sheets.zip")))Check(z.Entries.Count==3,"one SVG for every output page");
 File.WriteAllText(Path.Combine(dir,"passed.txt"),"PASS "+count+" XLSX, mapping, printer profile, quiet-zone and multipage export checks.");}catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failed.txt"),ex.ToString());Environment.ExitCode=1;}}
}
