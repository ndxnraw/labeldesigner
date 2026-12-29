using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety;

internal sealed record ProjectTabCaption(string Title, string Detail, bool Dirty);

internal sealed class ProjectTabStrip : Panel
{
    internal const int LogicalHeight = 38;
    private const string OpenProjects = "Otvorené projekty";
    private const string DirtyProject = "Neuložené zmeny";

    private readonly Panel tabList = new() { AccessibleRole = AccessibleRole.PageTabList, TabIndex = 0 };
    private readonly List<TabButton> buttons = new();
    private readonly ModernButton overflow = CreateAction("projectTabOverflow", '…', 1);
    private readonly ModernButton add = CreateAction("newProjectTab", '+', 2);
    private readonly ModernButton format = CreateAction("newLabelFormat", '⌄', 3);
    private readonly ModernButton close = CreateAction("closeProjectTab", '×', 4);
    private readonly UiContextMenuStrip menu = new() { ShowItemToolTips = true };
    private readonly UiToolTip toolTip = new() { AutoPopDelay = 10000 };
    private int selected = -1;
    private bool dark;
    private bool arranging;

    internal event Action<int> TabRequested;
    internal event Action AddRequested;
    internal event Action FormatRequested;
    internal event Action CloseRequested;

    internal ProjectTabStrip()
    {
        Name = "projectTabs";
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Controls.AddRange(new Control[] { tabList, overflow, add, format, close });
        overflow.Click += (_, _) => ShowOverflow();
        add.Click += (_, _) => AddRequested?.Invoke();
        format.Click += (_, _) => FormatRequested?.Invoke();
        close.Click += (_, _) => CloseRequested?.Invoke();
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
            }

            tabList.AccessibleName = Loc.T(OpenProjects);
            NameAction(overflow, OpenProjects);
            NameAction(add, "Nový projekt");
            NameAction(format, MainForm.NewFormatTitle);
            NameAction(close, "Zatvoriť aktívny projekt");
            close.Enabled = this.selected >= 0;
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
            base.OnPaint(e);
            if (Width < 12 || Height < 12) return;
            bool hot = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color ink = !Enabled ? SystemColors.GrayText : StudioTheme.HighContrast
                ? (hot ? SystemColors.HighlightText : SystemColors.ControlText) : ForeColor;
            int x = Width / 2, y = Height / 2, radius = LogicalToDeviceUnits(5);
            using var pen = new Pen(ink, Math.Max(1, DeviceDpi / 96f * 1.5f));
            if (mark == '+')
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
        StyleButton(close, false);
        for (int index = 0; index < buttons.Count; index++)
            StyleButton(buttons[index], index == selected);
    }

    private void StyleButton(Button button, bool active)
    {
        bool highContrast = StudioTheme.HighContrast;
        button.BackColor = active
            ? highContrast ? SystemColors.Highlight : dark ? Color.FromArgb(25, 80, 131) : Color.FromArgb(214, 228, 255)
            : StudioTheme.Panel(dark);
        button.ForeColor = active && highContrast ? SystemColors.HighlightText : ForeColor;
        button.FlatAppearance.BorderColor = active && !highContrast ? StudioTheme.Accent : StudioTheme.Edge(dark);
        button.FlatAppearance.MouseOverBackColor = highContrast
            ? SystemColors.Highlight
            : dark ? ControlPaint.Light(button.BackColor, .18f) : ControlPaint.Dark(button.BackColor, .08f);
        button.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (arranging || tabList == null || Disposing) return;

        arranging = true;
        try
        {
            int gap = LogicalToDeviceUnits(4);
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
                int width = Math.Clamp(text + LogicalToDeviceUnits(18),
                    LogicalToDeviceUnits(76), Math.Max(LogicalToDeviceUnits(220), Font.Height * 8)) + gap;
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

            tabList.SetBounds(gap, verticalGap, Math.Max(0, used - gap), buttonHeight);
            for (int index = 0; index < buttons.Count; index++)
                buttons[index].Visible = index >= first && index < end;

            int actionX = gap + used;
            int actionY = (ClientSize.Height - actionSize) / 2;
            overflow.Visible = showOverflow;
            if (showOverflow)
            {
                overflow.SetBounds(actionX, actionY, actionSize, actionSize);
                actionX += actionSize + gap;
            }
            add.SetBounds(actionX, actionY, actionSize, actionSize);
            format.SetBounds(actionX + actionSize + gap, actionY, actionSize, actionSize);
            close.SetBounds(actionX + 2 * (actionSize + gap), actionY, actionSize, actionSize);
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
            menu.Dispose();
            toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class TabButton : Button
    {
        private readonly ProjectTabStrip owner;
        private readonly int index;
        private bool hot;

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
            Click += (_, _) => owner.RequestTab(index, false);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int count = owner.buttons.Count;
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
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = false;
            Invalidate();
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
            Color back = hover ? FlatAppearance.MouseOverBackColor : BackColor;
            Color ink = !Enabled ? SystemColors.GrayText :
                hover && StudioTheme.HighContrast ? SystemColors.HighlightText : ForeColor;
            var graphics = e.Graphics;
            graphics.Clear(back);
            if (Width < 4 || Height < 4) return;

            using var border = new Pen(FlatAppearance.BorderColor);
            graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            int inset = LogicalToDeviceUnits(8);
            if (Width > inset * 2)
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(inset, 0, Width - inset * 2, Height),
                    ink, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && Width > 8 && Height > 8)
                ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(ClientRectangle, -4, -4), ink, back);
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
