using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OmniDriver
{
    public class MainForm : Form
    {
        // Modern Dark Theme Palette (Tokyo Night / Cyberpunk Inspired)
        private readonly Color BgDark = Color.FromArgb(18, 19, 28);           // #12131C Deepest Base
        private readonly Color CardBg = Color.FromArgb(26, 28, 42);           // #1A1C2A Card Base
        private readonly Color CardBgLight = Color.FromArgb(36, 39, 58);      // #24273A Secondary Card
        private readonly Color HeaderBg = Color.FromArgb(32, 35, 52);         // #202334 List Header
        private readonly Color BorderColor = Color.FromArgb(48, 52, 76);      // #30344C Subtle Dividers
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 255);    // #F0F4FF Crisp Bright Text
        private readonly Color TextMuted = Color.FromArgb(165, 175, 205);      // #A5AFCD Soft Silver Text
        private readonly Color AccentBlue = Color.FromArgb(122, 162, 247);     // #7AA2F7 Vibrant Blue
        private readonly Color AccentGreen = Color.FromArgb(115, 218, 150);    // #73DA96 Emerald Green
        private readonly Color AccentOrange = Color.FromArgb(255, 175, 75);    // #FFAF4B Bright Amber
        private readonly Color AccentRed = Color.FromArgb(255, 110, 120);      // #FF6E78 Luminous Coral Red (high contrast!)
        private readonly Color AccentPurple = Color.FromArgb(198, 120, 221);   // #C678DD Purple
        private readonly Color SelectionBg = Color.FromArgb(48, 64, 105);      // #304069 Sleek Selection Blue
        private readonly Color SelectionBorder = Color.FromArgb(122, 162, 247);

        // Data
        private List<DeviceItem> allDevices = new List<DeviceItem>();
        private List<DriverPackage> driverRepo = new List<DriverPackage>();
        private DeviceCategory currentFilter = DeviceCategory.All;

        // UI Controls
        private Panel topBar;
        private Panel titleContainer;
        private Label lblTitle;
        private Label lblSubtitle;
        private FlowLayoutPanel topButtonsPanel;
        private Button btnBatchUpgrade;
        private Button btnSmartFix;
        private Button btnPhoneSuite;
        private Button btnAppleSuite;
        private Button btnRefresh;
        private Button btnScanRepo;
        private Button btnExport;

        private Panel toolbarPanel;
        private FlowLayoutPanel filterPanel;
        private Panel searchContainer;
        private Button btnFilterAll;
        private Button btnFilterAttention;
        private Button btnFilterFallback;
        private Button btnFilterErrors;
        private Button btnFilterPhone;
        private Button btnFilterHidden;
        private TextBox txtSearch;

        private ListView lvDevices;
        private Panel rightPanel;

        // Inspector Controls
        private Label lblSelectedDevName;
        private Label lblSelectedDevClass;
        private Panel statusBannerPanel;
        private Label lblSelectedDevStatus;
        private RichTextBox txtHardwareIds;
        private Button btnCopyHwId;
        private Button btnSearchWeb;
        private RichTextBox txtCurrentDriverInfo;

        // Matcher Controls
        private Label lblMatcherTitle;
        private ListView lvMatches;
        private RichTextBox txtMatchNotes;
        private Button btnInstallMatch;

        // Responsive Inspector Table & ToolTip
        private TableLayoutPanel inspectorTable;
        private ToolTip toolTipDevices;

        // Bottom Bar
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private ToolStripProgressBar progressBar;

        // Row sizing image lists
        private ImageList rowSizerDevices;
        private ImageList rowSizerMatches;

        public MainForm()
        {
            InitializeComponent();
            ApplyDarkTheme();
            LoadDefaultDriverRepository();
            RefreshDevicesAsync();
        }

        private void InitializeComponent()
        {
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Text = AppConfig.WindowTitle;
            this.Size = new Size(1380, 890);
            this.MinimumSize = new Size(880, 600);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            rowSizerDevices = new ImageList { ImageSize = new Size(1, 30) };
            rowSizerMatches = new ImageList { ImageSize = new Size(1, 26) };

            // 1. Top Bar
            topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = CardBg,
                Padding = new Padding(18, 10, 18, 10)
            };

            titleContainer = new Panel
            {
                Dock = DockStyle.Left,
                Width = 480,
                BackColor = Color.Transparent
            };

            lblSubtitle = new Label
            {
                Text = AppConfig.EditionTagline,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 2, 0, 0)
            };

            lblTitle = new Label
            {
                Text = AppConfig.EditionName,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = AccentBlue,
                Dock = DockStyle.Top,
                AutoSize = true
            };

            titleContainer.Controls.Add(lblSubtitle);
            titleContainer.Controls.Add(lblTitle);

            topButtonsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            if (AppConfig.IsStoreEdition)
            {
                btnBatchUpgrade = CreateActionButton("🚀 Batch Audit", AccentGreen, Color.Black, 130, 40);
                btnBatchUpgrade.Click += (s, e) =>
                {
                    using (var batchDlg = new BatchUpgradeDialog(allDevices, driverRepo, () => RefreshDevicesAsync()))
                    {
                        batchDlg.ShowDialog(this);
                    }
                };

                btnSmartFix = CreateActionButton("🛡️ Smart Audit", CardBgLight, TextPrimary, 125, 40);
                btnSmartFix.Click += (s, e) => ExecuteSmartFix();

                btnPhoneSuite = CreateActionButton("📱 Mobile Inspector", AccentOrange, Color.Black, 140, 40);
                btnPhoneSuite.Click += (s, e) => OpenPhoneRepairSuite();

                btnAppleSuite = CreateActionButton("🍏 Apple Dev Hub", CardBgLight, TextPrimary, 130, 40);
                btnAppleSuite.Click += (s, e) => { using (var dlg = new AppleDeveloperDialog()) dlg.ShowDialog(this); };

                btnRefresh = CreateActionButton("🔄 Rescan", AccentBlue, Color.Black, 90, 40);
                btnRefresh.Click += (s, e) => RefreshDevicesAsync();

                btnScanRepo = CreateActionButton("📁 Driver Catalog", CardBgLight, TextPrimary, 130, 40);
                btnScanRepo.Click += (s, e) => SelectAndScanRepository();

                btnExport = CreateActionButton("📑 Export Audit", CardBgLight, TextPrimary, 115, 40);
                btnExport.Click += (s, e) => ExportReport();

                var btnProBridge = CreateActionButton("⚡ Technician Pro", CardBgLight, AccentOrange, 130, 40);
                btnProBridge.Click += (s, e) => AppConfig.TryLaunchTechnicianPro();

                topButtonsPanel.Controls.Add(btnBatchUpgrade);
                topButtonsPanel.Controls.Add(btnSmartFix);
                topButtonsPanel.Controls.Add(btnPhoneSuite);
                topButtonsPanel.Controls.Add(btnAppleSuite);
                topButtonsPanel.Controls.Add(btnRefresh);
                topButtonsPanel.Controls.Add(btnScanRepo);
                topButtonsPanel.Controls.Add(btnExport);
                topButtonsPanel.Controls.Add(btnProBridge);
            }
            else
            {
                // 1-Click Batch Driver Upgrade for All Drivers
                btnBatchUpgrade = CreateActionButton("🚀 Batch Upgrade All", AccentGreen, Color.Black, 155, 40);
                btnBatchUpgrade.Click += (s, e) =>
                {
                    using (var batchDlg = new BatchUpgradeDialog(allDevices, driverRepo, () => RefreshDevicesAsync()))
                    {
                        batchDlg.ShowDialog(this);
                    }
                };

                // Dynamic Context-Aware Fix Button
                btnSmartFix = CreateActionButton("⚡ Smart Fix", CardBgLight, TextPrimary, 115, 40);
                btnSmartFix.Click += (s, e) => ExecuteSmartFix();

                // Dedicated Phone Repair Toolkit Button
                btnPhoneSuite = CreateActionButton("📱 Phone Repair", AccentOrange, Color.Black, 130, 40);
                btnPhoneSuite.Click += (s, e) => OpenPhoneRepairSuite();

                btnAppleSuite = CreateActionButton("🍏 Apple Hub", CardBgLight, TextPrimary, 110, 40);
                btnAppleSuite.Click += (s, e) => { using (var dlg = new AppleDeveloperDialog()) dlg.ShowDialog(this); };

                btnRefresh = CreateActionButton("🔄 Rescan", AccentBlue, Color.Black, 90, 40);
                btnRefresh.Click += (s, e) => RefreshDevicesAsync();

                btnScanRepo = CreateActionButton("📁 Scan Repos", CardBgLight, TextPrimary, 110, 40);
                btnScanRepo.Click += (s, e) => SelectAndScanRepository();

                btnExport = CreateActionButton("📑 Export", CardBgLight, TextPrimary, 85, 40);
                btnExport.Click += (s, e) => ExportReport();

                topButtonsPanel.Controls.Add(btnBatchUpgrade);
                topButtonsPanel.Controls.Add(btnSmartFix);
                topButtonsPanel.Controls.Add(btnPhoneSuite);
                topButtonsPanel.Controls.Add(btnAppleSuite);
                topButtonsPanel.Controls.Add(btnRefresh);
                topButtonsPanel.Controls.Add(btnScanRepo);
                topButtonsPanel.Controls.Add(btnExport);
            }

            topBar.Controls.Add(topButtonsPanel);
            topBar.Controls.Add(titleContainer);

            // 2. Filter & Search Strip
            toolbarPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = BgDark,
                Padding = new Padding(18, 7, 18, 7)
            };

            filterPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            btnFilterAll = CreateFilterButton("All Devices (0)", DeviceCategory.All);
            btnFilterAttention = CreateFilterButton("⚠️ Needs Attention (0)", DeviceCategory.NeedsAttention);
            btnFilterFallback = CreateFilterButton("🔄 Generic Fallback (0)", DeviceCategory.GenericFallback);
            btnFilterErrors = CreateFilterButton("🔴 Errors / Missing (0)", DeviceCategory.UnknownOrError);
            btnFilterPhone = CreateFilterButton("📱 Phone Flashing (0)", DeviceCategory.PhoneFlashing);
            btnFilterHidden = CreateFilterButton("👻 Hidden / Offline (0)", DeviceCategory.HiddenOrDisconnected);

            filterPanel.Controls.Add(btnFilterAll);
            filterPanel.Controls.Add(btnFilterAttention);
            filterPanel.Controls.Add(btnFilterFallback);
            filterPanel.Controls.Add(btnFilterErrors);
            filterPanel.Controls.Add(btnFilterPhone);
            filterPanel.Controls.Add(btnFilterHidden);

            searchContainer = new Panel
            {
                Dock = DockStyle.Right,
                Width = 260,
                Height = 34,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 2, 0, 0)
            };

            var lblSearchIcon = new Label
            {
                Text = "🔍 Search:",
                Dock = DockStyle.Left,
                Width = 68,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5f)
            };

            txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f),
                BackColor = CardBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtSearch.TextChanged += (s, e) => FilterDeviceList();

            searchContainer.Controls.Add(lblSearchIcon);
            searchContainer.Controls.Add(txtSearch);
            txtSearch.BringToFront();

            toolbarPanel.Controls.Add(searchContainer);
            toolbarPanel.Controls.Add(filterPanel);

            // 3. Main Split Container
            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 780,
                SplitterWidth = 6,
                BackColor = BgDark
            };

            // Left: Device List
            lvDevices = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                BackColor = CardBg,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.None,
                OwnerDraw = true,
                SmallImageList = rowSizerDevices
            };

            lvDevices.Columns.Add("Device Name", 340);
            lvDevices.Columns.Add("Category / Status", 300);
            lvDevices.Columns.Add("Class", 140);
            lvDevices.Columns.Add("Service", 130);
            lvDevices.Columns.Add("Primary Hardware ID", 300);

            toolTipDevices = new ToolTip
            {
                AutoPopDelay = 10000,
                InitialDelay = 350,
                ReshowDelay = 150,
                ShowAlways = true
            };

            ListViewItem lastHovered = null;
            lvDevices.MouseMove += (s, e) =>
            {
                var hit = lvDevices.HitTest(e.Location);
                if (hit.Item != null && hit.Item != lastHovered)
                {
                    lastHovered = hit.Item;
                    var dev = hit.Item.Tag as DeviceItem;
                    if (dev != null)
                    {
                        string tip = string.Format("📱 {0}\nStatus: {1}\nClass: {2} | Service: {3}\nPrimary ID: {4}",
                            dev.Name,
                            dev.StatusBadge,
                            dev.ClassName ?? "Unknown",
                            dev.Service ?? "None",
                            dev.PrimaryHardwareId);
                        toolTipDevices.SetToolTip(lvDevices, tip);
                    }
                }
            };

            lvDevices.DrawColumnHeader += ListView_DrawColumnHeader;
            lvDevices.DrawItem += (s, e) => { e.DrawDefault = false; };
            lvDevices.DrawSubItem += LvDevices_DrawSubItem;
            lvDevices.SelectedIndexChanged += LvDevices_SelectedIndexChanged;

            splitContainer.Panel1.Controls.Add(lvDevices);

            // Right: Inspector & Matcher Panel
            rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardBg,
                Padding = new Padding(18, 14, 18, 14),
                AutoScroll = true
            };

            lblSelectedDevName = new Label
            {
                Text = "Select a device to inspect",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(500, 0),
                Padding = new Padding(0, 0, 0, 4)
            };

            lblSelectedDevClass = new Label
            {
                Text = "Class: -  •  Service: -",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            statusBannerPanel = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = CardBgLight,
                Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 0, 0, 10)
            };

            lblSelectedDevStatus = new Label
            {
                Text = "Status: -",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AccentGreen,
                Dock = DockStyle.Top,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            statusBannerPanel.Controls.Add(lblSelectedDevStatus);

            var lblHwIdTitle = new Label
            {
                Text = "Hardware & Compatible IDs:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                Height = 26,
                Padding = new Padding(0, 6, 0, 0)
            };

            txtHardwareIds = new RichTextBox
            {
                ReadOnly = true,
                Height = 110,
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(20, 21, 32),
                ForeColor = Color.FromArgb(120, 230, 155),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            var hwButtonsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 36,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 4)
            };

            btnCopyHwId = CreateSmallButton("📋 Copy Primary ID", 140);
            btnCopyHwId.Click += (s, e) => CopyPrimaryHardwareId();

            btnSearchWeb = CreateSmallButton("🌐 Search Web for Driver", 170);
            btnSearchWeb.Click += (s, e) => SearchWebForDriver();

            hwButtonsPanel.Controls.Add(btnCopyHwId);
            hwButtonsPanel.Controls.Add(btnSearchWeb);

            var lblDriverTitle = new Label
            {
                Text = "Current Driver Information & Latched Filters:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                Height = 26,
                Padding = new Padding(0, 6, 0, 0)
            };

            txtCurrentDriverInfo = new RichTextBox
            {
                ReadOnly = true,
                Height = 75,
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(20, 21, 32),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9f),
                BorderStyle = BorderStyle.None
            };

            lblMatcherTitle = new Label
            {
                Text = "🎯 Miracle Matcher — Recommended Driver Candidates:",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = AccentOrange,
                Dock = DockStyle.Top,
                Height = 38,
                Padding = new Padding(0, 12, 0, 4)
            };

            lvMatches = new ListView
            {
                Dock = DockStyle.Top,
                Height = 145,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                BackColor = Color.FromArgb(20, 21, 32),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9f),
                BorderStyle = BorderStyle.None,
                OwnerDraw = true,
                SmallImageList = rowSizerMatches
            };

            lvMatches.Columns.Add("Match Confidence", 140);
            lvMatches.Columns.Add("Driver INF", 150);
            lvMatches.Columns.Add("Provider", 110);
            lvMatches.Columns.Add("Version / Date", 120);

            lvMatches.DrawColumnHeader += ListView_DrawColumnHeader;
            lvMatches.DrawItem += (s, e) => { e.DrawDefault = false; };
            lvMatches.DrawSubItem += LvMatches_DrawSubItem;
            lvMatches.SelectedIndexChanged += LvMatches_SelectedIndexChanged;

            txtMatchNotes = new RichTextBox
            {
                ReadOnly = true,
                Height = 55,
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(20, 21, 32),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                BorderStyle = BorderStyle.None
            };

            var spacer = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.Transparent };

            btnInstallMatch = CreateActionButton("⚡ Install Selected Driver Package", AccentGreen, Color.Black, 300, 44);
            btnInstallMatch.Dock = DockStyle.Top;
            btnInstallMatch.Enabled = false;
            btnInstallMatch.Click += BtnInstallMatch_Click;

            // Create single-column TableLayoutPanel with explicit row heights to guarantee NO row overlaps
            inspectorTable = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 12,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 10, 16)
            };
            inspectorTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            inspectorTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));            // 0: Dev Name
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));            // 1: Dev Class
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));            // 2: Status Banner
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));       // 3: HW ID Title
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 110f));      // 4: HW IDs RichTextBox
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));       // 5: HW Buttons Panel (Copy / Search)
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));       // 6: Current Driver Title
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 85f));       // 7: Current Driver Info RichTextBox
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));       // 8: Matcher Title
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 150f));      // 9: Matcher ListView
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55f));       // 10: Match Notes
            inspectorTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));       // 11: Install Button

            lblSelectedDevName.Dock = DockStyle.Fill;
            lblSelectedDevClass.Dock = DockStyle.Fill;
            statusBannerPanel.Dock = DockStyle.Fill;
            lblHwIdTitle.Dock = DockStyle.Fill;
            txtHardwareIds.Dock = DockStyle.Fill;
            hwButtonsPanel.Dock = DockStyle.Fill;
            lblDriverTitle.Dock = DockStyle.Fill;
            txtCurrentDriverInfo.Dock = DockStyle.Fill;
            lblMatcherTitle.Dock = DockStyle.Fill;
            lvMatches.Dock = DockStyle.Fill;
            txtMatchNotes.Dock = DockStyle.Fill;
            btnInstallMatch.Dock = DockStyle.Fill;

            inspectorTable.Controls.Add(lblSelectedDevName, 0, 0);
            inspectorTable.Controls.Add(lblSelectedDevClass, 0, 1);
            inspectorTable.Controls.Add(statusBannerPanel, 0, 2);
            inspectorTable.Controls.Add(lblHwIdTitle, 0, 3);
            inspectorTable.Controls.Add(txtHardwareIds, 0, 4);
            inspectorTable.Controls.Add(hwButtonsPanel, 0, 5);
            inspectorTable.Controls.Add(lblDriverTitle, 0, 6);
            inspectorTable.Controls.Add(txtCurrentDriverInfo, 0, 7);
            inspectorTable.Controls.Add(lblMatcherTitle, 0, 8);
            inspectorTable.Controls.Add(lvMatches, 0, 9);
            inspectorTable.Controls.Add(txtMatchNotes, 0, 10);
            inspectorTable.Controls.Add(btnInstallMatch, 0, 11);

            rightPanel.Controls.Add(inspectorTable);

            splitContainer.Panel2.Controls.Add(rightPanel);

            // Bottom Status Strip
            statusStrip = new StatusStrip
            {
                BackColor = CardBg,
                ForeColor = TextMuted,
                SizingGrip = false
            };

            statusLabel = new ToolStripStatusLabel
            {
                Text = "Ready.",
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = TextMuted
            };

            progressBar = new ToolStripProgressBar
            {
                Width = 200,
                Visible = false
            };

            statusStrip.Items.Add(statusLabel);
            statusStrip.Items.Add(progressBar);

            this.Controls.Add(splitContainer);
            this.Controls.Add(statusStrip);
            this.Controls.Add(toolbarPanel);
            this.Controls.Add(topBar);

            // Responsive Auto-Sizing & Proportional Scaling on Window Grow / Shrink
            lvDevices.Resize += (s, e) => AutoSizeDeviceColumns();
            lvMatches.Resize += (s, e) => AutoSizeMatchColumns();

            rightPanel.Resize += (s, e) =>
            {
                int maxW = Math.Max(200, rightPanel.ClientSize.Width - 36);
                lblSelectedDevName.MaximumSize = new Size(maxW, 0);
                lblSelectedDevClass.MaximumSize = new Size(maxW, 0);
                lblSelectedDevStatus.MaximumSize = new Size(Math.Max(180, maxW - 24), 0);
                AutoSizeMatchColumns();
            };

            this.Resize += (s, e) =>
            {
                if (this.WindowState != FormWindowState.Minimized && splitContainer != null)
                {
                    int targetDist = (int)(this.ClientSize.Width * 0.62);
                    int maxDist = this.ClientSize.Width - 340;
                    if (targetDist > maxDist) targetDist = maxDist;
                    if (targetDist < 420) targetDist = 420;
                    if (targetDist < this.ClientSize.Width - 100)
                    {
                        try { splitContainer.SplitterDistance = targetDist; } catch { }
                    }
                    AutoSizeDeviceColumns();
                    AutoSizeMatchColumns();
                    LayoutResponsiveBars();
                }
            };

            this.Load += (s, e) =>
            {
                AutoSizeDeviceColumns();
                AutoSizeMatchColumns();
                LayoutResponsiveBars();
            };
        }

        private void LayoutResponsiveBars()
        {
            if (this.WindowState == FormWindowState.Minimized) return;
            this.SuspendLayout();

            int formW = this.ClientSize.Width;

            // 1. Top Bar Responsiveness
            if (topBar != null && titleContainer != null && topButtonsPanel != null)
            {
                topBar.SuspendLayout();
                if (formW < 1280)
                {
                    topBar.Height = 104;
                    titleContainer.Dock = DockStyle.Top;
                    titleContainer.Height = 44;
                    topButtonsPanel.Dock = DockStyle.Top;
                    topButtonsPanel.Padding = new Padding(0, 4, 0, 0);
                    topButtonsPanel.WrapContents = false;
                }
                else
                {
                    topBar.Height = 72;
                    titleContainer.Dock = DockStyle.Left;
                    titleContainer.Width = 480;
                    topButtonsPanel.Dock = DockStyle.Right;
                    topButtonsPanel.Padding = new Padding(0, 6, 0, 0);
                    topButtonsPanel.WrapContents = false;
                }
                topBar.ResumeLayout(true);
            }

            // 2. Toolbar & Filter Responsiveness
            if (toolbarPanel != null && filterPanel != null && searchContainer != null)
            {
                toolbarPanel.SuspendLayout();
                if (formW < 1180)
                {
                    toolbarPanel.Height = 84;
                    searchContainer.Dock = DockStyle.Top;
                    searchContainer.Height = 32;
                    searchContainer.Width = Math.Min(320, formW - 40);
                    filterPanel.Dock = DockStyle.Top;
                    filterPanel.WrapContents = false;
                }
                else
                {
                    toolbarPanel.Height = 48;
                    searchContainer.Dock = DockStyle.Right;
                    searchContainer.Width = 260;
                    searchContainer.Height = 32;
                    filterPanel.Dock = DockStyle.Left;
                    filterPanel.WrapContents = false;
                }
                toolbarPanel.ResumeLayout(true);
            }

            // 3. Right Inspector Text Wrapping
            if (rightPanel != null)
            {
                int maxW = Math.Max(200, rightPanel.ClientSize.Width - 36);
                if (lblSelectedDevName != null) lblSelectedDevName.MaximumSize = new Size(maxW, 0);
                if (lblSelectedDevClass != null) lblSelectedDevClass.MaximumSize = new Size(maxW, 0);
                if (lblSelectedDevStatus != null) lblSelectedDevStatus.MaximumSize = new Size(Math.Max(180, maxW - 24), 0);
            }

            this.ResumeLayout(true);
        }

        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE)
            {
                int wParam = m.WParam.ToInt32();
                if (wParam == DBT_DEVICEARRIVAL || wParam == DBT_DEVICEREMOVECOMPLETE)
                {
                    SmartPhoneGuardian.Instance.ProcessDeviceArrival(() =>
                    {
                        if (!this.IsDisposed && this.IsHandleCreated)
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                RefreshDevicesAsync();
                            });
                        }
                    });
                }
            }
        }

        private void ApplyDarkTheme()
        {
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        private Button CreateActionButton(string text, Color bg, Color fg, int width, int height)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Size = new Size(width, height),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 8)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private Button CreateSmallButton(string text, int width)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Size = new Size(width, 28),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private Button CreateFilterButton(string text, DeviceCategory category)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = (category == currentFilter) ? AccentBlue : CardBg,
                ForeColor = (category == currentFilter) ? Color.Black : TextMuted,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Height = 36,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 6),
                Tag = category
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += FilterButton_Click;
            return btn;
        }

        private void FilterButton_Click(object sender, EventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            currentFilter = (DeviceCategory)btn.Tag;

            foreach (Control c in filterPanel.Controls)
            {
                var b = c as Button;
                if (b == null) continue;
                bool active = (DeviceCategory)b.Tag == currentFilter;
                b.BackColor = active ? AccentBlue : CardBg;
                b.ForeColor = active ? Color.Black : TextMuted;
            }

            FilterDeviceList();
        }

        private void AutoSizeDeviceColumns()
        {
            if (lvDevices == null || lvDevices.Columns.Count < 5 || lvDevices.ClientSize.Width <= 0) return;
            int scrollBarWidth = SystemInformation.VerticalScrollBarWidth;
            int clientW = lvDevices.ClientSize.Width - scrollBarWidth;

            int classColWidth = 140;
            int serviceColWidth = 130;

            if (clientW >= 1200)
            {
                int remaining = clientW - (classColWidth + serviceColWidth);
                int nameW = Math.Max(320, (int)(remaining * 0.35));
                int statusW = Math.Max(300, (int)(remaining * 0.33));
                int hwIdW = Math.Max(300, remaining - (nameW + statusW));

                lvDevices.Columns[0].Width = nameW;
                lvDevices.Columns[1].Width = statusW;
                lvDevices.Columns[2].Width = classColWidth;
                lvDevices.Columns[3].Width = serviceColWidth;
                lvDevices.Columns[4].Width = hwIdW;
            }
            else
            {
                // When narrower, maintain generous widths with horizontal scrollbar so NO text is ever clipped
                lvDevices.Columns[0].Width = 340;
                lvDevices.Columns[1].Width = 300;
                lvDevices.Columns[2].Width = classColWidth;
                lvDevices.Columns[3].Width = serviceColWidth;
                lvDevices.Columns[4].Width = 320;
            }
        }

        private void AutoSizeMatchColumns()
        {
            if (lvMatches == null || lvMatches.Columns.Count < 4 || lvMatches.ClientSize.Width <= 0) return;
            int scrollBarWidth = SystemInformation.VerticalScrollBarWidth;
            int clientW = lvMatches.ClientSize.Width - scrollBarWidth;

            if (clientW >= 550)
            {
                int w0 = Math.Max(120, (int)(clientW * 0.24));
                int w1 = Math.Max(160, (int)(clientW * 0.32));
                int w2 = Math.Max(110, (int)(clientW * 0.22));
                int w3 = Math.Max(110, clientW - (w0 + w1 + w2));

                lvMatches.Columns[0].Width = w0;
                lvMatches.Columns[1].Width = w1;
                lvMatches.Columns[2].Width = w2;
                lvMatches.Columns[3].Width = w3;
            }
            else
            {
                lvMatches.Columns[0].Width = 115;
                lvMatches.Columns[1].Width = 160;
                lvMatches.Columns[2].Width = 110;
                lvMatches.Columns[3].Width = 125;
            }
        }

        private void ListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var b = new SolidBrush(HeaderBg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }
            using (var p = new Pen(BorderColor, 1))
            {
                e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            var bounds = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, new Font("Segoe UI", 9f, FontStyle.Bold), bounds, TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        // Custom Owner-Draw for Device ListView Rows (High Contrast & Clear Readability)
        private void LvDevices_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var dev = e.Item.Tag as DeviceItem;
            bool isSelected = (e.ItemState & ListViewItemStates.Selected) != 0;

            // 1. Row Background
            Color rowBg;
            if (isSelected)
            {
                rowBg = SelectionBg;
            }
            else
            {
                if (dev != null && dev.HasProblem)
                {
                    rowBg = Color.FromArgb(40, 20, 28); // Subtle dark rose highlight for problems
                }
                else if (dev != null && dev.IsPhoneFlashingDevice)
                {
                    rowBg = Color.FromArgb(32, 24, 44); // Subtle violet highlight for phone repair devices
                }
                else
                {
                    rowBg = (e.ItemIndex % 2 == 0) ? CardBg : Color.FromArgb(22, 24, 36);
                }
            }

            using (var b = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
                if (lvDevices != null && e.ColumnIndex == lvDevices.Columns.Count - 1 && e.Bounds.Right < lvDevices.ClientSize.Width)
                {
                    e.Graphics.FillRectangle(b, e.Bounds.Right, e.Bounds.Top, lvDevices.ClientSize.Width - e.Bounds.Right, e.Bounds.Height);
                }
            }

            // Highlight border when selected
            if (isSelected)
            {
                using (var pen = new Pen(SelectionBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Width - 1, e.Bounds.Height - 1);
                }
            }

            // 2. High-Contrast Text Color determination
            Color textColor;
            if (dev != null && dev.HasProblem)
            {
                textColor = isSelected ? Color.White : AccentRed;
            }
            else if (dev != null && dev.IsPhoneFlashingDevice)
            {
                textColor = isSelected ? Color.White : AccentPurple;
            }
            else if (dev != null && dev.IsGenericFallback)
            {
                textColor = isSelected ? Color.White : AccentOrange;
            }
            else if (dev != null && !dev.IsPresent)
            {
                textColor = isSelected ? Color.FromArgb(215, 220, 240) : TextMuted;
            }
            else
            {
                textColor = isSelected ? Color.White : TextPrimary;
            }

            // Status column special styling
            if (e.ColumnIndex == 1)
            {
                if (dev != null && dev.HasProblem) textColor = isSelected ? Color.FromArgb(255, 180, 190) : AccentRed;
                else if (dev != null && dev.IsPhoneFlashingDevice && !string.IsNullOrEmpty(dev.FlashingConflict)) textColor = AccentRed;
                else if (dev != null && dev.IsPhoneFlashingDevice) textColor = isSelected ? Color.FromArgb(230, 190, 255) : AccentPurple;
                else if (dev != null && dev.IsGenericFallback) textColor = isSelected ? Color.FromArgb(255, 210, 130) : AccentOrange;
                else if (dev != null && !dev.IsPresent) textColor = Color.FromArgb(170, 180, 210);
                else textColor = AccentGreen;
            }

            // Draw Text
            var bounds = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            using (var f = (dev != null && (dev.HasProblem || dev.IsPhoneFlashingDevice || dev.IsGenericFallback) && e.ColumnIndex <= 1) ?
                            new Font("Segoe UI", 9f, FontStyle.Bold) : new Font("Segoe UI", 9f, FontStyle.Regular))
            {
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, f, bounds, textColor, flags);
            }
        }

        private void LvMatches_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var match = e.Item.Tag as DriverMatchResult;
            bool isSelected = (e.ItemState & ListViewItemStates.Selected) != 0;

            Color rowBg = isSelected ? SelectionBg : ((e.ItemIndex % 2 == 0) ? Color.FromArgb(20, 21, 32) : Color.FromArgb(25, 27, 40));
            using (var b = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
                if (lvMatches != null && e.ColumnIndex == lvMatches.Columns.Count - 1 && e.Bounds.Right < lvMatches.ClientSize.Width)
                {
                    e.Graphics.FillRectangle(b, e.Bounds.Right, e.Bounds.Top, lvMatches.ClientSize.Width - e.Bounds.Right, e.Bounds.Height);
                }
            }

            if (isSelected)
            {
                using (var pen = new Pen(SelectionBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Width - 1, e.Bounds.Height - 1);
                }
            }

            Color textColor = TextPrimary;
            if (e.ColumnIndex == 0 && match != null)
            {
                if (match.ConfidenceScore >= 90) textColor = AccentGreen;
                else if (match.ConfidenceScore >= 75) textColor = AccentBlue;
                else textColor = AccentOrange;
            }

            var bounds = new Rectangle(e.Bounds.Left + 6, e.Bounds.Top, e.Bounds.Width - 10, e.Bounds.Height);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            using (var f = (e.ColumnIndex == 0) ? new Font("Segoe UI", 9f, FontStyle.Bold) : new Font("Segoe UI", 8.5f, FontStyle.Regular))
            {
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, f, bounds, textColor, flags);
            }
        }

        private void LoadDefaultDriverRepository()
        {
            ThreadPool.QueueUserWorkItem(state =>
            {
                UpdateStatus("Indexing known driver staging and system DriverStore...");
                var list = new List<DriverPackage>();

                // 1. Scratch AmtPtp folder
                string scratchPtp = @"C:\Users\bj90-mbp\.gemini\antigravity\scratch\amtptp\drivers\amd64";
                if (Directory.Exists(scratchPtp))
                    list.AddRange(RepositoryScanner.ScanRepository(scratchPtp));

                // 2. F:\Compiled Driver Disc (Full) Apple folder
                string fApple = @"F:\Compiled Driver Disc (Full)\Apple";
                if (Directory.Exists(fApple))
                    list.AddRange(RepositoryScanner.ScanRepository(fApple));

                // 3. F:\Compiled Driver Disc (Full) MTK folder
                string fMtk = @"F:\Compiled Driver Disc (Full)\MTK";
                if (Directory.Exists(fMtk))
                    list.AddRange(RepositoryScanner.ScanRepository(fMtk));

                // 4. F:\Compiled Driver Disc (Full) Qualcomm folder
                string fQcom = @"F:\Compiled Driver Disc (Full)\UNL\Qualcomm";
                if (Directory.Exists(fQcom))
                    list.AddRange(RepositoryScanner.ScanRepository(fQcom));

                // 5. SamFwTool data drivers
                string samfwDrivers = @"C:\SamFwTool\data\drivers";
                if (Directory.Exists(samfwDrivers))
                    list.AddRange(RepositoryScanner.ScanRepository(samfwDrivers));

                // 6. Desktop MTK Usb Driver v1.0.8
                string desktopMtk = @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8";
                if (Directory.Exists(desktopMtk))
                    list.AddRange(RepositoryScanner.ScanRepository(desktopMtk));

                lock (driverRepo)
                {
                    driverRepo.Clear();
                    driverRepo.AddRange(list);
                }

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    try
                    {
                        this.Invoke((MethodInvoker)delegate
                        {
                            UpdateStatus(string.Format("Indexed {0} driver packages in repository.", list.Count));
                        });
                    }
                    catch { }
                }
            });
        }

        private void RefreshDevicesAsync()
        {
            progressBar.Visible = true;
            progressBar.Style = ProgressBarStyle.Marquee;
            UpdateStatus("Scanning system hardware devices...");

            ThreadPool.QueueUserWorkItem(state =>
            {
                var devices = DeviceScanner.ScanAllDevices(msg =>
                {
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        try { this.Invoke((MethodInvoker)delegate { UpdateStatus(msg); }); } catch { }
                    }
                });

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    try
                    {
                        this.Invoke((MethodInvoker)delegate
                        {
                            allDevices = devices;
                            progressBar.Visible = false;
                            UpdateFilterCounts();
                            FilterDeviceList();
                            UpdateStatus(string.Format("Ready. Total devices: {0}", allDevices.Count));
                            UpdateSmartFixButton();
                        });
                    }
                    catch { }
                }
            });
        }

        private void UpdateFilterCounts()
        {
            int all = allDevices.Count;
            int attention = 0;
            int fallback = 0;
            int errors = 0;
            int phone = 0;
            int hidden = 0;

            foreach (var d in allDevices)
            {
                if (d.HasProblem || d.IsGenericFallback) attention++;
                if (d.IsGenericFallback) fallback++;
                if (d.HasProblem) errors++;
                if (d.IsPhoneFlashingDevice) phone++;
                if (!d.IsPresent) hidden++;
            }

            btnFilterAll.Text = string.Format("All Devices ({0})", all);
            btnFilterAttention.Text = string.Format("⚠️ Needs Attention ({0})", attention);
            btnFilterFallback.Text = string.Format("🔄 Generic Fallback ({0})", fallback);
            btnFilterErrors.Text = string.Format("🔴 Errors / Missing ({0})", errors);
            btnFilterPhone.Text = string.Format("📱 Phone Flashing ({0})", phone);
            btnFilterHidden.Text = string.Format("👻 Hidden / Offline ({0})", hidden);
        }

        private void FilterDeviceList()
        {
            lvDevices.BeginUpdate();
            lvDevices.Items.Clear();

            string search = (txtSearch.Text ?? "").Trim().ToLowerInvariant();

            foreach (var d in allDevices)
            {
                bool matchesCategory = true;
                switch (currentFilter)
                {
                    case DeviceCategory.NeedsAttention:
                        matchesCategory = d.HasProblem || d.IsGenericFallback;
                        break;
                    case DeviceCategory.GenericFallback:
                        matchesCategory = d.IsGenericFallback;
                        break;
                    case DeviceCategory.UnknownOrError:
                        matchesCategory = d.HasProblem;
                        break;
                    case DeviceCategory.PhoneFlashing:
                        matchesCategory = d.IsPhoneFlashingDevice;
                        break;
                    case DeviceCategory.HiddenOrDisconnected:
                        matchesCategory = !d.IsPresent;
                        break;
                }

                if (!matchesCategory) continue;

                if (!string.IsNullOrEmpty(search))
                {
                    bool matchSearch = (d.Name ?? "").ToLowerInvariant().Contains(search) ||
                                       (d.DeviceId ?? "").ToLowerInvariant().Contains(search) ||
                                       (d.ClassName ?? "").ToLowerInvariant().Contains(search) ||
                                       (d.PrimaryHardwareId ?? "").ToLowerInvariant().Contains(search);
                    if (!matchSearch) continue;
                }

                var item = new ListViewItem(d.Name);
                item.SubItems.Add(d.StatusBadge);
                item.SubItems.Add(d.ClassName ?? "-");
                item.SubItems.Add(d.Service ?? "-");
                item.SubItems.Add(d.PrimaryHardwareId);
                item.Tag = d;

                lvDevices.Items.Add(item);
            }

            lvDevices.EndUpdate();
        }

        private void LvDevices_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSmartFixButton();

            if (lvDevices.SelectedItems.Count == 0) return;
            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            if (dev == null) return;

            lblSelectedDevName.Text = dev.Name;
            lblSelectedDevClass.Text = string.Format("Class: {0}   •   Service: {1}",
                string.IsNullOrEmpty(dev.ClassName) ? "Unknown" : dev.ClassName,
                string.IsNullOrEmpty(dev.Service) ? "None" : dev.Service);

            int maxW = Math.Max(200, rightPanel.ClientSize.Width - 36);
            lblSelectedDevName.MaximumSize = new Size(maxW, 0);
            lblSelectedDevClass.MaximumSize = new Size(maxW, 0);
            lblSelectedDevStatus.MaximumSize = new Size(Math.Max(180, maxW - 24), 0);

            if (dev.IsPhoneFlashingDevice && !string.IsNullOrEmpty(dev.FlashingConflict))
            {
                statusBannerPanel.BackColor = Color.FromArgb(65, 20, 28);
                lblSelectedDevStatus.Text = "⚠️ " + dev.FlashingConflict;
                lblSelectedDevStatus.ForeColor = AccentRed;
            }
            else if (dev.IsPhoneFlashingDevice)
            {
                if (dev.PowerState == PhonePowerState.PoweredOff_Edl9008_Firehose)
                {
                    statusBannerPanel.BackColor = Color.FromArgb(20, 60, 36);
                    lblSelectedDevStatus.Text = string.Format("🎯 SNAPDRAGON 9008 EDL (Powered Off / Firehose Ready) • {0}", dev.IsPresent ? "ACTIVE" : "OFFLINE");
                    lblSelectedDevStatus.ForeColor = AccentGreen;
                }
                else if (dev.PowerState == PhonePowerState.PoweredOff_MtkBrom)
                {
                    statusBannerPanel.BackColor = Color.FromArgb(48, 25, 68);
                    lblSelectedDevStatus.Text = string.Format("⚡ MEDIATEK BROM (Powered Off - 3s Window) • {0}", dev.IsPresent ? "ACTIVE" : "OFFLINE");
                    lblSelectedDevStatus.ForeColor = Color.FromArgb(210, 160, 255);
                }
                else if (dev.PowerState == PhonePowerState.PoweredOn_MtpAdb)
                {
                    statusBannerPanel.BackColor = Color.FromArgb(65, 45, 20);
                    lblSelectedDevStatus.Text = string.Format("📱 PHONE IS POWERED ON (MTP/ADB Mode) • {0}", dev.IsPresent ? "ONLINE" : "OFFLINE");
                    lblSelectedDevStatus.ForeColor = AccentOrange;
                }
                else
                {
                    statusBannerPanel.BackColor = Color.FromArgb(42, 28, 60);
                    lblSelectedDevStatus.Text = string.Format("📱 {0} ({1})", dev.FlashingMode, dev.IsPresent ? "ACTIVE" : "OFFLINE");
                    lblSelectedDevStatus.ForeColor = AccentPurple;
                }
            }
            else if (dev.HasProblem)
            {
                statusBannerPanel.BackColor = Color.FromArgb(60, 24, 32);
                lblSelectedDevStatus.Text = "⚠️ PROBLEM: " + dev.ErrorDescription;
                lblSelectedDevStatus.ForeColor = AccentRed;
            }
            else if (dev.IsGenericFallback)
            {
                statusBannerPanel.BackColor = Color.FromArgb(60, 42, 22);
                lblSelectedDevStatus.Text = "🔄 GENERIC FALLBACK: Running basic inbox driver without proprietary multi-touch/features";
                lblSelectedDevStatus.ForeColor = AccentOrange;
            }
            else if (!dev.IsPresent)
            {
                statusBannerPanel.BackColor = Color.FromArgb(34, 36, 52);
                lblSelectedDevStatus.Text = "👻 HIDDEN: Device is currently disconnected or in standby";
                lblSelectedDevStatus.ForeColor = TextMuted;
            }
            else
            {
                statusBannerPanel.BackColor = Color.FromArgb(22, 50, 36);
                lblSelectedDevStatus.Text = "🟢 OK: Device is operating normally with matched driver";
                lblSelectedDevStatus.ForeColor = AccentGreen;
            }

            var sbHw = new StringBuilder();
            sbHw.AppendLine("Device ID: " + dev.DeviceId);
            if (dev.UpperFilters.Count > 0)
                sbHw.AppendLine("UpperFilters: " + string.Join(", ", dev.UpperFilters));
            if (dev.LowerFilters.Count > 0)
                sbHw.AppendLine("LowerFilters: " + string.Join(", ", dev.LowerFilters));

            sbHw.AppendLine("--- Hardware IDs ---");
            foreach (var h in dev.HardwareIds) sbHw.AppendLine(h);
            sbHw.AppendLine("--- Compatible IDs ---");
            foreach (var c in dev.CompatibleIds) sbHw.AppendLine(c);
            txtHardwareIds.Text = sbHw.ToString();

            var sbDrv = new StringBuilder();
            if (dev.IsPhoneFlashingDevice)
            {
                sbDrv.AppendLine("Chipset: " + dev.Chipset + "  |  Mode: " + dev.FlashingMode);
                if (!string.IsNullOrEmpty(dev.HandshakeWindow)) sbDrv.AppendLine("Handshake: " + dev.HandshakeWindow);
                if (!string.IsNullOrEmpty(dev.RecommendedAction)) sbDrv.AppendLine("Action: " + dev.RecommendedAction);
                sbDrv.AppendLine("--------------------------------------------------");
            }
            sbDrv.AppendLine("Provider: " + (string.IsNullOrEmpty(dev.DriverProvider) ? "Microsoft Inbox Fallback" : dev.DriverProvider));
            sbDrv.AppendLine("Version: " + dev.DriverVersion + "  |  Date: " + dev.DriverDate);
            sbDrv.AppendLine("INF: " + dev.InfName);
            txtCurrentDriverInfo.Text = sbDrv.ToString();

            // Run matching engine
            RunMatcherForDevice(dev);
        }

        private void UpdateSmartFixButton()
        {
            if (AppConfig.IsStoreEdition)
            {
                btnSmartFix.Text = "🛡️ Health Audit";
                btnSmartFix.BackColor = AccentGreen;
                btnSmartFix.Width = 145;
                return;
            }

            if (lvDevices.SelectedItems.Count == 0)
            {
                btnSmartFix.Text = "⚡ Smart Auto-Fix";
                btnSmartFix.BackColor = AccentGreen;
                btnSmartFix.Width = 155;
                return;
            }

            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            if (dev == null)
            {
                btnSmartFix.Text = "⚡ Smart Auto-Fix";
                btnSmartFix.BackColor = AccentGreen;
                btnSmartFix.Width = 155;
                return;
            }

            if (dev.IsPhoneFlashingDevice)
            {
                btnSmartFix.Text = "⚡ Route Phone Driver";
                btnSmartFix.BackColor = AccentOrange;
                btnSmartFix.Width = 165;
            }
            else if (dev.DeviceId.ToUpperInvariant().Contains("0340&MI_02") || (dev.Name ?? "").ToLowerInvariant().Contains("trackpad"))
            {
                if (dev.IsGenericFallback || dev.HasProblem)
                {
                    btnSmartFix.Text = "⚡ Fix Trackpad Scroll";
                    btnSmartFix.BackColor = AccentBlue;
                    btnSmartFix.Width = 155;
                }
                else
                {
                    btnSmartFix.Text = "🟢 Trackpad Active";
                    btnSmartFix.BackColor = AccentGreen;
                    btnSmartFix.Width = 155;
                }
            }
            else if (dev.HasProblem)
            {
                btnSmartFix.Text = "⚡ Auto-Fix Device";
                btnSmartFix.BackColor = AccentRed;
                btnSmartFix.Width = 155;
            }
            else if (dev.IsGenericFallback)
            {
                btnSmartFix.Text = "⚡ Upgrade to OEM";
                btnSmartFix.BackColor = AccentOrange;
                btnSmartFix.Width = 155;
            }
            else
            {
                btnSmartFix.Text = "⚡ Smart Auto-Fix";
                btnSmartFix.BackColor = AccentGreen;
                btnSmartFix.Width = 155;
            }
        }

        private void ExecuteSmartFix()
        {
            if (AppConfig.IsStoreEdition)
            {
                using (var audit = new StoreHealthAuditDialog(allDevices, driverRepo))
                {
                    audit.ShowDialog(this);
                }
                return;
            }

            if (lvDevices.SelectedItems.Count == 0)
            {
                // Open Generalized Smart Fix Hub
                using (var hub = new SmartFixHubDialog(allDevices, driverRepo, () => RefreshDevicesAsync()))
                {
                    hub.ShowDialog(this);
                }
                return;
            }

            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            if (dev == null) return;

            // Context-Aware Execution:
            if (dev.IsPhoneFlashingDevice)
            {
                using (var prd = new PhoneRepairDialog(allDevices, () => RefreshDevicesAsync()))
                {
                    prd.ShowDialog(this);
                }
            }
            else if (dev.DeviceId.ToUpperInvariant().Contains("0340&MI_02") || (dev.Name ?? "").ToLowerInvariant().Contains("trackpad"))
            {
                RunTrackpadFix();
            }
            else if (lvMatches.Items.Count > 0 && lvMatches.SelectedItems.Count > 0)
            {
                BtnInstallMatch_Click(null, null);
            }
            else if (lvMatches.Items.Count > 0)
            {
                lvMatches.Items[0].Selected = true;
                BtnInstallMatch_Click(null, null);
            }
            else
            {
                using (var hub = new SmartFixHubDialog(allDevices, driverRepo, () => RefreshDevicesAsync()))
                {
                    hub.ShowDialog(this);
                }
            }
        }

        private void OpenPhoneRepairSuite()
        {
            if (AppConfig.IsStoreEdition)
            {
                var res = MessageBox.Show(
                    "Mobile Phone Firmware & Flashing Router (UAT PRO & SamFw)\r\n\r\n" +
                    "Due to Microsoft Store and App Store sandbox security policies (Policy 10.2 / 10.4), " +
                    "low-level USB filter purging (libusb0/libusbK) and custom kernel driver unlatching require the elevated Technician Pro Edition.\r\n\r\n" +
                    "Would you like to launch OmniDriver Technician Pro?",
                    "Technician Pro Feature", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                if (res == DialogResult.Yes)
                {
                    AppConfig.TryLaunchTechnicianPro();
                }
                return;
            }

            using (var prd = new PhoneRepairDialog(allDevices, () => RefreshDevicesAsync()))
            {
                prd.ShowDialog(this);
            }
        }

        private void CopyPrimaryHardwareId()
        {
            if (lvDevices.SelectedItems.Count == 0) return;
            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            if (dev == null) return;

            string id = dev.PrimaryHardwareId;
            if (!string.IsNullOrEmpty(id))
            {
                Clipboard.SetText(id);
                UpdateStatus("Copied to clipboard: " + id);
            }
        }

        private void SearchWebForDriver()
        {
            if (lvDevices.SelectedItems.Count == 0) return;
            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            if (dev == null) return;

            string id = dev.PrimaryHardwareId;
            if (string.IsNullOrEmpty(id)) id = dev.DeviceId;

            string query = Uri.EscapeDataString(id + " driver windows");
            string url = "https://www.google.com/search?q=" + query;
            try
            {
                Process.Start(url);
                UpdateStatus("Opened web search for: " + id);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not launch browser: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RunMatcherForDevice(DeviceItem dev)
        {
            lvMatches.Items.Clear();
            txtMatchNotes.Text = "";
            btnInstallMatch.Enabled = false;

            List<DriverPackage> repoCopy;
            lock (driverRepo)
            {
                repoCopy = new List<DriverPackage>(driverRepo);
            }

            var matches = MatchingEngine.FindMatches(dev, repoCopy);
            if (matches.Count == 0)
            {
                var item = new ListViewItem("No Match Found");
                item.SubItems.Add("Click 'Index Repositories' to scan driver packs");
                item.ForeColor = TextMuted;
                lvMatches.Items.Add(item);
                return;
            }

            foreach (var m in matches)
            {
                string confText = string.Format("[{0}%] {1}", m.ConfidenceScore, m.MatchType.Split(' ')[0]);
                var item = new ListViewItem(confText);
                item.SubItems.Add(m.Package.InfFileName);
                item.SubItems.Add(m.Package.Provider ?? "-");
                item.SubItems.Add(m.Package.DriverVersion ?? m.Package.DriverDate ?? "-");
                item.Tag = m;

                lvMatches.Items.Add(item);
            }

            if (lvMatches.Items.Count > 0)
                lvMatches.Items[0].Selected = true;
        }

        private void LvMatches_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lvMatches.SelectedItems.Count == 0)
            {
                btnInstallMatch.Enabled = false;
                txtMatchNotes.Text = "";
                return;
            }

            var match = lvMatches.SelectedItems[0].Tag as DriverMatchResult;
            if (match == null)
            {
                btnInstallMatch.Enabled = false;
                return;
            }

            txtMatchNotes.Text = string.Format("Match: {0} ({1}%)\r\nPath: {2}\r\nNotes: {3}",
                match.MatchType, match.ConfidenceScore, match.Package.InfPath, match.Notes);

            if (AppConfig.IsStoreEdition)
            {
                btnInstallMatch.Text = string.Format("📥 Get Driver Package ({0}% Match)", match.ConfidenceScore);
            }
            else
            {
                btnInstallMatch.Text = string.Format("⚡ Install {0} ({1}% Match)", match.Package.InfFileName, match.ConfidenceScore);
            }
            btnInstallMatch.Enabled = true;
        }

        private void BtnInstallMatch_Click(object sender, EventArgs e)
        {
            if (lvMatches.SelectedItems.Count == 0) return;
            var match = lvMatches.SelectedItems[0].Tag as DriverMatchResult;
            if (match == null) return;

            string inf = match.Package.InfPath;

            if (AppConfig.IsStoreEdition)
            {
                string infoMsg = string.Format(
                    "Matching Driver Package:\r\n{0}\r\nProvider: {1}\r\nVersion: {2}\r\n\r\n" +
                    "Store Edition Security Policy:\r\n" +
                    "Direct kernel driver staging into Windows DriverStore requires administrative elevation.\r\n\r\n" +
                    "Options:\r\n" +
                    "• Yes: Launch OmniDriver Technician Pro to install this package immediately\r\n" +
                    "• No: Reveal the driver package in Windows Explorer\r\n" +
                    "• Cancel: Return to diagnostics",
                    match.Package.InfPath, match.Package.Provider, match.Package.DriverVersion ?? match.Package.DriverDate);

                var choice = MessageBox.Show(infoMsg, "Store Edition Driver Action", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
                if (choice == DialogResult.Yes)
                {
                    AppConfig.TryLaunchTechnicianPro();
                }
                else if (choice == DialogResult.No)
                {
                    try { Process.Start("explorer.exe", "/select,\"" + match.Package.InfPath + "\""); } catch { }
                }
                return;
            }

            if (MessageBox.Show(string.Format("Do you want to stage and install driver package:\r\n\r\n{0}\r\n\r\nfor this device?", inf),
                "Install Driver Confirmation", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var dev = lvDevices.SelectedItems[0].Tag as DeviceItem;
            string targetHwId = dev != null ? dev.PrimaryHardwareId : null;
            string targetDevId = dev != null ? dev.DeviceId : null;

            btnInstallMatch.Enabled = false;
            UpdateStatus("Installing driver: " + match.Package.InfFileName + "...");

            ThreadPool.QueueUserWorkItem(state =>
            {
                string output = DriverInstaller.InstallDriver(inf, targetHwId, targetDevId, msg =>
                {
                    this.Invoke((MethodInvoker)delegate { UpdateStatus(msg); });
                });

                this.Invoke((MethodInvoker)delegate
                {
                    MessageBox.Show(output, "Driver Installation & Verification Result", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshDevicesAsync();
                });
            });
        }

        private void RunTrackpadFix()
        {
            if (AppConfig.IsStoreEdition)
            {
                var res = MessageBox.Show(
                    "Restoring MacBook Pro Precision Trackpad two-finger scrolling requires staging the Microsoft-signed AmtPtpDevice.inf kernel driver.\r\n\r\n" +
                    "Would you like to launch OmniDriver Technician Pro to apply this fix automatically?",
                    "Trackpad Restoration", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                if (res == DialogResult.Yes)
                {
                    AppConfig.TryLaunchTechnicianPro();
                }
                return;
            }

            if (MessageBox.Show("OmniDriver will now install the Microsoft-signed Precision Touchpad driver and enable two-finger scrolling & gestures for your MacBook Pro.\r\n\r\nProceed?",
                "MacBook Pro Trackpad Quick-Fix", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
                return;

            btnSmartFix.Enabled = false;
            UpdateStatus("Running MacBook Pro Trackpad Fix...");

            ThreadPool.QueueUserWorkItem(state =>
            {
                string result = DriverInstaller.FixMacBookTrackpad(msg =>
                {
                    this.Invoke((MethodInvoker)delegate { UpdateStatus(msg); });
                });

                this.Invoke((MethodInvoker)delegate
                {
                    btnSmartFix.Enabled = true;
                    MessageBox.Show("MacBook Pro Trackpad Driver Action Completed!\r\n\r\n" + result,
                        "Trackpad Fix Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshDevicesAsync();
                });
            });
        }

        private void SelectAndScanRepository()
        {
            using (var fbd = new FolderBrowserDialog())
            {
                fbd.Description = "Select a folder, driver disk, or drive containing .INF driver packages to index:";
                fbd.ShowNewFolderButton = false;
                if (Directory.Exists(@"F:\Compiled Driver Disc (Full)"))
                    fbd.SelectedPath = @"F:\Compiled Driver Disc (Full)";

                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    string target = fbd.SelectedPath;
                    progressBar.Visible = true;
                    progressBar.Style = ProgressBarStyle.Continuous;
                    progressBar.Value = 0;

                    ThreadPool.QueueUserWorkItem(state =>
                    {
                        var newPkgs = RepositoryScanner.ScanRepository(target,
                            msg => { this.Invoke((MethodInvoker)delegate { UpdateStatus(msg); }); },
                            (current, total) =>
                            {
                                this.Invoke((MethodInvoker)delegate
                                {
                                    if (total > 0)
                                        progressBar.Value = Math.Min(100, (int)((current / (float)total) * 100));
                                });
                            });

                        lock (driverRepo)
                        {
                            driverRepo.AddRange(newPkgs);
                        }

                        this.Invoke((MethodInvoker)delegate
                        {
                            progressBar.Visible = false;
                            UpdateStatus(string.Format("Indexed {0} new driver packages from {1}. Total repository: {2}",
                                newPkgs.Count, target, driverRepo.Count));
                            if (lvDevices.SelectedItems.Count > 0)
                            {
                                LvDevices_SelectedIndexChanged(null, null);
                            }
                        });
                    });
                }
            }
        }

        private void ExportReport()
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "HTML Diagnostic Report (*.html)|*.html|Text Report (*.txt)|*.txt";
                sfd.FileName = string.Format("OmniDriver_Diagnostic_Report_{0:yyyyMMdd_HHmmss}.html", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    bool isHtml = sfd.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
                    if (isHtml)
                    {
                        string html = GenerateHtmlReport();
                        File.WriteAllText(sfd.FileName, html, Encoding.UTF8);
                    }
                    else
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine("=========================================================================");
                        sb.AppendLine("           OMNIDRIVER SYSTEM HARDWARE & DRIVER AUDIT REPORT              ");
                        sb.AppendLine("=========================================================================");
                        sb.AppendLine(string.Format("Edition:   {0}", AppConfig.EditionName));
                        sb.AppendLine(string.Format("Generated: {0}", DateTime.Now));
                        sb.AppendLine(string.Format("Total Devices Scanned: {0}", allDevices.Count));
                        sb.AppendLine();

                        foreach (var d in allDevices)
                        {
                            sb.AppendLine("-------------------------------------------------------------------------");
                            sb.AppendLine(string.Format("Device: {0}", d.Name));
                            sb.AppendLine(string.Format("Status: {0} (Code: {1})", d.StatusBadge, d.ConfigErrorCode));
                            sb.AppendLine(string.Format("Class: {0} ({1})", d.ClassName, d.ClassGuid));
                            sb.AppendLine(string.Format("Service: {0}", d.Service));
                            sb.AppendLine(string.Format("Device ID: {0}", d.DeviceId));
                            sb.AppendLine(string.Format("Current Driver: {0} v{1} ({2})", d.DriverProvider, d.DriverVersion, d.DriverDate));
                            if (d.UpperFilters.Count > 0) sb.AppendLine("UpperFilters: " + string.Join(", ", d.UpperFilters));
                            if (d.LowerFilters.Count > 0) sb.AppendLine("LowerFilters: " + string.Join(", ", d.LowerFilters));
                            sb.AppendLine("Hardware IDs:");
                            foreach (var hid in d.HardwareIds) sb.AppendLine("  - " + hid);
                            sb.AppendLine();
                        }

                        File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    }
                    MessageBox.Show("Report exported successfully to:\r\n" + sfd.FileName, "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private string GenerateHtmlReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html><head><meta charset='utf-8'><title>OmniDriver Hardware Diagnostic Report</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #12131C; color: #F0F4FF; margin: 0; padding: 24px; }");
            sb.AppendLine(".container { max-width: 1250px; margin: 0 auto; }");
            sb.AppendLine(".header { background: #1A1C2A; padding: 20px; border-radius: 12px; border: 1px solid #30344C; margin-bottom: 24px; }");
            sb.AppendLine(".title { font-size: 24px; font-weight: bold; color: #7AA2F7; margin-bottom: 6px; }");
            sb.AppendLine(".subtitle { font-size: 13.5px; color: #A5AFCD; }");
            sb.AppendLine("table { width: 100%; border-collapse: collapse; background: #1A1C2A; border-radius: 10px; overflow: hidden; border: 1px solid #30344C; }");
            sb.AppendLine("th { background: #202334; color: #A5AFCD; font-weight: 600; text-align: left; padding: 12px 14px; border-bottom: 1px solid #30344C; font-size: 13px; }");
            sb.AppendLine("td { padding: 12px 14px; border-bottom: 1px solid #24273A; font-size: 13px; vertical-align: top; }");
            sb.AppendLine("tr:hover { background: rgba(122, 162, 247, 0.05); }");
            sb.AppendLine(".badge-ok { background: rgba(115,218,150,0.18); color: #73DA96; padding: 3px 8px; border-radius: 4px; font-size: 12px; font-weight: bold; }");
            sb.AppendLine(".badge-err { background: rgba(255,110,120,0.22); color: #FF6E78; padding: 3px 8px; border-radius: 4px; font-size: 12px; font-weight: bold; }");
            sb.AppendLine(".badge-fall { background: rgba(255,175,75,0.2); color: #FFAF4B; padding: 3px 8px; border-radius: 4px; font-size: 12px; font-weight: bold; }");
            sb.AppendLine(".badge-phone { background: rgba(198,120,221,0.2); color: #C678DD; padding: 3px 8px; border-radius: 4px; font-size: 12px; font-weight: bold; }");
            sb.AppendLine(".badge-hidden { background: rgba(165,175,205,0.15); color: #A5AFCD; padding: 3px 8px; border-radius: 4px; font-size: 12px; }");
            sb.AppendLine(".mono { font-family: 'JetBrains Mono', Consolas, monospace; font-size: 11.5px; color: #73DA96; word-break: break-all; }");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine("<div class='container'>");
            sb.AppendLine("<div class='header'>");
            sb.AppendLine(string.Format("<div class='title'>{0} — System Hardware Diagnostic Audit</div>", EscapeHtml(AppConfig.EditionName)));
            sb.AppendLine(string.Format("<div class='subtitle'>Generated: {0} | Hardware Nodes: {1} | Platform: Windows {2} | Machine: {3}</div>",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), allDevices.Count, Environment.Is64BitOperatingSystem ? "x64" : "x86", EscapeHtml(Environment.MachineName)));
            sb.AppendLine("</div>");
            sb.AppendLine("<table><thead><tr><th>Device Name</th><th>Category / Status</th><th>Class</th><th>Service</th><th>Primary Hardware ID</th><th>Current Driver</th></tr></thead><tbody>");

            foreach (var d in allDevices)
            {
                string badgeClass = "badge-ok";
                if (!d.IsPresent) badgeClass = "badge-hidden";
                else if (d.HasProblem) badgeClass = "badge-err";
                else if (d.IsPhoneFlashingDevice) badgeClass = "badge-phone";
                else if (d.IsGenericFallback) badgeClass = "badge-fall";

                sb.Append("<tr>");
                sb.AppendFormat("<td><strong>{0}</strong></td>", EscapeHtml(d.Name));
                sb.AppendFormat("<td><span class='{0}'>{1}</span></td>", badgeClass, EscapeHtml(d.StatusBadge));
                sb.AppendFormat("<td>{0}</td>", EscapeHtml(d.ClassName ?? "-"));
                sb.AppendFormat("<td>{0}</td>", EscapeHtml(d.Service ?? "-"));
                sb.AppendFormat("<td class='mono'>{0}</td>", EscapeHtml(d.PrimaryHardwareId));
                sb.AppendFormat("<td>{0}<br><small style='color:#A5AFCD;'>v{1} ({2})</small></td>",
                    EscapeHtml(d.DriverProvider ?? "-"),
                    EscapeHtml(d.DriverVersion ?? "-"),
                    EscapeHtml(d.DriverDate ?? "-"));
                sb.AppendLine("</tr>");
            }

            sb.AppendLine("</tbody></table></div></body></html>");
            return sb.ToString();
        }

        private static string EscapeHtml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private void UpdateStatus(string text)
        {
            statusLabel.Text = text;
        }
    }
}
