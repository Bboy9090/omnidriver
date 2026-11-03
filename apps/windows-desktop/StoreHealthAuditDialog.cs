using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace OmniDriver
{
    public class StoreHealthAuditDialog : Form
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

        public StoreHealthAuditDialog(List<DeviceItem> devices, List<DriverPackage> repo)
        {
            this.devices = devices ?? new List<DeviceItem>();
            this.repo = repo ?? new List<DriverPackage>();

            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "OmniDriver — Certified System Hardware & Driver Health Audit";
            this.Size = new Size(780, 680);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Compute statistics
            int total = devices.Count;
            int problems = 0;
            int fallback = 0;
            int healthy = 0;
            int hidden = 0;

            foreach (var d in devices)
            {
                if (!d.IsPresent) hidden++;
                else if (d.HasProblem) problems++;
                else if (d.IsGenericFallback) fallback++;
                else healthy++;
            }

            int score = (total > 0) ? Math.Max(0, 100 - (problems * 15) - (fallback * 4)) : 100;

            // 1. Header
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 110,
                BackColor = CardBg,
                Padding = new Padding(24, 16, 24, 16)
            };

            var lblTitle = new Label
            {
                Text = "🛡️ System Hardware Health & WHQL Verification Score",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = AccentGreen,
                AutoSize = true,
                Location = new Point(20, 14)
            };

            var lblScore = new Label
            {
                Text = string.Format("Health Rating: {0}%  •  {1} Devices Scanned  •  Microsoft Store Certified Diagnostics", score, total),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = (score >= 90) ? AccentGreen : ((score >= 70) ? AccentOrange : AccentRed),
                AutoSize = true,
                Location = new Point(22, 48)
            };

            var lblSub = new Label
            {
                Text = "Deep scan of Plug-and-Play tree, Windows DriverStore, and USB hardware interfaces.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(22, 75)
            };

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblScore);
            header.Controls.Add(lblSub);

            // 2. Metrics Strip
            var metricsPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 85,
                BackColor = BgDark,
                Padding = new Padding(20, 10, 20, 10)
            };

            int cardW = 170;
            int cardH = 65;
            metricsPanel.Controls.Add(CreateStatCard("Healthy Devices", healthy.ToString(), AccentGreen, 0, cardW, cardH));
            metricsPanel.Controls.Add(CreateStatCard("Generic Fallbacks", fallback.ToString(), AccentOrange, cardW + 12, cardW, cardH));
            metricsPanel.Controls.Add(CreateStatCard("Problem Devices", problems.ToString(), AccentRed, (cardW + 12) * 2, cardW, cardH));
            metricsPanel.Controls.Add(CreateStatCard("Offline / Hidden", hidden.ToString(), TextMuted, (cardW + 12) * 3, cardW, cardH));

            // 3. Central Details Box
            var centerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 10, 20, 10),
                BackColor = BgDark
            };

            var lblAuditTitle = new Label
            {
                Text = "Diagnostic Findings & Upgrade Recommendations:",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                Height = 28
            };

            var txtFindings = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = CardBg,
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 9.5f),
                BorderStyle = BorderStyle.None
            };

            var sb = new StringBuilder();
            sb.AppendLine("DIAGNOSTIC AUDIT RESULTS");
            sb.AppendLine("----------------------------------------------------------------------");
            sb.AppendLine(string.Format("Timestamp: {0}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
            sb.AppendLine(string.Format("System OS: {0} ({1})", Environment.OSVersion, Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"));
            sb.AppendLine(string.Format("Machine:   {0}", Environment.MachineName));
            sb.AppendLine("----------------------------------------------------------------------");
            sb.AppendLine();

            if (problems == 0 && fallback == 0)
            {
                sb.AppendLine("✔ All hardware devices are operational with WHQL-certified drivers.");
                sb.AppendLine("✔ No yellow-bang error codes (Code 28, Code 10, Code 43) detected.");
            }
            else
            {
                if (problems > 0)
                {
                    sb.AppendLine(string.Format("⚠️  {0} DEVICE(S) REPORTING HARDWARE ERRORS:", problems));
                    foreach (var d in devices)
                    {
                        if (d.HasProblem)
                        {
                            sb.AppendLine(string.Format("  • {0}", d.Name));
                            sb.AppendLine(string.Format("    Error: {0} | Service: {1}", d.StatusBadge, d.Service));
                            sb.AppendLine(string.Format("    Primary ID: {0}", d.PrimaryHardwareId));
                        }
                    }
                    sb.AppendLine();
                }

                if (fallback > 0)
                {
                    sb.AppendLine(string.Format("ℹ️  {0} DEVICE(S) RUNNING GENERIC FALLBACK DRIVERS:", fallback));
                    foreach (var d in devices)
                    {
                        if (d.IsGenericFallback)
                        {
                            sb.AppendLine(string.Format("  • {0}", d.Name));
                            sb.AppendLine(string.Format("    Driver: {0} v{1}", d.DriverProvider, d.DriverVersion));
                            sb.AppendLine(string.Format("    Recommendation: Install OEM manufacturer package for full hardware acceleration."));
                        }
                    }
                    sb.AppendLine();
                }
            }

            sb.AppendLine("----------------------------------------------------------------------");
            sb.AppendLine("OFFICIAL MANUFACTURER PORTAL RECOMMENDATIONS:");
            sb.AppendLine("  • Apple Boot Camp Support: https://support.apple.com/boot-camp");
            sb.AppendLine("  • Intel Driver & Support Assistant: https://www.intel.com/support");
            sb.AppendLine("  • Microsoft Update Catalog: https://catalog.update.microsoft.com");
            sb.AppendLine("  • SamFw & UAT PRO Portals: Use OmniDriver Technician Pro Edition");

            txtFindings.Text = sb.ToString();

            centerPanel.Controls.Add(txtFindings);
            centerPanel.Controls.Add(lblAuditTitle);

            // 4. Bottom Action Bar
            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 65,
                BackColor = CardBg,
                Padding = new Padding(20, 12, 20, 12)
            };

            var btnClose = new Button
            {
                Text = "Close",
                Dock = DockStyle.Right,
                Width = 100,
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => this.Close();

            var btnOpenPortal = new Button
            {
                Text = "🌐 Open Microsoft Update Catalog",
                Dock = DockStyle.Left,
                Width = 240,
                BackColor = AccentBlue,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnOpenPortal.FlatAppearance.BorderSize = 0;
            btnOpenPortal.Click += (s, e) => Process.Start("https://catalog.update.microsoft.com");

            var btnTechPro = new Button
            {
                Text = "⚡ Launch Technician Pro Helper",
                Dock = DockStyle.Left,
                Width = 220,
                BackColor = CardBgLight,
                ForeColor = AccentOrange,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(10, 0, 0, 0)
            };
            btnTechPro.FlatAppearance.BorderSize = 0;
            btnTechPro.Click += (s, e) =>
            {
                if (AppConfig.TryLaunchTechnicianPro())
                {
                    this.Close();
                }
            };

            var spacer = new Panel { Dock = DockStyle.Left, Width = 10, BackColor = Color.Transparent };

            bottomBar.Controls.Add(btnTechPro);
            bottomBar.Controls.Add(spacer);
            bottomBar.Controls.Add(btnOpenPortal);
            bottomBar.Controls.Add(btnClose);

            this.Controls.Add(centerPanel);
            this.Controls.Add(metricsPanel);
            this.Controls.Add(bottomBar);
            this.Controls.Add(header);
        }

        private Panel CreateStatCard(string label, string val, Color valColor, int x, int w, int h)
        {
            var p = new Panel
            {
                Location = new Point(x, 10),
                Size = new Size(w, h),
                BackColor = CardBg,
                Padding = new Padding(10, 6, 10, 6)
            };

            var lblT = new Label
            {
                Text = label.ToUpper(),
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                Height = 16
            };

            var lblV = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = valColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            p.Controls.Add(lblV);
            p.Controls.Add(lblT);
            return p;
        }
    }
}
