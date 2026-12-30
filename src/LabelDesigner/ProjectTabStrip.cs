using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety;

internal sealed record ProjectTabCaption(string Title, string Detail, bool Dirty);

internal sealed class ProjectTabStrip : Panel
{
    internal const int LogicalHeight = 34;
    private const string OpenProjects = "Otvorené projekty";
    private const string DirtyProject = "Neuložené zmeny";

    private readonly Panel tabList = new() { AccessibleRole = AccessibleRole.PageTabList, TabIndex = 0 };
    private readonly List<TabButton> buttons = new();
    private readonly ModernButton overflow = CreateAction("projectTabOverflow", '…', 1);
    private readonly ModernButton add = CreateAction("newProjectTab", '+', 2);
    private readonly ModernButton format = CreateAction("newLabelFormat", '⌄', 3);
    private readonly ModernButton home = CreateAction("projectHome", '⌂', 0);
    private readonly Timer fade = new() { Interval = 16 };
    private int destination = -1;
    private readonly UiContextMenuStrip menu = new() { ShowItemToolTips = true };
    private readonly UiToolTip toolTip = new() { AutoPopDelay = 10000 };
    private int selected = -1;
    private bool dark;
    private bool arranging;

    internal event Action<int> TabRequested;
    internal event Action AddRequested;
    internal event Action FormatRequested;
    internal event Action HomeRequested;
    internal event Action<int> CloseRequested;
    internal event Action<int, int> MoveRequested;
    internal event Action<int, Point> MenuRequested;

    internal ProjectTabStrip()
    {
        Name = "projectTabs";
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        DoubleBuffered = true;
        Controls.AddRange([home, tabList, overflow, add, format]);
        tabList.TabIndex = 1;
        overflow.TabIndex = 2;
        add.TabIndex = 3;
        format.TabIndex = 4;
        fade.Tick += (_, _) => {
            bool painting = false;
            foreach (var button in buttons) painting |= button.AnimateHover();
            if (!painting) fade.Stop();
        };
        overflow.Click += (_, _) => ShowOverflow();
        add.Click += (_, _) => AddRequested?.Invoke();
        format.Click += (_, _) => FormatRequested?.Invoke();
        home.Click += (_, _) => HomeRequested?.Invoke();
        RefreshTabs(Array.Empty<ProjectTabCaption>(), -1, false);
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width, Math.Max(LogicalToDeviceUnits(LogicalHeight), Font.Height + LogicalToDeviceUnits(4)));

    internal void RefreshTabs(IReadOnlyList<ProjectTabCaption> tabs, int selected, bool dark)
    {
        int previous = this.selected;
        bool focusWasInTabList = tabList.ContainsFocus;
        this.selected = selected >= 0 && selected < tabs.Count ? selected : -1;
        this.dark = dark;
        bool layoutChanged = previous != this.selected || buttons.Count != tabs.Count;

        SuspendLayout();
        try
        {
            while (buttons.Count > tabs.Count)
            {
                var button = buttons[^1];
                buttons.RemoveAt(buttons.Count - 1);
                toolTip.SetToolTip(button.Close, null);
                toolTip.SetToolTip(button, null);
                button.Dispose();
            }

            for (int index = 0; index < tabs.Count; index++)
            {
                if (index == buttons.Count)
                {
                    var button = new TabButton(this, index);
                    buttons.Add(button);
                    tabList.Controls.Add(button);
                }

                var tab = tabs[index];
                var project = buttons[index];
                string text = tab.Dirty ? "• " + tab.Title : tab.Title;
                string description = tab.Dirty ? AppendLine(tab.Detail, Loc.T(DirtyProject)) : tab.Detail;
                if (project.Text != text)
                {
                    project.Text = text;
                    layoutChanged = true;
                }
                if (project.AccessibleName != tab.Title) project.AccessibleName = tab.Title;
                if (project.AccessibleDescription != description) project.AccessibleDescription = description;
                SetToolTip(project, string.IsNullOrEmpty(description) ? tab.Title : description);
                project.TabStop = index == this.selected;
                project.Close.Name = index == this.selected ? "closeProjectTab" : "closeProjectTab" + index;
                string closeLabel = Loc.T("Zatvoriť") + " · " + tab.Title;
                project.Close.AccessibleName = closeLabel;
                SetToolTip(project.Close, closeLabel);
            }

            tabList.AccessibleName = Loc.T(OpenProjects);
            NameAction(overflow, OpenProjects);
            NameAction(add, "Nový projekt");
            NameAction(format, MainForm.NewFormatTitle);
            NameAction(home, "Úvodná obrazovka");
            ApplyPalette();
        }
        finally
        {
            ResumeLayout(false);
        }

        if (layoutChanged) PerformLayout();
        if (previous != this.selected)
        {
            if (previous >= 0 && previous < buttons.Count) buttons[previous].NotifySelection(false);
            if (this.selected >= 0)
            {
                buttons[this.selected].NotifySelection(true);
                if (focusWasInTabList) buttons[this.selected].Focus();
            }
        }
    }

    private static string AppendLine(string detail, string status) =>
        string.IsNullOrEmpty(detail) ? status : detail + Environment.NewLine + status;

    private void NameAction(Button button, string name)
    {
        var translated = Loc.T(name);
        if (button.AccessibleName != translated) button.AccessibleName = translated;
        SetToolTip(button, translated);
    }

    private void SetToolTip(Control control, string text)
    {
        if (toolTip.GetToolTip(control) != text) toolTip.SetToolTip(control, text);
    }

    private static ModernButton CreateAction(string name, char mark, int tabIndex) => new TabAction(mark)
    {
        Name = name,
        AccessibleRole = AccessibleRole.PushButton,
        TabIndex = tabIndex,
        FlatStyle = FlatStyle.Flat,
        UseMnemonic = false,
        Cursor = Cursors.Hand
    };

    private sealed class TabAction(char mark) : ModernButton
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 12 || Height < 12) return;
            bool hot = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color ink = !Enabled ? SystemColors.GrayText : StudioTheme.HighContrast && hot
                ? SystemColors.HighlightText : ForeColor;
            var g = e.Graphics;
            g.Clear(hot ? FlatAppearance.MouseOverBackColor : BackColor);
            PaintKeyboardFocus(g, ink);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int x = Width / 2, y = Height / 2, radius = LogicalToDeviceUnits(5);
            using var pen = new Pen(ink, Math.Max(1, DeviceDpi / 96f * 1.5f));
            if (mark == '⌂')
            {
                int r = radius + LogicalToDeviceUnits(2);
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                g.DrawLines(pen, new Point[] { new Point(x-r-1,y), new Point(x,y-r), new Point(x+r+1,y) });
                g.DrawLines(pen, new Point[] { new Point(x-r+2,y-1), new Point(x-r+2,y+r), new Point(x-2,y+r),
                    new Point(x-2,y+2), new Point(x+2,y+2), new Point(x+2,y+r), new Point(x+r-2,y+r), new Point(x+r-2,y-1) });
            }
            else if (mark == '+')
            {
                e.Graphics.DrawLine(pen, x - radius, y, x + radius, y);
                e.Graphics.DrawLine(pen, x, y - radius, x, y + radius);
            }
            else if (mark == '⌄')
            {
                e.Graphics.DrawLines(pen, new[] { new Point(x - radius, y - radius / 2),
                    new Point(x, y + radius / 2), new Point(x + radius, y - radius / 2) });
            }
            else if (mark == '×')
            {
                e.Graphics.DrawLine(pen, x - radius, y - radius, x + radius, y + radius);
                e.Graphics.DrawLine(pen, x - radius, y + radius, x + radius, y - radius);
            }
            else
            {
                using var brush = new SolidBrush(ink);
                int dot = LogicalToDeviceUnits(2);
                for (int i = -1; i <= 1; i++)
                    e.Graphics.FillEllipse(brush, x + i * radius - dot / 2, y - dot / 2, dot, dot);
            }
        }
    }

    private void ApplyPalette()
    {
        BackColor = tabList.BackColor = StudioTheme.Bg(dark);
        ForeColor = tabList.ForeColor = StudioTheme.Text(dark);
        StyleButton(overflow, false);
        StyleButton(add, false);
        StyleButton(format, false);
        StyleButton(home, false);
        for (int index = 0; index < buttons.Count; index++)
            StyleButton(buttons[index], index == selected);
    }

    private void StyleButton(Button button, bool active)
    {
        bool highContrast = StudioTheme.HighContrast;
        button.BackColor = active
            ? highContrast ? SystemColors.Highlight : dark ? Color.FromArgb(25, 80, 131) : Color.FromArgb(214, 228, 255)
            : BackColor;
        button.ForeColor = active && highContrast ? SystemColors.HighlightText : ForeColor;
        button.FlatAppearance.BorderColor = active && !highContrast ? StudioTheme.Accent : StudioTheme.Edge(dark);
        button.FlatAppearance.MouseOverBackColor = highContrast
            ? SystemColors.Highlight
            : dark ? ControlPaint.Light(button.BackColor, .18f) : ControlPaint.Dark(button.BackColor, .08f);
        if (button is TabButton tab) tab.SyncClose();
        button.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (arranging || tabList == null || Disposing) return;

        arranging = true;
        try
        {
            int gap = LogicalToDeviceUnits(3);
            int verticalGap = Math.Min(gap, Math.Max(1, (ClientSize.Height - Font.Height) / 2));
            int buttonHeight = Math.Max(0, ClientSize.Height - verticalGap * 2);
            int actionSize = Math.Min(buttonHeight, LogicalToDeviceUnits(31));
            int available = Math.Max(0, ClientSize.Width - gap - 3 * (actionSize + gap));
            int total = 0;
            int beforeSelection = 0;
            int[] widths = new int[buttons.Count];
            for (int index = 0; index < buttons.Count; index++)
            {
                int text = TextRenderer.MeasureText(buttons[index].Text, Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                int width = Math.Clamp(text + LogicalToDeviceUnits(20) + CloseSize(buttonHeight),
                    LogicalToDeviceUnits(104), Math.Max(LogicalToDeviceUnits(220), Font.Height * 8)) + gap;
                widths[index] = width;
                total += width;
                if (index < selected) beforeSelection += width;
            }

            bool showOverflow = total > available;
            if (showOverflow) available = Math.Max(0, available - actionSize - gap);
            int first = 0;
            if (selected >= 0)
            {
                // Start with the earliest tab that leaves room for the active tab.
                int selectedWidth = Math.Min(widths[selected], available);
                while (beforeSelection + selectedWidth > available && first < selected)
                    beforeSelection -= widths[first++];
            }

            int end = first;
            int used = 0;
            for (; end < buttons.Count; end++)
            {
                int remaining = available - used;
                int width = end == selected ? Math.Min(widths[end], remaining) : widths[end];
                if (width > remaining || width <= gap) break;
                buttons[end].SetBounds(used, 0, width - gap, buttonHeight);
                used += width;
            }

            int tabStart = actionSize + gap * 2;
            tabList.SetBounds(tabStart, verticalGap, Math.Max(0, used - gap), buttonHeight);
            for (int index = 0; index < buttons.Count; index++)
                buttons[index].Visible = index >= first && index < end;

            int actionX = tabStart + used;
            int actionY = (ClientSize.Height - actionSize) / 2;
            home.SetBounds(gap, actionY, actionSize, actionSize);
            overflow.Visible = showOverflow;
            if (showOverflow)
            {
                overflow.SetBounds(actionX, actionY, actionSize, actionSize);
                actionX += actionSize + gap;
            }
            add.SetBounds(actionX, actionY, actionSize, actionSize);
            format.SetBounds(actionX + actionSize + gap, actionY, actionSize, actionSize);
        }
        finally
        {
            arranging = false;
        }
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        PerformLayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        PerformLayout();
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyPalette();
    }

    private void ShowOverflow()
    {
        while (menu.Items.Count > 0)
        {
            var old = menu.Items[0];
            menu.Items.RemoveAt(0);
            old.Dispose();
        }
        menu.Font = Font;
        menu.ForeColor = ForeColor;
        menu.Renderer = new StudioFeatureRenderer(dark);
        for (int index = 0; index < buttons.Count; index++)
        {
            var button = buttons[index];
            int target = index;
            var item = new ToolStripMenuItem(button.Text.Replace("&", "&&"))
            {
                AccessibleName = button.AccessibleName,
                AccessibleDescription = button.AccessibleDescription,
                ToolTipText = toolTip.GetToolTip(button),
                Checked = index == selected
            };
            item.Click += (_, _) => RequestTab(target, true);
            menu.Items.Add(item);
        }
        menu.Show(overflow, new Point(0, overflow.Height));
    }

    private void RequestTab(int index, bool focusTab)
    {
        TabRequested?.Invoke(index);
        if (focusTab && index == selected && index < buttons.Count)
            buttons[index].Focus();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            fade.Dispose();
            menu.Dispose();
            toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private int CloseSize(int height) => Math.Min(LogicalToDeviceUnits(26), Math.Max(0, height - 4));

    private void DragTarget(int target)
    {
        if (target == destination) return;
        int previous = destination;
        destination = target;
        if (previous >= 0 && previous < buttons.Count) buttons[previous].Invalidate();
        if (target >= 0) buttons[target].Invalidate();
    }

    private sealed class TabButton : StudioButton
    {
        private readonly ProjectTabStrip owner;
        private readonly int index;
        internal readonly ModernButton Close = CreateAction("closeProjectTab", '×', 0);
        private bool hot, pressed, dragging;
        private int shade;
        private Point origin;

        internal TabButton(ProjectTabStrip owner, int index)
        {
            this.owner = owner;
            this.index = index;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer, true);
            AccessibleRole = AccessibleRole.PageTab;
            TabIndex = index;
            FlatStyle = FlatStyle.Flat;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            Close.TabStop = false;
            Close.Click += (_, _) => owner.CloseRequested?.Invoke(index);
            Controls.Add(Close);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (owner == null || Close == null) return;
            int side = owner.CloseSize(Height);
            Close.SetBounds(Math.Max(0, Width - side - 4), (Height - side) / 2, side, side);
        }

        private Color Surface()
        {
            var a = BackColor;
            var b = FlatAppearance.MouseOverBackColor;
            int Mix(int from, int to) => from + (to - from) * shade / 5;
            return Color.FromArgb(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
        }

        internal void SyncClose()
        {
            Close.BackColor = Surface();
            Close.ForeColor = StudioTheme.HighContrast && hot ? SystemColors.HighlightText : ForeColor;
            Close.FlatAppearance.MouseOverBackColor = StudioTheme.HighContrast ? SystemColors.Highlight :
                owner.dark ? Color.FromArgb(110, 63, 76) : Color.FromArgb(249, 207, 208);
        }

        internal bool AnimateHover()
        {
            int target = hot ? 5 : 0;
            if (shade == target) return false;
            shade = StudioTheme.HighContrast || !SystemInformation.IsMenuAnimationEnabled
                ? target : shade + Math.Sign(target - shade);
            SyncClose();
            Invalidate();
            return shade != target;
        }

        protected override void OnClick(EventArgs e)
        {
            if (dragging) return;
            base.OnClick(e);
            owner.RequestTab(index, false);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed = e.Button == MouseButtons.Left;
            origin = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed || !Capture) return;
            if (!dragging && Math.Abs(e.X - origin.X) < SystemInformation.DragSize.Width / 2) return;
            dragging = true;
            var point = new Point(Left + e.X, e.Y);
            int target = -1;
            if (point.Y >= -Height && point.Y < 2 * Height)
            {
                foreach (var tab in owner.buttons)
                    if (tab.Visible && point.X >= tab.Left) target = tab.index;
                if (point.X < 0) target = owner.buttons.FindIndex(t => t.Visible);
            }
            owner.DragTarget(target == index ? -1 : target);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                int target = owner.destination;
                bool move = dragging && target >= 0;
                EndDrag();
                if (move) owner.MoveRequested?.Invoke(index, target);
            }
            else if (ClientRectangle.Contains(e.Location))
            {
                if (e.Button == MouseButtons.Middle) owner.CloseRequested?.Invoke(index);
                if (e.Button == MouseButtons.Right) owner.MenuRequested?.Invoke(index, PointToScreen(e.Location));
            }
        }

        private void EndDrag()
        {
            dragging = pressed = false;
            owner.DragTarget(-1);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && pressed && !IsDisposed) EndDrag();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int count = owner.buttons.Count;
            if (pressed && keyData == Keys.Escape)
            {
                EndDrag();
                Capture = false;
                return true;
            }
            if (keyData == Keys.Apps || keyData == (Keys.Shift | Keys.F10))
            {
                owner.MenuRequested?.Invoke(index, PointToScreen(new Point(0, Height)));
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.Left) || keyData == (Keys.Control | Keys.Shift | Keys.Right))
            {
                int targetIndex = index + ((keyData & Keys.KeyCode) == Keys.Left ? -1 : 1);
                owner.MoveRequested?.Invoke(index, targetIndex);
                return true;
            }
            if (count == 0 || keyData is not (Keys.Left or Keys.Right or Keys.Home or Keys.End))
                return base.ProcessCmdKey(ref msg, keyData);

            int target = keyData switch
            {
                Keys.Home => 0,
                Keys.End => count - 1,
                Keys.Left => (index + count - 1) % count,
                _ => (index + 1) % count
            };
            owner.RequestTab(target, true);
            return true;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hot = true;
            owner.fade.Start();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = false;
            owner.fade.Start();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool hover = Enabled && hot;
            Color back = Surface();
            Color ink = !Enabled ? SystemColors.GrayText :
                hover && StudioTheme.HighContrast ? SystemColors.HighlightText : ForeColor;
            var graphics = e.Graphics;
            graphics.Clear(back);
            if (Width < 4 || Height < 4) return;

            int line = Math.Max(2, LogicalToDeviceUnits(3));
            using var accent = new SolidBrush(StudioTheme.HighContrast ? ink :
                owner.dark ? Color.FromArgb(99, 178, 255) : StudioTheme.Accent);
            if (index == owner.selected) graphics.FillRectangle(accent, 0, Height - line, Width, line);
            if (owner.destination == index)
            {
                int from = owner.buttons.FindIndex(t => t.dragging);
                graphics.FillRectangle(accent, from < index ? Width - line : 0, 0, line, Height);
            }
            int inset = LogicalToDeviceUnits(8);
            if (Close.Left > inset)
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(inset, 0, Close.Left - inset, Height),
                    ink, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            PaintKeyboardFocus(graphics, ink);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new TabAccessibility(this);

        internal void NotifySelection(bool active)
        {
            if (active) AccessibilityNotifyClients(AccessibleEvents.Selection, -1);
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }

        private sealed class TabAccessibility : ControlAccessibleObject
        {
            private readonly TabButton button;

            internal TabAccessibility(TabButton button) : base(button) => this.button = button;

            public override AccessibleStates State => base.State | AccessibleStates.Selectable |
                (button.owner.selected == button.index ? AccessibleStates.Selected : AccessibleStates.None);

            public override string DefaultAction => Loc.T("Vybrať");

            public override void DoDefaultAction() => button.PerformClick();
        }
    }
}
