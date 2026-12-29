using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace EanEtikety;

internal sealed record FormatSheet(decimal Width, decimal Height, int Columns, int Rows,
    decimal MarginX, decimal MarginY, decimal GapX, decimal GapY)
{
    internal static int Fit(decimal page, decimal margin, decimal gap, decimal size) =>
        Math.Clamp((int)Math.Floor((page - 2 * margin + gap) / (size + gap)), 1, 100);
}

// Store dimensions, never a project, printer connection, calibration or print quantity.
internal sealed record LabelFormat(decimal Width, decimal Height, double Dpi = 300,
    LabelCutShape? Shape = null, decimal Inset = 0, decimal Radius = 0, FormatSheet Sheet = null)
{
    internal string Dimensions => $"{Width:0.##} × {Height:0.##} mm";
    internal LabelSettings Document(bool dark)
    {
        var label = new LabelSettings
        {
            Width = (double)Width, Height = (double)Height, Dpi = Dpi, DarkMode = dark,
            HideBarcode = true, PageWidth = (double)Width, PageHeight = (double)Height
        };
        double inset = (double)Inset;
        if (Shape.HasValue)
            label.CutContour = new LabelCutContour { Shape = Shape.Value, CornerRadius = (double)Radius, SafeInset = inset };
        else if (Inset > 0)
            label.Safety = new LabelSafetyZones { Left = inset, Top = inset, Right = inset, Bottom = inset };

        if (Sheet is { } page)
        {
            label.UsePaper = true;
            label.PaperPreset = page.Width == 210 && page.Height == 297 ? "A4" : "Custom";
            label.PageWidth = (double)page.Width;
            label.PageHeight = (double)page.Height;
            label.MarginX = label.MarginRight = (double)page.MarginX;
            label.MarginY = label.MarginBottom = (double)page.MarginY;
            label.GapX = (double)page.GapX;
            label.GapY = (double)page.GapY;
            label.Layout = new SheetLayout
            {
                Enabled = true, Columns = page.Columns, Rows = page.Rows, Count = 1, FirstSlot = 0,
                Left = label.MarginX, Right = label.MarginRight, Top = label.MarginY, Bottom = label.MarginBottom,
                HorizontalGap = label.GapX, VerticalGap = label.GapY
            };
        }
        return label;
    }

    internal LabelSettings Validate(bool dark)
    {
        var label = Document(dark);
        Engine.ValidateDraft(label);
        if (!MainForm.SupportsFormatDpi(Dpi) || Shape == LabelCutShape.Circle && Width != Height ||
            new[] { Width, Height, Inset, Radius, Sheet?.Width ?? 0, Sheet?.Height ?? 0,
                Sheet?.MarginX ?? 0, Sheet?.MarginY ?? 0, Sheet?.GapX ?? 0, Sheet?.GapY ?? 0 }
                .Any(n => n < 0 || decimal.Round(n, 2) != n))
            throw new InvalidDataException(Loc.T("Neplatný formát etikety."));
        if (Inset >= Math.Min(Width, Height) / 2)
            throw new InvalidDataException(Loc.T("Bezpečný odstup musí byť menší než polovica kratšej strany etikety."));
        if (Shape == LabelCutShape.RoundedRectangle ? Radius <= 0 || Radius > Math.Min(Width, Height) / 2 : Radius != 0)
            throw new InvalidDataException(Loc.T("Upravte polomer rohov podľa kratšej strany etikety."));
        OutputPlan.ValidateLayout(label);
        return label;
    }
}

internal sealed record FormatEntry(string Name, LabelFormat Format)
{
    public override string ToString() => string.IsNullOrEmpty(Name) ? Format.Dimensions : Name + " · " + Format.Dimensions;
}

internal sealed class LabelFormatLibrary
{
    internal static readonly FormatEntry[] Standard =
    {
        new("", new(40, 30)), new("", new(50, 30)), new("", new(60, 45)),
        new("", new(100, 50)), new("", new(100, 150)),
        new("A4 · 3 × 5", new(60, 45, Sheet: new(210, 297, 3, 5, 10, 10, 2, 2))),
        new("A4 · 2 × 4", new(99, 67, Sheet: new(210, 297, 2, 4, 5, 10, 2, 2)))
    };

    public List<FormatEntry> Custom { get; init; } = new();
    public List<FormatEntry> Favorites { get; init; } = new();
    public List<FormatEntry> Recent { get; init; } = new();

    internal void Remember(FormatEntry entry)
    {
        Recent.RemoveAll(item => item.Format == entry.Format);
        Recent.Insert(0, entry);
        if (Recent.Count > 8) Recent.RemoveRange(8, Recent.Count - 8);
    }

    internal void SaveCustom(FormatEntry entry)
    {
        if (Custom.Any(item => string.Equals(item.Name, entry.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException(Loc.T("Tento názov už existuje. Vyberte iný názov."));
        Custom.Insert(0, entry);
        // Keep the new name if an unnamed combination was already starred.
        int index = Favorites.FindIndex(f => f.Format == entry.Format && f.Name.Length == 0);
        if (index >= 0) Favorites[index] = entry;
    }

    internal void Remove(FormatEntry entry)
    {
        Custom.Remove(entry);
        Favorites.Remove(entry);
        Recent.Remove(entry);
    }

    internal void SetFavorite(FormatEntry entry, bool favorite)
    {
        Favorites.RemoveAll(item => item.Format == entry.Format);
        if (favorite) Favorites.Insert(0, entry);
    }

    internal static LabelFormatLibrary Load(string directory, Action<LabelFormatLibrary> update = null)
    {
        using var lease = WorkspaceBackup.LockDirectory(directory);
        string path = Path.Combine(directory, "label-formats.json");
        var data = File.Exists(path) ? JsonSerializer.Deserialize<LabelFormatLibrary>(File.ReadAllText(path)) : new();
        if (data?.Custom == null || data.Favorites == null || data.Recent == null)
            throw new InvalidDataException(Loc.T("Neplatný formát etikety."));
        update?.Invoke(data);
        if (data.Custom.Count > 200 || data.Favorites.Count > 200 || data.Recent.Count > 8)
            throw new InvalidDataException(Loc.T("Knižnica rozmerov je plná."));
        foreach (var item in data.Custom.Concat(data.Favorites).Concat(data.Recent))
        {
            if (item?.Format == null || item.Name == null || item.Name.Length > 512)
                throw new InvalidDataException(Loc.T("Neplatný formát etikety."));
            item.Format.Validate(false);
        }
        if (update != null)
            AtomicOutput.Save(path, file => File.WriteAllText(file, JsonSerializer.Serialize(data)));
        return data;
    }

    internal static IEnumerable<FormatEntry> Media(string directory)
    {
        foreach (var p in new PrinterProfileStore(Path.Combine(directory, "printers.xml")).Profiles)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Printer)) continue;
            decimal w = Math.Round((p.Landscape ? p.Height : p.Width) * .254m, 2);
            decimal h = Math.Round((p.Landscape ? p.Width : p.Height) * .254m, 2);
            if (w is < 10 or > 500 || h is < 10 or > 500) continue;
            double dpi = p.ZebraZpl && MainForm.SupportsFormatDpi(p.ZplDpi) ? p.ZplDpi : 300;
            yield return new(p.DisplayName + " · " + p.Printer, new(w, h, dpi));
        }
    }
}
