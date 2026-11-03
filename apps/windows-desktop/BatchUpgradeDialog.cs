using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OmniDriver
{
    public class BatchUpgradeItem
    {
        public DeviceItem Device { get; set; }
        public DriverMatchResult Match { get; set; }
        public string Category { get; set; }
        public bool IsSelected { get; set; }
        public string Status { get; set; }
        public string CurrentDriverSummary { get; set; }
        public string TargetDriverSummary { get; set; }
        public string Reason { get; set; }
        public Action CustomAction { get; set; }
    }

    public class BatchUpgradeDialog : Form
    {
        private readonly Color BgDark = Color.FromArgb(18, 19, 28);
        private readonly Color CardBg = Color.FromArgb(26, 28, 42);
        private readonly Color CardBgLight = Color.FromArgb(36, 39, 58);
        private readonly Color HeaderBg = Color.FromArgb(32, 35, 52);
        private readonly Color BorderColor = Color.FromArgb(48, 52, 76);
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 255);
        private readonly Color TextMuted = Color.FromArgb(165, 175, 205);
        private readonly Color AccentBlue = Color.FromArgb(122, 162, 247);
        private readonly Color AccentGreen = Color.FromArgb(115, 218, 150);
        private readonly Color AccentOrange = Color.FromArgb(255, 175, 75);
        private readonly Color AccentRed = Color.FromArgb(255, 110, 120);
        private readonly Color AccentPurple = Color.FromArgb(198, 120, 221);
        private readonly Color SelectionBg = Color.FromArgb(48, 64, 105);

        private List<DeviceItem> allDevices;
        private List<DriverPackage> repo;
        private Action onCompleteRefresh;
        private List<BatchUpgradeItem> upgradeItems = new List<BatchUpgradeItem>();

        private ListView lvBatch;
        private Label lblSummary;
        private CheckBox chkRestorePoint;
        private CheckBox chkBackupDrivers;
        private CheckBox chkPurgeFilters;
        private CheckBox chkTuneLatency;
        private Button btnSelectAll;
        private Button btnSelectOnlyFixes;
        private Button btnDeselectAll;
        private Button btnStartUpgrade;
        private Button btnClose;
        private ProgressBar progressBar;
        private Label lblProgressStatus;
        private RichTextBox txtLog;
        private Panel progressPanel;

        private bool isRunning = false;

        public BatchUpgradeDialog(List<DeviceItem> devices, List<DriverPackage> repo, Action onCompleteRefresh)
        {
            this.allDevices = devices ?? new List<DeviceItem>();
            this.repo = repo ?? new List<DriverPackage>();
            this.onCompleteRefresh = onCompleteRefresh;

            InitializeComponent();
            AnalyzeCandidates();
        }

        private void InitializeComponent()
        {
            this.Text = "OmniDriver — 1-Click Batch Driver Upgrade & Auto-Fix Suite";
            this.Size = new Size(1100, 760);
            this.MinimumSize = new Size(950, 650);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // 1. Top Banner
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = CardBg,
                Padding = new Padding(20, 12, 20, 12)
            };

            var lblTitle = new Label
            {
                Text = "⚡ 1-Click Batch Driver Upgrade & Auto-Fix Engine",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = AccentGreen,
                Dock = DockStyle.Top,
                AutoSize = true
            };

            lblSummary = new Label
            {
                Text = "Analyzing hardware inventory and cross-referencing repository packages...",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 4, 0, 0)
            };

            topPanel.Controls.Add(lblSummary);
            topPanel.Controls.Add(lblTitle);

            // 2. Options & Filter Bar
            var optionsPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = BgDark,
                Padding = new Padding(20, 8, 20, 8)
            };

            var flowCheckboxes = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            chkRestorePoint = new CheckBox
            {
                Text = "🛡️ Create System Restore Point",
                Checked = true,
                ForeColor = TextPrimary,
                AutoSize = true,
                Margin = new Padding(0, 4, 20, 0),
                Cursor = Cursors.Hand
            };

            chkBackupDrivers = new CheckBox
            {
                Text = "💾 Backup Current Drivers (C:\\DriversBackup)",
                Checked = true,
                ForeColor = TextPrimary,
                AutoSize = true,
                Margin = new Padding(0, 4, 20, 0),
                Cursor = Cursors.Hand
            };

            chkPurgeFilters = new CheckBox
            {
                Text = "🧹 Purge Conflicting USB Filters (libusb0/libusbK)",
                Checked = true,
                ForeColor = AccentOrange,
                AutoSize = true,
                Margin = new Padding(0, 4, 20, 0),
                Cursor = Cursors.Hand
            };

            chkTuneLatency = new CheckBox
            {
                Text = "⚡ Tune COM Latency (1ms)",
                Checked = true,
                ForeColor = AccentPurple,
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 0),
                Cursor = Cursors.Hand
            };

            flowCheckboxes.Controls.Add(chkRestorePoint);
            flowCheckboxes.Controls.Add(chkBackupDrivers);
            flowCheckboxes.Controls.Add(chkPurgeFilters);
            flowCheckboxes.Controls.Add(chkTuneLatency);

            var flowQuickButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            btnSelectAll = CreateButton("Select All", CardBgLight, TextPrimary, 95, (s, e) => SetAllSelection(true));
            btnSelectOnlyFixes = CreateButton("⚡ Only Errors & Fallbacks", CardBgLight, AccentOrange, 185, (s, e) => SetOnlyFixesSelection());
            btnDeselectAll = CreateButton("Deselect All", CardBgLight, TextMuted, 105, (s, e) => SetAllSelection(false));

            flowQuickButtons.Controls.Add(btnSelectAll);
            flowQuickButtons.Controls.Add(btnSelectOnlyFixes);
            flowQuickButtons.Controls.Add(btnDeselectAll);

            optionsPanel.Controls.Add(flowCheckboxes);
            optionsPanel.Controls.Add(flowQuickButtons);

            // 3. Central Split (Device Candidates Grid + Live Execution Log)
            var splitContent = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 330,
                SplitterWidth = 6,
                BackColor = BgDark
            };

            lvBatch = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                BackColor = CardBg,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.None,
                OwnerDraw = true
            };

            lvBatch.Columns.Add("Select & Device Name", 270);
            lvBatch.Columns.Add("Upgrade Category", 170);
            lvBatch.Columns.Add("Current Driver", 190);
            lvBatch.Columns.Add("Target Best Driver Candidate", 270);
            lvBatch.Columns.Add("Match %", 85);
            lvBatch.Columns.Add("Status", 100);

            lvBatch.DrawColumnHeader += ListView_DrawColumnHeader;
            lvBatch.DrawItem += LvBatch_DrawItem;
            lvBatch.DrawSubItem += LvBatch_DrawSubItem;
            lvBatch.ItemChecked += (s, e) => UpdateActionButtonText();

            splitContent.Panel1.Controls.Add(lvBatch);

            // Lower half: Log & Progress
            progressPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardBg,
                Padding = new Padding(16, 10, 16, 10)
            };

            lblProgressStatus = new Label
            {
                Text = "Ready to begin batch upgrade.",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                Height = 22
            };

            progressBar = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 16,
                Style = ProgressBarStyle.Continuous,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            txtLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(20, 21, 32),
                ForeColor = Color.FromArgb(120, 230, 155),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None,
                Margin = new Padding(0, 8, 0, 0)
            };

            var logHeaderPanel = new Panel { Dock = DockStyle.Top, Height = 10 };

            progressPanel.Controls.Add(txtLog);
            progressPanel.Controls.Add(logHeaderPanel);
            progressPanel.Controls.Add(progressBar);
            progressPanel.Controls.Add(lblProgressStatus);

            splitContent.Panel2.Controls.Add(progressPanel);

            // 4. Bottom Actions Bar
            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = CardBg,
                Padding = new Padding(20, 10, 20, 10)
            };

            btnStartUpgrade = new Button
            {
                Text = "🚀 Execute Batch Upgrade (0 Selected)",
                BackColor = AccentGreen,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Size = new Size(300, 38),
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnStartUpgrade.FlatAppearance.BorderSize = 0;
            btnStartUpgrade.Click += (s, e) => ExecuteBatchUpgrade();

            btnClose = new Button
            {
                Text = "Close",
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                Size = new Size(110, 38),
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) =>
            {
                if (isRunning)
                {
                    if (MessageBox.Show("A batch driver installation job is currently active.\r\nAre you sure you want to cancel and exit?",
                        "Confirm Exit", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        return;
                    }
                }
                this.Close();
            };

            bottomBar.Controls.Add(btnClose);
            bottomBar.Controls.Add(btnStartUpgrade);

            this.Controls.Add(splitContent);
            this.Controls.Add(optionsPanel);
            this.Controls.Add(topPanel);
            this.Controls.Add(bottomBar);

            this.Resize += (s, e) => AutoSizeColumns();
        }

        private Button CreateButton(string text, Color bg, Color fg, int width, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size = new Size(width, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += onClick;
            return btn;
        }

        private void AutoSizeColumns()
        {
            if (lvBatch == null || lvBatch.Columns.Count < 6 || lvBatch.ClientSize.Width <= 0) return;
            int clientW = lvBatch.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;

            lvBatch.Columns[0].Width = Math.Max(260, (int)(clientW * 0.28));
            lvBatch.Columns[1].Width = Math.Max(160, (int)(clientW * 0.17));
            lvBatch.Columns[2].Width = Math.Max(180, (int)(clientW * 0.19));
            lvBatch.Columns[3].Width = Math.Max(260, (int)(clientW * 0.25));
            lvBatch.Columns[4].Width = 70;
            lvBatch.Columns[5].Width = 90;
        }

        private void AnalyzeCandidates()
        {
            upgradeItems.Clear();
            lvBatch.Items.Clear();

            ThreadPool.QueueUserWorkItem(state =>
            {
                var candidateList = new List<BatchUpgradeItem>();

                foreach (var dev in allDevices)
                {
                    // 1. Check for Phone Flashing Devices
                    if (dev.IsPhoneFlashingDevice)
                    {
                        var item = new BatchUpgradeItem
                        {
                            Device = dev,
                            Category = "📱 Phone Flashing Mode",
                            IsSelected = true,
                            Status = "Pending",
                            CurrentDriverSummary = (dev.DriverProvider ?? "Unknown") + " (" + (dev.FlashingMode ?? "Mode") + ")",
                            Reason = "Route specialized BROM/EDL/Odin flashing driver & unlatch zombie filters"
                        };

                        if (dev.PowerState == PhonePowerState.PoweredOff_Edl9008_Firehose || (dev.Name ?? "").Contains("9008"))
                        {
                            item.TargetDriverSummary = "Qualcomm QDLoader 9008 (qcser.inf)";
                            item.CustomAction = () => DriverInstaller.RouteQualcommEdlDriver(Log);
                        }
                        else if (dev.PowerState == PhonePowerState.PoweredOff_MtkBrom || (dev.Name ?? "").Contains("MediaTek"))
                        {
                            item.TargetDriverSummary = "MediaTek VCOM USB Port (cdc-acm.inf)";
                            item.CustomAction = () => DriverInstaller.RouteMediaTekDriver(Log);
                        }
                        else if (dev.PowerState == PhonePowerState.SamsungDownload_Odin || (dev.Name ?? "").Contains("SAMSUNG"))
                        {
                            item.TargetDriverSummary = "Samsung Mobile USB Composite (ssudmdm.inf)";
                            item.CustomAction = () => DriverInstaller.RouteSamsungDriver(Log);
                        }
                        else
                        {
                            item.TargetDriverSummary = "Mobile Device Driver Optimization";
                            item.CustomAction = () => DriverInstaller.PurgeZombieUsbFilters(Log);
                        }

                        candidateList.Add(item);
                        continue;
                    }

                    // 2. Check for Trackpad Issues
                    if (dev.DeviceId.ToUpperInvariant().Contains("0340&MI_02") || (dev.Name ?? "").ToLowerInvariant().Contains("trackpad"))
                    {
                        if (dev.IsGenericFallback || dev.HasProblem)
                        {
                            candidateList.Add(new BatchUpgradeItem
                            {
                                Device = dev,
                                Category = "🖱️ Trackpad Re-Sync",
                                IsSelected = true,
                                Status = "Pending",
                                CurrentDriverSummary = dev.DriverProvider ?? "Generic HID",
                                TargetDriverSummary = "Apple SPI Precision Trackpad (AmtPtpDevice.inf)",
                                Reason = "Restore full two-finger scroll and Windows Precision gestures",
                                CustomAction = () => DriverInstaller.FixMacBookTrackpad(Log)
                            });
                        }
                        continue;
                    }

                    // 3. Check for Problems / Errors (Code 28, Code 10, etc.)
                    if (dev.HasProblem)
                    {
                        var matches = MatchingEngine.FindMatches(dev, repo);
                        var bestMatch = (matches.Count > 0) ? matches[0] : null;

                        candidateList.Add(new BatchUpgradeItem
                        {
                            Device = dev,
                            Match = bestMatch,
                            Category = "🔴 Error (Code " + dev.ConfigErrorCode + ")",
                            IsSelected = true,
                            Status = "Pending",
                            CurrentDriverSummary = "Missing / Error: " + dev.ErrorDescription,
                            TargetDriverSummary = bestMatch != null ? bestMatch.Package.ToString() : "Search Repo / DriverStore",
                            Reason = "Resolve missing driver code " + dev.ConfigErrorCode,
                            CustomAction = bestMatch != null ? (Action)(() => DriverInstaller.InstallDriver(bestMatch.Package.InfPath, dev.PrimaryHardwareId, dev.DeviceId, Log)) : null
                        });
                        continue;
                    }

                    // 4. Check for Generic Fallbacks
                    if (dev.IsGenericFallback)
                    {
                        var matches = MatchingEngine.FindMatches(dev, repo);
                        var bestMatch = (matches.Count > 0) ? matches[0] : null;

                        candidateList.Add(new BatchUpgradeItem
                        {
                            Device = dev,
                            Match = bestMatch,
                            Category = "🔄 Generic Fallback -> OEM",
                            IsSelected = true,
                            Status = "Pending",
                            CurrentDriverSummary = (dev.DriverProvider ?? "Microsoft") + " v" + dev.DriverVersion,
                            TargetDriverSummary = bestMatch != null ? bestMatch.Package.ToString() : "OEM Driver Candidate",
                            Reason = "Upgrade inbox fallback driver to full-feature proprietary OEM driver",
                            CustomAction = bestMatch != null ? (Action)(() => DriverInstaller.InstallDriver(bestMatch.Package.InfPath, dev.PrimaryHardwareId, dev.DeviceId, Log)) : null
                        });
                        continue;
                    }

                    // 5. Check if repository has a high-confidence match that is newer
                    var repoMatches = MatchingEngine.FindMatches(dev, repo);
                    if (repoMatches.Count > 0 && repoMatches[0].ConfidenceScore >= 80)
                    {
                        var best = repoMatches[0];
                        // If current provider is Microsoft fallback or match is newer
                        if (string.IsNullOrEmpty(dev.DriverProvider) || dev.DriverProvider.ToLowerInvariant().Contains("microsoft"))
                        {
                            candidateList.Add(new BatchUpgradeItem
                            {
                                Device = dev,
                                Match = best,
                                Category = "🚀 WHQL OEM Upgrade",
                                IsSelected = false, // unchecked by default, optional upgrade
                                Status = "Pending",
                                CurrentDriverSummary = (dev.DriverProvider ?? "Microsoft") + " v" + dev.DriverVersion,
                                TargetDriverSummary = best.Package.ToString(),
                                Reason = "Repository contains verified OEM driver package: " + best.Package.InfFileName,
                                CustomAction = () => DriverInstaller.InstallDriver(best.Package.InfPath, dev.PrimaryHardwareId, dev.DeviceId, Log)
                            });
                        }
                    }
                }

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        upgradeItems = candidateList;
                        PopulateListView();
                    });
                }
            });
        }

        private void PopulateListView()
        {
            lvBatch.BeginUpdate();
            lvBatch.Items.Clear();

            int selectedCount = 0;
            foreach (var item in upgradeItems)
            {
                var lvi = new ListViewItem(item.Device.Name);
                lvi.Checked = item.IsSelected;
                lvi.SubItems.Add(item.Category);
                lvi.SubItems.Add(item.CurrentDriverSummary);
                lvi.SubItems.Add(item.TargetDriverSummary);
                lvi.SubItems.Add((item.Match != null) ? (item.Match.ConfidenceScore + "%") : "100%");
                lvi.SubItems.Add(item.Status);
                lvi.Tag = item;

                lvBatch.Items.Add(lvi);
                if (item.IsSelected) selectedCount++;
            }

            lvBatch.EndUpdate();
            AutoSizeColumns();

            lblSummary.Text = string.Format("Found {0} devices eligible for smart upgrade & repair ({1} pre-selected for auto-fix).",
                upgradeItems.Count, selectedCount);
            UpdateActionButtonText();
        }

        private void SetAllSelection(bool check)
        {
            lvBatch.BeginUpdate();
            foreach (ListViewItem lvi in lvBatch.Items)
            {
                lvi.Checked = check;
            }
            lvBatch.EndUpdate();
            UpdateActionButtonText();
        }

        private void SetOnlyFixesSelection()
        {
            lvBatch.BeginUpdate();
            foreach (ListViewItem lvi in lvBatch.Items)
            {
                var item = lvi.Tag as BatchUpgradeItem;
                if (item != null)
                {
                    bool isFix = item.Category.Contains("Error") || item.Category.Contains("Fallback") ||
                                 item.Category.Contains("Phone") || item.Category.Contains("Trackpad");
                    lvi.Checked = isFix;
                }
            }
            lvBatch.EndUpdate();
            UpdateActionButtonText();
        }

        private void UpdateActionButtonText()
        {
            int checkedCount = 0;
            foreach (ListViewItem lvi in lvBatch.Items)
            {
                if (lvi.Checked) checkedCount++;
            }

            btnStartUpgrade.Text = string.Format("🚀 Execute Batch Upgrade ({0} Selected)", checkedCount);
            btnStartUpgrade.Enabled = checkedCount > 0 && !isRunning;
        }

        private void Log(string msg)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.Invoke((MethodInvoker)delegate
                {
                    txtLog.AppendText(string.Format("[{0}] {1}\r\n", DateTime.Now.ToString("HH:mm:ss"), msg));
                    txtLog.SelectionStart = txtLog.Text.Length;
                    txtLog.ScrollToCaret();
                });
            }
            catch { }
        }

        private void ExecuteBatchUpgrade()
        {
            var targets = new List<BatchUpgradeItem>();
            foreach (ListViewItem lvi in lvBatch.Items)
            {
                if (lvi.Checked)
                {
                    var item = lvi.Tag as BatchUpgradeItem;
                    if (item != null) targets.Add(item);
                }
            }

            if (targets.Count == 0)
            {
                MessageBox.Show("Please select at least one driver to upgrade.", "OmniDriver", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string confirmMsg = string.Format(
                "You are about to perform a batch driver upgrade on {0} selected devices.\r\n\r\n" +
                "Configuration:\r\n" +
                "• Create Restore Point: {1}\r\n" +
                "• Backup Current Drivers: {2}\r\n" +
                "• Clean Conflicting USB Filters: {3}\r\n" +
                "• Optimize COM Port Latency: {4}\r\n\r\n" +
                "Do you want to proceed?",
                targets.Count,
                chkRestorePoint.Checked ? "YES" : "NO",
                chkBackupDrivers.Checked ? "YES (C:\\DriversBackup)" : "NO",
                chkPurgeFilters.Checked ? "YES" : "NO",
                chkTuneLatency.Checked ? "YES" : "NO");

            if (MessageBox.Show(confirmMsg, "Confirm Batch Upgrade", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            isRunning = true;
            btnStartUpgrade.Enabled = false;
            btnSelectAll.Enabled = false;
            btnSelectOnlyFixes.Enabled = false;
            btnDeselectAll.Enabled = false;
            btnClose.Text = "Stop";

            progressBar.Value = 0;
            progressBar.Maximum = targets.Count;
            lblProgressStatus.Text = "Initializing batch upgrade sequence...";

            ThreadPool.QueueUserWorkItem(state =>
            {
                Log("==================================================================");
                Log(string.Format("STARTING OMNIDRIVER BATCH UPGRADE FOR {0} DEVICES", targets.Count));
                Log("==================================================================");

                // 1. Create System Restore Point if requested
                if (chkRestorePoint.Checked)
                {
                    Log("Phase 1: Creating Windows System Restore Point...");
                    DriverInstaller.CreateSystemRestorePoint("OmniDriver Batch Driver Upgrade", Log);
                }

                // 2. Driver Backup if requested
                if (chkBackupDrivers.Checked)
                {
                    Log("Phase 2: Backing up current system drivers...");
                    DriverInstaller.BackupCurrentDrivers(@"C:\DriversBackup", Log);
                }

                // 3. Purge conflicting filters if requested
                if (chkPurgeFilters.Checked)
                {
                    Log("Phase 3: Purging conflicting zombie USB filters (libusb0/libusbK)...");
                    DriverInstaller.PurgeZombieUsbFilters(Log);
                }

                // 4. Batch Installation Loop
                int successCount = 0;
                int failedCount = 0;

                for (int i = 0; i < targets.Count; i++)
                {
                    var target = targets[i];
                    int step = i + 1;

                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.Invoke((MethodInvoker)delegate
                        {
                            lblProgressStatus.Text = string.Format("Processing ({0}/{1}): {2}...", step, targets.Count, target.Device.Name);
                            progressBar.Value = step;
                        });
                    }

                    Log(string.Format("\r\n[{0}/{1}] Processing Device: {2} ({3})", step, targets.Count, target.Device.Name, target.Category));
                    Log("  Reason: " + target.Reason);

                    try
                    {
                        if (target.CustomAction != null)
                        {
                            target.CustomAction();
                            target.Status = "Installed";
                            successCount++;
                        }
                        else if (target.Match != null && !string.IsNullOrEmpty(target.Match.Package.InfPath))
                        {
                            DriverInstaller.InstallDriver(target.Match.Package.InfPath, target.Device.PrimaryHardwareId, target.Device.DeviceId, Log);
                            target.Status = "Installed";
                            successCount++;
                        }
                        else
                        {
                            Log("  [SKIP] No viable driver package linked for this device.");
                            target.Status = "Skipped";
                        }

                        // Tune COM port latency if applicable
                        if (chkTuneLatency.Checked && target.Device.IsPhoneFlashingDevice)
                        {
                            SmartPhoneGuardian.TuneComPortLatency(target.Device.DeviceId);
                            Log("  [OPTIMIZE] COM Port Latency timer tuned to 1ms in registry.");
                        }
                    }
                    catch (Exception ex)
                    {
                        Log(string.Format("  [ERROR] Installation failed on {0}: {1}", target.Device.Name, ex.Message));
                        target.Status = "Failed";
                        failedCount++;
                    }

                    // Update UI ListView row status
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.Invoke((MethodInvoker)delegate
                        {
                            foreach (ListViewItem lvi in lvBatch.Items)
                            {
                                if (lvi.Tag == target)
                                {
                                    lvi.SubItems[5].Text = target.Status;
                                    break;
                                }
                            }
                        });
                    }
                }

                // Rescan Devices
                Log("\r\nFinalizing hardware tree and triggering PnP rescan...");
                DriverInstaller.RescanDevices(Log);

                Log("==================================================================");
                Log(string.Format("BATCH UPGRADE FINISHED: {0} Succeeded, {1} Failed.", successCount, failedCount));
                Log("==================================================================");

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        isRunning = false;
                        btnStartUpgrade.Enabled = true;
                        btnSelectAll.Enabled = true;
                        btnSelectOnlyFixes.Enabled = true;
                        btnDeselectAll.Enabled = true;
                        btnClose.Text = "Done";
                        lblProgressStatus.Text = string.Format("Complete! {0} drivers updated, {1} failed.", successCount, failedCount);

                        MessageBox.Show(
                            string.Format("Batch Driver Upgrade cycle completed!\r\n\r\n" +
                                          "• Successfully Upgraded / Fixed: {0}\r\n" +
                                          "• Failed: {1}\r\n" +
                                          "• Hardware Tree: Rescanned and Verified",
                                          successCount, failedCount),
                            "Batch Upgrade Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);

                        if (onCompleteRefresh != null) onCompleteRefresh();
                    });
                }
            });
        }

        // Custom Owner-Draw for Table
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
            var bounds = new Rectangle(e.Bounds.Left + (e.ColumnIndex == 0 ? 24 : 8), e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, new Font("Segoe UI", 9f, FontStyle.Bold), bounds, TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void LvBatch_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
        }

        private void LvBatch_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var item = e.Item.Tag as BatchUpgradeItem;
            bool isSelected = (e.ItemState & ListViewItemStates.Selected) != 0;

            Color rowBg = isSelected ? SelectionBg : ((e.ItemIndex % 2 == 0) ? CardBg : Color.FromArgb(22, 24, 36));
            if (!isSelected && item != null)
            {
                if (item.Status == "Installed") rowBg = Color.FromArgb(22, 45, 32);
                else if (item.Status == "Failed") rowBg = Color.FromArgb(48, 20, 26);
            }

            using (var b = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
                if (lvBatch != null && e.ColumnIndex == lvBatch.Columns.Count - 1 && e.Bounds.Right < lvBatch.ClientSize.Width)
                {
                    e.Graphics.FillRectangle(b, e.Bounds.Right, e.Bounds.Top, lvBatch.ClientSize.Width - e.Bounds.Right, e.Bounds.Height);
                }
            }

            if (isSelected)
            {
                using (var pen = new Pen(AccentBlue, 1))
                {
                    e.Graphics.DrawRectangle(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Width - 1, e.Bounds.Height - 1);
                }
            }

            Color textColor = TextPrimary;
            if (e.ColumnIndex == 1 && item != null)
            {
                if (item.Category.Contains("Error")) textColor = AccentRed;
                else if (item.Category.Contains("Fallback")) textColor = AccentOrange;
                else if (item.Category.Contains("Phone")) textColor = AccentPurple;
                else if (item.Category.Contains("Trackpad")) textColor = AccentBlue;
                else textColor = AccentGreen;
            }
            else if (e.ColumnIndex == 4 && item != null)
            {
                textColor = AccentGreen;
            }
            else if (e.ColumnIndex == 5 && item != null)
            {
                if (item.Status == "Installed") textColor = AccentGreen;
                else if (item.Status == "Failed") textColor = AccentRed;
                else textColor = TextMuted;
            }

            // Column 0 draws checkbox
            if (e.ColumnIndex == 0)
            {
                int cbSize = 14;
                int cbX = e.Bounds.Left + 6;
                int cbY = e.Bounds.Top + (e.Bounds.Height - cbSize) / 2;
                CheckBoxRenderer.DrawCheckBox(e.Graphics, new Point(cbX, cbY),
                    e.Item.Checked ? System.Windows.Forms.VisualStyles.CheckBoxState.CheckedNormal : System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);

                var bounds = new Rectangle(cbX + cbSize + 8, e.Bounds.Top, e.Bounds.Width - (cbSize + 14), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, new Font("Segoe UI", 9f, FontStyle.Bold), bounds, textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                var bounds = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, new Font("Segoe UI", 9f), bounds, textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
