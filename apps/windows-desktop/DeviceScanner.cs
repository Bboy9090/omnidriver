using System;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32;

namespace OmniDriver
{
    public class DeviceScanner
    {
        public static List<DeviceItem> ScanDevices()
        {
            return ScanAllDevices(null);
        }

        public static List<DeviceItem> ScanAllDevices(Action<string> logCallback = null)
        {
            var list = new List<DeviceItem>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (logCallback != null) logCallback("Enumerating active PnP devices via CIM/WMI...");

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_PnPEntity"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            var item = new DeviceItem();
                            item.Name = obj["Name"] != null ? obj["Name"].ToString() : "Unknown Device";
                            item.DeviceId = obj["DeviceID"] != null ? obj["DeviceID"].ToString() : string.Empty;
                            item.Manufacturer = obj["Manufacturer"] != null ? obj["Manufacturer"].ToString() : "";
                            item.Service = obj["Service"] != null ? obj["Service"].ToString() : "";
                            item.Status = obj["Status"] != null ? obj["Status"].ToString() : "";
                            item.ClassGuid = obj["ClassGuid"] != null ? obj["ClassGuid"].ToString() : "";

                            if (obj["PNPClass"] != null)
                                item.ClassName = obj["PNPClass"].ToString();

                            if (obj["ConfigManagerErrorCode"] != null)
                            {
                                int code = 0;
                                int.TryParse(obj["ConfigManagerErrorCode"].ToString(), out code);
                                item.ConfigErrorCode = code;
                            }

                            if (obj["HardwareID"] != null)
                            {
                                string[] hwIds = obj["HardwareID"] as string[];
                                if (hwIds != null)
                                {
                                    foreach (var hid in hwIds)
                                    {
                                        if (!string.IsNullOrWhiteSpace(hid))
                                            item.HardwareIds.Add(hid.Trim());
                                    }
                                }
                            }

                            if (obj["CompatibleID"] != null)
                            {
                                string[] compIds = obj["CompatibleID"] as string[];
                                if (compIds != null)
                                {
                                    foreach (var cid in compIds)
                                    {
                                        if (!string.IsNullOrWhiteSpace(cid))
                                            item.CompatibleIds.Add(cid.Trim());
                                    }
                                }
                            }

                            item.IsPresent = true;
                            item.ErrorDescription = GetErrorCodeDescription(item.ConfigErrorCode);
                            item.HasProblem = item.ConfigErrorCode != 0;

                            // Detect Generic Fallback:
                            item.IsGenericFallback = CheckIfGenericFallback(item);

                            if (!string.IsNullOrEmpty(item.DeviceId))
                            {
                                seenIds.Add(item.DeviceId);
                                PopulateDriverDetailsFromRegistry(item);
                                AnalyzeFlashingStatus(item);
                                list.Add(item);
                            }
                        }
                        catch
                        {
                            // continue on single device error
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("Error querying WMI: " + ex.Message);
            }

            // Also check registry Enum to find hidden/disconnected devices:
            if (logCallback != null) logCallback("Scanning registry for hidden, offline, and flashing devices...");
            try
            {
                ScanRegistryForHiddenDevices(list, seenIds);
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("Error checking registry offline devices: " + ex.Message);
            }

            if (logCallback != null) logCallback(string.Format("Scan complete. Total devices: {0}", list.Count));
            return list;
        }

        private static bool CheckIfGenericFallback(DeviceItem item)
        {
            if (item.HasProblem) return false;

            string svc = (item.Service ?? "").ToLowerInvariant();
            string name = (item.Name ?? "").ToLowerInvariant();
            string devId = (item.DeviceId ?? "").ToUpperInvariant();
            string className = (item.ClassName ?? "").ToLowerInvariant();

            // 1. Ignore standard PCI infrastructure nodes (Host Bridge, Root Port, RAM Controller, SMBus)
            // that normally and correctly bind to Microsoft machine.inf:
            if (className == "system" || name.Contains("bridge") || name.Contains("root port") ||
                name.Contains("switch port") || name.Contains("ram controller") || name.Contains("smbus") ||
                name.Contains("thermal subsystem") || name.Contains("spi (flash) controller") ||
                name.Contains("pci standard") || name.Contains("system device"))
            {
                return false;
            }

            // 2. Apple Trackpad: check if it's running on generic mouse fallback (mouhid/msmouse)
            if (devId.Contains("VID_05AC&PID_0340"))
            {
                // If it's the USB parent node running AmtPtpDevice or already running precision touchpad:
                if (svc.Contains("amtptp") || (item.DriverProvider ?? "").ToLowerInvariant().Contains("bingxing"))
                    return false;

                // If it's the child collection and PrecisionTouchPad is active, it's operating normally:
                if (name.Contains("touch pad") || name.Contains("input configuration"))
                {
                    if (IsAmtPtpInstalled())
                        return false;
                }

                if (svc == "mouhid" || svc == "msmouse")
                    return true;
            }

            // 3. Display fallback:
            if (className == "display" && (svc == "basicdisplay" || svc == "basicrender" || name.Contains("microsoft basic display")))
            {
                return true;
            }

            // 4. Mouse / Touchpad fallback:
            if ((className == "mouse" || name.Contains("trackpad") || name.Contains("touchpad")) &&
                (svc == "mouhid" || svc == "msmouse") && (devId.Contains("05AC") || devId.Contains("046D") || devId.Contains("1532")))
            {
                return true;
            }

            // 5. High Definition Audio fallback:
            if ((className == "media" || className == "sound") && name.Contains("high definition audio") &&
                (item.DriverProvider ?? "").ToLowerInvariant().Contains("microsoft"))
            {
                return true;
            }

            // 6. Phone Flashing fallbacks:
            if (item.IsPhoneFlashingDevice && (svc == "usbser" || svc == "winusb" || string.IsNullOrEmpty(svc)) &&
                !string.IsNullOrEmpty(item.FlashingConflict))
            {
                return true;
            }

            return false;
        }

        private static bool IsAmtPtpInstalled()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\AmtPtpDeviceUsbKm"))
                {
                    if (key != null) return true;
                }
            }
            catch { }
            return false;
        }

        private static void PopulateDriverDetailsFromRegistry(DeviceItem item)
        {
            try
            {
                string subPath = "System\\CurrentControlSet\\Enum\\" + item.DeviceId;
                using (var key = Registry.LocalMachine.OpenSubKey(subPath))
                {
                    if (key != null)
                    {
                        ReadFiltersFromKey(key, item);

                        var driver = key.GetValue("Driver") as string;
                        if (!string.IsNullOrEmpty(driver))
                        {
                            using (var classKey = Registry.LocalMachine.OpenSubKey("System\\CurrentControlSet\\Control\\Class\\" + driver))
                            {
                                if (classKey != null)
                                {
                                    item.DriverProvider = classKey.GetValue("ProviderName") as string ?? "";
                                    item.DriverVersion = classKey.GetValue("DriverVersion") as string ?? "";
                                    item.DriverDate = classKey.GetValue("DriverDate") as string ?? "";
                                    item.InfName = classKey.GetValue("MatchingDeviceId") as string ??
                                                   classKey.GetValue("InfPath") as string ?? "";
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // ignored
            }
        }

        private static void ReadFiltersFromKey(RegistryKey key, DeviceItem item)
        {
            try
            {
                var up = key.GetValue("UpperFilters");
                if (up is string[])
                {
                    foreach (var u in (string[])up)
                        if (!string.IsNullOrWhiteSpace(u)) item.UpperFilters.Add(u.Trim());
                }
                else if (up is string && !string.IsNullOrWhiteSpace((string)up))
                {
                    item.UpperFilters.Add(((string)up).Trim());
                }

                var low = key.GetValue("LowerFilters");
                if (low is string[])
                {
                    foreach (var l in (string[])low)
                        if (!string.IsNullOrWhiteSpace(l)) item.LowerFilters.Add(l.Trim());
                }
                else if (low is string && !string.IsNullOrWhiteSpace((string)low))
                {
                    item.LowerFilters.Add(((string)low).Trim());
                }
            }
            catch
            {
                // ignored
            }
        }

        public static void AnalyzeFlashingStatus(DeviceItem item)
        {
            string idSearch = ((item.DeviceId ?? "") + " " + string.Join(" ", item.HardwareIds)).ToUpperInvariant();
            string name = (item.Name ?? "").ToUpperInvariant();
            string svc = (item.Service ?? "").ToLowerInvariant();

            // 1. Qualcomm Snapdragon (EDL 9008 / Firehose / Diagnostics)
            bool isQualcommHw = idSearch.Contains("VID_05C6") ||
                               idSearch.Contains("QUSB_BULK") ||
                               idSearch.Contains("QHSUSB") ||
                               idSearch.Contains("VID_04E8&PID_7001") || // Samsung Snapdragon Emergency Download
                               idSearch.Contains("VID_04E8&PID_6601") || // Samsung Diagnostics
                               name.Contains("QUALCOMM") ||
                               name.Contains("QDLOADER") ||
                               name.Contains("QUSB_BULK") ||
                               name.Contains("QHSUSB") ||
                               svc == "qcser" || svc == "qcusbser" || svc == "qdbusb";

            if (isQualcommHw)
            {
                item.IsPhoneFlashingDevice = true;
                item.Chipset = "Qualcomm Snapdragon";

                if (idSearch.Contains("PID_9008") || name.Contains("9008") || name.Contains("QUSB_BULK") || name.Contains("QHSUSB") || idSearch.Contains("PID_7001"))
                {
                    item.PowerState = PhonePowerState.PoweredOff_Edl9008_Firehose;
                    item.FlashingMode = "Qualcomm Snapdragon 9008 (EDL / Sahara Firehose)";
                    item.HandshakeWindow = "Sahara Handshake Active (Ready for Firehose ELF/MBN)";
                    item.RecommendedAction = "Device is in Powered-Off EDL 9008 Mode! Ready for Firehose flashing in UAT PRO / SamFwTool.";

                    if (item.ConfigErrorCode == 28 || name.Contains("QUSB_BULK") || string.IsNullOrEmpty(item.DriverProvider) || item.DriverProvider.Contains("Microsoft"))
                    {
                        item.FlashingConflict = "Latched as QUSB_BULK without QDLoader driver. Auto-Grab will force-bind qcser.inf.";
                        item.HasProblem = true;
                    }
                }
                else if (idSearch.Contains("PID_9006"))
                {
                    item.PowerState = PhonePowerState.PoweredOff_Edl9008_Firehose;
                    item.FlashingMode = "Qualcomm 9006 (Diagnostic / Raw Disk Mode)";
                    item.HandshakeWindow = "Persistent Raw Disk";
                    item.RecommendedAction = "Direct raw partition eMMC read/write mode.";
                }
                else if (idSearch.Contains("PID_900E") || idSearch.Contains("PID_9025") || idSearch.Contains("PID_9091") || idSearch.Contains("PID_9011"))
                {
                    item.PowerState = PhonePowerState.PoweredOn_MtpAdb;
                    item.FlashingMode = "Qualcomm HS-USB Diagnostics / Modem (Powered ON)";
                    item.HandshakeWindow = "Persistent COM Port";
                    item.RecommendedAction = "Modem / Diagnostic port active. To flash via Firehose, reboot to EDL 9008.";
                }
                else
                {
                    item.PowerState = PhonePowerState.Unknown;
                    item.FlashingMode = "Qualcomm Mobile Interface";
                }

                CheckFilterConflicts(item, "Qualcomm 9008 COM port");
                return;
            }

            // 2. MediaTek (MTK) (BROM / Preloader / DA / MTP)
            if (idSearch.Contains("VID_0E8D") || name.Contains("MEDIATEK") || name.Contains("MTK"))
            {
                item.IsPhoneFlashingDevice = true;
                item.Chipset = "MediaTek (MTK)";

                if (idSearch.Contains("PID_0003") || name.Contains("BOOTROM") || name.Contains("BROM"))
                {
                    item.PowerState = PhonePowerState.PoweredOff_MtkBrom;
                    item.FlashingMode = "MediaTek BROM Mode (Powered Off)";
                    item.HandshakeWindow = "Fleeting 1.5 - 3.0 Seconds Handshake Window!";
                    item.RecommendedAction = "Device is in Powered-Off BROM Mode! Auto-Grab Guardian will latch COM port immediately.";
                }
                else if (idSearch.Contains("PID_2000") || name.Contains("PRELOADER"))
                {
                    item.PowerState = PhonePowerState.PoweredOff_MtkPreloader;
                    item.FlashingMode = "MediaTek PreLoader USB VCOM Port";
                    item.HandshakeWindow = "Preloader Active";
                    item.RecommendedAction = "Preloader active. SP Flash Tool / UAT PRO can communicate.";
                }
                else if (idSearch.Contains("PID_2001") || name.Contains("DA USB"))
                {
                    item.PowerState = PhonePowerState.PoweredOff_MtkPreloader;
                    item.FlashingMode = "MediaTek DA USB VCOM Port";
                    item.HandshakeWindow = "Download Agent Handshake";
                }
                else if (idSearch.Contains("PID_201D") || idSearch.Contains("PID_2008"))
                {
                    item.PowerState = PhonePowerState.PoweredOn_MtpAdb;
                    item.FlashingMode = "MediaTek Android (Powered ON in MTP/ADB)";
                    item.RecommendedAction = "Phone is turned ON. To flash BROM, turn off device and hold Vol Down while inserting USB.";
                }
                else
                {
                    item.FlashingMode = "MediaTek Mobile Interface";
                }

                CheckFilterConflicts(item, "MediaTek VCOM / BROM port");
                return;
            }

            // 3. Samsung (Odin Download vs Powered ON MTP/ADB)
            if (idSearch.Contains("VID_04E8") || name.Contains("SAMSUNG MOBILE"))
            {
                item.IsPhoneFlashingDevice = true;
                item.Chipset = "Samsung (Snapdragon / Exynos)";

                if (idSearch.Contains("PID_685D") || name.Contains("CDC COMPOSITE") || name.Contains("MODEM"))
                {
                    item.PowerState = PhonePowerState.SamsungDownload_Odin;
                    item.FlashingMode = "Samsung Odin / FRP Download Mode (Loke)";
                    item.HandshakeWindow = "Persistent Download Mode";
                    item.RecommendedAction = "Ready for Samsung Odin / SamFwTool FRP flash.";
                }
                else if (idSearch.Contains("PID_6860"))
                {
                    item.PowerState = PhonePowerState.PoweredOn_MtpAdb;
                    item.FlashingMode = "Samsung Powered ON (MTP / Normal OS)";
                    item.HandshakeWindow = "Operating System Active";
                    item.RecommendedAction = "Phone is turned ON in MTP/ADB. To flash Snapdragon Firehose or MTK BROM, reboot to EDL or turn off.";
                }
                else
                {
                    item.PowerState = PhonePowerState.Unknown;
                    item.FlashingMode = "Samsung Mobile USB";
                }

                CheckFilterConflicts(item, "Samsung USB interface");
                return;
            }

            // 4. Android Fastboot & ADB
            if (idSearch.Contains("VID_18D1") || idSearch.Contains("VID_2717") || name.Contains("FASTBOOT") || name.Contains("BOOTLOADER"))
            {
                if (idSearch.Contains("PID_D00D") || name.Contains("FASTBOOT") || name.Contains("BOOTLOADER"))
                {
                    item.IsPhoneFlashingDevice = true;
                    item.Chipset = "Android Fastboot";
                    item.PowerState = PhonePowerState.AndroidFastboot;
                    item.FlashingMode = "Android Fastboot Bootloader Mode";
                    item.HandshakeWindow = "Persistent Bootloader";
                    item.RecommendedAction = "Fastboot protocol active. Ready for fastboot flash commands.";

                    if (item.ConfigErrorCode == 28 || item.IsGenericFallback)
                    {
                        item.FlashingConflict = "Missing WinUSB Fastboot interface. fastboot.exe shows 'waiting for device'.";
                        item.HasProblem = true;
                    }
                    return;
                }
                else if (idSearch.Contains("PID_4EE2") || idSearch.Contains("PID_4EE0") || name.Contains("ADB"))
                {
                    item.IsPhoneFlashingDevice = true;
                    item.PowerState = PhonePowerState.PoweredOn_MtpAdb;
                    item.FlashingMode = "Android ADB Interface (Powered ON)";
                    item.RecommendedAction = "ADB enabled. Can execute 1-click reboot to EDL or Download mode.";
                    return;
                }
            }

            // 5. Apple Mobile / DFU / Recovery
            if (idSearch.Contains("VID_05AC") && (idSearch.Contains("PID_1227") || idSearch.Contains("PID_1281") || idSearch.Contains("PID_12A8") || idSearch.Contains("PID_12AB")))
            {
                item.IsPhoneFlashingDevice = true;
                item.Chipset = "Apple Bionic / A-Series";

                if (idSearch.Contains("PID_1227"))
                {
                    item.PowerState = PhonePowerState.AppleDfuRecovery;
                    item.FlashingMode = "Apple Mobile Device (DFU Mode)";
                    item.HandshakeWindow = "Persistent DFU Handshake";
                }
                else if (idSearch.Contains("PID_1281"))
                {
                    item.PowerState = PhonePowerState.AppleDfuRecovery;
                    item.FlashingMode = "Apple Mobile Device (Recovery Mode)";
                }
                else
                {
                    item.PowerState = PhonePowerState.PoweredOn_MtpAdb;
                    item.FlashingMode = "Apple Mobile Device (Normal iOS)";
                }

                if ((item.Service ?? "").ToLowerInvariant().Contains("libusb"))
                {
                    item.FlashingConflict = "Latched in PwnDFU (libusbK). 3uTools/iTunes will not recognize device.";
                }
                return;
            }
        }

        private static void CheckFilterConflicts(DeviceItem item, string targetName)
        {
            foreach (var f in item.UpperFilters)
            {
                string fl = f.ToLowerInvariant();
                if (fl.Contains("libusb") || fl.Contains("winusb") || fl.Contains("usbpcap") || fl.Contains("usbaapl"))
                {
                    item.FlashingConflict = string.Format("UpperFilter '{0}' latched! Blocking {1} from flashing tool.", f, targetName);
                    item.HasProblem = true;
                }
            }
            foreach (var f in item.LowerFilters)
            {
                string fl = f.ToLowerInvariant();
                if (fl.Contains("libusb") || fl.Contains("winusb") || fl.Contains("usbpcap") || fl.Contains("usbaapl"))
                {
                    item.FlashingConflict = string.Format("LowerFilter '{0}' latched! Blocking {1} from flashing tool.", f, targetName);
                    item.HasProblem = true;
                }
            }
        }

        private static void ScanRegistryForHiddenDevices(List<DeviceItem> list, HashSet<string> seenIds)
        {
            string enumPath = "System\\CurrentControlSet\\Enum";
            using (var enumKey = Registry.LocalMachine.OpenSubKey(enumPath))
            {
                if (enumKey == null) return;
                foreach (var busName in enumKey.GetSubKeyNames())
                {
                    // Scan USB, PCI, HID, ACPI, BTHENUM
                    if (busName != "USB" && busName != "PCI" && busName != "HID" && busName != "ACPI" && busName != "BTHENUM")
                        continue;

                    using (var busKey = enumKey.OpenSubKey(busName))
                    {
                        if (busKey == null) continue;
                        foreach (var devSubKeyName in busKey.GetSubKeyNames())
                        {
                            using (var devKey = busKey.OpenSubKey(devSubKeyName))
                            {
                                if (devKey == null) continue;
                                foreach (var instName in devKey.GetSubKeyNames())
                                {
                                    string fullDevId = busName + "\\" + devSubKeyName + "\\" + instName;
                                    if (seenIds.Contains(fullDevId)) continue;

                                    using (var instKey = devKey.OpenSubKey(instName))
                                    {
                                        if (instKey == null) continue;
                                        string desc = instKey.GetValue("DeviceDesc") as string ??
                                                      instKey.GetValue("FriendlyName") as string;

                                        if (string.IsNullOrEmpty(desc)) continue;

                                        // Resolve @inf string if present
                                        if (desc.StartsWith("@"))
                                        {
                                            int semi = desc.IndexOf(';');
                                            if (semi > 0 && semi < desc.Length - 1)
                                                desc = desc.Substring(semi + 1);
                                        }

                                        var item = new DeviceItem();
                                        item.DeviceId = fullDevId;
                                        item.Name = desc;
                                        item.IsPresent = false; // Offline / Hidden
                                        item.ClassName = instKey.GetValue("Class") as string ?? "";
                                        item.ClassGuid = instKey.GetValue("ClassGUID") as string ?? "";
                                        item.Service = instKey.GetValue("Service") as string ?? "";

                                        ReadFiltersFromKey(instKey, item);

                                        var hwIds = instKey.GetValue("HardwareID") as string[];
                                        if (hwIds != null)
                                        {
                                            foreach (var h in hwIds)
                                                if (!string.IsNullOrWhiteSpace(h)) item.HardwareIds.Add(h.Trim());
                                        }

                                        var compIds = instKey.GetValue("CompatibleIDs") as string[];
                                        if (compIds != null)
                                        {
                                            foreach (var c in compIds)
                                                if (!string.IsNullOrWhiteSpace(c)) item.CompatibleIds.Add(c.Trim());
                                        }

                                        AnalyzeFlashingStatus(item);

                                        seenIds.Add(fullDevId);
                                        list.Add(item);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private static string GetErrorCodeDescription(int code)
        {
            switch (code)
            {
                case 0: return "Working properly";
                case 1: return "Device is not configured correctly (Code 1)";
                case 10: return "This device cannot start (Code 10)";
                case 18: return "Reinstall the drivers for this device (Code 18)";
                case 22: return "This device is disabled (Code 22)";
                case 28: return "The drivers for this device are not installed (Code 28)";
                case 31: return "This device is not working properly because Windows cannot load the drivers (Code 31)";
                case 39: return "Windows cannot load the device driver for this hardware (Code 39)";
                case 43: return "Windows has stopped this device because it has reported problems (Code 43)";
                case 45: return "Currently, this hardware device is not connected to the computer (Code 45)";
                default: return string.Format("Configuration Manager Error Code {0}", code);
            }
        }
    }
}
