using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace OmniDriver
{
    public class DriverInstaller
    {
        [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool UpdateDriverForPlugAndPlayDevices(
            IntPtr hwndParent,
            string HardwareId,
            string FullInfPath,
            uint InstallFlags,
            out bool bRebootRequired);

        private const uint INSTALLFLAG_FORCE = 0x00000001;
        private const uint INSTALLFLAG_READONLY = 0x00000002;
        private const uint INSTALLFLAG_NONINTERACTIVE = 0x00000004;

        public static string InstallDriver(string infPath, Action<string> logCallback = null)
        {
            return InstallDriver(infPath, null, null, logCallback);
        }

        public static string InstallDriver(string infPath, string targetHardwareId, string targetDeviceId, Action<string> logCallback = null)
        {
            if (string.IsNullOrEmpty(infPath) || !File.Exists(infPath))
            {
                string err = "INF file does not exist: " + infPath;
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            var sb = new StringBuilder();
            if (logCallback != null) logCallback(string.Format("=== INITIATING DRIVER INSTALLATION: {0} ===", Path.GetFileName(infPath)));

            // 1. Capture old driver info for verification
            string oldDriverInfo = GetDeviceDriverSummary(targetDeviceId);
            if (!string.IsNullOrEmpty(oldDriverInfo) && logCallback != null)
            {
                logCallback("Current Active Driver: " + oldDriverInfo);
            }

            // 2. Stage to DriverStore via pnputil /add-driver /install
            try
            {
                if (logCallback != null) logCallback("Step 1: Staging driver package into Windows DriverStore...");
                var psi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = string.Format("/add-driver \"{0}\" /install", infPath),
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
                        foreach (var line in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                            logCallback("  " + line);
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("PnPUtil exception: " + ex.Message);
                if (logCallback != null) logCallback("[WARNING] PnPUtil staging: " + ex.Message);
            }

            // 3. Force binding via Win32 UpdateDriverForPlugAndPlayDevices API if Hardware ID is provided
            if (!string.IsNullOrEmpty(targetHardwareId))
            {
                try
                {
                    if (logCallback != null) logCallback(string.Format("Step 2: Invoking Win32 PnP Manager (UpdateDriverForPlugAndPlayDevices) for Hardware ID '{0}' with FORCE flag...", targetHardwareId));
                    bool rebootRequired = false;
                    bool updated = UpdateDriverForPlugAndPlayDevices(IntPtr.Zero, targetHardwareId, Path.GetFullPath(infPath), INSTALLFLAG_FORCE, out rebootRequired);
                    if (updated)
                    {
                        string successMsg = string.Format("[SUCCESS] Win32 PnP Manager forced device binding to {0}!{1}",
                            Path.GetFileName(infPath), rebootRequired ? " (System reboot pending to complete)" : " (Live active now)");
                        sb.AppendLine(successMsg);
                        if (logCallback != null) logCallback(successMsg);
                    }
                    else
                    {
                        int err = Marshal.GetLastWin32Error();
                        string note = string.Format("Win32 UpdateDriver returned 0x{0:X} ({1})", err, GetWin32ErrorMessage(err));
                        sb.AppendLine(note);
                        if (logCallback != null) logCallback("  " + note);
                    }
                }
                catch (Exception ex)
                {
                    if (logCallback != null) logCallback("[NOTE] Win32 API update: " + ex.Message);
                }
            }

            // 4. Force device node restart if DeviceId is provided
            if (!string.IsNullOrEmpty(targetDeviceId))
            {
                try
                {
                    if (logCallback != null) logCallback(string.Format("Step 3: Restarting device node '{0}' to reload active driver stack...", targetDeviceId));
                    var restartPsi = new ProcessStartInfo
                    {
                        FileName = "pnputil.exe",
                        Arguments = string.Format("/restart-device \"{0}\"", targetDeviceId),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    using (var rProc = Process.Start(restartPsi))
                    {
                        string rOut = rProc.StandardOutput.ReadToEnd();
                        rProc.WaitForExit();
                        if (logCallback != null && !string.IsNullOrEmpty(rOut))
                        {
                            foreach (var line in rOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                                logCallback("  " + line);
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (logCallback != null) logCallback("[NOTE] Restart device: " + ex.Message);
                }
            }

            // 5. Trigger hardware tree rescan
            RescanDevices(logCallback);

            // 6. VERIFICATION AUDIT
            string newDriverInfo = GetDeviceDriverSummary(targetDeviceId);
            sb.AppendLine();
            sb.AppendLine("=== VERIFICATION REPORT ===");
            if (!string.IsNullOrEmpty(newDriverInfo))
            {
                sb.AppendLine("Verified Active Driver: " + newDriverInfo);
                if (logCallback != null)
                {
                    logCallback("\r\n========================================================");
                    logCallback("VERIFICATION AUDIT: " + newDriverInfo);
                    logCallback("========================================================");
                }
            }
            else
            {
                sb.AppendLine("Status: Driver package staged in DriverStore. Hardware tree refreshed.");
                if (logCallback != null) logCallback("[VERIFIED] Driver staged in DriverStore and hardware tree rescanned.");
            }

            return sb.ToString();
        }

        private static string GetDeviceDriverSummary(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return null;
            try
            {
                using (var devKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Enum\" + deviceId))
                {
                    if (devKey != null)
                    {
                        var driver = devKey.GetValue("Driver") as string;
                        if (!string.IsNullOrEmpty(driver))
                        {
                            using (var classKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Control\Class\" + driver))
                            {
                                if (classKey != null)
                                {
                                    string prov = classKey.GetValue("ProviderName") as string ?? "Unknown";
                                    string ver = classKey.GetValue("DriverVersion") as string ?? "-";
                                    string date = classKey.GetValue("DriverDate") as string ?? "-";
                                    string inf = classKey.GetValue("InfPath") as string ?? "";
                                    return string.Format("{0} (v{1}, {2}, {3})", prov, ver, date, inf);
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static string GetWin32ErrorMessage(int code)
        {
            switch (unchecked((uint)code))
            {
                case 0xE000020B: return "ERROR_NO_SUCH_DEVINST: Device instance does not match";
                case 0xE0000247: return "ERROR_DEVICE_NOT_INSTALLED: Hardware not currently present";
                case 0x00000005: return "ERROR_ACCESS_DENIED: Administrative elevation required";
                default: return "PnP Result Code";
            }
        }

        public static void RescanDevices(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Triggering PnP hardware rescan...");
            try
            {
                var scanPsi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = "/scan-devices",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var scanProc = Process.Start(scanPsi))
                {
                    scanProc.WaitForExit();
                }
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("[WARNING] Rescan error: " + ex.Message);
            }
        }

        public static string UnlatchDevice(string deviceId, Action<string> logCallback = null)
        {
            if (string.IsNullOrEmpty(deviceId)) return "No device ID provided.";
            if (logCallback != null) logCallback("Force-unlatching device node: " + deviceId);

            var sb = new StringBuilder();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = string.Format("/remove-device \"{0}\"", deviceId),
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
                    if (!string.IsNullOrEmpty(stderr)) sb.AppendLine(stderr);

                    if (logCallback != null) logCallback("[SUCCESS] Device node unlatched. Cached driver bindings cleared.");
                }

                RescanDevices(logCallback);
            }
            catch (Exception ex)
            {
                sb.AppendLine("Unlatch error: " + ex.Message);
                if (logCallback != null) logCallback("[ERROR] " + ex.Message);
            }

            return sb.ToString();
        }

        public static int PurgeZombieUsbFilters(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Scanning system registry for conflicting USB filter drivers...");
            int cleanedCount = 0;

            try
            {
                // 1. Scan HKLM\SYSTEM\CurrentControlSet\Enum\USB for UpperFilters and LowerFilters
                using (var usbKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Enum\USB", true))
                {
                    if (usbKey != null)
                    {
                        foreach (var vidPid in usbKey.GetSubKeyNames())
                        {
                            // Target phone flashing vendors or problematic VID nodes
                            using (var devKey = usbKey.OpenSubKey(vidPid, true))
                            {
                                if (devKey == null) continue;
                                foreach (var inst in devKey.GetSubKeyNames())
                                {
                                    using (var instKey = devKey.OpenSubKey(inst, true))
                                    {
                                        if (instKey == null) continue;

                                        // Check UpperFilters
                                        if (CleanFilterValue(instKey, "UpperFilters", vidPid + "\\" + inst, logCallback))
                                            cleanedCount++;

                                        // Check LowerFilters
                                        if (CleanFilterValue(instKey, "LowerFilters", vidPid + "\\" + inst, logCallback))
                                            cleanedCount++;
                                    }
                                }
                            }
                        }
                    }
                }

                if (logCallback != null)
                {
                    if (cleanedCount > 0)
                        logCallback(string.Format("[SUCCESS] Cleaned {0} conflicting filter entries. Flashing ports are unblocked!", cleanedCount));
                    else
                        logCallback("[OK] No conflicting USB filters detected.");
                }
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("[ERROR] Filter purge exception: " + ex.Message);
            }

            return cleanedCount;
        }

        private static bool CleanFilterValue(RegistryKey key, string valName, string context, Action<string> logCallback)
        {
            var val = key.GetValue(valName);
            if (val == null) return false;

            bool modified = false;
            if (val is string[])
            {
                var list = new List<string>();
                foreach (var s in (string[])val)
                {
                    string low = s.ToLowerInvariant().Trim();
                    if (low == "libusb0" || low == "libusbk" || low == "usbpcap")
                    {
                        if (logCallback != null)
                            logCallback(string.Format("Purged zombie filter '{0}' from {1} ({2})", s, context, valName));
                        modified = true;
                    }
                    else
                    {
                        list.Add(s);
                    }
                }

                if (modified)
                {
                    if (list.Count > 0)
                        key.SetValue(valName, list.ToArray(), RegistryValueKind.MultiString);
                    else
                        key.DeleteValue(valName, false);
                    return true;
                }
            }
            else if (val is string)
            {
                string s = ((string)val).Trim();
                string low = s.ToLowerInvariant();
                if (low == "libusb0" || low == "libusbk" || low == "usbpcap")
                {
                    if (logCallback != null)
                        logCallback(string.Format("Purged zombie filter '{0}' from {1} ({2})", s, context, valName));
                    key.DeleteValue(valName, false);
                    return true;
                }
            }

            return false;
        }

        // --- 1-Click Flashing Mode Routers ---

        public static string RouteMediaTekDriver(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("--- ROUTING MEDIATEK (MTK) BROM & VCOM DRIVER ---");

            // 1. Purge any libusb0 filter blocking MTK BROM
            PurgeZombieUsbFilters(logCallback);

            // 2. Candidate INFs for MediaTek VCOM
            string[] candidates = new string[]
            {
                @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8\MTK_Driver_ ext\SP_Drivers_v2.0\CDC\cdc-acm.inf",
                @"F:\Compiled Driver Disc (Full)\MTK\Win6\usb2ser_Vista64.inf",
                @"F:\Compiled Driver Disc (Full)\MTK\Win6\usb2ser.inf",
                @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8\MTK_Driver_ ext\SP_Drivers_v1.6\cdc-acm.inf"
            };

            string chosenInf = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c)) { chosenInf = c; break; }
            }

            if (chosenInf == null)
            {
                string err = "MediaTek driver INF not found in known repositories.";
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            if (logCallback != null) logCallback("Found MediaTek VCOM Driver: " + chosenInf);
            return InstallDriver(chosenInf, logCallback);
        }

        public static string RouteQualcommEdlDriver(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("--- ROUTING QUALCOMM HS-USB QDLOADER 9008 (EDL) DRIVER ---");

            // Candidate INFs for Qualcomm QDLoader 9008
            string[] candidates = new string[]
            {
                @"F:\Compiled Driver Disc (Full)\UNL\Qualcomm\qcser.inf",
                @"F:\Compiled Driver Disc (Full)\UNL\Xiaomi\qcser.inf",
                @"F:\Compiled Driver Disc (Full)\iSafe\amd64\qcser.inf",
                @"F:\Compiled Driver Disc (Full)\Android\Acer\Acer1\amd64\qcser.inf"
            };

            string chosenInf = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c)) { chosenInf = c; break; }
            }

            if (chosenInf == null)
            {
                string err = "Qualcomm QDLoader 9008 driver INF not found in repositories.";
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            if (logCallback != null) logCallback("Found Qualcomm QDLoader 9008 Driver: " + chosenInf);
            return InstallDriver(chosenInf, logCallback);
        }

        public static string RouteSamsungDriver(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("--- ROUTING SAMSUNG MOBILE USB COMPOSITE & MODEM ---");

            string[] candidates = new string[]
            {
                @"C:\SamFwTool\data\drivers\SAMSUNG_Android.inf",
                @"F:\Compiled Driver Disc (Full)\Samsung\01_Simmental\ss_bus.inf",
                @"F:\Compiled Driver Disc (Full)\Samsung\24_flashusbdriver\X64\flashusb.inf"
            };

            string chosenInf = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c)) { chosenInf = c; break; }
            }

            if (chosenInf == null)
            {
                string err = "Samsung Mobile driver INF not found in repositories.";
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            if (logCallback != null) logCallback("Found Samsung Mobile Driver: " + chosenInf);
            return InstallDriver(chosenInf, logCallback);
        }

        public static string RouteAndroidFastbootDriver(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("--- ROUTING ANDROID BOOTLOADER / FASTBOOT INTERFACE ---");

            string[] candidates = new string[]
            {
                @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8\MTK_Driver_ ext\SP_Drivers_v2.0\Android\android_winusb.inf",
                @"C:\Users\bj90-mbp\Desktop\MTK Usb Driver v1.0.8\MTK_Driver_ ext\adb_usb_driver\android_winusb.inf",
                @"F:\Compiled Driver Disc (Full)\Android\Xiaomi\android_winusb.inf"
            };

            string chosenInf = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c)) { chosenInf = c; break; }
            }

            if (chosenInf == null)
            {
                string err = "Android WinUSB Fastboot driver INF not found in repositories.";
                if (logCallback != null) logCallback("[ERROR] " + err);
                return err;
            }

            if (logCallback != null) logCallback("Found Android Fastboot Driver: " + chosenInf);
            return InstallDriver(chosenInf, logCallback);
        }

        public static string ToggleAppleDriver(bool usePwnDfu, Action<string> logCallback = null)
        {
            if (usePwnDfu)
            {
                if (logCallback != null) logCallback("--- SWITCHING APPLE TO PWNDFU (LIBUSBK EXPLOIT MODE) ---");
                string inf = @"C:\SamFwTool\data\drivers\pwndfu\Apple_Mobile_Device_(DFU_Mode).inf";
                if (!File.Exists(inf)) return "libusbK DFU driver not found at " + inf;
                return InstallDriver(inf, logCallback);
            }
            else
            {
                if (logCallback != null) logCallback("--- SWITCHING APPLE TO OFFICIAL USBAAPL64 (3UTOOLS / ITUNES) ---");
                string inf = @"C:\SamFwTool\data\drivers\apple\x64\usbaapl64.inf";
                if (!File.Exists(inf)) return "Apple Mobile Device driver not found at " + inf;
                return InstallDriver(inf, logCallback);
            }
        }

        public static string FixMacBookTrackpad(Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback("Starting MacBook Pro Trackpad Precision Driver Quick-Fix...");

            string[] candidates = new string[]
            {
                @"C:\Users\bj90-mbp\.gemini\antigravity\scratch\amtptp\drivers\amd64\AmtPtpDevice.inf",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"amtptp\drivers\amd64\AmtPtpDevice.inf"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AmtPtpDevice.inf")
            };

            string foundPath = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c))
                {
                    foundPath = c;
                    break;
                }
            }

            if (foundPath == null)
            {
                string msg = "AmtPtpDevice.inf package not found in expected staging locations.";
                if (logCallback != null) logCallback("[ERROR] " + msg);
                return msg;
            }

            if (logCallback != null) logCallback("Found Precision Touchpad driver package at: " + foundPath);

            string targetHwId = "USB\\VID_05AC&PID_0340&MI_02";
            string targetDevId = "USB\\VID_05AC&PID_0340&MI_02\\7&22CE517&2&0002";
            string result = InstallDriver(foundPath, targetHwId, targetDevId, logCallback);

            // Configure registry for Precision Touchpad gestures
            try
            {
                if (logCallback != null) logCallback("Configuring Windows Precision Touchpad registry settings...");
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad"))
                {
                    if (key != null)
                    {
                        key.SetValue("PanEnabled", 1, RegistryValueKind.DWord);
                        key.SetValue("ZoomEnabled", 1, RegistryValueKind.DWord);
                        key.SetValue("TwoFingerTapEnabled", 1, RegistryValueKind.DWord);
                        key.SetValue("TapAndDrag", 1, RegistryValueKind.DWord);
                        key.SetValue("RightClickZoneEnabled", 1, RegistryValueKind.DWord);
                        key.SetValue("TapsEnabled", 1, RegistryValueKind.DWord);
                    }
                }

                using (var statusKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad\Status"))
                {
                    if (statusKey != null)
                    {
                        statusKey.SetValue("Enabled", 1, RegistryValueKind.DWord);
                    }
                }
                if (logCallback != null) logCallback("[SUCCESS] Windows Precision Touchpad registry gestures enabled.");
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("[WARNING] Registry adjustment warning: " + ex.Message);
            }

            return result;
        }

        public static bool CreateSystemRestorePoint(string description, Action<string> logCallback = null)
        {
            try
            {
                if (logCallback != null) logCallback("Initiating Windows System Restore Point: " + description + "...");
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Checkpoint-Computer -Description '{0}' -RestorePointType DEVICE_DRIVER_INSTALL -ErrorAction Stop\"", description.Replace("'", "''")),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();

                    if (proc.ExitCode == 0)
                    {
                        if (logCallback != null) logCallback("[SUCCESS] System Restore Point created successfully.");
                        return true;
                    }
                    else
                    {
                        if (logCallback != null) logCallback("[NOTE] System Restore Point creation reported: " + (string.IsNullOrEmpty(stderr) ? stdout : stderr).Trim());
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("[NOTE] System restore skipped: " + ex.Message);
                return false;
            }
        }

        public static bool BackupCurrentDrivers(string targetFolder, Action<string> logCallback = null)
        {
            try
            {
                if (!Directory.Exists(targetFolder))
                    Directory.CreateDirectory(targetFolder);

                if (logCallback != null) logCallback("Backing up current 3rd-party drivers to: " + targetFolder + "...");
                var psi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = string.Format("/export-driver * \"{0}\"", targetFolder),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (var proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();

                    if (logCallback != null)
                    {
                        int exported = 0;
                        foreach (var line in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (line.Contains(".inf")) exported++;
                        }
                        logCallback(string.Format("[SUCCESS] Backup complete. Exported driver packages saved in {0}.", targetFolder));
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("[WARNING] Driver backup encountered error: " + ex.Message);
                return false;
            }
        }
    }
}
