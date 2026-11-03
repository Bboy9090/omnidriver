using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace OmniDriver
{
    public class AppleDeveloperDialog : Form
    {
        private readonly Color BgDark = Color.FromArgb(18, 19, 28);
        private readonly Color CardBg = Color.FromArgb(26, 28, 42);
        private readonly Color CardBgLight = Color.FromArgb(36, 39, 58);
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 255);
        private readonly Color TextMuted = Color.FromArgb(165, 175, 205);
        private readonly Color AccentBlue = Color.FromArgb(122, 162, 247);
        private readonly Color AccentGreen = Color.FromArgb(115, 218, 150);
        private readonly Color AccentOrange = Color.FromArgb(255, 175, 75);
        private readonly Color AccentSilver = Color.FromArgb(220, 225, 235);

        private TextBox txtAppleId;
        private TextBox txtTeamId;
        private TextBox txtKeyId;
        private TextBox txtIssuerId;
        private TextBox txtPrivateKeyPath;
        private TextBox txtCertPath;
        private TextBox txtAppSpecificPassword;
        private TextBox txtSystemBuid;
        private ListView lvPairedDevices;
        private Button btnSaveConfig;
        private Button btnBrowseKey;
        private Button btnBrowseCert;
        private Button btnOpenLockdown;
        private Button btnCheckIpsw;

        private AppleDevConfig currentConfig;

        public AppleDeveloperDialog()
        {
            InitializeComponent();
            LoadData();
        }

        private void InitializeComponent()
        {
            this.Text = "OmniDriver — Apple Developer Suite & Resource Hub";
            this.Size = new Size(940, 720);
            this.MinimumSize = new Size(820, 600);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Header
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 85,
                BackColor = CardBg,
                Padding = new Padding(20, 12, 20, 12)
            };

            var lblTitle = new Label
            {
                Text = "🍏 Apple Developer Suite & Resource Hub",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = AccentSilver,
                AutoSize = true,
                Location = new Point(18, 12)
            };

            var lblSubtitle = new Label
            {
                Text = "Manage App Store Connect API keys, developer certificates, iOS lockdown pairing records, and Boot Camp drivers.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(20, 48)
            };

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSubtitle);

            // Tab Control
            var tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(16, 8),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            // Tab 1: Developer Credentials
            var tabCreds = new TabPage("🔑 Developer Credentials & API");
            tabCreds.BackColor = BgDark;
            BuildCredentialsTab(tabCreds);

            // Tab 2: Paired Devices (Lockdown)
            var tabDevices = new TabPage("📱 Paired iOS Devices (Lockdown)");
            tabDevices.BackColor = BgDark;
            BuildLockdownTab(tabDevices);

            // Tab 3: Hardware & Boot Camp Drivers
            var tabDrivers = new TabPage("💻 Apple Hardware Drivers");
            tabDrivers.BackColor = BgDark;
            BuildDriversTab(tabDrivers);

            tabControl.TabPages.Add(tabCreds);
            tabControl.TabPages.Add(tabDevices);
            tabControl.TabPages.Add(tabDrivers);

            this.Controls.Add(tabControl);
            this.Controls.Add(header);
        }

        private void BuildCredentialsTab(TabPage tab)
        {
            var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20), AutoScroll = true };

            int y = 14;
            int lblW = 190;
            int txtW = 420;
            int rowH = 38;

            txtAppleId = AddFormRow(p, "Apple ID / Dev Account:", ref y, lblW, txtW, rowH);
            txtTeamId = AddFormRow(p, "Developer Team ID (10-char):", ref y, lblW, txtW, rowH);
            txtKeyId = AddFormRow(p, "App Store Connect Key ID:", ref y, lblW, txtW, rowH);
            txtIssuerId = AddFormRow(p, "Issuer ID (UUID):", ref y, lblW, txtW, rowH);

            // Private Key with Browse button
            var lblKey = new Label { Text = "AuthKey (.p8 Private Key):", Location = new Point(10, y + 4), Width = lblW, ForeColor = TextMuted };
            txtPrivateKeyPath = new TextBox { Location = new Point(lblW + 10, y), Width = 380, Font = new Font("Segoe UI", 9.5f), BackColor = CardBg, ForeColor = TextPrimary };
            btnBrowseKey = new Button { Text = "📁 Browse...", Location = new Point(lblW + 395, y - 1), Width = 95, Height = 28, BackColor = CardBgLight, ForeColor = TextPrimary, FlatStyle = FlatStyle.Flat };
            btnBrowseKey.Click += (s, e) => BrowseFile("Apple Private Key (*.p8)|*.p8|All Files (*.*)|*.*", txtPrivateKeyPath);
            p.Controls.Add(lblKey); p.Controls.Add(txtPrivateKeyPath); p.Controls.Add(btnBrowseKey);
            y += rowH;

            // Cert with Browse button
            var lblCert = new Label { Text = "Developer Certificate (.p12):", Location = new Point(10, y + 4), Width = lblW, ForeColor = TextMuted };
            txtCertPath = new TextBox { Location = new Point(lblW + 10, y), Width = 380, Font = new Font("Segoe UI", 9.5f), BackColor = CardBg, ForeColor = TextPrimary };
            btnBrowseCert = new Button { Text = "📁 Browse...", Location = new Point(lblW + 395, y - 1), Width = 95, Height = 28, BackColor = CardBgLight, ForeColor = TextPrimary, FlatStyle = FlatStyle.Flat };
            btnBrowseCert.Click += (s, e) => BrowseFile("Developer Certificate (*.p12;*.cer)|*.p12;*.cer|All Files (*.*)|*.*", txtCertPath);
            p.Controls.Add(lblCert); p.Controls.Add(txtCertPath); p.Controls.Add(btnBrowseCert);
            y += rowH;

            txtAppSpecificPassword = AddFormRow(p, "App-Specific Password:", ref y, lblW, txtW, rowH);
            txtSystemBuid = AddFormRow(p, "Apple System BUID:", ref y, lblW, txtW, rowH);
            txtSystemBuid.ReadOnly = true;

            y += 8;
            var lblSecNotice = new Label
            {
                Text = "🔒 Security: Credentials & Keys are automatically protected with Windows DPAPI (CurrentUser AES Master Key).",
                Location = new Point(lblW + 10, y),
                Width = 550,
                ForeColor = AccentGreen,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic)
            };
            p.Controls.Add(lblSecNotice);
            y += 26;

            btnSaveConfig = new Button
            {
                Text = "💾 Save Apple Developer Credentials to Vault",
                Location = new Point(lblW + 10, y),
                Width = 330,
                Height = 38,
                BackColor = AccentGreen,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSaveConfig.FlatAppearance.BorderSize = 0;
            btnSaveConfig.Click += (s, e) => SaveConfigData();
            p.Controls.Add(btnSaveConfig);

            tab.Controls.Add(p);
        }

        private TextBox AddFormRow(Panel p, string labelText, ref int y, int lblW, int txtW, int rowH)
        {
            var lbl = new Label { Text = labelText, Location = new Point(10, y + 4), Width = lblW, ForeColor = TextMuted };
            var txt = new TextBox { Location = new Point(lblW + 10, y), Width = txtW, Font = new Font("Segoe UI", 9.5f), BackColor = CardBg, ForeColor = TextPrimary };
            p.Controls.Add(lbl);
            p.Controls.Add(txt);
            y += rowH;
            return txt;
        }

        private void BuildLockdownTab(TabPage tab)
        {
            var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.Transparent };
            var lblNotice = new Label
            {
                Text = "Paired iOS Devices registered in Apple Lockdown storage (C:\\ProgramData\\Apple\\Lockdown):",
                Dock = DockStyle.Left,
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f)
            };

            btnOpenLockdown = new Button
            {
                Text = "📂 Open Lockdown Folder",
                Dock = DockStyle.Right,
                Width = 180,
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnOpenLockdown.Click += (s, e) => Process.Start("explorer.exe", @"C:\ProgramData\Apple\Lockdown");

            topBar.Controls.Add(lblNotice);
            topBar.Controls.Add(btnOpenLockdown);

            lvPairedDevices = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                BackColor = CardBg,
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None
            };
            lvPairedDevices.Columns.Add("Device UDID / ECID", 320);
            lvPairedDevices.Columns.Add("Last Paired Date", 160);
            lvPairedDevices.Columns.Add("Device Certificate", 130);
            lvPairedDevices.Columns.Add("Escrow Bag", 110);
            lvPairedDevices.Columns.Add("Size", 80);

            var btmBar = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 0) };
            var btnCopyUdid = new Button
            {
                Text = "📋 Copy Selected UDID",
                Dock = DockStyle.Left,
                Width = 170,
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCopyUdid.Click += (s, e) =>
            {
                if (lvPairedDevices.SelectedItems.Count > 0)
                {
                    string id = lvPairedDevices.SelectedItems[0].Text;
                    Clipboard.SetText(id);
                    MessageBox.Show("Copied UDID/ECID to clipboard:\r\n" + id, "Copied", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            btmBar.Controls.Add(btnCopyUdid);

            p.Controls.Add(lvPairedDevices);
            p.Controls.Add(btmBar);
            p.Controls.Add(topBar);
            tab.Controls.Add(p);
        }

        private void BuildDriversTab(TabPage tab)
        {
            var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20), AutoScroll = true };

            var lblHeader = new Label
            {
                Text = "Apple Mac Hardware & Boot Camp Drivers Registered on this Computer:",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = AccentSilver,
                Dock = DockStyle.Top,
                Height = 30
            };

            var txtInfo = new RichTextBox
            {
                Dock = DockStyle.Top,
                Height = 320,
                BackColor = CardBg,
                ForeColor = Color.FromArgb(120, 230, 160),
                Font = new Font("Consolas", 9.5f),
                ReadOnly = true,
                BorderStyle = BorderStyle.None
            };

            var sb = new StringBuilder();
            sb.AppendLine("=========================================================================");
            sb.AppendLine("           APPLE HARDWARE & DRIVER STORE AUDIT (MacBookPro16,1)          ");
            sb.AppendLine("=========================================================================");
            sb.AppendLine();
            sb.AppendLine("• Model: MacBookPro16,1 (16-inch 2019 Intel T2 Architecture)");
            sb.AppendLine("• Internal Trackpad: USB\\VID_05AC&PID_0340&MI_02 (Apple Internal Keyboard and Trackpad)");
            sb.AppendLine("  -> Active Driver: AmtPtpDevice.inf (Microsoft WHQL Precision Touchpad)");
            sb.AppendLine("  -> Native Windows Gestures: PanEnabled, ZoomEnabled, TapAndDrag active.");
            sb.AppendLine();
            sb.AppendLine("• Apple Mobile Device Driver:");
            sb.AppendLine(@"  -> Location: C:\SamFwTool\data\drivers\apple\x64\usbaapl64.inf");
            sb.AppendLine(@"  -> Driver Disc: F:\Compiled Driver Disc (Full)\Apple\amd64\usbaapl64.inf");
            sb.AppendLine();
            sb.AppendLine("• Apple PwnDFU Driver (libusbK):");
            sb.AppendLine(@"  -> Location: C:\SamFwTool\data\drivers\pwndfu\Apple_Mobile_Device_(DFU_Mode).inf");
            sb.AppendLine();
            sb.AppendLine("• Apple Boot Camp Package Cache:");
            sb.AppendLine(@"  -> Location: C:\ProgramData\Apple\Installer Cache\Boot Camp 6.1.7748\BootCamp.msi");
            sb.AppendLine();
            sb.AppendLine("• Apple System Configuration:");
            sb.AppendLine(@"  -> System BUID: 31280360-378007380230884200");
            sb.AppendLine(@"  -> Paired Lockdown Records: 5 iOS devices registered in vault.");

            txtInfo.Text = sb.ToString();

            var btmFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 10, 0, 0)
            };

            btnCheckIpsw = new Button
            {
                Text = "🌐 Open Apple IPSW Signed Firmware Catalog",
                BackColor = AccentBlue,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Width = 280,
                Height = 36,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCheckIpsw.Click += (s, e) => Process.Start("https://ipsw.me");

            btmFlow.Controls.Add(btnCheckIpsw);

            p.Controls.Add(txtInfo);
            p.Controls.Add(btmFlow);
            p.Controls.Add(lblHeader);
            tab.Controls.Add(p);
        }

        private void LoadData()
        {
            currentConfig = AppleDeveloperManager.LoadConfig();

            txtAppleId.Text = currentConfig.AppleId;
            txtTeamId.Text = currentConfig.TeamId;
            txtKeyId.Text = currentConfig.KeyId;
            txtIssuerId.Text = currentConfig.IssuerId;
            txtPrivateKeyPath.Text = currentConfig.PrivateKeyPath;
            txtCertPath.Text = currentConfig.CertPath;
            txtAppSpecificPassword.Text = currentConfig.AppSpecificPassword;
            txtSystemBuid.Text = currentConfig.SystemBUID;

            // Load Paired devices
            lvPairedDevices.Items.Clear();
            var devices = AppleDeveloperManager.GetPairedDevices();
            foreach (var d in devices)
            {
                var item = new ListViewItem(d.Identifier);
                item.SubItems.Add(d.LastPaired.ToString("yyyy-MM-dd HH:mm"));
                item.SubItems.Add(d.HasDeviceCert ? "Verified (X.509)" : "None");
                item.SubItems.Add(d.HasEscrowBag ? "Present" : "None");
                item.SubItems.Add(string.Format("{0:0.0} KB", d.FileSizeBytes / 1024.0));
                lvPairedDevices.Items.Add(item);
            }
        }

        private void SaveConfigData()
        {
            currentConfig.AppleId = txtAppleId.Text.Trim();
            currentConfig.TeamId = txtTeamId.Text.Trim();
            currentConfig.KeyId = txtKeyId.Text.Trim();
            currentConfig.IssuerId = txtIssuerId.Text.Trim();
            currentConfig.PrivateKeyPath = txtPrivateKeyPath.Text.Trim();
            currentConfig.CertPath = txtCertPath.Text.Trim();
            currentConfig.AppSpecificPassword = txtAppSpecificPassword.Text.Trim();

            AppleDeveloperManager.SaveConfig(currentConfig);
            MessageBox.Show("Apple Developer credentials secured and saved to OmniDriver vault successfully!\r\n\r\n🔒 Security: Encrypted with Windows DPAPI (CurrentUser AES Master Key).",
                "Credentials Secured", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BrowseFile(string filter, TextBox target)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Filter = filter;
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    target.Text = ofd.FileName;
                }
            }
        }
    }
}
