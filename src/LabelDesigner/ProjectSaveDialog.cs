using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EanEtikety;

public partial class MainForm
{
    bool ChooseProjectSaves(OpenProjectTab[] changes, out OpenProjectTab[] selected)
    {
        using var dialog = FeatureForm("Neuložené zmeny", 720, 440);
        dialog.Name = "projectSaveDialog";
        var root = ManagementLayout.Rows();
        dialog.Controls.Add(root);
        var instruction = ManagementLayout.Description("Označte etikety, ktoré chcete uložiť. Ostatné sa zatvoria bez uloženia.");
        ManagementLayout.AddRow(root, instruction);
        root.SizeChanged += (_, _) => instruction.MaximumSize = new Size(Math.Max(1, root.DisplayRectangle.Width), 0);
        var list = new DataGridView {
            Name = "saveProjects", AccessibleName = dialog.Text, AccessibleDescription = instruction.Text,
            StandardTab = true, RowHeadersVisible = false, MultiSelect = false,
            BorderStyle = BorderStyle.None, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
        };
        list.Columns.Add(new DataGridViewCheckBoxColumn {
            HeaderText = Loc.T("Uložiť"), AutoSizeMode = DataGridViewAutoSizeColumnMode.ColumnHeader,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        foreach (var header in new[] { "Etiketa", "Priečinok" })
            list.Columns.Add(new DataGridViewTextBoxColumn {
                HeaderText = Loc.T(header), ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 72
            });
        foreach (var tab in changes)
        {
            string path = TabPath(tab);
            int i = list.Rows.Add(true, TabTitle(tab), path == null ? Loc.T("Nový súbor") : Path.GetDirectoryName(path));
            list.Rows[i].Cells[2].ToolTipText = path;
        }
        ManagementLayout.AddRow(root, list, SizeType.Percent);
        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var cancel = ManagementLayout.Action("Zrušiť", () => dialog.DialogResult = DialogResult.Cancel);
        var confirm = ManagementLayout.Action("Uložiť vybrané", () => {
            if (list.EndEdit()) dialog.DialogResult = DialogResult.OK;
        }, HeaderIcon.Save);
        confirm.Name = "confirmSaves";
        actions.Controls.AddRange([cancel, confirm]);
        ManagementLayout.AddRow(root, actions);
        dialog.CancelButton = cancel;
        dialog.AcceptButton = confirm;
        bool Save(int index) => list.Rows[index].Cells[0].Value is true;
        list.CurrentCellDirtyStateChanged += (_, _) => {
            if (list.IsCurrentCellDirty) list.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        list.CellValueChanged += (_, _) => {
            bool any = Enumerable.Range(0, changes.Length).Any(Save);
            confirm.Text = Loc.T(any ? "Uložiť vybrané" : "Zahodiť všetky zmeny");
            confirm.Glyph = any ? HeaderIcon.Save : HeaderIcon.Delete;
            dialog.AcceptButton = any ? confirm : null;
        };
        // Allow both button captions and at least two rows even after the
        // last checkbox is cleared. Measure in the dialog's actual DPI.
        void FitDialog()
        {
            var work = Screen.FromControl(dialog).WorkingArea;
            var frame = dialog.Size - dialog.ClientSize;
            int Caption(string text) => TextRenderer.MeasureText(Loc.T(text), confirm.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + confirm.CaptionPadding;
            int actionWidth = Math.Max(Caption("Uložiť vybrané"), Caption("Zahodiť všetky zmeny"))
                + cancel.CaptionWidth + confirm.Margin.Horizontal + cancel.Margin.Horizontal;
            int width = Math.Min(work.Width, Math.Max(dialog.LogicalToDeviceUnits(480),
                Math.Max(actionWidth, list.Font.Height * 15) + root.Padding.Horizontal + frame.Width));
            int contentWidth = Math.Max(1, width - root.Padding.Horizontal - frame.Width);
            int help = TextRenderer.MeasureText(instruction.Text, instruction.Font, new Size(contentWidth, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            int buttons = Math.Max(confirm.PreferredSize.Height, cancel.PreferredSize.Height) + confirm.Margin.Vertical;
            int table = Math.Max(list.ColumnHeadersHeight, list.Font.Height + 8) + 2 * (list.Font.Height + 8);
            int height = frame.Height + root.Padding.Vertical + instruction.Margin.Vertical + actions.Margin.Vertical
                + list.Margin.Vertical + help + table + buttons * (contentWidth < actionWidth ? 2 : 1);
            dialog.MinimumSize = new Size(width, Math.Min(work.Height, Math.Max(dialog.LogicalToDeviceUnits(360), height)));
        }
        ApplyColors(dialog);
        dialog.Load += (_, _) => FitDialog();
        dialog.DpiChanged += (_, _) => FitDialog();
        dialog.FontChanged += (_, _) => FitDialog();
        dialog.Shown += (_, _) => list.Focus();
        bool accepted = dialog.ShowDialog(this) == DialogResult.OK;
        selected = accepted ? changes.Where((_, i) => Save(i)).ToArray() : [];
        return accepted;
    }
}
