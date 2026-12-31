using System;using System.Drawing;using System.Windows.Forms;
namespace EanEtikety {
 public partial class PrintPanel {
  readonly RadioButton windowsMode=new(),zebraZpl=new();
  readonly CheckBox zebraDarknessOverride=new();
  readonly NumericUpDown zebraDpi=new ClickWheelNumericUpDown(),zebraDarkness=new ClickWheelNumericUpDown();
  readonly TrackBar darknessSlider=new HeatSlider();
  TableLayoutPanel zebraOptions,darknessOptions,transport;
  readonly ModernButton[] resolutions=new ModernButton[3];
  Action<LabelPrintDocument,PrinterPageGeometry,ZebraSettings,int> zebraSender=(doc,geometry,settings,copies)=>ZebraPrint.Send(doc,geometry,settings,copies);

  sealed class HeatSlider:TrackBar {
   protected override void OnMouseWheel(MouseEventArgs e) {
    if(Focused)base.OnMouseWheel(e);
    else WheelInput.ScrollParent(this,e);
   }
  }

  ZebraSettings ReadZebra(){
   var value=new ZebraSettings{Enabled=zebraZpl.Checked,Dpi=(double)zebraDpi.Value,
    Darkness=zebraZpl.Checked&&zebraDarknessOverride.Checked?(decimal?)zebraDarkness.Value:null};
   value.Validate();
   return value;
  }
  static ZebraSettings ProfileZebra(PrinterProfile profile){
   var value=new ZebraSettings{Enabled=profile.ZebraZpl,Dpi=profile.ZplDpi,Darkness=profile.Darkness};
   value.Validate();
   return value;
  }
  void ApplyZebra(ZebraSettings value,decimal? storedHeat=null){
   value.Validate();
   if(value.Enabled)zebraZpl.Checked=true;else windowsMode.Checked=true;
   zebraDpi.Value=(decimal)value.Dpi;
   decimal? heat=value.Darkness??storedHeat;
   if(value.Enabled||storedHeat.HasValue) {
    zebraDarknessOverride.Checked=heat.HasValue;
    if(heat.HasValue)zebraDarkness.Value=heat.Value;
   }
   UpdateZebraEnabled();
  }

  void UpdateZebraEnabled(){
   bool editable=!sending&&!busy&&!calibrationTargetMode&&!actualSizeSheet&&!stationMediaLocked;
   foreach(var mode in new[]{windowsMode,zebraZpl}){
    mode.FlatAppearance.CheckedBackColor=SystemColors.Highlight;
    mode.FlatAppearance.MouseOverBackColor=mode.Checked?SystemColors.Highlight:transport.BackColor;
    mode.ForeColor=mode.Checked?SystemColors.HighlightText:transport.ForeColor;
   }
   transport.Visible=!actualSizeSheet&&!calibrationTargetMode;
   windowsMode.Enabled=zebraZpl.Enabled=editable;
   zebraOptions.Visible=zebraZpl.Checked&&!actualSizeSheet;
   darknessOptions.Visible=zebraDarknessOverride.Checked;
   zebraDpi.Enabled=zebraDarknessOverride.Enabled=editable&&zebraZpl.Checked;
   zebraDarkness.Enabled=darknessSlider.Enabled=editable&&zebraZpl.Checked&&zebraDarknessOverride.Checked;
   foreach(var preset in resolutions){
    preset.Enabled=zebraDpi.Enabled;
    bool chosen=zebraDpi.Value==(int)preset.Tag;
    preset.BackColor=chosen?SystemColors.Highlight:zebraDpi.BackColor;
    preset.ForeColor=chosen?SystemColors.HighlightText:zebraDpi.ForeColor;
    preset.AccessibleDescription=chosen?Loc.T("Vybrané"):null;
   }
  }

  void ZebraControls(TableLayoutPanel fields){
   transport=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1,AccessibleName=Loc.T("Spôsob tlače")};
   Add(fields,transport);
   AddMode(windowsMode,"printWindows","Windows","Windows",0);
   AddMode(zebraZpl,"printZpl","Zebra ZPL",Loc.T("Priama tlač Zebra (ZPL)"),1);
   void FitMode(){
    var caption=TextRenderer.MeasureText("Zebra ZPL",zebraZpl.Font);
    zebraZpl.Text=zebraZpl.Width>=caption.Width+12?"Zebra ZPL":"ZPL";
   }
   zebraZpl.SizeChanged+=delegate{FitMode();};
   zebraZpl.FontChanged+=delegate{FitMode();};
   windowsMode.Checked=true;
   void AddMode(RadioButton mode,string name,string text,string title,int column){
    mode.Name=name;
    mode.Text=text;
    mode.AccessibleName=title;
    mode.Appearance=Appearance.Button;
    mode.FlatStyle=FlatStyle.Flat;
    mode.FlatAppearance.BorderColor=Color.SlateGray;
    mode.TextAlign=ContentAlignment.MiddleCenter;
    mode.TabIndex=column;
    mode.AutoSize=true;
    mode.Dock=DockStyle.Fill;
    mode.Margin=new Padding(column==1?3:0,0,column==0?3:0,0);
    mode.MinimumSize=new Size(0,38);
    transport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
    transport.Controls.Add(mode,column,0);
    ManagementLayout.ScrollIntoViewOnFocus(mode);
   }
   Explain("Použite iba na tlačiarni so ZPL. Rozlíšenie musí zodpovedať tlačiarni. Použijú sa rozmery média a korekcie aplikácie; ostatné vlastnosti ovládača sa nepoužijú. Nastavená tmavosť môže ovplyvniť aj ďalšie úlohy.",zebraZpl);
   zebraOptions=PrintSettingsStack(Padding.Empty);
   Add(fields,zebraOptions);
   zebraDpi.Minimum=50;zebraDpi.Maximum=1200;zebraDpi.DecimalPlaces=1;zebraDpi.Increment=.2m;
   zebraDpi.Value=(decimal)snapshot.Dpi;
   zebraDpi.AccessibleName=Loc.T("Rozlíšenie ZPL tlačiarne (DPI)");
   Add(zebraOptions,new Label{Text=Loc.T("Rozlíšenie (DPI)"),AutoSize=true});
   var row=new TableLayoutPanel{ColumnCount=4,RowCount=1,AutoSize=true};
   Add(zebraOptions,row);
   int[] values={203,300,600};
   for(int i=0;i<values.Length;i++){
    int dpi=values[i];
    var preset=Button(dpi.ToString(),()=>zebraDpi.Value=dpi);
    preset.Tag=dpi;
    preset.Name="printDpi"+dpi;
    preset.AccessibleName=dpi+" DPI";
    preset.Dock=DockStyle.Fill;
    preset.TabIndex=i;
    preset.Margin=new Padding(0,0,4,0);
    resolutions[i]=preset;
    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
    row.Controls.Add(preset,i,0);
    ManagementLayout.ScrollIntoViewOnFocus(preset);
   }
   row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   zebraDpi.TabIndex=3;
   zebraDpi.Dock=DockStyle.Top;
   zebraDpi.Margin=Padding.Empty;
   void FitDpi()=>zebraDpi.Width=TextRenderer.MeasureText("1200,0",zebraDpi.Font).Width+30;
   zebraDpi.FontChanged+=delegate{FitDpi();};
   FitDpi();
   row.Controls.Add(zebraDpi,3,0);
   ManagementLayout.ScrollIntoViewOnFocus(zebraDpi);
   zebraDarknessOverride.Text=Loc.T("Tmavosť Zebra (0–30)");
   zebraDarknessOverride.AccessibleName=zebraDarknessOverride.Text;
   zebraDarknessOverride.AutoSize=true;
   Add(zebraOptions,zebraDarknessOverride);
   darknessOptions=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1};
   darknessOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   darknessOptions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   Add(zebraOptions,darknessOptions);
   zebraDarkness.Minimum=0;zebraDarkness.Maximum=30;zebraDarkness.DecimalPlaces=1;zebraDarkness.Increment=.1m;
   zebraDarkness.Value=10;zebraDarkness.AccessibleName=Loc.T("Tmavosť Zebra (0–30)");
   zebraDarkness.TabIndex=1;zebraDarkness.Margin=Padding.Empty;
   zebraDarkness.Dock=DockStyle.Top;
   darknessSlider.Name="printDarknessSlider";
   void AnnounceHeat()=>darknessSlider.AccessibleName=$"{zebraDarkness.AccessibleName} · {zebraDarkness.Value:0.0}";
   AnnounceHeat();
   darknessSlider.Dock=DockStyle.Fill;
   darknessSlider.Maximum=300;
   darknessSlider.TickFrequency=50;
   darknessSlider.SmallChange=1;
   darknessSlider.LargeChange=10;
   darknessSlider.Value=100;
   darknessSlider.Margin=Padding.Empty;
   darknessOptions.Controls.Add(darknessSlider,0,0);
   darknessOptions.Controls.Add(zebraDarkness,1,0);
   ManagementLayout.ScrollIntoViewOnFocus(darknessSlider);
   ManagementLayout.ScrollIntoViewOnFocus(zebraDarkness);
   Explain("Zadajte skutočné DPI tlačiarne, napríklad 203 alebo 300. Nesprávna hodnota zmení fyzickú veľkosť výtlačku.",zebraDpi);
   Explain("Vyššia tmavosť znamená tmavší výtlačok. Vypnutá voľba ponechá nastavenie tlačiarne; 0 je výslovne zadaná najnižšia hodnota. Zmena môže platiť aj pre ďalšie úlohy.",zebraDarkness,zebraDarknessOverride,darknessSlider);
   EventHandler changed=delegate{
    UpdateZebraEnabled();
    if(!updating&&!sending)Schedule();
   };
   zebraZpl.CheckedChanged+=changed;
   zebraDarknessOverride.CheckedChanged+=changed;
   zebraDpi.ValueChanged+=changed;
   darknessSlider.ValueChanged+=delegate{zebraDarkness.Value=darknessSlider.Value/10m;};
   zebraDarkness.ValueChanged+=delegate{darknessSlider.Value=(int)(zebraDarkness.Value*10);AnnounceHeat();};
   zebraDarkness.ValueChanged+=changed;
   UpdateZebraEnabled();
  }
  static void ReviewZebra(PreflightReport report,ZebraSettings settings,double documentDpi,string printer){
   settings.Validate();
   if(!settings.Enabled)return;
   report.Context+="|"+settings.Context();
   if(Math.Abs(settings.Dpi-documentDpi)>.05)
    report.AddWarning(Loc.T("DPI dokumentu a ZPL tlačiarne sa líšia. Pre najlepšiu ostrosť zosúlaďte rozlíšenie kódu s tlačiarňou."));
   if(!PrinterPicker.LooksLikeZebra(printer))
    report.AddWarning(Loc.T("Priama tlač ZPL: overte kompatibilitu tlačiarne a zadané DPI. Ostatné nastavenia ovládača sa nepoužijú."));
   if(settings.Darkness.HasValue)
    report.AddWarning(Loc.T("Tmavosť ZPL sa nastaví na tlačiarni a môže platiť aj pre ďalšie úlohy.")+" "+settings.Darkness.Value.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));
  }
 }
}
