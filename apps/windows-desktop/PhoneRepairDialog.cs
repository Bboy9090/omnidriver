using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace OmniDriver
{
    public class PhoneRepairDialog : Form
    {
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        private readonly Color BgDark = Color.FromArgb(18, 19, 28);
        private readonly Color CardBg = Color.FromArgb(26, 28, 42);
        private readonly Color CardBgLight = Color.FromArgb(36, 39, 58);
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 255);
        private readonly Color TextMuted = Color.FromArgb(165, 175, 205);
        private readonly Color AccentBlue = Color.FromArgb(122, 162, 247);
        private readonly Color AccentGreen = Color.FromArgb(115, 218, 150);
        private readonly Color AccentOrange = Color.FromArgb(255, 175, 75);
        private readonly Color AccentRed = Color.FromArgb(255, 110, 120);

        private Panel guardianPanel;
        private Label lblGuardianStatus;
        private CheckBox chkAutoGrab;
        private Button btnRebootEdl;
        private Button btnRebootOdin;
        private Button btnAutoGrab9008;
        private Button btnEdlGuide;

        private Panel bannerPanel;
        private Label lblBanner;
        private Button btnPurgeFilters;
        private ComboBox cbDevices;
        private Button btnUnlatchSelected;
        private RichTextBox txtLog;
        private FlowLayoutPanel presetFlow;
        private List<Panel> presetCards = new List<Panel>();
        private List<DeviceItem> allDevices;
        private Action onRefreshRequested;

        public PhoneRepairDialog(List<DeviceItem> devices, Action refreshCallback)
        {
            this.allDevices = devices ?? new List<DeviceItem>();
            this.onRefreshRequested = refreshCallback;
            InitializeComponent();
            CheckForConflicts();
            PopulateDeviceDropdown();
            UpdateGuardianDisplay();

            SmartPhoneGuardian.Instance.OnLog += AppendLog;
            SmartPhoneGuardian.Instance.OnPhoneStatusChanged += (msg, dev) =>
            {
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        UpdateGuardianDisplay();
                    });
                }
            };
        }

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
                                allDevices = DeviceScanner.ScanDevices();
                                CheckForConflicts();
                                PopulateDeviceDropdown();
                                UpdateGuardianDisplay();
                                if (onRefreshRequested != null) onRefreshRequested();
                            });
                        }
                    });
                }
            }
        }

        private void InitializeComponent()
        {
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Text = "OmniDriver — Smart Phone Repair & Firmware Flashing Router (Snapdragon 9008 & MTK BROM Edition)";
            this.Size = new Size(1100, 820);
            this.MinimumSize = new Size(760, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = BgDark;
            this.ForeColor = TextPrimary;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // 1. Header Panel (Auto-flowing, no overlapping labels)
            var header = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = CardBg,
                Padding = new Padding(20, 14, 20, 12)
            };

            var lblSubtitle = new Label
            {
                Text = "Snapdragon 9008 EDL Firehose • MediaTek BROM Auto-Catch • Samsung Odin • Real-Time Handshake Guardian",
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 4, 0, 0)
            };

            var lblTitle = new Label
            {
                Text = "📱 Phone Repair Suite & Smart Auto-Grabber",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = AccentOrange,
                Dock = DockStyle.Top,
                AutoSize = true
            };

            header.Controls.Add(lblSubtitle);
            header.Controls.Add(lblTitle);

            // 2. Real-Time Smart Auto-Grab Guardian Bar
            guardianPanel = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = CardBg,
                Padding = new Padding(16, 10, 16, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var guardianTop = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 6)
            };

            chkAutoGrab = new CheckBox
            {
                Text = "Auto-Grab Enabled",
                Checked = SmartPhoneGuardian.Instance.IsAutoGrabActive,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(10, 0, 0, 0)
            };
            chkAutoGrab.CheckedChanged += (s, e) =>
            {
                SmartPhoneGuardian.Instance.IsAutoGrabActive = chkAutoGrab.Checked;
                AppendLog("Auto-Grab Guardian set to: " + (chkAutoGrab.Checked ? "ACTIVE" : "DISABLED"));
            };

            lblGuardianStatus = new Label
            {
                Text = "🛡️ Auto-Grab Guardian: LISTENING (Plug in phone powered off or on. Sahara/BROM will be caught instantly!)",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AccentBlue,
                Dock = DockStyle.Fill,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            guardianTop.Controls.Add(lblGuardianStatus);
            guardianTop.Controls.Add(chkAutoGrab);

            var guardianActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            btnAutoGrab9008 = CreateSmallActionBtn("🎯 Force-Grab 9008 (qcser + 1ms)", AccentGreen, 230);
            btnAutoGrab9008.Click += (s, e) => RunAction("Qualcomm QDLoader 9008 Force-Grab", () =>
            {
                DriverInstaller.PurgeZombieUsbFilters(AppendLog);
                DriverInstaller.RouteQualcommEdlDriver(AppendLog);
            });

            btnRebootEdl = CreateSmallActionBtn("⚡ Reboot to EDL 9008 (ADB)", AccentOrange, 185);
            btnRebootEdl.Click += (s, e) => RunAction("ADB Reboot EDL", () => SmartPhoneGuardian.RebootToEdl(AppendLog));

            btnRebootOdin = CreateSmallActionBtn("📥 Reboot to Odin (ADB)", CardBgLight, 160);
            btnRebootOdin.Click += (s, e) => RunAction("ADB Reboot Download", () => SmartPhoneGuardian.RebootToDownload(AppendLog));

            btnEdlGuide = CreateSmallActionBtn("📖 Snapdragon Test Point Guide", CardBgLight, 205);
            btnEdlGuide.Click += (s, e) => ShowEdlGuide();

            guardianActions.Controls.Add(btnAutoGrab9008);
            guardianActions.Controls.Add(btnRebootEdl);
            guardianActions.Controls.Add(btnRebootOdin);
            guardianActions.Controls.Add(btnEdlGuide);

            guardianPanel.Controls.Add(guardianActions);
            guardianPanel.Controls.Add(guardianTop);

            // 3. Conflict Warning Banner
            bannerPanel = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(50, 25, 30),
                Padding = new Padding(15, 8, 15, 8),
                Visible = false
            };

            lblBanner = new Label
            {
                Text = "⚠️ Conflict Detected",
                ForeColor = AccentRed,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            btnPurgeFilters = new Button
            {
                Text = "🧹 Purge Filters & Fix Ports",
                BackColor = AccentRed,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Right,
                AutoSize = true,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnPurgeFilters.FlatAppearance.BorderSize = 0;
            btnPurgeFilters.Click += (s, e) => RunPurgeFilters();

            bannerPanel.Controls.Add(lblBanner);
            bannerPanel.Controls.Add(btnPurgeFilters);

            // 4. Main Body: Presets Grid, Unlatcher, Activity Console
            var mainContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 10, 16, 10),
                BackColor = BgDark
            };

            var presetsTitle = new Label
            {
                Text = "1-Click Flashing Mode Driver Routers (Force Assignment for UAT PRO & SamFwTool):",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            // Preset Buttons Flow Panel
            presetFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            presetCards.Clear();
            presetCards.Add(CreatePresetCard(
                "MediaTek (MTK)",
                "BROM & Preloader VCOM",
                "Unlatches libusb0 filters; binds MTK VCOM for UAT PRO & SP Flash Tool.",
                AccentOrange,
                "⚡ Route MTK VCOM",
                (s, e) => RunAction("MediaTek MTK VCOM", () => DriverInstaller.RouteMediaTekDriver(AppendLog))
            ));

            presetCards.Add(CreatePresetCard(
                "Qualcomm EDL",
                "HS-USB QDLoader 9008",
                "Unbinds QUSB_BULK; binds signed Qualcomm 9008 for UAT / QFIL / SamFw.",
                AccentBlue,
                "⚡ Route Qualcomm 9008",
                (s, e) => RunAction("Qualcomm QDLoader 9008", () => DriverInstaller.RouteQualcommEdlDriver(AppendLog))
            ));

            presetCards.Add(CreatePresetCard(
                "Samsung Odin / FRP",
                "CDC Composite & Modem",
                "Binds Samsung Mobile USB Composite & Modem for Odin-compatible firmware restore tools.",
                AccentGreen,
                "⚡ Route Samsung Modem",
                (s, e) => RunAction("Samsung Mobile USB", () => DriverInstaller.RouteSamsungDriver(AppendLog))
            ));

            presetCards.Add(CreatePresetCard(
                "Android Fastboot",
                "Bootloader Interface (WinUSB)",
                "Fixes 'waiting for device' in fastboot; binds signed WinUSB bootloader.",
                Color.FromArgb(180, 140, 255),
                "⚡ Route Fastboot",
                (s, e) => RunAction("Android Fastboot", () => DriverInstaller.RouteAndroidFastbootDriver(AppendLog))
            ));

            presetCards.Add(CreateAppleCard());

            foreach (var card in presetCards)
            {
                presetFlow.Controls.Add(card);
            }

            // Unlatcher Section
            var unlatchPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = CardBg,
                Padding = new Padding(12, 6, 12, 6),
                Margin = new Padding(0, 8, 0, 8)
            };

            var lblUnlatch = new Label
            {
                Text = "⚡ Force-Unlatch Driver:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 0, 8, 0)
            };

            cbDevices = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(20, 22, 34),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f)
            };

            btnUnlatchSelected = new Button
            {
                Text = "Force Unlatch",
                BackColor = AccentOrange,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Right,
                AutoSize = true,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnUnlatchSelected.FlatAppearance.BorderSize = 0;
            btnUnlatchSelected.Click += (s, e) => RunForceUnlatch();

            unlatchPanel.Controls.Add(cbDevices);
            unlatchPanel.Controls.Add(lblUnlatch);
            unlatchPanel.Controls.Add(btnUnlatchSelected);

            // Log Console Section
            var lblLogTitle = new Label
            {
                Text = "Real-Time Handshake & PnP Routing Activity Console:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 4)
            };

            txtLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(14, 15, 24),
                ForeColor = Color.FromArgb(140, 240, 180),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None,
                ReadOnly = true
            };

            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = CardBg,
                Padding = new Padding(12, 6, 12, 6)
            };

            var btnClearLog = new Button
            {
                Text = "Clear Console",
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Width = 110,
                Dock = DockStyle.Left,
                Cursor = Cursors.Hand
            };
            btnClearLog.FlatAppearance.BorderSize = 0;
            btnClearLog.Click += (s, e) => txtLog.Clear();

            var btnClose = new Button
            {
                Text = "Close",
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Width = 90,
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => this.Close();

            bottomBar.Controls.Add(btnClearLog);
            bottomBar.Controls.Add(btnClose);

            mainContainer.Controls.Add(txtLog);
            mainContainer.Controls.Add(lblLogTitle);
            mainContainer.Controls.Add(unlatchPanel);
            mainContainer.Controls.Add(presetFlow);
            mainContainer.Controls.Add(presetsTitle);

            this.Controls.Add(mainContainer);
            this.Controls.Add(bannerPanel);
            this.Controls.Add(guardianPanel);
            this.Controls.Add(header);
            this.Controls.Add(bottomBar);

            this.Resize += (s, e) => LayoutDialogResponsive();
            presetFlow.Resize += (s, e) => LayoutDialogResponsive();
            this.Load += (s, e) => LayoutDialogResponsive();
            LayoutDialogResponsive();
        }

        private Button CreateSmallActionBtn(string text, Color bg, int width)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = (bg == CardBgLight) ? TextPrimary : Color.Black,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size = new Size(width, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void UpdateGuardianDisplay()
        {
            DeviceItem activePhone = null;
            foreach (var d in allDevices)
            {
                if (d.IsPhoneFlashingDevice && d.IsPresent)
                {
                    activePhone = d;
                    if (d.PowerState == PhonePowerState.PoweredOff_Edl9008_Firehose ||
                        d.PowerState == PhonePowerState.PoweredOff_MtkBrom)
                        break;
                }
            }

            if (activePhone != null)
            {
                switch (activePhone.PowerState)
                {
                    case PhonePowerState.PoweredOff_Edl9008_Firehose:
                        guardianPanel.BackColor = Color.FromArgb(20, 55, 35);
                        lblGuardianStatus.ForeColor = AccentGreen;
                        lblGuardianStatus.Text = string.Format("🎯 SNAPDRAGON 9008 EDL DETECTED (Powered Off / Sahara Firehose Ready) • {0}", activePhone.Name);
                        btnRebootEdl.Visible = false;
                        btnAutoGrab9008.Text = "⚡ Force-Bind 9008 (qcser)";
                        break;

                    case PhonePowerState.PoweredOff_MtkBrom:
                        guardianPanel.BackColor = Color.FromArgb(45, 25, 65);
                        lblGuardianStatus.ForeColor = Color.FromArgb(210, 160, 255);
                        lblGuardianStatus.Text = string.Format("⚡ MEDIATEK BROM DETECTED (Powered Off - 3s Window) • {0}", activePhone.Name);
                        btnRebootEdl.Visible = false;
                        btnAutoGrab9008.Text = "⚡ Auto-Catch MTK BROM";
                        break;

                    case PhonePowerState.PoweredOn_MtpAdb:
                        guardianPanel.BackColor = Color.FromArgb(65, 45, 20);
                        lblGuardianStatus.ForeColor = AccentOrange;
                        lblGuardianStatus.Text = string.Format("📱 PHONE IS POWERED ON ({0}) - MTP/ADB Active. Click 'Reboot to EDL 9008' below.", activePhone.Name);
                        btnRebootEdl.Visible = true;
                        btnAutoGrab9008.Text = "⚡ Auto-Grab 9008";
                        break;

                    case PhonePowerState.SamsungDownload_Odin:
                        guardianPanel.BackColor = Color.FromArgb(20, 50, 45);
                        lblGuardianStatus.ForeColor = AccentGreen;
                        lblGuardianStatus.Text = string.Format("📥 SAMSUNG ODIN / FRP DOWNLOAD MODE (Loke) • {0}", activePhone.Name);
                        btnRebootEdl.Visible = false;
                        break;

                    default:
                        guardianPanel.BackColor = CardBg;
                        lblGuardianStatus.ForeColor = TextPrimary;
                        lblGuardianStatus.Text = string.Format("📱 Phone connected: {0} ({1})", activePhone.Name, activePhone.FlashingMode);
                        break;
                }
            }
            else
            {
                guardianPanel.BackColor = CardBg;
                lblGuardianStatus.ForeColor = AccentBlue;
                lblGuardianStatus.Text = "🛡️ Auto-Grab Guardian: LISTENING (Plug in phone powered off or on. Sahara/BROM will be caught instantly!)";
                btnRebootEdl.Visible = true;
            }
        }

        private void ShowEdlGuide()
        {
            string guide = SmartPhoneGuardian.GetSnapdragonEdlGuide();
            MessageBox.Show(guide, "Snapdragon 9008 EDL Connection Guide", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void LayoutDialogResponsive()
        {
            if (this.WindowState == FormWindowState.Minimized) return;

            if (lblGuardianStatus != null && chkAutoGrab != null)
            {
                int availW = Math.Max(220, this.ClientSize.Width - chkAutoGrab.Width - 60);
                lblGuardianStatus.MaximumSize = new Size(availW, 0);
            }

            if (lblBanner != null && btnPurgeFilters != null)
            {
                int bannerW = Math.Max(220, this.ClientSize.Width - btnPurgeFilters.Width - 60);
                lblBanner.MaximumSize = new Size(bannerW, 0);
            }

            LayoutPresetCards();
        }

        private void LayoutPresetCards()
        {
            if (presetFlow == null || presetCards.Count == 0) return;
            presetFlow.SuspendLayout();

            int availableWidth = presetFlow.ClientSize.Width - 10;
            if (availableWidth < 300) availableWidth = 300;

            int cols;
            if (availableWidth >= 1150)
                cols = 5;
            else if (availableWidth >= 700)
                cols = 3;
            else
                cols = 2;

            int spacing = 8;
            int cardWidth = (availableWidth - (spacing * (cols - 1))) / cols;
            if (cardWidth < 170) cardWidth = 170;

            float dpiScale = 1.0f;
            try
            {
                using (var g = this.CreateGraphics())
                {
                    dpiScale = Math.Max(1.0f, g.DpiY / 96.0f);
                }
            }
            catch { }

            int cardHeight = (int)(158 * dpiScale);

            foreach (var card in presetCards)
            {
                card.Size = new Size(cardWidth, cardHeight);
                card.Margin = new Padding(0, 0, spacing, spacing);
            }

            presetFlow.ResumeLayout(true);
        }

        private Panel CreatePresetCard(string brand, string mode, string desc, Color accent, string btnText, EventHandler onClick)
        {
            var p = new Panel
            {
                BackColor = CardBg,
                Padding = new Padding(12, 10, 12, 10)
            };

            var lblT = new Label
            {
                Text = brand,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = accent,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 2)
            };

            var lblM = new Label
            {
                Text = mode,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            var btn = new Button
            {
                Text = btnText,
                BackColor = accent,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Bottom,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += onClick;

            var lblD = new Label
            {
                Text = desc,
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill
            };

            p.Controls.Add(lblD);
            p.Controls.Add(btn);
            p.Controls.Add(lblM);
            p.Controls.Add(lblT);
            return p;
        }

        private Panel CreateAppleCard()
        {
            var p = new Panel
            {
                BackColor = CardBg,
                Padding = new Padding(12, 10, 12, 10)
            };

            var lblT = new Label
            {
                Text = "Apple iOS Mobile",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(220, 225, 235),
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 2)
            };

            var lblM = new Label
            {
                Text = "DFU USB Driver",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            var btnPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.Transparent
            };

            var btnNorm = new Button
            {
                Text = "🍏 Standard (usbaapl64)",
                BackColor = CardBgLight,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 27,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnNorm.FlatAppearance.BorderSize = 0;
            btnNorm.Click += (s, e) => RunAction("Apple Standard (usbaapl64)", () => DriverInstaller.ToggleAppleDriver(false, AppendLog));

            var btnPwn = new Button
            {
                Text = "⚡ DFU driver (libusbK)",
                BackColor = Color.FromArgb(255, 120, 180),
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Dock = DockStyle.Bottom,
                Height = 27,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnPwn.FlatAppearance.BorderSize = 0;
            btnPwn.Click += (s, e) => RunAction("Apple DFU driver (libusbK)", () => DriverInstaller.ToggleAppleDriver(true, AppendLog));

            btnPanel.Controls.Add(btnPwn);
            btnPanel.Controls.Add(btnNorm);

            var lblD = new Label
            {
                Text = "Switch the DFU-mode USB driver binding (driver only; no exploit or bypass).",
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill
            };

            p.Controls.Add(lblD);
            p.Controls.Add(btnPanel);
            p.Controls.Add(lblM);
            p.Controls.Add(lblT);
            return p;
        }

        private void CheckForConflicts()
        {
            foreach (var d in allDevices)
            {
                if (d.IsPhoneFlashingDevice && !string.IsNullOrEmpty(d.FlashingConflict))
                {
                    bannerPanel.Visible = true;
                    lblBanner.Text = "⚠️ " + d.FlashingConflict;
                    AppendLog("[WARNING] Conflicting driver / filter detected on: " + d.Name);
                    AppendLog("Details: " + d.FlashingConflict);
                    return;
                }
            }

            bannerPanel.Visible = false;
        }

        private void PopulateDeviceDropdown()
        {
            cbDevices.Items.Clear();
            foreach (var d in allDevices)
            {
                if (d.IsPhoneFlashingDevice || d.DeviceId.ToUpperInvariant().Contains("USB"))
                {
                    cbDevices.Items.Add(string.Format("{0} [{1}]", d.Name, d.DeviceId));
                }
            }
            if (cbDevices.Items.Count > 0)
                cbDevices.SelectedIndex = 0;
        }

        private void RunPurgeFilters()
        {
            btnPurgeFilters.Enabled = false;
            AppendLog("Starting automatic USB UpperFilters / LowerFilters purge...");

            ThreadPool.QueueUserWorkItem(state =>
            {
                int count = DriverInstaller.PurgeZombieUsbFilters(AppendLog);
                this.Invoke((MethodInvoker)delegate
                {
                    btnPurgeFilters.Enabled = true;
                    MessageBox.Show(string.Format("Successfully checked and purged {0} conflicting filters.\r\nFlashing COM ports unblocked for UAT PRO & SamFwTool.", count),
                        "Filter Purge Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    bannerPanel.Visible = false;
                    if (onRefreshRequested != null) onRefreshRequested();
                });
            });
        }

        private void RunForceUnlatch()
        {
            if (cbDevices.SelectedIndex < 0) return;
            string selectedText = cbDevices.SelectedItem.ToString();
            int bStart = selectedText.IndexOf('[');
            int bEnd = selectedText.LastIndexOf(']');
            if (bStart < 0 || bEnd < 0) return;
            string devId = selectedText.Substring(bStart + 1, bEnd - bStart - 1);

            if (MessageBox.Show("Force-unlatch device:\r\n\r\n" + devId + "\r\n\r\nThis drops Windows driver node caching so your flashing tool or driver can bind freshly. Proceed?",
                "Confirm Force Unlatch", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            btnUnlatchSelected.Enabled = false;
            ThreadPool.QueueUserWorkItem(state =>
            {
                DriverInstaller.UnlatchDevice(devId, AppendLog);
                this.Invoke((MethodInvoker)delegate
                {
                    btnUnlatchSelected.Enabled = true;
                    MessageBox.Show("Device node unlatched and PnP cache cleared!", "Unlatch Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (onRefreshRequested != null) onRefreshRequested();
                });
            });
        }

        private void RunAction(string actionName, Action action)
        {
            AppendLog(string.Format(">>> Executing: {0}...", actionName));
            ThreadPool.QueueUserWorkItem(state =>
            {
                try
                {
                    action();
                    this.Invoke((MethodInvoker)delegate
                    {
                        AppendLog(string.Format("<<< Finished: {0} successfully.", actionName));
                        MessageBox.Show(string.Format("{0} driver routing completed!\r\nYour flashing tool (UAT PRO / SamFwTool) can now open the device.", actionName),
                            "Action Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        if (onRefreshRequested != null) onRefreshRequested();
                    });
                }
                catch (Exception ex)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        AppendLog("[ERROR] " + ex.Message);
                        MessageBox.Show("Error executing action: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
            });
        }

        private void AppendLog(string text)
        {
            if (txtLog.InvokeRequired)
            {
                txtLog.Invoke((MethodInvoker)delegate { AppendLog(text); });
                return;
            }
            txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}\r\n", DateTime.Now, text));
            txtLog.SelectionStart = txtLog.Text.Length;
            txtLog.ScrollToCaret();
        }
    }
}
