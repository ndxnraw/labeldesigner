using System;
using System.Drawing;
using System.Windows.Forms;

namespace EanEtikety;

internal sealed class PrinterPicker : ModernComboBox
{
    internal PrinterPicker()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        ItemHeight = Font.Height + LogicalToDeviceUnits(10);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ItemHeight = Font.Height + LogicalToDeviceUnits(10);
    }

    internal static bool LooksLikeZebra(string name) =>
        name.Contains("Zebra", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ZDesigner", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ZPL", StringComparison.OrdinalIgnoreCase);

    internal static HeaderIcon IconFor(string name)
    {
        if (name.Contains("PDF", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("XPS", StringComparison.OrdinalIgnoreCase)) return HeaderIcon.Export;
        return LooksLikeZebra(name) ? HeaderIcon.Label : HeaderIcon.Print;
    }

    protected override void OnDropDown(EventArgs e)
    {
        base.OnDropDown(e);
        DropDownWidth = Math.Min(Screen.FromControl(this).WorkingArea.Width,
            DropDownWidth + ItemHeight);
    }

    void PaintQueue(Graphics g, Rectangle area, string name, Color color)
    {
        int pad = LogicalToDeviceUnits(7);
        int size = Math.Min(Font.Height, area.Height - 4);
        if (size <= 0 || area.Width <= 3 * pad + size) return;
        WelcomePage.DrawIcon(g, IconFor(name), color,
            new Rectangle(area.X + pad, area.Y + (area.Height - size) / 2, size, size));
        area.X += 2 * pad + size;
        area.Width -= 3 * pad + size;
        TextRenderer.DrawText(g, name, Font, area, color, TextFormatFlags.NoPrefix |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index >= 0 && e.Index < Items.Count)
            PaintQueue(e.Graphics, e.Bounds, GetItemText(Items[e.Index]), e.ForeColor);
        e.DrawFocusRectangle();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color ink = !Enabled ? SystemColors.GrayText : StudioTheme.HighContrast ? SystemColors.WindowText : ForeColor;
        var g = e.Graphics;
        g.Clear(StudioTheme.HighContrast ? SystemColors.Window : BackColor);
        if (Width < 32 || Height < 8) return;
        using var edge = new Pen(Focused ? SystemColors.Highlight :
            StudioTheme.HighContrast ? ink : Color.FromArgb(85,107,128));
        g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        PaintQueue(g, new Rectangle(1, 0, Width - LogicalToDeviceUnits(24), Height), Text, ink);
        using var arrow = new Pen(ink, 1.6f);
        int x = Width - LogicalToDeviceUnits(14), y = Height / 2;
        g.DrawLines(arrow, new Point[] { new(x - 5, y - 2), new(x, y + 3), new(x + 5, y - 2) });
    }
}
