using System;
using System.Collections.Generic;
using System.IO;

namespace EanEtikety;

// One entry per Windows queue. The dimensions guard the calibration only.
// They are never used to set the paper or to select a media profile.
public sealed class PrintDevicePreference
{
    public string Printer;
    public bool Zpl;
    public double Dpi = 300;
    public decimal? Darkness;
    public int Width, Height;
    public bool Landscape;
    public double X, Y, ScaleX = 1, ScaleY = 1;

    internal ZebraSettings Transport() => new() { Enabled = Zpl, Dpi = Dpi, Darkness = Zpl ? Darkness : null };

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Printer) || Width <= 0 || Height <= 0) throw new InvalidDataException();
        new ZebraSettings { Enabled = true, Dpi = Dpi, Darkness = Darkness }.Validate();
        new PrintCalibration { X = X, Y = Y, ScaleX = ScaleX, ScaleY = ScaleY }.Validate();
    }

    internal bool Matches(string printer) => string.Equals(printer, Printer, StringComparison.OrdinalIgnoreCase);
    internal bool Fits(int width, int height, bool landscape) =>
        Width == width && Height == height && Landscape == landscape;

    internal static List<PrintDevicePreference> Read(string path)
    {
        if (!File.Exists(path)) return [];
        var items = ProjectXml.Decode<List<PrintDevicePreference>>(File.ReadAllText(path));
        foreach (var item in items) item.Validate();
        return items;
    }

    // Existing station jobs use the same print settings snapshot as archived jobs.
    // Leave the final paper selection to the prepared label or sheet.
    internal PrinterProfile ForStation() => new()
    {
        Printer = Printer, Name = Loc.T("Rozmery dokumentu"), Device = this,
        ZebraZpl = Zpl, ZplDpi = Dpi, Darkness = Zpl ? Darkness : null
    };
}

public partial class PrintPanel
{
    string preferenceFile;
    List<PrintDevicePreference> devices = [];
    bool RememberDevice => preferenceFile != null && !calibrationTargetMode && !actualSizeSheet &&
        !replaying && !routedMedia && !stationMediaLocked;

    List<PrintDevicePreference> ReadPreferences() => PrintDevicePreference.Read(preferenceFile);

    internal void LoadPrinterPreferences(string file)
    {
        preferenceFile = Path.GetFullPath(file);
        try { devices = ReadPreferences(); }
        catch (Exception ex) { preferenceFile = null; DiagnosticLog.Write("print-preferences", ex); }
    }

    void MatchDeviceCalibration()
    {
        if (!RememberDevice || selectedPrinter == null || selectedPage == null) return;
        var paper = selectedPage.PaperSize;
        var device = devices.FindLast(d => d.Matches(selectedPrinter.PrinterName));
        if (device == null || !device.Fits(paper.Width, paper.Height, selectedPage.Landscape)) device = null;
        bool wasUpdating = updating;
        updating = true;
        try
        {
            offsetX.Value = (decimal)(device?.X ?? 0);
            offsetY.Value = (decimal)(device?.Y ?? 0);
            scaleX.Value = (decimal)((device?.ScaleX ?? 1) * 100);
            scaleY.Value = (decimal)((device?.ScaleY ?? 1) * 100);
        }
        finally { updating = wasUpdating; }
    }

    void SaveDevicePreference(PrinterProfile current, bool calibration = false)
    {
        if (!RememberDevice) return;
        var previous = devices.FindLast(d => d.Matches(current.Printer));
        var entry = new PrintDevicePreference
        {
            Printer = current.Printer, Zpl = current.ZebraZpl, Dpi = current.ZplDpi,
            Darkness = zebraDarknessOverride.Checked ? zebraDarkness.Value : null,
            Width = current.Width, Height = current.Height, Landscape = current.Landscape,
            X = current.X, Y = current.Y, ScaleX = current.ScaleX, ScaleY = current.ScaleY
        };
        // Viewing a different size must not erase a measured correction.
        if (!calibration && previous != null && !previous.Fits(entry.Width, entry.Height, entry.Landscape) &&
            entry.X == 0 && entry.Y == 0 && entry.ScaleX == 1 && entry.ScaleY == 1)
        {
            entry.Width = previous.Width; entry.Height = previous.Height; entry.Landscape = previous.Landscape;
            entry.X = previous.X; entry.Y = previous.Y; entry.ScaleX = previous.ScaleX; entry.ScaleY = previous.ScaleY;
        }
        entry.Validate();
        if (!calibration && previous != null && previous == devices[^1] &&
            previous.Zpl == entry.Zpl && previous.Dpi == entry.Dpi && previous.Darkness == entry.Darkness &&
            previous.Fits(entry.Width, entry.Height, entry.Landscape) && previous.X == entry.X &&
            previous.Y == entry.Y && previous.ScaleX == entry.ScaleX && previous.ScaleY == entry.ScaleY) return;
        using (WorkspaceBackup.LockDirectory(Path.GetDirectoryName(preferenceFile)))
        {
            var next = ReadPreferences();
            next.RemoveAll(d => d.Matches(entry.Printer));
            next.Add(entry);
            ProjectXml.Save(preferenceFile, next);
            devices = next;
        }
    }

    void RememberPreview()
    {
        if (!RememberDevice || selectedPrinter == null || selectedPage == null) return;
        try { SaveDevicePreference(CurrentMediaProfile()); }
        catch (Exception ex)
        {
            preferenceFile = null;
            DiagnosticLog.Write("print-preferences", ex);
            info.Text = Loc.T("Nastavenia tlačiarne sa nepodarilo uložiť.");
        }
    }
}
