using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace OmniDriver
{
    public class SmartFixHubDialog : Form
    {
        private readonly Color BgDark = Color.FromArgb(18, 19, 28);
        private readonly Color CardBg = Color.FromArgb(26, 28, 42);
        private readonly Color CardBgLight = Color.FromArgb(36, 39, 58);
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 255);
        private readonly Color TextMuted = Color.FromArgb(165, 175, 205);
        private readonly Color AccentBlue = Color.FromArgb(122, 162, 247);
        private readonly Color AccentGreen = Color.FromArgb(115, 218, 150);
        private readonly Color AccentOrange = Color.FromArgb(255, 175, 75);
        private readonly Color AccentRed = Color.FromArgb(255, 110, 120);

        private List<DeviceItem> devices;
        private List<DriverPackage> repo;
        private Action onRefresh;

        public SmartFixHubDialog(List<DeviceItem> devices, List<DriverPackage> repo, Action onRefresh)
        {
            this.devices = devices ?? new List<DeviceItem>();
            this.repo = repo ?? new List<DriverPackage>();
            this.onRefresh = onRefresh;

            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "OmniDriver — Smart Auto-Fix & Diagnostics Hub";
            this.Size = new Size(680, 650);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 85,
                BackColor = CardBg,
                Padding = new Padding(20, 14, 20, 14)
            };

            var lblTitle = new Label
            {
                Text = "⚡ Smart Auto-Fix & Driver Diagnostics",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = AccentGreen,
                AutoSize = true,
                Location = new Point(18, 12)
            };

            var lblSubtitle = new Label
            {
                Text = "Select a repair action or let OmniDriver resolve driver conflicts automatically:",
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(20, 46)
            };

            topPanel.Controls.Add(lblTitle);
            topPanel.Controls.Add(lblSubtitle);

            var contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 16),
                BackColor = BgDark
            };

            int y = 8;
            int h = 76;
            int spacing = 12;

            // 0. Flagship: 1-Click Batch Driver Upgrade & Auto-Fix
            contentPanel.Controls.Add(CreateActionRow(
                "🚀 1-Click Batch Driver Upgrade & Auto-Fix Suite",
                "Automatically stages best WHQL/OEM drivers for all errors, fallbacks, and phone chipsets with Restore Point safety.",
                AccentGreen,
                "Launch Batch Suite",
                y,
                (s, e) => { this.Close(); new BatchUpgradeDialog(devices, repo, onRefresh).ShowDialog(); }
            ));
            y += h + spacing;

            // 1. Phone Repair Suite
            contentPanel.Controls.Add(CreateActionRow(
                "📱 Phone Repair & Flashing Mode Suite (UAT PRO & SamFw)",
                "Route MTK BROM/VCOM, Qualcomm 9008 EDL, Samsung Odin, Fastboot, Apple DFU.",
                AccentOrange,
                "Open Flashing Suite",
                y,
                (s, e) => { this.Close(); new PhoneRepairDialog(devices, onRefresh).ShowDialog(); }
            ));
            y += h + spacing;

            // 2. Zombie Filter Purge
            contentPanel.Controls.Add(CreateActionRow(
                "🧹 Clean Conflicting USB Filters (Unblock COM Ports)",
                "Purge zombie libusb0, libusbK, and usbaapl64 upper/lower filters trapping devices.",
                AccentRed,
                "Purge Filters Now",
                y,
                (s, e) => RunPurge()
            ));
            y += h + spacing;

            // 3. Trackpad Scroll Fix
            contentPanel.Controls.Add(CreateActionRow(
                "🖱️ MacBook Pro Precision Trackpad Re-Sync",
                "Restores two-finger scrolling, gestures, and Microsoft WHQL Precision Touchpad driver.",
                AccentBlue,
                "Restore Trackpad",
                y,
                (s, e) => RunTrackpad()
            ));
            y += h + spacing;

            // 4. Auto-Fix All Error Devices
            contentPanel.Controls.Add(CreateActionRow(
                "🔧 Quick Auto-Repair All Devices with Problems",
                "Scans system error codes (Code 28, Code 10, etc.) and stages best matching drivers immediately.",
                Color.FromArgb(140, 220, 170),
                "Quick Fix All",
                y,
                (s, e) => RunAutoFixAll()
            ));

            this.Controls.Add(contentPanel);
            this.Controls.Add(topPanel);
        }

        private Panel CreateActionRow(string title, string desc, Color accent, string btnText, int top, EventHandler onClick)
        {
            var p = new Panel
            {
                Location = new Point(0, top),
                Width = 624,
                Height = 76,
                BackColor = CardBg,
                Padding = new Padding(12)
            };

            var lblT = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = accent,
                Location = new Point(12, 10),
                AutoSize = true
            };

            var lblD = new Label
            {
                Text = desc,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                Location = new Point(14, 34),
                Width = 430,
                Height = 34
            };

            var btn = new Button
            {
                Text = btnText,
                BackColor = accent,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size = new Size(150, 36),
                Location = new Point(458, 20),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += onClick;

            p.Controls.Add(lblT);
            p.Controls.Add(lblD);
            p.Controls.Add(btn);
            return p;
        }

        private void RunPurge()
        {
            this.Cursor = Cursors.WaitCursor;
            ThreadPool.QueueUserWorkItem(state =>
            {
                int count = DriverInstaller.PurgeZombieUsbFilters();
                this.Invoke((MethodInvoker)delegate
                {
                    this.Cursor = Cursors.Default;
                    MessageBox.Show(string.Format("Filter purge complete!\r\nCleaned {0} conflicting filter entries.", count),
                        "Filter Purge", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (onRefresh != null) onRefresh();
                    this.Close();
                });
            });
        }

        private void RunTrackpad()
        {
            this.Cursor = Cursors.WaitCursor;
            ThreadPool.QueueUserWorkItem(state =>
            {
                string res = DriverInstaller.FixMacBookTrackpad();
                this.Invoke((MethodInvoker)delegate
                {
                    this.Cursor = Cursors.Default;
                    MessageBox.Show("Precision Trackpad fix applied successfully!\r\n\r\n" + res,
                        "Trackpad Restored", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (onRefresh != null) onRefresh();
                    this.Close();
                });
            });
        }

        private void RunAutoFixAll()
        {
            var problemDevs = new List<DeviceItem>();
            foreach (var d in devices)
            {
                if (d.HasProblem || d.IsGenericFallback)
                    problemDevs.Add(d);
            }

            if (problemDevs.Count == 0)
            {
                MessageBox.Show("No devices currently report errors or missing drivers!", "All Devices Healthy", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(string.Format("Found {0} devices needing attention.\r\nOmniDriver will cross-reference driver packages and attempt automatic installation.\r\n\r\nProceed?", problemDevs.Count),
                "Confirm Auto-Fix", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            this.Cursor = Cursors.WaitCursor;
            ThreadPool.QueueUserWorkItem(state =>
            {
                int fixedCount = 0;
                foreach (var d in problemDevs)
                {
                    var matches = MatchingEngine.FindMatches(d, repo);
                    if (matches.Count > 0 && matches[0].ConfidenceScore >= 70)
                    {
                        DriverInstaller.InstallDriver(matches[0].Package.InfPath);
                        fixedCount++;
                    }
                }

                this.Invoke((MethodInvoker)delegate
                {
                    this.Cursor = Cursors.Default;
                    MessageBox.Show(string.Format("Auto-Repair cycle completed.\r\nMatched and staged drivers for {0} of {1} devices.", fixedCount, problemDevs.Count),
                        "Repair Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (onRefresh != null) onRefresh();
                    this.Close();
                });
            });
        }
    }
}
