using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace SERajzGeneralo
{
    internal sealed class AssemblyReportForm : Form
    {
        private readonly TextBox filter = new TextBox
        {
            Dock = DockStyle.Fill, Enabled = false, BorderStyle = BorderStyle.FixedSingle,
            BackColor = ReleaseTheme.Field, ForeColor = ReleaseTheme.Text
        };
        private readonly Button export = new ReleaseButton
        {
            Text = "Excel export…", AutoSize = true, Enabled = false, FlatStyle = FlatStyle.Flat,
            BackColor = ReleaseTheme.PrimaryAction, ForeColor = Color.White, UseVisualStyleBackColor = false,
            DisabledForeColor = Color.White,
            Padding = new Padding(12, 3, 12, 3)
        };
        private readonly Label status = new Label
        {
            AutoSize = true,
            ForeColor = ReleaseTheme.Muted,
            Margin = new Padding(3, 5, 3, 8)
        };
        private readonly DataGridView grid = CreateGrid();
        private readonly DataGridView unassigned = CreateGrid();
        private readonly TextBox occurrences = CreateDetails();
        private readonly TextBox errors = CreateDetails();
        private readonly TabPage errorsPage = new TabPage("Bejárási hibák") { BackColor = ReleaseTheme.Panel };
        private readonly TabControl tabs = new TabControl
        {
            Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed, Padding = new Point(12, 5)
        };
        private AssemblyReport report;
        private bool reading = true;

        internal AssemblyReportForm(string path)
        {
            SuspendLayout();
            Text = "SERajzGeneralo IV – Gyártmánykimutatás – " + Path.GetFileName(path);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(920, 590);
            MinimumSize = new Size(640, 380);
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(7F, 15F);
            BackColor = ReleaseTheme.Background;
            ForeColor = ReleaseTheme.Text;
            export.FlatAppearance.BorderSize = 0;
            export.FlatAppearance.MouseOverBackColor = ControlPaint.Light(ReleaseTheme.PrimaryAction, 0.15f);
            export.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(ReleaseTheme.PrimaryAction, 0.08f);
            tabs.DrawItem += DrawReportTab;
            UseWaitCursor = true;
            status.Text = "A fő összeállítás bejárása folyamatban van…";

            AddColumn(grid, "Elem", 200, 190);
            AddColumn(grid, "Gyártmány", 100, 105);
            AddColumn(grid, "Db./gyártmány", 85, 100);
            AddColumn(grid, "Gyártmány db.", 85, 100);
            AddColumn(grid, "Össz. db.", 65, 75);
            AddColumn(unassigned, "Elem", 220, 190);
            AddColumn(unassigned, "Darabszám", 80, 90);

            var filterPanel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
            filterPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            filterPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            filterPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            filterPanel.Controls.Add(new Label { Text = "Szűrés elemnévre", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            filterPanel.Controls.Add(filter, 1, 0);
            filterPanel.Controls.Add(export, 2, 0);
            export.Click += (sender, args) => ExportReport(path);
            filter.TextChanged += (sender, args) => FillGrids();

            AddTab("Darabszámok", grid);
            AddTab("Gyártmányhoz nem rendelt elemek", unassigned);
            AddTab("COM-előfordulások", occurrences);
            errorsPage.Controls.Add(errors);
            tabs.TabPages.Add(errorsPage);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(filterPanel, 0, 0);
            layout.Controls.Add(status, 0, 1);
            layout.Controls.Add(tabs, 0, 2);
            Controls.Add(layout);
            ResumeLayout(true);

            Shown += (sender, args) => StartReading(path);
            FormClosing += (sender, args) =>
            {
                if (reading && args.CloseReason == CloseReason.UserClosing)
                    args.Cancel = true;
            };
        }

        private void StartReading(string path)
        {
            // A modális ablak alatt a főablakból nem indítható másik COM-művelet.
            // A COM-kapcsolat a bejárás STA szálán jön létre és ott marad.
            var thread = new Thread(() =>
            {
                var details = new List<string>();
                AssemblyReport result = null;
                string error = null;
                try
                {
                    result = SolidEdgeWorker.ReadAssemblyReport(path, details);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    if (ex is FileNotFoundException missing && !string.IsNullOrEmpty(missing.FileName))
                        error += Environment.NewLine + missing.FileName;
                    if (ex.InnerException != null)
                        error += Environment.NewLine + ex.InnerException.Message;
                }

                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(() => ShowResult(result, details, error)));
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        private void ShowResult(AssemblyReport result, List<string> details, string error)
        {
            reading = false;
            UseWaitCursor = false;
            occurrences.Lines = new[]
            {
                "A COM által visszaadott ASM/PAR/PSM előfordulások, bejárási sorrendben.",
                "Az elnyomás hatása az aktív és elnyomott állapot listáinak összevetésével ellenőrizhető.",
                "A referencia- és jelentésjelzők tájékoztatóak. A számláló minden felsorolt előfordulást figyelembe vesz.",
                ""
            }.Concat(details).ToArray();

            if (error != null)
            {
                status.Text = "Sikertelen bejárás. Darabszámok nem állnak rendelkezésre.";
                errors.Text = error;
                tabs.SelectedTab = errorsPage;
                return;
            }

            report = result;
            status.Text = "Ellenőrzési darabszámok. Vesd össze őket a Solid Edge összeállítással.";
            errors.Text = "A bejárás nem jelzett hibát.";
            filter.Enabled = true;
            export.Enabled = true;
            FillGrids();
        }

        private void ExportReport(string assemblyPath)
        {
            if (report == null)
                return;
            using (var dialog = new SaveFileDialog
            {
                Filter = "Excel-munkafüzet (*.xlsx)|*.xlsx",
                DefaultExt = "xlsx",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = Path.GetFileNameWithoutExtension(assemblyPath) + "_Gyártmánykimutatás.xlsx"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                if (!AssemblyOccurrence.HasExtension(dialog.FileName, ".xlsx"))
                {
                    MessageBox.Show(this, "A fájlnév kiterjesztése .xlsx legyen.", "Excel export",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    AssemblyReportExcel.Save(dialog.FileName, report);
                    MessageBox.Show(this, "Az Excel-kimutatás elkészült.", "Excel export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    MessageBox.Show(this, "Az Excel-kimutatás mentése sikertelen." + Environment.NewLine + ex.Message,
                        "Excel export", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void FillGrids()
        {
            if (report == null)
                return;

            string query = filter.Text.Trim();
            grid.Rows.Clear();
            unassigned.Rows.Clear();
            foreach (string partPath in report.PartPaths.Where(path => MatchesName(path, query)))
            {
                string name = Path.GetFileName(partPath);
                foreach (AssemblyReportRow row in report.GetRows(partPath))
                    AddPartRow(grid, partPath, name, row.AssemblyId, row.PartsPerAssembly, row.AssemblyCount, row.Total);
                int totalIndex = AddPartRow(grid, partPath, name, "Összesen", null, null, report.GetTotal(partPath));
                grid.Rows[totalIndex].DefaultCellStyle.BackColor = ReleaseTheme.Selection;
                grid.Rows[totalIndex].DefaultCellStyle.ForeColor = ReleaseTheme.Accent;
            }
            foreach (var part in report.UnassignedParts.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (MatchesName(part.Key, query))
                    AddPartRow(unassigned, part.Key, Path.GetFileName(part.Key), part.Value);
            }
        }

        private static bool MatchesName(string path, string query) =>
            Path.GetFileName(path).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        private static int AddPartRow(DataGridView view, string path, params object[] values)
        {
            int index = view.Rows.Add(values);
            view.Rows[index].Cells[0].ToolTipText = path;
            return index;
        }

        private void AddTab(string title, Control content)
        {
            var page = new TabPage(title) { BackColor = ReleaseTheme.Panel };
            page.Controls.Add(content);
            tabs.TabPages.Add(page);
        }

        private static DataGridView CreateGrid() => new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            BackgroundColor = ReleaseTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = ReleaseTheme.GridLine,
            EnableHeadersVisualStyles = false,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ReleaseTheme.Selection, ForeColor = ReleaseTheme.Text,
                SelectionBackColor = ReleaseTheme.Selection, SelectionForeColor = ReleaseTheme.Text
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ReleaseTheme.Panel, ForeColor = ReleaseTheme.Text,
                SelectionBackColor = ReleaseTheme.Selection, SelectionForeColor = ReleaseTheme.Text
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = ReleaseTheme.Field },
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        private static TextBox CreateDetails() => new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = ReleaseTheme.Panel,
            ForeColor = ReleaseTheme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };

        private void DrawReportTab(object sender, DrawItemEventArgs e)
        {
            bool selected = e.Index == tabs.SelectedIndex;
            using (var background = new SolidBrush(selected ? ReleaseTheme.Selection : ReleaseTheme.Panel))
                e.Graphics.FillRectangle(background, e.Bounds);
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds,
                selected ? ReleaseTheme.Text : ReleaseTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static void AddColumn(DataGridView view, string title, float weight, int minimumWidth)
        {
            view.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = title,
                FillWeight = weight,
                MinimumWidth = minimumWidth,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }
    }
}
