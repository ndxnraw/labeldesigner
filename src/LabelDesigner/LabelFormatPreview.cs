using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety;

// Draw only geometry. A large sheet must not allocate a bitmap at printer resolution.
internal sealed class LabelFormatPreview : Panel
{
    readonly bool dark;
    LabelFormat format;
    bool valid;

    internal LabelFormatPreview(bool dark)
    {
        this.dark = dark;
        Name = "formatPreview";
        DoubleBuffered = ResizeRedraw = true;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = Loc.T("Náhľad");
    }

    internal void UpdateFormat(LabelFormat value, bool ok, string description)
    {
        format = value;
        valid = ok;
        AccessibleDescription = description;
        Invalidate();
    }

    static GraphicsPath Outline(LabelSettings label, double inset)
    {
        var path = new GraphicsPath();
        if (inset * 2 >= Math.Min(label.Width, label.Height)) return path;
        if (label.CutContour is { } cut)
        {
            var points = cut.Outline(label, inset > 0);
            if (points.Length >= 3) path.AddPolygon(points);
        }
        else path.AddRectangle(new RectangleF((float)inset, (float)inset,
            (float)(label.Width - 2 * inset), (float)(label.Height - 2 * inset)));
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(StudioTheme.Bg(dark));
        if (format == null || Width < 40 || Height < 40) return;
        var label = format.Document(dark);
        var sheet = label.Layout;
        int rows = sheet.Enabled ? sheet.Rows : 1, columns = sheet.Enabled ? sheet.Columns : 1;
        bool measure = Width > 220 && Height > 220 && Font.Height < 30;
        int pad = measure ? Font.Height + 20 : 14;
        float scale = (float)Math.Min((Width - 2 * pad) / label.PageWidth, (Height - 2 * pad) / label.PageHeight);
        float x = (Width - (float)label.PageWidth * scale) / 2;
        float y = (Height - (float)label.PageHeight * scale) / 2;
        var page = new RectangleF(x, y, (float)label.PageWidth * scale, (float)label.PageHeight * scale);
        bool contrast = StudioTheme.HighContrast;
        using var paper = new SolidBrush(contrast ? SystemColors.Window : Color.White);
        using var cell = new SolidBrush(contrast ? SystemColors.Window : Color.FromArgb(229, 241, 255));
        using var edge = new Pen(contrast ? SystemColors.WindowText : Color.SteelBlue, 1.25f / scale);
        using var error = new Pen(contrast ? SystemColors.WindowText : Color.Firebrick, 2 / scale);
        using var safe = new Pen(contrast ? SystemColors.WindowText : Color.Teal, 1 / scale) { DashStyle = DashStyle.Dash };
        using var outline = Outline(label, 0);
        using var inset = format.Inset > 0 ? Outline(label, (double)format.Inset) : null;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!contrast)
        {
            using var dot = new SolidBrush(Color.FromArgb(70, StudioTheme.Edge(dark)));
            int spacing = Math.Max(14, LogicalToDeviceUnits(16));
            for (int dy = spacing / 2; dy < Height; dy += spacing)
                for (int dx = spacing / 2; dx < Width; dx += spacing)
                    g.FillRectangle(dot, dx, dy, 1.5f, 1.5f);
        }
        if (measure) DrawMeasurements(g, page, label);
        if (sheet.Enabled)
        {
            g.FillRectangle(paper, page);
            g.SetClip(page, CombineMode.Intersect);
        }
        // Stop at the page edge, including the first partially visible row and column.
        for (int row = 0; row < rows; row++)
        {
            double top = sheet.Enabled ? sheet.Top + row * (label.Height + sheet.VerticalGap) : 0;
            if (top >= label.PageHeight) break;
            for (int column = 0; column < columns; column++)
            {
                double left = sheet.Enabled ? sheet.Left + column * (label.Width + sheet.HorizontalGap) : 0;
                if (left >= label.PageWidth) break;
                bool overflow = sheet.Enabled && (left + label.Width + sheet.Right > label.PageWidth + .001 ||
                    top + label.Height + sheet.Bottom > label.PageHeight + .001);
                g.ResetTransform();
                g.TranslateTransform(x + (float)left * scale, y + (float)top * scale);
                g.ScaleTransform(scale, scale);
                g.FillPath(sheet.Enabled ? cell : paper, outline);
                g.DrawPath(overflow || !sheet.Enabled && !valid ? error : edge, outline);
                if (inset is { PointCount: > 0 }) g.DrawPath(safe, inset);
            }
        }
        g.ResetTransform();
        if (!sheet.Enabled) return;
        g.ResetClip();
        using var border = new Pen(valid ? StudioTheme.Edge(dark) : error.Color, valid ? 1 : 3);
        g.DrawRectangle(border, page);
    }

    void DrawMeasurements(Graphics g, RectangleF page, LabelSettings label)
    {
        using var pen = new Pen(StudioTheme.Edge(dark));
        using var ink = new SolidBrush(ForeColor);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };
        void Dimension(float length, double mm)
        {
            g.DrawLine(pen, 0, 0, length, 0);
            g.DrawLine(pen, 0, -4, 0, 4);
            g.DrawLine(pen, length, -4, length, 4);
            g.DrawString($"{mm:0.##} mm", Font, ink, length / 2, -2, format);
        }
        var state = g.Save();
        g.TranslateTransform(page.Left, page.Top - 10);
        Dimension(page.Width, label.PageWidth);
        g.ResetTransform();
        g.TranslateTransform(page.Left - 10, page.Bottom);
        g.RotateTransform(-90);
        Dimension(page.Height, label.PageHeight);
        g.Restore(state);
    }
}
