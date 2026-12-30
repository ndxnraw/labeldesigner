using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety;

internal sealed class WelcomePage : Panel
{
    readonly Button create, open, templates, resume;
    readonly Label startTitle, recentTitle, empty;
    readonly RecentProjectsList recent;
    Rectangle banner;

    internal WelcomePage(bool dark, List<string> files, Action newLabel, Action openFile,
        Action library, Action<string> openRecent, Action returnToEditor)
    {
        Name = "welcomePage";
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        BackColor = StudioTheme.Bg(dark);
        ForeColor = StudioTheme.Text(dark);
        startTitle = Title("Začať");
        recentTitle = Title("Nedávne projekty");
        create = ActionButton("welcomeNew", "Nová etiketa", HeaderIcon.NewProject, "Ctrl+N", newLabel, 0);
        open = ActionButton("welcomeOpen", "Otvoriť", HeaderIcon.Open, "Ctrl+O", openFile, 1);
        templates = ActionButton("welcomeTemplates", "Šablóny", HeaderIcon.Library, "", library, 2);
        templates.Enabled = files != null;
        if (returnToEditor != null)
        {
            resume = ActionButton("welcomeReturn", "Späť do editora", HeaderIcon.Previous, "Esc", returnToEditor, 3);
            Controls.Add(resume);
        }
        recent = new RecentProjectsList(files ?? [], welcome: true)
        {
            Dock = DockStyle.None, BackColor = BackColor, ForeColor = ForeColor,
            TabIndex = 4, Visible = files?.Count > 0
        };
        empty = new Label
        {
            Name = "welcomeEmpty", Text = Loc.T("Žiadne nedávne projekty."), TextAlign = ContentAlignment.MiddleCenter,
            BackColor = StudioTheme.Panel(dark), Visible = recent.Items.Count == 0
        };
        recent.Enter += (_, _) => { if (recent.SelectedIndex < 0 && recent.Items.Count > 0) recent.SelectedIndex = 0; };
        recent.MouseClick += (_, e) =>
        {
            int row = recent.IndexFromPoint(e.Location);
            if (e.Button == MouseButtons.Left && row >= 0) openRecent((string)recent.Items[row]);
        };
        recent.KeyDown += (_, e) =>
        {
            if (e.KeyData != Keys.Enter || recent.SelectedItem is not string path) return;
            e.SuppressKeyPress = true;
            openRecent(path);
        };
        Controls.AddRange([startTitle, recentTitle, create, open, templates, recent, empty]);

        Label Title(string key) => new() { Text = Loc.T(key), TextAlign = ContentAlignment.MiddleLeft };
        Button ActionButton(string name, string key, HeaderIcon glyph, string shortcut, Action action, int index)
        {
            var button = new StartButton(glyph, shortcut, dark, index == 0)
            {
                Name = name, Text = Loc.T(key), AccessibleName = Loc.T(key), AccessibleDescription = shortcut,
                TabIndex = index, Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat
            };
            button.Click += (_, _) => action();
            return button;
        }
    }

    internal void RefreshRecent(List<string> paths)
    {
        recent.ReplaceRecent(paths);
        empty.Visible = recent.Items.Count == 0;
        recent.Visible = !empty.Visible;
    }

    internal void FocusStart()
    {
        FindForm().ActiveControl = resume ?? create;
        (resume ?? create).Focus();
    }

    internal bool Command(Keys keys)
    {
        if (keys == (Keys.Control | Keys.N)) create.PerformClick();
        else if (keys == (Keys.Control | Keys.O)) open.PerformClick();
        else if (keys == Keys.Escape && resume != null) resume.PerformClick();
        else return false;
        return true;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (empty == null || ClientSize.Width < 1 || ClientSize.Height < 1) return;
        int Px(int units) => LogicalToDeviceUnits(units);
        int height = Math.Min(Px(690), ClientSize.Height - Px(48));
        int width = Math.Min(Px(1060), ClientSize.Width - Px(64));
        int left = (ClientSize.Width - width) / 2, top = (ClientSize.Height - height) / 2;
        int gap = Math.Min(width / 20, Px(48)), column = (width - gap) * 38 / 100;
        int right = left + column + gap, remaining = width - column - gap;
        var title = UiFonts.Get(Math.Max(14, Font.Size * 1.16f), FontStyle.Bold);
        startTitle.Font = recentTitle.Font = title;
        int heading = title.Height + Px(12);
        int row = Math.Max(Px(60), Font.Height + Px(20)), spacing = Px(10);
        int count = resume == null ? 3 : 4;
        int room = height - heading - count * row - (count - 1) * spacing - Px(20);
        int art = Math.Min(Math.Max(0, room), Math.Min(width / 4, height / 3));
        if (art < Px(86)) art = 0;
        var newBanner = new Rectangle(left, top, width, art);
        if (banner != newBanner) { banner = newBanner; Invalidate(); }
        int y = top + art + (art > 0 ? Px(20) : 0);
        startTitle.SetBounds(left, y, column, heading);
        recentTitle.SetBounds(right, y, remaining, heading);
        y += heading;
        row = Math.Min(row, (top + height - y - (count - 1) * spacing) / count);
        create.SetBounds(left, y, column, row);
        open.SetBounds(left, y + row + spacing, column, row);
        templates.SetBounds(left, y + 2 * (row + spacing), column, row);
        resume?.SetBounds(left, y + 3 * (row + spacing), column, row);
        recent.Font = UiFonts.Get(Math.Max(11, Font.Size));
        int item = Math.Min(255, Math.Max(Px(70), recent.Font.Height * 2 + Px(20)));
        if (recent.ItemHeight != item) recent.ItemHeight = item;
        int available = top + height - y;
        int rows = Math.Max(1, available / item);
        recent.SetBounds(right, y, remaining, Math.Min(rows * item, available));
        empty.SetBounds(right, y, remaining, 3 * row + 2 * spacing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (banner.IntersectsWith(e.ClipRectangle)) LaunchArtwork.Draw(e.Graphics, banner, false);
    }

    internal static void DrawIcon(Graphics g, HeaderIcon glyph, Color color, Rectangle box)
    {
        using var path = HeaderActionButton.CreateIcon(glyph);
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(box.Left, box.Top);
        g.ScaleTransform(box.Width / 20f, box.Height / 20f);
        using var pen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawPath(pen, path);
        g.Restore(state);
    }

    sealed class StartButton(HeaderIcon icon, string shortcut, bool dark, bool primary) : StudioButton
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 4 || Height < 4) return;
            var g = e.Graphics;
            bool hot = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            bool contrast = StudioTheme.HighContrast;
            Color surface = contrast ? hot ? SystemColors.Highlight : SystemColors.Control :
                primary ? hot ? Color.FromArgb(49, 112, 243) : StudioTheme.Accent :
                hot ? dark ? Color.FromArgb(38, 63, 94) : Color.AliceBlue : StudioTheme.Panel(dark);
            Color ink = !Enabled ? SystemColors.GrayText : contrast ? hot ? SystemColors.HighlightText : SystemColors.ControlText :
                primary ? Color.White : StudioTheme.Text(dark);
            Color accent = primary || contrast || !Enabled ? ink : dark ? Color.FromArgb(121, 186, 255) : StudioTheme.Accent;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = LaunchArtwork.Rounded(new Rectangle(1, 1, Width - 3, Height - 3), LogicalToDeviceUnits(9));
            using var fill = new SolidBrush(surface);
            g.FillPath(fill, shape);
            using var edge = new Pen(contrast ? ink : primary ? surface : Color.FromArgb(38, ink));
            g.DrawPath(edge, shape);
            int pad = Math.Min(Width / 18, LogicalToDeviceUnits(20));
            int size = Math.Min(Height / 2, Math.Max(LogicalToDeviceUnits(22), Font.Height));
            DrawIcon(g, icon, accent, new Rectangle(pad, (Height - size) / 2, size, size));
            var text = new Rectangle(pad * 2 + size, 0, Width - 3 * pad - size, Height);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            var bold = UiFonts.Get(Math.Max(12f, Font.Size), FontStyle.Bold);
            var small = UiFonts.Get(Font.Size * .92f);
            int hint = TextRenderer.MeasureText(shortcut, small).Width;
            if (hint > 0 && TextRenderer.MeasureText(Text, bold).Width + pad + hint <= text.Width)
            {
                TextRenderer.DrawText(g, shortcut, small, text, ink, flags | TextFormatFlags.Right);
                text.Width -= hint + pad;
            }
            TextRenderer.DrawText(g, Text, bold, text, ink, flags | TextFormatFlags.EndEllipsis);
            PaintKeyboardFocus(g, ink);
        }
    }
}
