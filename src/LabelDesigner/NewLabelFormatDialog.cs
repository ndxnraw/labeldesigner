using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;
using static EanEtikety.ManagementLayout;

namespace EanEtikety;

public partial class MainForm
{
    internal const string NewFormatTitle = "Nová etiketa podľa formátu…";
    internal static bool SupportsFormatDpi(double dpi) => Array.IndexOf(Dpis, dpi) >= 0;

    void ShowNewLabelFormat()
    {
        if (!CanSwitchProjects()) return;
        using var dialog = new NewLabelFormatDialog(this);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (dialog.OpenTemplates) { ShowLibrary(); return; }
        string caption = welcome != null ? activeProject.Title : NewProjectCaption();
        if (OpenProjectDocument(dialog.Document, null, caption, false, useStarter: welcome != null))
        {
            preview.Focus();
            dialog.Remember();
        }
    }

    sealed class NewLabelFormatDialog : Form
    {
        readonly string directory;
        readonly bool dark;
        readonly UiToolTip tips = new();
        readonly ListBox library = new()
        {
            Name = "formatLibrary", IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None, AccessibleName = Loc.T("Knižnica rozmerov")
        };
        readonly ModernComboBox filter = Choice("formatFilter", "Knižnica rozmerov",
            "Formáty", "Obľúbené", "Nedávne", "Médiá");
        readonly ModernComboBox mode = Choice("formatMode", "Formát", "Rolka", "Hárok");
        readonly ModernComboBox shape = Choice("formatShape", "Tvar výseku",
            "Obdĺžnik", "Kruh", "Ovál", "Zaoblený");
        readonly ModernComboBox resolution = Choice("formatDpi", "Rozlíšenie (DPI)",
            Dpis.Select(d => d.ToString("0.#") + " DPI").ToArray());
        readonly NumericUpDown width = Number("formatWidth", 10, 500, LabelFormatLibrary.Default.Format.Width);
        readonly NumericUpDown height = Number("formatHeight", 10, 500, LabelFormatLibrary.Default.Format.Height);
        readonly NumericUpDown inset = Number("formatInset", 0, 250, 0);
        readonly NumericUpDown radius = Number("formatRadius", 0, 250, 3);
        readonly NumericUpDown pageWidth = Number("formatPageWidth", 10, 500, 210);
        readonly NumericUpDown pageHeight = Number("formatPageHeight", 10, 500, 297);
        readonly NumericUpDown columns = Number("formatColumns", 1, 100, 3, 0);
        readonly NumericUpDown rows = Number("formatRows", 1, 100, 5, 0);
        readonly NumericUpDown marginX = Number("formatMarginX", 0, 250, 10);
        readonly NumericUpDown marginY = Number("formatMarginY", 0, 250, 10);
        readonly NumericUpDown gapX = Number("formatGapX", 0, 100, 2);
        readonly NumericUpDown gapY = Number("formatGapY", 0, 100, 2);
        readonly Label summary = Description("");
        readonly Label details = Description("");
        readonly Label warning = Description("");
        readonly LabelFormatPreview preview;
        readonly TableLayoutPanel sheetFields = Rows();
        readonly Label empty = Description("Žiadne formáty");
        Control radiusField;
        Panel fieldViewport;
        readonly ModernButton swap, fit, save, star, remove, create;
        readonly List<FormatEntry> media = new();
        LabelFormatLibrary data = new();
        string loadError;
        bool updating, canSave;
        FormatEntry selected;

        internal LabelSettings Document { get; private set; }
        internal bool OpenTemplates { get; private set; }

        internal NewLabelFormatDialog(MainForm owner)
        {
            directory = owner.workspace?.DirectoryPath;
            dark = owner.dark;
            Font = owner.Font;
            Name = "newLabelFormatDialog";
            Text = Loc.T(NewFormatTitle).TrimEnd('…');
            ShowInTaskbar = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(780, 470);
            var screen = Screen.FromControl(owner).WorkingArea;
            Size = new Size(Math.Min(1000, screen.Width - 24), Math.Min(620, screen.Height - 28));
            Padding = new Padding(12);
            preview = new LabelFormatPreview(dark);
            swap = IconAction("formatSwap", "Zameniť šírku a výšku", HeaderIcon.SwapDimensions, Swap);
            fit = Action("Prispôsobiť mriežku", Fit);
            fit.WrapLongWords = true;
            fit.Name = "formatFit";
            save = IconAction("formatSave", "Uložiť formát", HeaderIcon.Save, SaveCustom);
            star = IconAction("formatFavorite", "Pridať medzi obľúbené", HeaderIcon.Favorite, Favorite);
            remove = IconAction("formatDelete", "Odstrániť", HeaderIcon.Delete, Delete);
            create = Action("Vytvoriť", CreateLabel, HeaderIcon.Check);
            create.Name = "formatCreate";
            var cancel = Action("Zrušiť", () => DialogResult = DialogResult.Cancel);
            var templates = Action("Šablóny", () => { OpenTemplates = true; DialogResult = DialogResult.OK; }, HeaderIcon.Library);
            templates.Name = "formatTemplates";
            templates.Enabled = directory != null;
            foreach (var button in new[] { create, cancel, templates })
            {
                button.Font = Font;
                button.WrapLongWords = true;
                if (button.CaptionWidth > (MinimumSize.Width - 70) / 3) button.Glyph = null;
            }
            var footer = new UiMessageBox.ActionRow { TabIndex = 2 };
            footer.AddAction(templates);
            footer.AddAction(cancel);
            footer.AddAction(create);
            AcceptButton = create;
            CancelButton = cancel;

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            body.ColumnStyles.Add(new(SizeType.Percent, 30));
            body.ColumnStyles.Add(new(SizeType.Percent, 38));
            body.ColumnStyles.Add(new(SizeType.Percent, 32));
            body.RowStyles.Add(new(SizeType.Percent, 100));
            body.Controls.Add(BuildLibrary(), 0, 0);
            body.Controls.Add(BuildEditor(), 1, 0);
            var view = Rows();
            view.Padding = new Padding(8);
            summary.Name = "formatSummary";
            summary.Font = UiFonts.Get(Font.Size, FontStyle.Bold);
            details.Name = "formatDetails";
            summary.TextAlign = details.TextAlign = ContentAlignment.MiddleCenter;
            ManagementLayout.AddRow(view, summary);
            ManagementLayout.AddRow(view, preview, SizeType.Percent);
            ManagementLayout.AddRow(view, details);
            body.Controls.Add(view, 2, 0);
            warning.Name = "formatWarning";
            warning.Dock = DockStyle.Bottom;
            warning.Padding = new Padding(6, 4, 6, 0);
            void SizeWarning() => warning.MaximumSize = new Size(Math.Max(1, ClientSize.Width - Padding.Horizontal), 0);
            SizeChanged += (_, _) => SizeWarning();
            SizeWarning();
            Controls.AddRange(new Control[] { body, warning, footer });
            owner.ApplyColors(this);
            if (!StudioTheme.HighContrast)
            {
                create.BackColor = StudioTheme.Accent;
                create.ForeColor = Color.White;
                warning.ForeColor = dark ? Color.LightSalmon : Color.Firebrick;
            }

            if (directory != null)
            {
                try { data = LabelFormatLibrary.Load(directory); canSave = true; }
                catch (Exception) { loadError = Loc.T("Knižnicu rozmerov sa nepodarilo načítať."); }
            }
            filter.SelectedIndexChanged += (_, _) => ReloadList();
            library.SelectedIndexChanged += (_, _) =>
            {
                if (!updating && library.SelectedItem is FormatEntry entry) SelectFormat(entry);
            };
            library.DoubleClick += (_, _) => { if (library.SelectedIndex >= 0) CreateLabel(); };
            foreach (var input in new[] { width, height, inset, radius, pageWidth, pageHeight, columns, rows, marginX, marginY, gapX, gapY })
            {
                input.ValueChanged += (_, _) => RefreshPreview();
                input.TextChanged += (_, _) => { if (input.ContainsFocus) RefreshPreview(); };
                input.Validated += (_, _) => RefreshPreview();
            }
            foreach (var input in new[] { shape, resolution, mode })
                input.SelectedIndexChanged += (_, _) => RefreshPreview();
            ReloadList(LabelFormatLibrary.Default);
            Shown += (_, _) => library.Focus();
        }

        static ModernComboBox Choice(string name, string title, params string[] items)
        {
            var box = new ModernComboBox { Name = name, AccessibleName = Loc.T(title), DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var item in items) box.Items.Add(Loc.T(item));
            box.SelectedIndex = 0;
            return box;
        }

        static NumericUpDown Number(string name, decimal min, decimal max, decimal value, int decimals = 2) =>
            new ClickWheelNumericUpDown { Name = name, Maximum = max, Minimum = min, DecimalPlaces = decimals, Value = value };

        ModernButton IconAction(string name, string title, HeaderIcon icon, Action click)
        {
            var button = Action(title, click, icon);
            button.IconOnly = true;
            button.Name = name;
            button.AccessibleName = button.Text;
            tips.SetToolTip(button, button.Text);
            return button;
        }

        static TableLayoutPanel WithButtons(Control input, params ModernButton[] buttons)
        {
            var line = new TableLayoutPanel { AutoSize = true, RowCount = 1, ColumnCount = 1 + buttons.Length };
            line.ColumnStyles.Add(new(SizeType.Percent, 100));
            input.Dock = DockStyle.Top;
            input.Margin = new Padding(0, 4, 0, 0);
            line.Controls.Add(input, 0, 0);
            for (int i = 0; i < buttons.Length; i++)
            {
                line.ColumnStyles.Add(new(SizeType.AutoSize));
                buttons[i].TabIndex = i + 1;
                buttons[i].Margin = new Padding(4, 0, 0, 0);
                line.Controls.Add(buttons[i], i + 1, 0);
            }
            return line;
        }

        Control BuildLibrary()
        {
            var pane = Rows();
            pane.Padding = new Padding(8);
            library.ItemHeight = Math.Min(250, Font.Height * 2 + 10);
            library.DrawItem += DrawEntry;
            ManagementLayout.AddRow(pane, filter);
            var list = new Panel();
            empty.Dock = DockStyle.Fill;
            empty.AutoSize = false;
            empty.TextAlign = ContentAlignment.MiddleCenter;
            library.Dock = DockStyle.Fill;
            list.Controls.AddRange(new Control[] { empty, library });
            ManagementLayout.AddRow(pane, list, SizeType.Percent);
            var actions = new TableLayoutPanel { AutoSize = true, RowCount = 1, ColumnCount = 3 };
            foreach (var button in new[] { save, star, remove })
            {
                actions.ColumnStyles.Add(new(SizeType.Percent, 100));
                button.Dock = DockStyle.Fill;
                button.TabIndex = actions.Controls.Count;
                button.Margin = new Padding(1);
                actions.Controls.Add(button);
            }
            ManagementLayout.AddRow(pane, actions);
            library.SizeChanged += (_, _) =>
            {
                int lines = library.Height < (Font.Height * 2 + 10) * 2 || library.Width < Font.Height * 6 ? 1 : 2;
                int itemHeight = Math.Min(250, Font.Height * lines + 10);
                if (library.ItemHeight != itemHeight) library.ItemHeight = itemHeight;
            };
            return pane;
        }

        void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= library.Items.Count) return;
            var entry = (FormatEntry)library.Items[e.Index];
            var value = entry.Format;
            bool active = (e.State & DrawItemState.Selected) != 0;
            bool favorite = data.Favorites.Any(f => f.Format == value);
            Color bg = active ? StudioTheme.HighContrast ? SystemColors.Highlight : StudioTheme.Accent : library.BackColor;
            Color fg = active ? StudioTheme.HighContrast ? SystemColors.HighlightText : Color.White : library.ForeColor;
            using var brush = new SolidBrush(bg);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var bounds = Rectangle.Inflate(e.Bounds, -6, -4);
            bool compact = bounds.Height < 2 * Font.Height;
            if (!compact && bounds.Width > 180 && Font.Height < 30)
            {
                using var pen = new Pen(fg, 1.4f);
                int x = bounds.Left + 3, y = bounds.Top + bounds.Height / 2;
                if (value.Sheet != null)
                {
                    e.Graphics.DrawRectangle(pen, x, y - 12, 19, 24);
                    e.Graphics.DrawLine(pen, x + 9, y - 12, x + 9, y + 12);
                    for (int dy = -4; dy <= 4; dy += 8) e.Graphics.DrawLine(pen, x, y + dy, x + 19, y + dy);
                }
                else
                {
                    float scale = 24f / (float)Math.Max(value.Width, value.Height);
                    float w = Math.Max(3, (float)value.Width * scale), h = Math.Max(3, (float)value.Height * scale);
                    if (value.Shape is LabelCutShape.Circle or LabelCutShape.Oval)
                        e.Graphics.DrawEllipse(pen, x, y - h / 2, w, h);
                    else e.Graphics.DrawRectangle(pen, x, y - h / 2, w, h);
                }
                bounds.X += 34;
                bounds.Width -= 34;
            }
            bounds.Height = Font.Height + 1;
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            string title = string.IsNullOrEmpty(entry.Name) ? value.Dimensions : entry.Name;
            TextRenderer.DrawText(e.Graphics, (favorite ? "★ " : "") + title, Font, bounds, fg, flags);
            if (compact) { e.DrawFocusRectangle(); return; }
            bounds.Y += bounds.Height;
            string kind = value.Sheet != null ? Loc.T("Hárok") : Loc.T("Rolka");
            string detail = string.IsNullOrEmpty(entry.Name) ? $"{kind} · {value.Dpi:0.#} DPI" : value.Dimensions;
            TextRenderer.DrawText(e.Graphics, detail, Font, bounds, fg, flags);
            e.DrawFocusRectangle();
        }

        Control Field(string title, Control input)
        {
            var panel = Rows();
            panel.AutoSize = true;
            panel.Padding = panel.Margin = Padding.Empty;
            var caption = Description(title);
            ManagementLayout.AddRow(panel, caption);
            caption.Margin = new Padding(0, 0, 0, 2);
            ManagementLayout.AddRow(panel, input);
            input.Margin = Padding.Empty;
            input.AccessibleName = caption.Text;
            ScrollIntoViewOnFocus(input);
            return panel;
        }

        // A 500.00 mm value and the spinner must fit even at double text size.
        void Pair(TableLayoutPanel parent, Control first, Control second)
        {
            var pair = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 2 };
            pair.ColumnStyles.Add(new(SizeType.Percent, 50));
            pair.ColumnStyles.Add(new(SizeType.Percent, 50));
            pair.RowStyles.Add(new(SizeType.AutoSize));
            pair.RowStyles.Add(new(SizeType.AutoSize));
            pair.Controls.Add(first, 0, 0);
            pair.Controls.Add(second, 1, 0);
            first.Dock = second.Dock = DockStyle.Top;
            second.TabIndex = 1;
            bool stacked = false;
            void Arrange()
            {
                bool narrow = pair.Width / 2 < TextRenderer.MeasureText("500,00", Font).Width +
                    SystemInformation.VerticalScrollBarWidth + 18;
                if (narrow == stacked) return;
                stacked = narrow;
                pair.SuspendLayout();
                pair.SetColumnSpan(first, stacked ? 2 : 1);
                pair.SetCellPosition(second, stacked ? new(0, 1) : new(1, 0));
                pair.SetColumnSpan(second, stacked ? 2 : 1);
                second.Margin = stacked ? new Padding(0, 8, 0, 0) : new Padding(8, 0, 0, 0);
                pair.ResumeLayout(true);
            }
            second.Margin = new Padding(8, 0, 0, 0);
            pair.SizeChanged += (_, _) => Arrange();
            ManagementLayout.AddRow(parent, pair);
        }

        Control BuildEditor()
        {
            fieldViewport = new Panel { Dock = DockStyle.Fill, TabIndex = 1, Name = "formatFields" };
            var fields = ScrollRows(fieldViewport);
            fields.Padding = new Padding(4, 8, 4, 8);
            var mediaLine = WithButtons(mode, swap);
            // Keep the vector icon compact, leaving room for the localized media type.
            swap.Font = UiFonts.Get(Math.Min(Font.Size, 11));
            swap.MinimumSize = new Size(38, Font.Height + 9);
            mediaLine.Margin = Padding.Empty;
            ManagementLayout.AddRow(fields, mediaLine);
            Pair(fields, Field("Šírka (mm)", width), Field("Výška (mm)", height));
            ManagementLayout.AddRow(fields, shape);
            radiusField = Field("Polomer rohov (mm)", radius);
            Pair(fields, Field("Bezpečný odstup (mm)", inset), radiusField);
            ManagementLayout.AddRow(fields, resolution);
            sheetFields.AutoSize = true;
            sheetFields.Padding = Padding.Empty;
            Pair(sheetFields, Field("Šírka hárka (mm)", pageWidth), Field("Výška hárka (mm)", pageHeight));
            Pair(sheetFields, Field("Stĺpce", columns), Field("Riadky", rows));
            Pair(sheetFields, Field("Okraj X (mm)", marginX), Field("Okraj Y (mm)", marginY));
            Pair(sheetFields, Field("Medzera X (mm)", gapX), Field("Medzera Y (mm)", gapY));
            ManagementLayout.AddRow(fields, sheetFields);
            ManagementLayout.AddRow(fields, fit);
            foreach (var input in new Control[] { mode, swap, shape, resolution, fit }) ScrollIntoViewOnFocus(input);
            return fieldViewport;
        }

        void ReloadList(FormatEntry target = null)
        {
            updating = true;
            library.BeginUpdate();
            try
            {
                if (filter.SelectedIndex == 3 && directory != null && media.Count == 0)
                {
                    try { media.AddRange(LabelFormatLibrary.Media(directory)); }
                    catch (Exception) { loadError = Loc.T("Profily médií nie sú dostupné."); }
                }
                IEnumerable<FormatEntry> entries = filter.SelectedIndex switch
                {
                    1 => data.Favorites, 2 => data.Recent, 3 => media,
                    _ => data.Custom.Concat(LabelFormatLibrary.Standard)
                };
                library.Items.Clear();
                foreach (var item in entries) library.Items.Add(item);
                empty.Visible = library.Items.Count == 0;
                tips.SetToolTip(library, null);
                library.Enabled = library.Items.Count > 0;
                if (target != null) library.SelectedItem = target;
                else if (library.Items.Count > 0) library.SelectedIndex = 0;
            }
            finally { library.EndUpdate(); updating = false; }
            if (library.SelectedItem is FormatEntry match) SelectFormat(match);
            else RefreshPreview();
        }

        void SelectFormat(FormatEntry entry)
        {
            updating = true;
            try
            {
                selected = entry;
                var value = entry.Format;
                width.Value = value.Width;
                height.Value = value.Height;
                shape.SelectedIndex = value.Shape.HasValue ? (int)value.Shape + 1 : 0;
                inset.Value = value.Inset;
                radius.Value = value.Radius > 0 ? value.Radius : 3;
                resolution.SelectedIndex = Array.IndexOf(Dpis, value.Dpi);
                mode.SelectedIndex = value.Sheet == null ? 0 : 1;
                if (value.Sheet is { } page)
                {
                    pageWidth.Value = page.Width;
                    pageHeight.Value = page.Height;
                    columns.Value = page.Columns;
                    rows.Value = page.Rows;
                    marginX.Value = page.MarginX;
                    marginY.Value = page.MarginY;
                    gapX.Value = page.GapX;
                    gapY.Value = page.GapY;
                }
                fieldViewport.AutoScrollPosition = Point.Empty;
                tips.SetToolTip(library, entry.ToString());
            }
            finally { updating = false; }
            RefreshPreview();
        }

        // Reading NumericUpDown.Value while typing commits and reformats the partial input.
        static decimal Input(NumericUpDown field)
        {
            if (!field.ContainsFocus) return field.Value;
            if (decimal.TryParse(field.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var value)
                && value >= field.Minimum && value <= field.Maximum && value == Math.Round(value, field.DecimalPlaces))
                return value;
            throw new FormatException($"{field.AccessibleName} · {field.Minimum} – {field.Maximum}");
        }

        LabelFormat Current() => new(Input(width), shape.SelectedIndex == 1 ? Input(width) : Input(height),
            Dpis[resolution.SelectedIndex], shape.SelectedIndex == 0 ? null : (LabelCutShape)(shape.SelectedIndex - 1),
            Input(inset), shape.SelectedIndex == 3 ? Input(radius) : 0,
            mode.SelectedIndex == 1 ? new FormatSheet(Input(pageWidth), Input(pageHeight), (int)Input(columns),
                (int)Input(rows), Input(marginX), Input(marginY), Input(gapX), Input(gapY)) : null);

        void RefreshPreview()
        {
            if (updating) return;
            updating = true;
            try
            {
                bool circle = shape.SelectedIndex == 1;
                LabelFormat value;
                try { value = Current(); }
                catch (FormatException ex)
                {
                    Document = null;
                    create.Enabled = false;
                    warning.Text = ex.Message;
                    warning.Visible = true;
                    summary.Text = details.Text = "";
                    preview.UpdateFormat(null, false, ex.Message);
                    RefreshActions();
                    return;
                }
                if (circle) height.Value = value.Width;
                swap.Enabled = height.Enabled = !circle;
                radiusField.Visible = shape.SelectedIndex == 3;
                sheetFields.Visible = fit.Visible = mode.SelectedIndex == 1;
                if (value != selected?.Format)
                {
                    library.ClearSelected();
                    tips.SetToolTip(library, null);
                    selected = new("", value);
                }
                string error = null;
                try { Document = value.Validate(dark); }
                catch (Exception ex) { Document = null; error = ex.Message; }
                create.Enabled = Document != null;
                warning.Text = error ?? loadError ?? "";
                warning.Visible = warning.Text.Length > 0;
                summary.Text = value.Dimensions;
                string orientation = value.Width == value.Height
                    ? Loc.T(value.Shape == LabelCutShape.Circle ? "Kruh" : "Štvorec")
                    : Loc.T(value.Width > value.Height ? "Na šírku" : "Na výšku");
                details.Text = value.Sheet is { } page
                    ? $"{page.Columns} × {page.Rows}" + (error == null ? $" = {page.Rows * page.Columns}" : "")
                    : orientation;
                tips.SetToolTip(details, value.Sheet is { } grid
                    ? $"{grid.Width:0.##} × {grid.Height:0.##} mm · " + (error ??
                        string.Format(Loc.T("Kapacita hárka je {0}."), grid.Rows * grid.Columns))
                    : $"{value.Dpi:0.#} DPI");
                preview.UpdateFormat(value, Document != null, summary.Text + " " + shape.Text + " " + (error ?? details.Text));
                RefreshActions();
            }
            finally { updating = false; }
        }

        void RefreshActions()
        {
            save.Enabled = canSave && Document != null;
            star.Enabled = canSave && Document != null;
            remove.Enabled = canSave && data.Custom.Contains(selected);
            bool favorite = data.Favorites.Any(f => f.Format == selected?.Format);
            star.AccessibleName = Loc.T(favorite ? "Odobrať z obľúbených" : "Pridať medzi obľúbené");
            tips.SetToolTip(star, star.AccessibleName);
            star.BackColor = favorite && !StudioTheme.HighContrast ? StudioTheme.Accent : remove.BackColor;
            star.ForeColor = favorite && !StudioTheme.HighContrast ? Color.White : remove.ForeColor;
        }

        void Swap()
        {
            updating = true;
            (width.Value, height.Value) = (height.Value, width.Value);
            updating = false;
            RefreshPreview();
        }

        void Fit()
        {
            updating = true;
            columns.Value = FormatSheet.Fit(pageWidth.Value, marginX.Value, gapX.Value, width.Value);
            rows.Value = FormatSheet.Fit(pageHeight.Value, marginY.Value, gapY.Value, height.Value);
            updating = false;
            RefreshPreview();
        }

        bool UpdateLibrary(Action<LabelFormatLibrary> action)
        {
            try { data = LabelFormatLibrary.Load(directory, action); return true; }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, ex.Message, Loc.T("Knižnica rozmerov"));
                return false;
            }
        }

        void SaveCustom()
        {
            using var prompt = new Form
            {
                Text = Loc.T("Uložiť formát"), Name = "formatNameDialog", StartPosition = FormStartPosition.CenterParent,
                Font = Font, ClientSize = new Size(460, 110 + Font.Height * 3), Padding = new Padding(12),
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog,
                BackColor = BackColor, ForeColor = ForeColor
            };
            var name = new TextBox
            {
                Name = "formatName", Dock = DockStyle.Top, AccessibleName = Loc.T("Názov formátu"),
                MaxLength = 60, BackColor = BackColor, ForeColor = ForeColor, Text = Current().Dimensions
            };
            var caption = Description("Názov formátu");
            caption.Dock = DockStyle.Top;
            var footer = new UiMessageBox.ActionRow { TabIndex = 1 };
            var ok = Action("Uložiť", () => prompt.DialogResult = DialogResult.OK);
            var cancel = Action("Zrušiť", () => prompt.DialogResult = DialogResult.Cancel);
            name.TextChanged += (_, _) => ok.Enabled = !string.IsNullOrWhiteSpace(name.Text);
            foreach (var b in new[] { cancel, ok })
            {
                footer.AddAction(b);
                b.BackColor = b == ok ? create.BackColor : remove.BackColor;
                b.ForeColor = b == ok ? create.ForeColor : remove.ForeColor;
                b.FlatAppearance.MouseOverBackColor = create.FlatAppearance.MouseOverBackColor;
            }
            prompt.AcceptButton = ok;
            prompt.CancelButton = cancel;
            prompt.Controls.AddRange(new Control[] { name, caption, footer });
            WindowTheme.Apply(prompt, dark);
            prompt.Shown += (_, _) => { name.Focus(); name.SelectAll(); };
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            var item = new FormatEntry(name.Text.Trim(), Current());
            if (!UpdateLibrary(d => d.SaveCustom(item))) return;
            filter.SelectedIndex = 0;
            ReloadList(item);
        }

        void Favorite()
        {
            bool add = !data.Favorites.Any(f => f.Format == selected.Format);
            if (UpdateLibrary(d => d.SetFavorite(selected, add))) ReloadList(selected);
        }

        void Delete()
        {
            using var confirm = UiMessageBox.Create(this, string.Format(Loc.T("Odstrániť formát „{0}“?"), selected.Name),
                Loc.T("Knižnica rozmerov"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, true);
            if (confirm.ShowDialog(this) != DialogResult.Yes || !UpdateLibrary(d => d.Remove(selected))) return;
            selected = null;
            ReloadList();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S)) { save.PerformClick(); return true; }
            if (keyData == (Keys.Control | Keys.Space)) { star.PerformClick(); return true; }
            if (keyData == (Keys.Control | Keys.R)) { if (Document != null) swap.PerformClick(); return true; }
            if (keyData == Keys.Enter && library.Focused) { create.PerformClick(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void CreateLabel()
        {
            RefreshPreview();
            if (Document != null) DialogResult = DialogResult.OK;
        }

        internal void Remember()
        {
            if (canSave) LabelFormatLibrary.Load(directory, d => d.Remember(selected));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
