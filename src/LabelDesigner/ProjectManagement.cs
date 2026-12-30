using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety;

public partial class MainForm
{
    readonly UiContextMenuStrip tabMenu = new();
    readonly Timer saveNotice = new() { Interval = 2400 };
    string previousStatus, confirmation;

    string TabPath(OpenProjectTab tab) => tab == activeProject ? settingsPath : tab.Path;
    bool HasEdits(OpenProjectTab tab) => tab == activeProject ? dirty : tab.Dirty;
    string TabTitle(OpenProjectTab tab) => DocumentCaption(TabPath(tab), tab.Title);

    void MoveProject(int from, int to)
    {
        if (!CanSwitchProjects() || from == to || from < 0 || from >= openProjects.Count ||
            to < 0 || to >= openProjects.Count) return;
        var moved = openProjects[from];
        openProjects.RemoveAt(from);
        openProjects.Insert(to, moved);
        RefreshProjectTabs();
    }

    void DuplicateProject(OpenProjectTab source)
    {
        if (!CanSwitchProjects()) return;
        if (source == activeProject) CaptureActiveProject();
        string stem = ProjectFileStem(TabTitle(source), TabPath(source)) + " – " + Loc.T("Kópia");
        string title = stem;
        for (int n = 2; openProjects.Any(t => t.Title == title); n++) title = stem + " " + n;
        if (OpenProjectDocument(ProjectXml.Clone(source.Document), null, title, true,
            useStarter: false, copyOf: source)) preview.Focus();
    }

    void ShowProjectTabMenu(int index, System.Drawing.Point screenPoint)
    {
        var tab = openProjects[index];
        string path = TabPath(tab) ?? tab.SourcePath;
        PrepareFeatureMenu(tabMenu);
        tabMenu.Font = Font;
        void Item(string id, string label, HeaderIcon icon, Action command, bool enabled = true)
        {
            var item = FeatureItem(label, icon, () => {
                if (openProjects.Contains(tab) && CanSwitchProjects()) command();
            });
            item.Name = id;
            item.Enabled = enabled;
            tabMenu.Items.Add(item);
        }

        Item("save", "Uložiť", HeaderIcon.Save, () => SaveTabs([tab]));
        Item("save-as", "Uložiť ako", HeaderIcon.SaveAs, () => SaveTabs([tab], true));
        Item("duplicate", "Duplikovať etiketu", HeaderIcon.Duplicate, () => DuplicateProject(tab));
        tabMenu.Items.Add(new ToolStripSeparator());
        Item("location", "Otvoriť umiestnenie súboru", HeaderIcon.Open, () => {
            var folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
            using var explorer = Process.Start(new ProcessStartInfo {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                UseShellExecute = false, ArgumentList = { folder }
            });
        }, path != null);
        Item("copy-path", "Kopírovať cestu", HeaderIcon.Duplicate, () => Clipboard.SetText(path), path != null);
        tabMenu.Items.Add(new ToolStripSeparator());
        Item("close", "Zatvoriť", HeaderIcon.Delete, () => CloseTabs([tab]));
        Item("close-others", "Zatvoriť ostatné karty", HeaderIcon.Layers,
            () => CloseTabs(openProjects.Where(t => t != tab).ToArray()), openProjects.Count > 1);
        Item("close-all", "Zatvoriť všetky karty", HeaderIcon.Panels, CloseAllTabs);
        tabMenu.Show(screenPoint);
    }

    void CommitTabEdits()
    {
        CommitInspectorIfFocused();
        CommitProjectNumber();
        grid.EndEdit();
    }

    void SaveAllProjects() => RunProjectAction(() => {
        if (!CanSwitchProjects()) return;
        CommitTabEdits();
        SaveTabs(openProjects.Where(HasEdits).ToArray());
    });

    // Resolve every destination first. Cancelling a Save As must not discard
    // other drafts or write a partial set of files.
    bool SaveTabs(OpenProjectTab[] tabs, bool saveAs = false)
    {
        var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var plan = new List<(OpenProjectTab Tab, string Path)>();
        foreach (var tab in tabs)
        {
            string path = TabPath(tab);
            if (path == null || saveAs)
            {
                path = ChooseProjectSavePath(this, ProjectFileStem(TabTitle(tab), path));
                if (path == null) return false;
            }
            path = Path.GetFullPath(path);
            CheckProjectSavePath(path, tab);
            if (!destinations.Add(path)) throw new IOException(Loc.T("Tento súbor je otvorený v inej karte."));
            plan.Add((tab, path));
        }
        try
        {
            foreach (var (tab, path) in plan)
            {
                if (tab == activeProject)
                {
                    SaveDocument(path);
                    continue;
                }
                Engine.Save(path, tab.Document);
                tab.Path = path;
                tab.Saved = ProjectXml.Encode(tab.Document);
                tab.Dirty = false;
                ReleaseRecovery(tab, true);
                workspace?.Remember(path);
            }
            if (tabs.Length > 1) ShowSaved(Loc.T("Uložené etikety") + " · " + tabs.Length);
            else if (tabs.Length == 1 && tabs[0] != activeProject)
                ShowSaved(Loc.T("Uložené") + " · " + TabTitle(tabs[0]));
            return true;
        }
        finally { RefreshProjectTabs(); }
    }

    void ShowSaved(string message)
    {
        if (status.Text != confirmation) previousStatus = status.Text;
        status.Text = confirmation = message;
        saveNotice.Stop();
        saveNotice.Tick -= RestoreStatus;
        saveNotice.Tick += RestoreStatus;
        saveNotice.Start();
    }

    void RestoreStatus(object sender, EventArgs e)
    {
        saveNotice.Stop();
        if (status.Text == confirmation) status.Text = previousStatus;
        confirmation = null;
    }

    bool ConfirmCloseProjects()
    {
        try { return ConfirmTabChanges(openProjects.ToArray()); }
        catch (Exception ex) { Error(ex); return false; }
    }

    bool ConfirmTabChanges(OpenProjectTab[] closing)
    {
        if (closing.Length == 0) return true;
        if (!CanSwitchProjects()) return false;
        if (closing.Contains(activeProject)) CommitTabEdits();
        var changed = closing.Where(HasEdits).ToArray();
        if (changed.Length == 0) return true;
        if (changed.Length == 1)
        {
            var answer = AskSaveProject(this, TabPath(changed[0]) ?? TabTitle(changed[0]));
            return answer == DialogResult.No || answer == DialogResult.Yes && SaveTabs(changed);
        }
        return ChooseProjectSaves(changed, out var selected) && SaveTabs(selected);
    }

    void CloseAllTabs() => CloseTabs(openProjects.ToArray());

    void CloseTabs(OpenProjectTab[] closing)
    {
        if (closing.Length == 0 || !ConfirmTabChanges(closing)) return;
        if (closing.Contains(activeProject))
        {
            var next = openProjects.Skip(openProjects.IndexOf(activeProject) + 1)
                .FirstOrDefault(tab => !closing.Contains(tab)) ?? openProjects.LastOrDefault(tab => !closing.Contains(tab));
            if (next != null) DisplayProject(next);
            else
            {
                SaveStudioLayout();
                ResetClosedProject();
            }
        }
        foreach (var tab in closing)
        {
            openProjects.Remove(tab);
            ReleaseRecovery(tab, true);
        }
        if (openProjects.Count == 0) VisitHome();
        else
        {
            UpdateWindowTitle();
            preview.Focus();
        }
    }
}
