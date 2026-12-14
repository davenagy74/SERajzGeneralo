using System;
using System.Drawing;
using System.Windows.Forms;

namespace SERajzGeneralo
{
    internal sealed class AssemblyReportManagementForm : Form
    {
        private readonly ComboBox action = new ComboBox();
        private readonly ComboBox mode = new ComboBox();
        private readonly NumericUpDown groups = Number(1, 4, 1, 0);
        private readonly NumericUpDown rows = Number(1, 500, 30, 0);

        internal AssemblyReportManagementForm()
        {
            Text = "Gyártmánykimutatás kezelése";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(520, 300);
            Size = new Size(560, 330);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 9F);
            AutoScaleDimensions = new SizeF(7F, 15F);
            BackColor = ReleaseTheme.Background;
            ForeColor = ReleaseTheme.Text;

            action.DropDownStyle = ComboBoxStyle.DropDownList;
            action.Items.AddRange(new object[] { "Kimutatás elhelyezése / frissítése", "Kimutatástípus váltása" });
            action.SelectedIndex = 0;
            mode.DropDownStyle = ComboBoxStyle.DropDownList;
            mode.Items.AddRange(new object[] { "Részletes gyártmánykimutatás", "Egyszerű gyártmánylista" });
            mode.SelectedIndex = 0;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18),
                ColumnCount = 2,
                RowCount = 4,
                BackColor = ReleaseTheme.Background
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < layout.RowCount; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            AddRow(layout, 0, "Művelet", action);
            AddRow(layout, 1, "Táblázat típusa", mode);
            AddRow(layout, 2, "Oszlopcsoportok (1–4)", groups);
            AddRow(layout, 3, "Maximális adatsor / csoport", rows);

            var buttons = new Panel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(18, 4, 18, 12) };
            var cancel = new Button { Text = "Mégse", DialogResult = DialogResult.Cancel, Dock = DockStyle.Right, Width = 100 };
            var apply = new Button { Text = "Tovább", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 120,
                BackColor = ReleaseTheme.PrimaryAction, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            apply.Click += (s, e) =>
            {
                try { Settings.Validate(); }
                catch (Exception ex) { DialogResult = DialogResult.None; MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(apply);
            Controls.Add(layout);
            Controls.Add(buttons);
            CancelButton = cancel;
            AcceptButton = apply;
        }

        internal AssemblyReportManagementAction Action => (AssemblyReportManagementAction)action.SelectedIndex;

        internal AssemblyReportTableSettings Settings => new AssemblyReportTableSettings
        {
            Mode = mode.SelectedIndex == 1 ? DrawingReportMode.Simple : DrawingReportMode.Detailed,
            ColumnGroups = (int)groups.Value,
            MaxDataRows = (int)rows.Value
        };

        private static NumericUpDown Number(decimal minimum, decimal maximum, decimal value, int decimals) => new NumericUpDown
        {
            Minimum = minimum, Maximum = maximum, Value = value, DecimalPlaces = decimals,
            Increment = decimals == 0 ? 1 : 0.5m, Width = 140, BackColor = ReleaseTheme.Field,
            ForeColor = ReleaseTheme.Text, BorderStyle = BorderStyle.FixedSingle
        };

        private static void AddRow(TableLayoutPanel layout, int row, string labelText, Control editor)
        {
            var label = new Label { Text = labelText, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = ReleaseTheme.Text };
            editor.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            editor.Margin = new Padding(3, 5, 3, 5);
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(editor, 1, row);
        }
    }
}
