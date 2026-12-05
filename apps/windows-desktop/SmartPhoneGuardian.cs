using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace OmniDriver
{
    public class SmartPhoneGuardian
    {
        private static SmartPhoneGuardian instance;
        public static SmartPhoneGuardian Instance
        {
            get
            {
                if (instance == null) instance = new SmartPhoneGuardian();
                return instance;
            }
        }

        public bool IsAutoGrabActive { get; set; }
        public DeviceItem LastDetectedPhone { get; private set; }
        public PhonePowerState CurrentState { get; private set; }

        public event Action<string, DeviceItem> OnPhoneStatusChanged;
        public event Action<string> OnLog;

        private SmartPhoneGuardian()
        {
            IsAutoGrabActive = true;
            CurrentState = PhonePowerState.Unknown;
        }

        public void Log(string msg)
        {
            if (OnLog != null) OnLog(msg);
        }

        public void ProcessDeviceArrival(Action onCompleted = null)
        {
            ThreadPool.QueueUserWorkItem(state =>
            {
                try
                {
                    Log("[GUARDIAN] USB device arrival event detected. Scanning for phone hardware...");
                    var devices = DeviceScanner.ScanDevices();
                    DeviceItem targetPhone = null;

                    // Prioritize phone flashing devices
                    foreach (var d in devices)
                    {
                        if (d.IsPhoneFlashingDevice && d.IsPresent)
                        {
                            targetPhone = d;
                            // Priority to EDL or BROM
                            if (d.PowerState == PhonePowerState.PoweredOff_Edl9008_Firehose ||
                                d.PowerState == PhonePowerState.PoweredOff_MtkBrom)
                            {
                                break;
                            }
                        }
                    }

                    if (targetPhone != null)
                    {
                        LastDetectedPhone = targetPhone;
                        CurrentState = targetPhone.PowerState;
                        HandleDetectedPhone(targetPhone);
                    }
                    else
                    {
                        Log("[GUARDIAN] Device arrival was not a recognized phone flashing interface.");
                    }
                }
                catch (Exception ex)
                {
                    Log("[GUARDIAN ERROR] Exception during arrival processing: " + ex.Message);
                }
                finally
                {
                    if (onCompleted != null) onCompleted();
                }
            });
        }

        private void HandleDetectedPhone(DeviceItem dev)
        {
            string statusMsg = "";
            bool grabActionTaken = false;

            switch (dev.PowerState)
            {
                case PhonePowerState.PoweredOff_Edl9008_Firehose:
                    statusMsg = string.Format("🎯 SNAPDRAGON 9008 EDL DETECTED ({0}) - Powered Off / Sahara Firehose Active!", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);

                    if (IsAutoGrabActive)
                    {
                        Log("[GUARDIAN] Auto-Grab active: Ensuring Qualcomm 9008 port is unlatched & bound to qcser.inf...");
                        DriverInstaller.PurgeZombieUsbFilters(msg => Log("  " + msg));
                        
                        if (dev.ConfigErrorCode == 28 || (dev.Name ?? "").ToUpperInvariant().Contains("QUSB_BULK"))
                        {
                            Log("[GUARDIAN] Force-binding Qualcomm QDLoader 9008 driver (qcser.inf)...");
                            DriverInstaller.RouteQualcommEdlDriver(msg => Log("  " + msg));
                        }

                        TuneComPortLatency(dev.DeviceId);
                        grabActionTaken = true;
                    }
                    break;

                case PhonePowerState.PoweredOff_MtkBrom:
                    statusMsg = string.Format("⚡ MEDIATEK BROM DETECTED ({0}) - Powered Off (3-Sec Handshake Window)!", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);

                    if (IsAutoGrabActive)
                    {
                        Log("[GUARDIAN] Fast Auto-Catch active: Stripping libusb0 filter and locking COM port...");
                        DriverInstaller.PurgeZombieUsbFilters(msg => Log("  " + msg));
                        DriverInstaller.RouteMediaTekDriver(msg => Log("  " + msg));
                        TuneComPortLatency(dev.DeviceId);
                        grabActionTaken = true;
                    }
                    break;

                case PhonePowerState.PoweredOff_MtkPreloader:
                    statusMsg = string.Format("⚡ MEDIATEK PRELOADER DETECTED ({0}) - Powered Off VCOM Active.", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);
                    break;

                case PhonePowerState.PoweredOn_MtpAdb:
                    statusMsg = string.Format("📱 PHONE IS POWERED ON ({0}) - MTP/ADB OS Active. (Reboot to EDL/Download needed for flashing)", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);
                    Log("[GUARDIAN] Smart Hint: Use 'Reboot to EDL 9008' button or Test Point while powered off.");
                    break;

                case PhonePowerState.SamsungDownload_Odin:
                    statusMsg = string.Format("📥 SAMSUNG ODIN DOWNLOAD MODE DETECTED ({0}) - Ready for Odin-compatible tools.", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);
                    break;

                case PhonePowerState.AndroidFastboot:
                    statusMsg = string.Format("🚀 ANDROID FASTBOOT BOOTLOADER DETECTED ({0})", dev.Name);
                    Log("[GUARDIAN] " + statusMsg);
                    break;

                default:
                    statusMsg = string.Format("📱 Phone interface detected: {0} ({1})", dev.Name, dev.FlashingMode);
                    Log("[GUARDIAN] " + statusMsg);
                    break;
            }

            if (grabActionTaken)
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
            }

            if (OnPhoneStatusChanged != null)
                OnPhoneStatusChanged(statusMsg, dev);
        }

        public static void TuneComPortLatency(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return;
            try
            {
                string regPath = @"SYSTEM\CurrentControlSet\Enum\" + deviceId + @"\Device Parameters";
                using (var key = Registry.LocalMachine.OpenSubKey(regPath, true))
                {
                    if (key != null)
                    {
                        key.SetValue("LatencyTimer", 1, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
                // ignore
            }
        }

        public static string FindAdbPath()
        {
            string[] searchPaths = new string[]
            {
                @"C:\SamFwTool\data\adb.exe",
                @"C:\Users\bj90-mbp\AppData\Local\Android\Sdk\platform-tools\adb.exe",
                @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8\MTK_Driver_ ext\adb_exe\adb.exe"
            };

            foreach (var p in searchPaths)
            {
                if (File.Exists(p)) return p;
            }

            // Check PATH
            return "adb.exe";
        }

        public static string ExecuteAdbCommand(string arguments, Action<string> logCallback = null)
        {
            string adb = FindAdbPath();
            if (logCallback != null) logCallback(string.Format("Executing ADB [{0}]: {1}...", Path.GetFileName(adb), arguments));

            var sb = new StringBuilder();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = adb,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();

                    sb.AppendLine(stdout);
                    if (!string.IsNullOrEmpty(stderr)) sb.AppendLine("STDERR: " + stderr);

                    if (logCallback != null)
                    {
                        foreach (var l in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                            logCallback(l);
                    }
                }
            }
            catch (Exception ex)
            {
                string err = "ADB execution error: " + ex.Message;
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            return sb.ToString();
        }

        public static string RebootToEdl(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Sending ADB command: 'reboot edl' to kick Snapdragon into 9008 mode...");
            return ExecuteAdbCommand("reboot edl", logCallback);
        }

        public static string RebootToDownload(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Sending ADB command: 'reboot download' for Samsung Odin mode...");
            return ExecuteAdbCommand("reboot download", logCallback);
        }

        public static string RebootToBootloader(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Sending ADB command: 'reboot bootloader' for Fastboot mode...");
            return ExecuteAdbCommand("reboot bootloader", logCallback);
        }

        public static string GetSnapdragonEdlGuide()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=========================================================================");
            sb.AppendLine("   QUALCOMM SNAPDRAGON 9008 EDL & FIREHOSE HARDWARE CONNECTION GUIDE     ");
            sb.AppendLine("=========================================================================");
            sb.AppendLine();
            sb.AppendLine("METHOD 1: ADB REBOOT (WHEN PHONE IS POWERED ON)");
            sb.AppendLine("  1. In phone Settings -> About Phone -> tap 'Build Number' 7 times.");
            sb.AppendLine("  2. In Developer Options -> Enable 'USB Debugging'.");
            sb.AppendLine("  3. Connect USB cable -> Click '⚡ Reboot to Qualcomm EDL 9008' in OmniDriver.");
            sb.AppendLine("  4. Screen goes black immediately and phone enumerates as QDLoader 9008.");
            sb.AppendLine();
            sb.AppendLine("METHOD 2: 910K EDL DEEP FLASH CABLE (WHEN PHONE IS POWERED OFF)");
            sb.AppendLine("  1. Power off Samsung Snapdragon completely.");
            sb.AppendLine("  2. Press and hold the EDL cable button (resistor switch).");
            sb.AppendLine("  3. Insert USB cable into PC while holding button for 5-7 seconds.");
            sb.AppendLine("  4. Release button. OmniDriver Auto-Grab will immediately latch the 9008 port!");
            sb.AppendLine();
            sb.AppendLine("METHOD 3: TEST POINT (TP) METHOD (DEAD / BRICKED / NO ADB)");
            sb.AppendLine("  1. Open back cover of phone. Disconnect battery flex cable.");
            sb.AppendLine("  2. Locate the two EDL Test Point gold pads (or TP to Motherboard Ground).");
            sb.AppendLine("  3. Short the two pads with metal tweezers.");
            sb.AppendLine("  4. Plug in USB cable while holding short for 2 seconds, then release tweezers.");
            sb.AppendLine("  5. Phone enters Qualcomm HS-USB QDLoader 9008 Firehose mode.");
            sb.AppendLine();
            sb.AppendLine("METHOD 4: MEDIATEK (MTK) BROM POWERED-OFF CATCH (3-SECOND WINDOW)");
            sb.AppendLine("  1. Power off MediaTek phone completely.");
            sb.AppendLine("  2. Press and hold Volume Down (or Volume Down + Volume Up).");
            sb.AppendLine("  3. Insert USB cable.");
            sb.AppendLine("  4. OmniDriver Auto-Catch grabs the BROM COM port in <100ms before it times out!");
            sb.AppendLine("=========================================================================");
            return sb.ToString();
        }
    }
}
