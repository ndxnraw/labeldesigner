using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EanEtikety;

public partial class MainForm
{
    WelcomePage welcome;

    // Use the scaled OUTER bounds. The working area already excludes the
    // taskbar, including when it sits to the left or on a secondary display.
    internal static Rectangle FitWindow(Rectangle bounds, Rectangle work, bool center)
    {
        int width = Math.Min(bounds.Width, work.Width), height = Math.Min(bounds.Height, work.Height);
        int x = center ? work.Left + (work.Width - width) / 2 : Math.Clamp(bounds.X, work.Left, work.Right - width);
        int y = center ? work.Top + (work.Height - height) / 2 : Math.Clamp(bounds.Y, work.Top, work.Bottom - height);
        return new Rectangle(x, y, width, height);
    }

    void FitEditorWindow(bool starting)
    {
        if (IsDisposed || Disposing) return;
        var work = Screen.FromControl(this).WorkingArea;
        var minimum = LogicalToDeviceUnits(new Size(1024, 640));
        MinimumSize = new Size(Math.Min(minimum.Width, work.Width), Math.Min(minimum.Height, work.Height));
        if (WindowState != FormWindowState.Normal || starting && StartPosition == FormStartPosition.Manual) return;
        Bounds = FitWindow(Bounds, work, starting);
    }

    internal void ShowWelcome()
    {
        // Both startup and closing the last tab lead to an empty workspace.
        if (welcome != null || openProjects.Count != 1 || !CanSwitchProjects() || !CanDiscard()) return;
        if (Visible) SaveStudioLayout();
        welcome = new WelcomePage(dark, workspace?.Options.Recent, ShowNewLabelFormat, Open,
            ShowLibrary, OpenWelcomeRecent);
        studio.Visible = false;
        openProjects.Remove(activeProject);
        ReleaseRecovery(activeProject, true);
        ResetClosedProject();
        Controls.Add(welcome);
        welcome.BringToFront();
        UpdateWindowTitle();
        if (Visible) welcome.FocusStart();
    }

    void ResetClosedProject()
    {
        timer.Stop();
        activeProject = null;
        settingsPath = savedDocument = activeScenarioId = activeLayoutVariantId = null;
        history = null;
        dirty = false;
        newProjectNumber = 0;
    }

    void OpenWelcomeRecent(string path)
    {
        try { OpenImportedFile(path); }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // Keep the entry. A removable drive or shared folder may return later.
            UiMessageBox.Show(this, Loc.T("Súbor sa nenašiel") + ": " + path, Loc.T("Nedávne projekty"));
        }
        catch (Exception error) { Error(error); }
    }

    // Only a successful open (including recovery) replaces the start page.
    void FinishWelcome()
    {
        if (welcome == null) return;
        var page = welcome;
        welcome = null;
        page.Dispose();
        studio.Visible = true;
        LayoutStudioPanels();
        UpdateToolbarLayout();
        UpdateWindowTitle();
        preview.Focus();
    }
}
