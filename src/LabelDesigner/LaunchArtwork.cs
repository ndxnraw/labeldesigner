using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EanEtikety;

// Shared identity for the first paint and the welcome page. All geometry is
// vector artwork in logical units. There are no files or web requests to wait for.
internal static class LaunchArtwork
{
    internal static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void Draw(Graphics g, Rectangle area, bool splash)
    {
        if (area.Width < 2 || area.Height < 2) return;
        bool contrast = StudioTheme.HighContrast;
        var state = g.Save();
        g.TranslateTransform(area.X, area.Y);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int w = area.Width, h = area.Height;
        var bounds = new Rectangle(0, 0, w, h);
        using var shape = splash ? null : Rounded(bounds, h * .085f);
        using var background = new LinearGradientBrush(bounds,
            Color.FromArgb(11, 24, 58), Color.FromArgb(25, 95, 235), 12f);
        Brush fill = contrast ? SystemBrushes.Window : background;
        if (splash) g.FillRectangle(fill, bounds);
        else { g.FillPath(fill, shape); g.SetClip(shape); }

        if (!contrast)
        {
            // Registration grid and two sweeps of backing paper.
            using var stripe = new LinearGradientBrush(bounds,
                Color.FromArgb(0, 52, 94, 255), Color.FromArgb(160, 37, 220, 247), 25f);
            g.FillPolygon(stripe, new PointF[] { new(w * .47f,h), new(w, -h * .16f), new(w,h) });
            using var pale = new Pen(Color.FromArgb(55, 162, 233, 255), Math.Max(1f, w / 980f));
            g.DrawLine(pale, w * .40f, h, w, -h * .21f);
            g.DrawLine(pale, w * .69f, h * 1.15f, w, h * .41f);
            using var dots = new SolidBrush(Color.FromArgb(85, 204, 245, 255));
            float step = Math.Max(8, w / 55f);
            for (float x = w * .53f; x < w; x += step)
                for (float y = step * .5f; y < h; y += step)
                    g.FillEllipse(dots, x, y, step * .10f, step * .10f);

            var paper = g.Save();
            g.TranslateTransform(w * .766f, h * .49f);
            float scale = Math.Min(w / 730f, h / 218f);
            g.ScaleTransform(scale, scale);
            g.RotateTransform(-13f);
            DrawLabel(g);
            g.Restore(paper);
        }

        // A single wordmark remains legible even in the short layout.
        float size = Math.Min(w / 16.8f, h * .31f);
        float left = w * .064f;
        using var logo = BrandLogo.Image(Math.Max(1, (int)size));
        g.DrawImage(logo, left, h * .5f - size * 1.26f, size, size);
        using var title = new Font(UiFonts.Default.FontFamily, size, FontStyle.Bold, GraphicsUnit.Pixel);
        using var edition = new Font(title.FontFamily, size * .34f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var sub = new SolidBrush(contrast ? SystemColors.WindowText : Color.FromArgb(185, 222, 255));
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.DrawString("Pre-release", edition, sub, left + size * 1.19f, h * .5f - size * .99f, StringFormat.GenericTypographic);
        g.DrawString("LabelDesigner", title, contrast ? SystemBrushes.WindowText : Brushes.White,
            left - size * .05f, h * .5f - size * .13f, StringFormat.GenericTypographic);
        g.Restore(state);
    }

    static void DrawLabel(Graphics g)
    {
        // Offset sheets beneath a peeled die-cut label.
        using var label = Rounded(new RectangleF(-110, -68, 220, 120), 12);
        var state = g.Save();
        g.TranslateTransform(19, 34);
        using var shadow = new SolidBrush(Color.FromArgb(48, 5, 23, 80));
        g.FillPath(shadow, label);
        g.TranslateTransform(-4, -7);
        using var blue = new LinearGradientBrush(label.GetBounds(), Color.RoyalBlue, Color.Navy, 54f);
        g.FillPath(blue, label);
        g.TranslateTransform(-8, -13);
        using var cyan = new LinearGradientBrush(label.GetBounds(), Color.Aquamarine, Color.DeepSkyBlue, 60f);
        g.FillPath(cyan, label);
        g.Restore(state);
        using var white = new LinearGradientBrush(label.GetBounds(), Color.White, Color.FromArgb(218, 234, 255), 75f);
        g.FillPath(white, label);
        g.DrawPath(Pens.White, label);

        using var ink = new SolidBrush(Color.FromArgb(22, 46, 99));
        using var small = new SolidBrush(Color.FromArgb(133, 166, 209));
        using var heading = Rounded(new RectangleF(-88, -45, 98, 9), 4);
        g.FillPath(ink, heading);
        using var line = Rounded(new RectangleF(-88, -27, 62, 5), 2);
        g.FillPath(small, line);
        float x = -88;
        foreach (char bar in "113121412112311224111231112314121113")
        {
            float width = (bar - '0') * 1.45f;
            g.FillRectangle(ink, x, 3, width, 30);
            x += width + 1.9f;
        }
        using var badge = new LinearGradientBrush(new RectangleF(44, -50, 48, 48), Color.DeepSkyBlue, Color.RoyalBlue, 60f);
        g.FillEllipse(badge, 44, -50, 48, 48);
        using var check = new Pen(Color.White, 4.5f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(check, new PointF[] { new(57, -26), new(65, -18), new(79, -33) });
    }
}

internal sealed class LaunchSplash : Form
{
    internal LaunchSplash()
    {
        Text = "ND LabelDesigner — Pre-release";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(11, 24, 58);
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        int width = Math.Min(LogicalToDeviceUnits(620), Math.Min(work.Width, work.Height * 2));
        ClientSize = new Size(width, width * 9 / 20);
    }

    protected override void OnPaint(PaintEventArgs e) => LaunchArtwork.Draw(e.Graphics, ClientRectangle, true);
}
