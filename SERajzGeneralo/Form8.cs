using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SERajzGeneralo
{
    // =========================================================================
    // 1. RÉSZ: FELHASZNÁLÓI FELÜLET (Form1)
    // =========================================================================
    public partial class Form1 : Form
    {
        private TextBox txtTemplate;
        private TextBox txtMainAssembly;
        private Button btnCheckAssembly;
        private ComboBox cmbDrawingReportMode;
        private CheckBox chkRefreshReport;
        private bool suggestingMainAssembly, mainAssemblyOverridden;
        private RadioButton rbLemez, rbElem, rbGyartmany;
        private CheckBox chkPrefixFilter;
        private ListBox lstFiles;
        private TextBox txtLog;
        private Button filesToggle;
        private Label batchStatus;
        private bool filesExpanded;
        private string currentBatchFile;
        private int batchWarnings, batchErrors;
        private static readonly Color StatusWarning = Color.FromArgb(253, 224, 71);
        private static readonly Color StatusError = Color.FromArgb(252, 165, 165);
        private static readonly Color StatusSuccess = Color.FromArgb(134, 239, 172);
        private Button btnStart, btnStop, btnUpdateExport, btnReportManage;
        private ProgressBar progressBar;
        private volatile bool cancelRequested = false;
        private readonly string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "utolso_sablon.txt");

        private TableLayoutPanel headerPanel;
        private PictureBox picLogo;
        private Label lblTitle, lblSubtitle;

        private readonly Dictionary<string, FileProcessingStatus> fileStatuses =
            new Dictionary<string, FileProcessingStatus>(StringComparer.OrdinalIgnoreCase);

        public Form1()
        {
            InitializeComponent();
            BuildCustomUI();
            LoadBrandAssets();
            LoadLastTemplate();
        }

        private void LoadBrandAssets()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;

            string icoPath = Path.Combine(baseDir, "app.ico");
            if (File.Exists(icoPath))
            {
                try { this.Icon = new Icon(icoPath); }
                catch { }
            }

            string logoPath = Path.Combine(baseDir, "se_logo.png");
            if (File.Exists(logoPath) && picLogo != null)
            {
                try
                {
                    picLogo.Image = Image.FromFile(logoPath);
                    picLogo.Visible = true;
                }
                catch { }
            }
        }
        private void BuildCustomUI()
        {
            SuspendLayout();
            Text = "SERajzGeneralo IV – 4.0.0";
            MinimumSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            BackColor = ReleaseTheme.Background;
            ForeColor = ReleaseTheme.Text;

            var mainLayout = new TableLayoutPanel
            {
                Name = "mainLayout",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                AutoScroll = false,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(12),
                Margin = Padding.Empty,
                BackColor = ReleaseTheme.Background,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 7; i++)
                mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var scrollViewport = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = ReleaseTheme.Background,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            // Fejléc: a címsor, a logó és a verziójelzés mért tartalomhoz igazodik.
            headerPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3,
                RowCount = 2,
                Padding = new Padding(12),
                Margin = new Padding(0, 0, 0, 8),
                BackColor = ReleaseTheme.Panel
            };
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132F));
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
            headerPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            headerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 2F));

            picLogo = new PictureBox
            {
                Size = new Size(120, 44),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White,
                Visible = false,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 12, 0)
            };

            var titleLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            titleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            titleLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            titleLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            lblTitle = new Label
            {
                Text = "SERajzGeneralo IV",
                AutoSize = true,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = ReleaseTheme.Text,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 1)
            };
            lblSubtitle = new Label
            {
                Text = "Automatikus rajzgenerálás  •  Solid Edge 2023",
                AutoSize = true,
                Font = Font,
                ForeColor = ReleaseTheme.Muted,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            titleLayout.Controls.Add(lblTitle, 0, 0);
            titleLayout.Controls.Add(lblSubtitle, 0, 1);

            var versionBadge = new Label
            {
                Text = "IV / 4.0.0",
                Size = new Size(119, 34),
                Anchor = AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                BackColor = ReleaseTheme.Field,
                ForeColor = ReleaseTheme.Accent,
                Margin = Padding.Empty
            };
            var headerAccent = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ReleaseTheme.Accent,
                Margin = Padding.Empty
            };
            headerPanel.Controls.Add(picLogo, 0, 0);
            headerPanel.Controls.Add(titleLayout, 1, 0);
            headerPanel.Controls.Add(versionBadge, 2, 0);
            headerPanel.Controls.Add(headerAccent, 0, 1);
            headerPanel.SetColumnSpan(headerAccent, 3);

            // 1. Rajzsablon
            var templateSection = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, 8),
                Padding = Padding.Empty
            };
            templateSection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            templateSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            templateSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var lblTpl = new Label
            {
                Text = "1.  Rajzsablon  (.dft – A4 fekvő)",
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold),
                ForeColor = ReleaseTheme.Text,
                Margin = new Padding(0, 0, 0, 5)
            };
            txtTemplate = new TextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = ReleaseTheme.Field,
                ForeColor = ReleaseTheme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                MinimumSize = new Size(100, 30),
                Margin = new Padding(0, 0, 8, 0)
            };
            Button btnBrowseTpl = MakeButton("Tallózás...", Point.Empty, 130, 34,
                ReleaseTheme.SecondaryAction, Color.White);
            btnBrowseTpl.Dock = DockStyle.Fill;
            btnBrowseTpl.AutoSize = false;
            btnBrowseTpl.MinimumSize = new Size(120, 34);
            btnBrowseTpl.Margin = Padding.Empty;
            btnBrowseTpl.Click += BtnBrowseTpl_Click;
            var templatePath = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            templatePath.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            templatePath.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            templatePath.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            templatePath.Controls.Add(txtTemplate, 0, 0);
            templatePath.Controls.Add(btnBrowseTpl, 1, 0);
            templateSection.Controls.Add(lblTpl, 0, 0);
            templateSection.Controls.Add(templatePath, 0, 1);

            // 2. Generálási mód és összeállítási beállítások
            GroupBox grpMode = new GroupBox
            {
                Text = "  2.  Generálási üzemmód  ",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 18, 12, 12),
                Margin = new Padding(0, 0, 0, 8),
                Font = new Font(Font, FontStyle.Bold),
                ForeColor = ReleaseTheme.Text,
                BackColor = ReleaseTheme.Panel
            };
            rbLemez = new RadioButton
            {
                Text = "Lemez  (pl. 200×100×6)",
                AutoSize = true,
                Checked = true,
                Margin = new Padding(0, 2, 18, 2)
            };
            rbElem = new RadioButton
            {
                Text = "Elem / Szelvény  (pl. IPE180-1540)",
                AutoSize = true,
                Margin = new Padding(0, 2, 18, 2)
            };
            rbGyartmany = new RadioButton
            {
                Text = "Gyártmány  (csak nézetek)",
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 2)
            };
            chkPrefixFilter = new CheckBox
            {
                Text = "Automatikus névszűrés  (Lemez = „L…”, Szelvény = „E…“)",
                AutoSize = true,
                Checked = true,
                ForeColor = ReleaseTheme.Text,
                BackColor = ReleaseTheme.Panel,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Margin = Padding.Empty
            };
            var modeChoices = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 0, 0, 4),
                Padding = Padding.Empty
            };
            modeChoices.Controls.AddRange(new Control[] { rbLemez, rbElem, rbGyartmany });
            var modeContent = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            modeContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 2; i++)
                modeContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            modeContent.Controls.Add(modeChoices, 0, 0);
            modeContent.Controls.Add(chkPrefixFilter, 0, 1);
            grpMode.Controls.Add(modeContent);
            AddAssemblyControls(grpMode);

            // 3. Fájlok: külön cím-, művelet- és lista-sor.
            var filesSection = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0, 0, 0, 8),
                Padding = Padding.Empty
            };
            filesSection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            filesSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            filesSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            filesSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            filesToggle = MakeSectionToggle();
            filesToggle.Click += (sender, args) =>
            {
                filesExpanded = !filesExpanded;
                lstFiles.Visible = filesExpanded;
                RefreshFilesHeader();
            };
            Button btnAddFiles = MakeButton("Fájlok kiválasztása…", Point.Empty, 175, 34,
                ReleaseTheme.PrimaryAction, Color.White);
            btnAddFiles.AutoSize = true;
            btnAddFiles.MinimumSize = new Size(150, 34);
            btnAddFiles.Click += BtnAddFiles_Click;
            Button btnClearFiles = MakeButton("Lista törlése", Point.Empty, 130, 34,
                ReleaseTheme.SecondaryAction, Color.White);
            btnClearFiles.AutoSize = true;
            btnClearFiles.MinimumSize = new Size(120, 34);
            btnClearFiles.Click += (s, e) => { lstFiles.Items.Clear(); fileStatuses.Clear(); RefreshFilesHeader(); SuggestMainAssembly(); };
            btnReportManage = MakeButton("Kimutatás kezelése…", Point.Empty, 190, 34,
                ReleaseTheme.PrimaryAction, Color.White);
            btnReportManage.AutoSize = true;
            btnReportManage.MinimumSize = new Size(170, 34);
            btnReportManage.Click += BtnReportManage_Click;
            var fileActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 0, 0, 6),
                Padding = Padding.Empty
            };
            foreach (Button button in new[] { btnReportManage, btnAddFiles, btnClearFiles })
                button.Margin = new Padding(0, 0, 8, 4);
            fileActions.Controls.AddRange(new Control[] { btnReportManage, btnAddFiles, btnClearFiles });

            lstFiles = new ListBox
            {
                Dock = DockStyle.Fill,
                HorizontalScrollbar = true,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Font.Height + 7,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ReleaseTheme.Panel,
                ForeColor = ReleaseTheme.Text,
                SelectionMode = SelectionMode.MultiExtended,
                Height = 144,
                MinimumSize = new Size(0, 120),
                Visible = false,
                Margin = Padding.Empty
            };
            lstFiles.DrawItem += LstFiles_DrawItem;
            lstFiles.SelectedIndexChanged += (s, e) => SuggestMainAssembly();
            RefreshFilesHeader();
            filesSection.Controls.Add(filesToggle, 0, 0);
            filesSection.Controls.Add(fileActions, 0, 1);
            filesSection.Controls.Add(lstFiles, 0, 2);

            // Fő műveletek: három azonos oszlopszélességű és -magasságú gomb.
            btnStop = MakeButton("LEÁLLÍTÁS", Point.Empty, 230, 44,
                ReleaseTheme.StopAction, Color.White);
            btnStop.Font = new Font(Font, FontStyle.Bold);
            btnStop.Enabled = false;
            btnStop.Click += BtnStop_Click;
            btnStart = MakeButton("RAJZOK GENERÁLÁSA", Point.Empty, 230, 44,
                ReleaseTheme.PrimaryAction, Color.White);
            btnStart.Font = new Font(Font, FontStyle.Bold);
            btnStart.Click += BtnStart_Click;
            btnStart.EnabledChanged += (s, e) =>
            {
                btnCheckAssembly.Enabled = btnStart.Enabled;
                if (btnReportManage != null)
                    btnReportManage.Enabled = btnStart.Enabled;
            };
            btnUpdateExport = MakeButton("FRISSÍTÉS + PDF/DWG", Point.Empty, 230, 44,
                ReleaseTheme.UpdateAction, Color.White);
            btnUpdateExport.Font = new Font(Font, FontStyle.Bold);
            btnUpdateExport.Click += BtnUpdateExport_Click;
            var actionButtons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 8),
                Padding = Padding.Empty
            };
            for (int i = 0; i < 3; i++)
                actionButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3F));
            actionButtons.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            foreach (Button button in new[] { btnStop, btnStart, btnUpdateExport })
            {
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(4, 0, 4, 0);
                button.MinimumSize = new Size(0, 44);
            }
            actionButtons.Controls.Add(btnStop, 0, 0);
            actionButtons.Controls.Add(btnStart, 1, 0);
            actionButtons.Controls.Add(btnUpdateExport, 2, 0);

            progressBar = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Style = ProgressBarStyle.Continuous,
                MinimumSize = new Size(0, 16),
                Margin = new Padding(0, 0, 0, 8)
            };

            var logHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 5),
                Padding = Padding.Empty
            };
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            logHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var logToggle = MakeSectionToggle();
            logToggle.Text = "▶ Részletes napló";
            Button copyLog = MakeButton("Napló másolása", Point.Empty, 145, 32,
                ReleaseTheme.SecondaryAction, Color.White);
            copyLog.AutoSize = true;
            copyLog.MinimumSize = new Size(130, 32);
            copyLog.Margin = Padding.Empty;
            copyLog.Click += (s, e) => CopyLog();
            copyLog.Visible = false;
            logHeader.Controls.Add(logToggle, 0, 0);
            logHeader.Controls.Add(copyLog, 1, 0);

            txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Height = 160,
                Visible = false,
                Multiline = true,
                ReadOnly = true,
                MaxLength = int.MaxValue,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ReleaseTheme.Panel,
                ForeColor = ReleaseTheme.Text,
                MinimumSize = new Size(0, 160),
                Margin = Padding.Empty
            };
            txtLog.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A)
                {
                    txtLog.SelectAll();
                    e.SuppressKeyPress = true;
                }
            };

            logToggle.Click += (sender, args) =>
            {
                bool expanded = !txtLog.Visible;
                txtLog.Visible = copyLog.Visible = expanded;
                logToggle.Text = (expanded ? "▼" : "▶") + " Részletes napló";
            };

            mainLayout.Controls.Add(headerPanel, 0, 0);
            mainLayout.Controls.Add(templateSection, 0, 1);
            mainLayout.Controls.Add(grpMode, 0, 2);
            mainLayout.Controls.Add(filesSection, 0, 3);
            mainLayout.Controls.Add(actionButtons, 0, 4);
            mainLayout.Controls.Add(logHeader, 0, 5);
            mainLayout.Controls.Add(txtLog, 0, 6);
            scrollViewport.Controls.Add(mainLayout);

            var windowLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty
            };
            windowLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            windowLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            windowLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(12, 4, 12, 4),
                Margin = Padding.Empty,
                BackColor = ReleaseTheme.Panel
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            batchStatus = new Label
            {
                Text = "Készen áll",
                ForeColor = Color.White,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = Font.Height + 4,
                Margin = Padding.Empty
            };
            progressBar.Width = 108;
            progressBar.Margin = new Padding(8, 1, 0, 1);
            footer.Controls.Add(batchStatus, 0, 0);
            footer.Controls.Add(progressBar, 1, 0);
            windowLayout.Controls.Add(scrollViewport, 0, 0);
            windowLayout.Controls.Add(footer, 0, 1);
            Controls.Add(windowLayout);

            Action resizeLog = () =>
            {
                if (!txtLog.Visible)
                    return;
                mainLayout.PerformLayout();
                int occupiedHeight = mainLayout.GetRowHeights().Take(6).Sum() + mainLayout.Padding.Vertical;
                txtLog.Height = Math.Max(txtLog.MinimumSize.Height, scrollViewport.ClientSize.Height - occupiedHeight);
            };
            scrollViewport.Resize += (sender, args) => resizeLog();
            txtLog.VisibleChanged += (sender, args) => resizeLog();
            lstFiles.VisibleChanged += (sender, args) => resizeLog();
            Shown += (sender, args) => resizeLog();

            var wheelRouter = new MainWindowWheelRouter(scrollViewport, lstFiles, txtLog);
            HandleCreated += (sender, args) => Application.AddMessageFilter(wheelRouter);
            HandleDestroyed += (sender, args) => Application.RemoveMessageFilter(wheelRouter);
            if (IsHandleCreated)
                Application.AddMessageFilter(wheelRouter);
            ResumeLayout(true);
        }

        private Button MakeSectionToggle()
        {
            Button toggle = MakeButton("", Point.Empty, 0, 0, ReleaseTheme.Background, ReleaseTheme.Text);
            toggle.AutoSize = true;
            toggle.Anchor = AnchorStyles.Left;
            toggle.Margin = new Padding(0, 0, 0, 4);
            return toggle;
        }

        private void RefreshFilesHeader()
        {
            filesToggle.Text = $"{(filesExpanded ? "▼" : "▶")} Feldolgozandó fájlok ({lstFiles.Items.Count} db)";
        }

        private void SetBatchStatus(string message, Color color)
        {
            batchStatus.Text = message;
            batchStatus.ForeColor = color;
        }

        private void ShowBatchProgress(List<FileProcessingStatus> results)
        {
            batchWarnings = results.Count(status => status == FileProcessingStatus.Warning);
            batchErrors = results.Count(status => status == FileProcessingStatus.Failed);
            ShowBatchProgress();
        }

        private void ShowBatchProgress()
        {
            string file = currentBatchFile == null ? "" : $" · {currentBatchFile}";
            string details = batchWarnings + batchErrors == 0 ? "" : " · Részletek a naplóban";
            SetBatchStatus($"{progressBar.Value}/{progressBar.Maximum} feldolgozva · Figyelmeztetés: {batchWarnings} · Hiba: {batchErrors}{details}{file}",
                batchErrors > 0 ? StatusError : batchWarnings > 0 ? StatusWarning : Color.White);
        }

        private sealed class MainWindowWheelRouter : IMessageFilter
        {
            private const int MouseWheelMessage = 0x020A;
            private const int VerticalBar = 1;
            private const int ScrollInfoRangePagePosition = 7;
            private const int WheelNotch = 120;
            private readonly Panel viewport;
            private readonly ListBox fileList;
            private readonly TextBox log;
            private int wheelRemainder;

            internal MainWindowWheelRouter(Panel viewport, ListBox fileList, TextBox log)
            {
                this.viewport = viewport;
                this.fileList = fileList;
                this.log = log;
            }

            public bool PreFilterMessage(ref Message message)
            {
                if (message.Msg != MouseWheelMessage || !viewport.Visible)
                    return false;
                Control recipient = Control.FromChildHandle(message.HWnd);
                Control ancestor = recipient;
                while (ancestor != null && ancestor != viewport)
                    ancestor = ancestor.Parent;
                Point pointer = Control.MousePosition;
                if (ancestor == null || !viewport.RectangleToScreen(viewport.ClientRectangle).Contains(pointer))
                    return false;

                int delta = unchecked((short)(message.WParam.ToInt64() >> 16));
                if (delta == 0)
                    return false;
                Control inner = IsUnderPointer(fileList, pointer) ? (Control)fileList :
                    IsUnderPointer(log, pointer) ? log : null;
                if (inner != null && CanScroll(inner, delta))
                {
                    wheelRemainder = 0;
                    if (recipient == inner)
                        return false;
                    SendMessage(inner.Handle, message.Msg, message.WParam, message.LParam);
                    return true;
                }

                if (!viewport.VerticalScroll.Visible)
                    return false;
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines == 0)
                    return true;
                if (Math.Sign(delta) != Math.Sign(wheelRemainder))
                    wheelRemainder = 0;
                wheelRemainder += delta;
                int steps = wheelRemainder / WheelNotch;
                wheelRemainder %= WheelNotch;
                if (steps != 0)
                {
                    int amount = lines < 0 ? viewport.ClientSize.Height : lines * viewport.Font.Height;
                    Point position = viewport.AutoScrollPosition;
                    int maximum = Math.Max(0, viewport.DisplayRectangle.Height - viewport.ClientSize.Height);
                    int next = Math.Max(0, Math.Min(maximum, -position.Y - steps * amount));
                    viewport.AutoScrollPosition = new Point(-position.X, next);
                }
                return true;
            }

            private static bool IsUnderPointer(Control control, Point pointer) =>
                control.Visible && control.RectangleToScreen(control.ClientRectangle).Contains(pointer);

            private static bool CanScroll(Control control, int delta)
            {
                var info = new ScrollInfo { Size = Marshal.SizeOf(typeof(ScrollInfo)), Mask = ScrollInfoRangePagePosition };
                return GetScrollInfo(control.Handle, VerticalBar, ref info) &&
                    (delta > 0 ? info.Position > info.Minimum :
                    info.Position < info.Maximum - Math.Max(0, info.Page - 1));
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ScrollInfo
            {
                internal int Size, Mask, Minimum, Maximum, Page, Position, TrackPosition;
            }

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool GetScrollInfo(IntPtr handle, int bar, ref ScrollInfo info);

            [DllImport("user32.dll", CharSet = CharSet.Auto)]
            private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        }

        private void AddAssemblyControls(GroupBox modeGroup)
        {
            var layout = modeGroup.Controls.OfType<TableLayoutPanel>().Single();
            int row = layout.RowCount;
            layout.RowCount += 4;
            for (int i = 0; i < 4; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var label = new Label
            {
                Text = "Fő összeállítás (.asm)",
                AutoSize = true,
                ForeColor = ReleaseTheme.Text,
                Margin = new Padding(0, 8, 0, 3)
            };
            txtMainAssembly = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = ReleaseTheme.Field,
                ForeColor = ReleaseTheme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                MinimumSize = new Size(100, 30),
                Margin = new Padding(0, 0, 8, 0)
            };
            txtMainAssembly.TextChanged += (s, e) =>
            {
                if (!suggestingMainAssembly)
                    mainAssemblyOverridden = !string.IsNullOrWhiteSpace(txtMainAssembly.Text);
            };
            var browse = MakeButton("Tallózás...", Point.Empty, 130, 34,
                ReleaseTheme.SecondaryAction, Color.White);
            browse.AutoSize = true;
            browse.MinimumSize = new Size(120, 34);
            browse.Margin = Padding.Empty;
            browse.Click += (s, e) =>
            {
                using (var dialog = new OpenFileDialog
                {
                    Filter = "Solid Edge összeállítás (*.asm)|*.asm",
                    CheckFileExists = true,
                    InitialDirectory = CurrentModelDirectory() ?? "",
                    Title = "Fő összeállítás kiválasztása"
                })
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK &&
                        AssemblyOccurrence.HasExtension(dialog.FileName, ".asm"))
                    {
                        txtMainAssembly.Text = dialog.FileName;
                        mainAssemblyOverridden = true;
                    }
                }
            };

            btnCheckAssembly = MakeButton("Gyártmánykimutatás ellenőrzése", Point.Empty, 280, 38,
                ReleaseTheme.PrimaryAction, Color.White);
            btnCheckAssembly.AutoSize = true;
            btnCheckAssembly.MinimumSize = new Size(250, 36);
            btnCheckAssembly.UseVisualStyleBackColor = false;
            btnCheckAssembly.Margin = new Padding(0, 0, 8, 0);
            btnCheckAssembly.Click += BtnCheckAssembly_Click;
            cmbDrawingReportMode = new ComboBox
            {
                AccessibleName = "Gyártmánykimutatás a rajzon",
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = ReleaseTheme.Field,
                ForeColor = ReleaseTheme.Text,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                MinimumSize = new Size(240, 32),
                Enabled = !rbGyartmany.Checked
            };
            cmbDrawingReportMode.Items.AddRange(new object[]
            {
                "Kimutatás nélkül",
                "Részletes gyártmánykimutatás",
                "Egyszerű gyártmánylista"
            });
            cmbDrawingReportMode.SelectedIndex = (int)DrawingReportMode.Detailed;
            chkRefreshReport = new CheckBox
            {
                Text = "Rajzfrissítéskor a kimutatás frissítése",
                AutoSize = true,
                ForeColor = ReleaseTheme.Text,
                Margin = new Padding(0, 4, 0, 2)
            };
            chkRefreshReport.CheckedChanged += (s, e) => { if (cmbDrawingReportMode != null) cmbDrawingReportMode.Enabled = !rbGyartmany.Checked; };

            var assemblyPath = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 6),
                Padding = Padding.Empty
            };
            assemblyPath.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            assemblyPath.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            assemblyPath.Controls.Add(txtMainAssembly, 0, 0);
            assemblyPath.Controls.Add(browse, 1, 0);

            var assemblyOptions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 2),
                Padding = Padding.Empty
            };
            assemblyOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            assemblyOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            assemblyOptions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            assemblyOptions.Controls.Add(btnCheckAssembly, 0, 0);
            assemblyOptions.Controls.Add(cmbDrawingReportMode, 1, 0);

            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(assemblyPath, 0, row + 1);
            layout.Controls.Add(assemblyOptions, 0, row + 2);
            layout.Controls.Add(chkRefreshReport, 0, row + 3);
            rbGyartmany.CheckedChanged += (s, e) => cmbDrawingReportMode.Enabled = !rbGyartmany.Checked;
        }


        private string CurrentModelDirectory()
        {
            string model = lstFiles.SelectedItem as string;
            if (!IsModelPath(model))
                model = lstFiles.Items.Cast<string>().FirstOrDefault(IsModelPath);
            return model == null ? null : Path.GetDirectoryName(model);
        }

        private static bool IsModelPath(string path)
        {
            return AssemblyOccurrence.HasExtension(path, ".asm") ||
                AssemblyOccurrence.HasExtension(path, ".par") || AssemblyOccurrence.HasExtension(path, ".psm");
        }

        private void SuggestMainAssembly()
        {
            if (mainAssemblyOverridden)
                return;
            string directory = CurrentModelDirectory();
            string candidate = directory == null ? null : Path.Combine(directory, "ÖSSZEÁLLÍTÁS.asm");
            suggestingMainAssembly = true;
            txtMainAssembly.Text = File.Exists(candidate) ? candidate : "";
            suggestingMainAssembly = false;
        }

        private bool ConfirmUseSavedAssemblyReport(AssemblyReportCacheInfo info)
        {
            string changed = info.ChangedFiles.Length == 0
                ? "A fájlidőbélyegek alapján változás nem látható."
                : "A mentés óta módosult vagy nem ellenőrizhető fájlok:" + Environment.NewLine +
                  string.Join(Environment.NewLine, info.ChangedFiles.Take(12)) +
                  (info.ChangedFiles.Length > 12 ? Environment.NewLine + "…" : "");
            DialogResult answer = MessageBox.Show(this,
                $"Utolsó lekérdezés: {info.QueriedAtUtc.ToLocalTime():yyyy.MM.dd HH:mm}.{Environment.NewLine}{changed}{Environment.NewLine}{Environment.NewLine}" +
                "Változott a modell az utolsó lekérdezés óta? Igen: friss bejárás. Nem: mentett kimutatás használata.",
                "Mentett gyártmánykimutatás", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
            return answer == DialogResult.No;
        }

        private void BtnCheckAssembly_Click(object sender, EventArgs e)
        {
            if (!btnStart.Enabled)
                return;
            SuggestMainAssembly();
            string path = txtMainAssembly.Text.Trim();
            if (!AssemblyOccurrence.HasExtension(path, ".asm") || !File.Exists(path))
            {
                MessageBox.Show(this, "Adj meg egy létező .asm fő összeállítást.", "Fő összeállítás",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dialog = new AssemblyReportForm(Path.GetFullPath(path)))
            {
                string previousStatus = batchStatus.Text;
                Color previousColor = batchStatus.ForeColor;
                SetBatchStatus("Solid Edge kapcsolódás és gyártmánykimutatás lekérdezése…", Color.White);
                try { dialog.ShowDialog(this); }
                finally { SetBatchStatus(previousStatus, previousColor); }
            }
        }

        private static Button MakeButton(string text, Point location, int width, int height, Color back, Color fore)
        {
            Button b = new ReleaseButton
            {
                Text = text,
                Location = location,
                Size = new Size(width, height),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
            b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(back, 0.08f);
            return b;
        }
        private void SetFileStatus(string filePath, FileProcessingStatus status)
        {
            fileStatuses[filePath] = status;
            lstFiles.Invalidate();
        }

        private void SetExportStatus(string dftPath, FileProcessingStatus status)
        {
            foreach (string filePath in lstFiles.Items)
            {
                if (string.Equals(Path.ChangeExtension(filePath, ".dft"), dftPath, StringComparison.OrdinalIgnoreCase))
                    fileStatuses[filePath] = status;
            }
            lstFiles.Invalidate();
        }

        private void LstFiles_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstFiles.Items.Count) return;

            string itemText = lstFiles.Items[e.Index].ToString();
            fileStatuses.TryGetValue(itemText, out FileProcessingStatus status);

            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color backColor = isSelected ? ReleaseTheme.Selection : lstFiles.BackColor;
            Color foreColor = ReleaseTheme.Text;

            switch (status)
            {
                case FileProcessingStatus.Generated:
                    foreColor = Color.FromArgb(147, 197, 253);
                    break;
                case FileProcessingStatus.Exported:
                    foreColor = Color.FromArgb(134, 239, 172);
                    break;
                case FileProcessingStatus.Warning:
                    foreColor = Color.FromArgb(252, 211, 77);
                    itemText += " [figyelmeztetés]";
                    break;
                case FileProcessingStatus.Failed:
                    foreColor = Color.FromArgb(253, 164, 175);
                    itemText += " [hiba]";
                    break;
            }

            using (SolidBrush bgBrush = new SolidBrush(backColor))
                e.Graphics.FillRectangle(bgBrush, e.Bounds);

            bool hasStatus = status != FileProcessingStatus.Pending;
            Font itemFont = hasStatus ? new Font(e.Font, FontStyle.Bold) : e.Font;
            TextRenderer.DrawText(e.Graphics, itemText, itemFont, e.Bounds, foreColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (hasStatus) itemFont.Dispose();

            e.DrawFocusRectangle();
        }

        private void LoadLastTemplate()
        {
            if (File.Exists(configPath))
            {
                string saved = File.ReadAllText(configPath).Trim();
                if (File.Exists(saved)) txtTemplate.Text = saved;
            }
        }

        private void BtnBrowseTpl_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Solid Edge rajzsablon (*.dft)|*.dft", Title = "Válaszd ki a rajzsablont" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    txtTemplate.Text = ofd.FileName;
                    File.WriteAllText(configPath, ofd.FileName);
                }
            }
        }

        private void BtnAddFiles_Click(object sender, EventArgs e)
        {
            string filter = "Minden támogatott fájl (*.par;*.psm;*.asm;*.dft)|*.par;*.psm;*.asm;*.dft|" +
                            "Solid Edge modellek (*.par;*.psm;*.asm)|*.par;*.psm;*.asm|" +
                            "Solid Edge rajzok (*.dft)|*.dft";

            using (OpenFileDialog ofd = new OpenFileDialog { Filter = filter, Multiselect = true, Title = "Válaszd ki a fájlokat" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    foreach (string f in ofd.FileNames)
                    {
                        if (!lstFiles.Items.Contains(f)) lstFiles.Items.Add(f);
                    }
                    RefreshFilesHeader();
                    SuggestMainAssembly();
                }
            }
        }

        private void Log(string msg)
        {
            AppendLog(msg);
            if (btnStop.Enabled)
            {
                if (msg.StartsWith("Kapcsolódás a futó Solid Edge", StringComparison.Ordinal) ||
                    msg.StartsWith("Solid Edge indítása", StringComparison.Ordinal))
                    SetBatchStatus("Kapcsolódás a Solid Edge-hez…", Color.White);
                else if (msg.StartsWith("Gyártmánykimutatás JSON gyorsítótár", StringComparison.Ordinal) ||
                    msg.StartsWith("Gyártmánykimutatás: mentett", StringComparison.Ordinal))
                    SetBatchStatus("Gyártmánykimutatás betöltése…", Color.White);
                else if (msg.StartsWith("Gyártmánykimutatás: friss ASM-bejárás", StringComparison.Ordinal) ||
                    msg.StartsWith("Elem–gyártmány kimutatás:", StringComparison.Ordinal) ||
                    msg.StartsWith("A gyorsítótár nem használható", StringComparison.Ordinal))
                    SetBatchStatus("Gyártmánykimutatás lekérdezése…", Color.White);
                else if (msg.StartsWith(SolidEdgeWorker.ProcessingFilePrefix, StringComparison.Ordinal))
                {
                    currentBatchFile = msg.Substring(SolidEdgeWorker.ProcessingFilePrefix.Length);
                    ShowBatchProgress();
                }
            }
            Application.DoEvents();
        }

        private void AppendLog(string msg)
        {
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
            txtLog.SelectionStart = txtLog.TextLength;
            if (txtLog.Visible)
                txtLog.ScrollToCaret();
        }

        private void CopyLog()
        {
            if (txtLog.TextLength == 0)
                return;
            try
            {
                Clipboard.SetText(txtLog.Text);
            }
            catch (ExternalException ex)
            {
                Log(SolidEdgeWorker.FormatProcessingError("vágólap", nameof(CopyLog), ex));
                MessageBox.Show(this, "A napló nem másolható a vágólapra. Próbáld újra.", "Napló",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            cancelRequested = true;
            SetBatchStatus("Megszakítás kérve…", StatusWarning);
            Log(">>> LEÁLLÍTÁS KÉRVE – a jelenlegi fájl után megállok...");
            btnStop.Enabled = false;
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txtTemplate.Text) || !File.Exists(txtTemplate.Text))
            {
                MessageBox.Show("Kérlek válassz ki egy érvényes .dft sablonfájlt!", "Hiányzó sablon", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (lstFiles.Items.Count == 0)
            {
                MessageBox.Show("Nincs kiválasztva egyetlen modellfájl sem!", "Hiányzó fájlok", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            WorkMode mode = rbLemez.Checked ? WorkMode.Lemez : (rbElem.Checked ? WorkMode.Elem : WorkMode.Gyartmany);
            List<string> allFiles = lstFiles.Items.Cast<string>().ToList();
            List<string> filteredFiles = new List<string>();

            foreach (string file in allFiles)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".dft") continue;
                if ((mode == WorkMode.Lemez || mode == WorkMode.Elem) && ext == ".asm") continue;

                string name = Path.GetFileNameWithoutExtension(file);
                if (chkPrefixFilter.Checked)
                {
                    if (mode == WorkMode.Lemez && !name.StartsWith("L", StringComparison.OrdinalIgnoreCase)) continue;
                    if (mode == WorkMode.Elem && !name.StartsWith("E", StringComparison.OrdinalIgnoreCase)) continue;
                }
                filteredFiles.Add(file);
            }

            if (filteredFiles.Count == 0)
            {
                MessageBox.Show("A kijelölt fájlok közül egyik sem felelt meg a kiválasztott üzemmódnak vagy a névszűrésnek!", "Szűrés", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DrawingReportMode reportMode = mode == WorkMode.Lemez || mode == WorkMode.Elem
                ? (DrawingReportMode)cmbDrawingReportMode.SelectedIndex
                : DrawingReportMode.None;
            string mainAssemblyPath = null;
            if (reportMode != DrawingReportMode.None)
            {
                SuggestMainAssembly();
                mainAssemblyPath = txtMainAssembly.Text.Trim();
                if (!AssemblyOccurrence.HasExtension(mainAssemblyPath, ".asm") || !File.Exists(mainAssemblyPath))
                {
                    MessageBox.Show(this, "A rajzi gyártmánykimutatáshoz adj meg egy létező .asm fő összeállítást.",
                        "Fő összeállítás", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                mainAssemblyPath = Path.GetFullPath(mainAssemblyPath);
            }

            cancelRequested = false;
            btnStop.Enabled = true;
            btnStart.Enabled = false;
            btnUpdateExport.Enabled = false;
            btnReportManage.Enabled = false;

            txtLog.Clear();
            currentBatchFile = null;
            batchWarnings = batchErrors = 0;
            SetBatchStatus("Kapcsolódás a Solid Edge-hez…", Color.White);
            foreach (string filePath in filteredFiles)
                SetFileStatus(filePath, FileProcessingStatus.Pending);
            progressBar.Minimum = 0;
            progressBar.Maximum = filteredFiles.Count;
            progressBar.Value = 0;

            SolidEdgeWorker worker = new SolidEdgeWorker(Log);
            var results = new List<FileProcessingStatus>();
            string error;
            try
            {
                error = worker.RunBatch(filteredFiles, txtTemplate.Text, mode,
                    (filePath, status) =>
                    {
                        SetFileStatus(filePath, status);
                        results.Add(status);
                        progressBar.Value++;
                        ShowBatchProgress(results);
                        Application.DoEvents();
                    },
                    () => cancelRequested, mainAssemblyPath, reportMode,
                    reportMode == DrawingReportMode.None ? null : new Func<AssemblyReportCacheInfo, bool>(ConfirmUseSavedAssemblyReport));
            }
            catch (Exception ex)
            {
                Log(SolidEdgeWorker.FormatProcessingError(mainAssemblyPath ?? txtTemplate.Text, nameof(BtnStart_Click), ex));
                error = $"A rajzgenerálási köteg leállt. {ex.Message}";
            }
            finally
            {
                btnStop.Enabled = false;
                btnStart.Enabled = true;
                btnUpdateExport.Enabled = true;
                btnReportManage.Enabled = true;
            }

            ShowBatchResult(filteredFiles.Count, results, "rajz készült el", error);
        }

        private void BtnUpdateExport_Click(object sender, EventArgs e)
        {
            if (lstFiles.Items.Count == 0)
            {
                MessageBox.Show("Nincs kiválasztva egyetlen fájl sem!", "Hiányzó fájlok", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var dftFiles = lstFiles.Items.Cast<string>()
                .Select(f => Path.ChangeExtension(f, ".dft"))
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (dftFiles.Count == 0)
            {
                MessageBox.Show("Nem található egyetlen .dft rajz sem a kiválasztott fájlok mellett!", "Nincs rajz", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string mainAssemblyPath = null;
            if (chkRefreshReport.Checked)
            {
                SuggestMainAssembly();
                mainAssemblyPath = txtMainAssembly.Text.Trim();
                if (!AssemblyOccurrence.HasExtension(mainAssemblyPath, ".asm") || !File.Exists(mainAssemblyPath))
                {
                    MessageBox.Show(this, "A rajzfrissítéskori kimutatásfrissítéshez adj meg egy létező fő ASM-et.",
                        "Fő összeállítás", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                mainAssemblyPath = Path.GetFullPath(mainAssemblyPath);
            }

            cancelRequested = false;
            btnStop.Enabled = true;
            btnStart.Enabled = false;
            btnUpdateExport.Enabled = false;
            btnReportManage.Enabled = false;

            txtLog.Clear();
            currentBatchFile = null;
            batchWarnings = batchErrors = 0;
            SetBatchStatus("Kapcsolódás a Solid Edge-hez…", Color.White);
            foreach (string path in dftFiles)
                SetExportStatus(path, FileProcessingStatus.Pending);
            progressBar.Minimum = 0;
            progressBar.Maximum = dftFiles.Count;
            progressBar.Value = 0;

            SolidEdgeWorker worker = new SolidEdgeWorker(Log);
            var results = new List<FileProcessingStatus>();
            string error;
            try
            {
                error = worker.RunUpdateAndExportWithStatus(dftFiles,
                    (dftPath, status) =>
                    {
                        SetExportStatus(dftPath, status);
                        results.Add(status);
                        progressBar.Value++;
                        ShowBatchProgress(results);
                        Application.DoEvents();
                    },
                    () => cancelRequested, mainAssemblyPath, chkRefreshReport.Checked,
                    chkRefreshReport.Checked ? new Func<AssemblyReportCacheInfo, bool>(ConfirmUseSavedAssemblyReport) : null);
            }
            catch (Exception ex)
            {
                Log(SolidEdgeWorker.FormatProcessingError(string.Join(", ", dftFiles), nameof(BtnUpdateExport_Click), ex));
                error = $"Az exportköteg leállt. {ex.Message}";
            }
            finally
            {
                btnStop.Enabled = false;
                btnStart.Enabled = true;
                btnUpdateExport.Enabled = true;
                btnReportManage.Enabled = true;
            }
            ShowBatchResult(dftFiles.Count, results, "rajz frissült és lett exportálva", error);
        }

        private void BtnReportManage_Click(object sender, EventArgs e)
        {
            var dftFiles = lstFiles.SelectedItems.Cast<string>()
                .Where(path => AssemblyOccurrence.HasExtension(path, ".dft") && File.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (dftFiles.Count == 0)
            {
                MessageBox.Show(this, "Jelölj ki legalább egy létező DFT rajzot a fájllistában.", "Kimutatás kezelése",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new AssemblyReportManagementForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                AssemblyReportManagementAction action = dialog.Action;
                AssemblyReportTableSettings settings = dialog.Settings;
                string mainAssemblyPath = null;
                SuggestMainAssembly();
                mainAssemblyPath = txtMainAssembly.Text.Trim();
                if (!AssemblyOccurrence.HasExtension(mainAssemblyPath, ".asm") || !File.Exists(mainAssemblyPath))
                {
                    MessageBox.Show(this, "A táblázat létrehozásához vagy frissítéséhez adj meg egy létező fő ASM-et.",
                        "Fő összeállítás", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                mainAssemblyPath = Path.GetFullPath(mainAssemblyPath);

                if (MessageBox.Show(this,
                        "A kijelölt rajzok program által létrehozott kimutatásának adatai frissülnek. A kézzel módosított cellaszöveg megváltozhat; az elhelyezés és a meglévő formázás megmarad. Folytatod?",
                        "Kimutatás megerősítése", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                cancelRequested = false;
                btnStop.Enabled = true;
                btnStart.Enabled = false;
                btnUpdateExport.Enabled = false;
                btnReportManage.Enabled = false;
                txtLog.Clear();
                currentBatchFile = null;
                batchWarnings = batchErrors = 0;
                SetBatchStatus("Kapcsolódás a Solid Edge-hez…", Color.White);
                foreach (string path in dftFiles)
                    SetFileStatus(path, FileProcessingStatus.Pending);
                progressBar.Minimum = 0;
                progressBar.Maximum = dftFiles.Count;
                progressBar.Value = 0;

                var results = new List<FileProcessingStatus>();
                string error;
                try
                {
                    var worker = new SolidEdgeWorker(Log);
                    error = worker.RunAssemblyReportManagement(dftFiles, mainAssemblyPath, settings, action,
                        ChooseReportModel,
                        sheetName => MessageBox.Show(this,
                            $"A(z) {sheetName} lapon talált, azonosító nélküli gyártmánykimutatás programtáblázat lehet. Frissíthető?",
                            "Régi kimutatás", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes,
                        (path, status) =>
                        {
                            SetFileStatus(path, status);
                            results.Add(status);
                            progressBar.Value = Math.Min(progressBar.Maximum, progressBar.Value + 1);
                            ShowBatchProgress(results);
                            Application.DoEvents();
                        },
                        () => cancelRequested,
                        ConfirmUseSavedAssemblyReport);
                }
                catch (Exception ex)
                {
                    Log(SolidEdgeWorker.FormatProcessingError(string.Join(", ", dftFiles), nameof(BtnReportManage_Click), ex));
                    error = "A kimutatáskezelés nem fejeződött be. " + ex.Message;
                }
                finally
                {
                    btnStop.Enabled = false;
                    btnStart.Enabled = true;
                    btnUpdateExport.Enabled = true;
                    btnReportManage.Enabled = true;
                }

                string actionText = action == AssemblyReportManagementAction.ChangeType
                    ? "kimutatástípus frissült" : "kimutatás elhelyezve vagy frissítve";
                ShowBatchResult(dftFiles.Count, results, actionText, error);
            }
        }

        private string ChooseReportModel(IReadOnlyList<string> modelPaths)
        {
            using (var dialog = new Form
            {
                Text = "Rajzmodell kiválasztása",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false,
                ClientSize = new Size(620, 125),
                BackColor = ReleaseTheme.Background,
                ForeColor = ReleaseTheme.Text,
                Font = new Font("Segoe UI", 9F)
            })
            {
                var combo = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Location = new Point(16, 16),
                    Width = 588,
                    BackColor = ReleaseTheme.Field,
                    ForeColor = ReleaseTheme.Text,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                combo.Items.AddRange(modelPaths.Cast<object>().ToArray());
                combo.SelectedIndex = 0;
                var ok = MakeButton("Kiválasztás", new Point(370, 68), 110, 32, ReleaseTheme.PrimaryAction, Color.White);
                ok.DialogResult = DialogResult.OK;
                var cancel = MakeButton("Mégse", new Point(492, 68), 110, 32, ReleaseTheme.SecondaryAction, Color.White);
                cancel.DialogResult = DialogResult.Cancel;
                dialog.Controls.AddRange(new Control[] { combo, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? combo.SelectedItem as string : null;
            }
        }

        private void ShowBatchResult(int total, List<FileProcessingStatus> results, string action, string error)
        {
            int failed = results.Count(status => status == FileProcessingStatus.Failed);
            int warnings = results.Count(status => status == FileProcessingStatus.Warning);
            int completed = results.Count - failed;
            int remaining = total - results.Count;
            string title;
            MessageBoxIcon icon;
            if (error == null && cancelRequested && remaining > 0)
            {
                title = "Felhasználó által megszakítva";
                icon = MessageBoxIcon.Warning;
            }
            else if (failed > 0 || error != null || remaining > 0)
            {
                title = completed > 0 ? "Részben sikeres" : "Sikertelen";
                icon = completed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Error;
            }
            else if (warnings > 0)
            {
                title = "Feldolgozás figyelmeztetésekkel";
                icon = MessageBoxIcon.Warning;
            }
            else
            {
                title = "Sikeres feldolgozás";
                icon = MessageBoxIcon.Information;
            }

            string message = $"{title}: {completed}/{total} {action}. Hibás fájlok: {failed}.";
            if (warnings > 0)
                message += $" Figyelmeztetéses fájlok: {warnings}.";
            if (remaining > 0)
                message += $" Nem feldolgozott fájlok: {remaining}.";
            if (error != null)
                message += Environment.NewLine + error;
            if (icon != MessageBoxIcon.Information)
                message += Environment.NewLine + "Részletek a naplóban.";
            AppendLog(message);
            int errors = failed + (error != null ? 1 : 0);
            SetBatchStatus($"{title} · {results.Count}/{total} feldolgozva · Figyelmeztetés: {warnings} · Hiba: {errors}" +
                (icon == MessageBoxIcon.Information ? "" : " · Részletek a naplóban"),
                errors > 0 ? StatusError : icon == MessageBoxIcon.Information ? StatusSuccess : StatusWarning);
            MessageBox.Show(this, message, title, MessageBoxButtons.OK, icon);
        }
    }
}
