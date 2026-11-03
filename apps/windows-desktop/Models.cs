using System;
using System.Collections.Generic;

namespace OmniDriver
{
    public enum DeviceCategory
    {
        All,
        NeedsAttention,
        GenericFallback,
        UnknownOrError,
        HiddenOrDisconnected,
        PhoneFlashing,
        WorkingNormal
    }

    public enum PhonePowerState
    {
        Unknown,
        PoweredOn_MtpAdb,               // Device is ON (MTP/ADB in Android OS)
        PoweredOff_Edl9008_Firehose,    // Device is OFF in Qualcomm 9008 EDL (Sahara / Firehose ELF ready)
        PoweredOff_MtkBrom,             // Device is OFF in MediaTek BROM (Handshake 2-3s window)
        PoweredOff_MtkPreloader,        // Device is OFF in MediaTek Preloader VCOM
        SamsungDownload_Odin,           // Device in Samsung Odin / FRP Download mode (Loke)
        AndroidFastboot,                // Device in Android Fastboot Bootloader
        AppleDfuRecovery,               // Apple DFU or Recovery Mode
        Offline_WaitingForConnection    // Disconnected / Offline
    }

    public class DeviceItem
    {
        public string Name { get; set; }
        public string DeviceId { get; set; }
        public List<string> HardwareIds { get; set; }
        public List<string> CompatibleIds { get; set; }
        public string ClassName { get; set; }
        public string ClassGuid { get; set; }
        public string Manufacturer { get; set; }
        public string Service { get; set; }
        public string Status { get; set; }
        public int ConfigErrorCode { get; set; }
        public string ErrorDescription { get; set; }
        public string DriverProvider { get; set; }
        public string DriverVersion { get; set; }
        public string DriverDate { get; set; }
        public string InfName { get; set; }
        public bool IsPresent { get; set; }
        public bool IsGenericFallback { get; set; }
        public bool HasProblem { get; set; }

        // Mobile Phone Repair & Flashing Mode Extensions
        public bool IsPhoneFlashingDevice { get; set; }
        public string FlashingMode { get; set; }
        public string FlashingConflict { get; set; }
        public PhonePowerState PowerState { get; set; }
        public string Chipset { get; set; }
        public string HandshakeWindow { get; set; }
        public string RecommendedAction { get; set; }
        public List<string> UpperFilters { get; set; }
        public List<string> LowerFilters { get; set; }

        public DeviceItem()
        {
            HardwareIds = new List<string>();
            CompatibleIds = new List<string>();
            UpperFilters = new List<string>();
            LowerFilters = new List<string>();
            IsPresent = true;
            FlashingMode = "None";
            PowerState = PhonePowerState.Unknown;
            Chipset = "Standard";
            HandshakeWindow = "Persistent";
            RecommendedAction = "";
        }

        public string PrimaryHardwareId
        {
            get
            {
                if (HardwareIds != null && HardwareIds.Count > 0)
                    return HardwareIds[0];
                return DeviceId ?? string.Empty;
            }
        }

        public string StatusBadge
        {
            get
            {
                if (IsPhoneFlashingDevice && !string.IsNullOrEmpty(FlashingConflict))
                    return "⚠️ CONFLICT: " + FlashingConflict;
                if (IsPhoneFlashingDevice)
                {
                    string powerPrefix = "";
                    switch (PowerState)
                    {
                        case PhonePowerState.PoweredOff_Edl9008_Firehose: powerPrefix = "⚡ [OFF/EDL] "; break;
                        case PhonePowerState.PoweredOff_MtkBrom: powerPrefix = "⚡ [OFF/BROM] "; break;
                        case PhonePowerState.PoweredOff_MtkPreloader: powerPrefix = "⚡ [OFF/PRELOADER] "; break;
                        case PhonePowerState.PoweredOn_MtpAdb: powerPrefix = "📱 [ON/MTP] "; break;
                        case PhonePowerState.SamsungDownload_Odin: powerPrefix = "📥 [DOWNLOAD/ODIN] "; break;
                        case PhonePowerState.AndroidFastboot: powerPrefix = "🚀 [FASTBOOT] "; break;
                        case PhonePowerState.AppleDfuRecovery: powerPrefix = "🍏 [DFU/RECOVERY] "; break;
                        default: powerPrefix = "📱 "; break;
                    }
                    return powerPrefix + FlashingMode + " (" + (IsPresent ? "ONLINE" : "OFFLINE") + ")";
                }
                if (HasProblem) 
                    return "ERR: " + (string.IsNullOrEmpty(ErrorDescription) ? "Problem Code " + ConfigErrorCode : ErrorDescription);
                if (IsGenericFallback) 
                    return "GENERIC FALLBACK (Missing OEM Driver)";
                if (!IsPresent) 
                    return "DISCONNECTED / HIDDEN";
                return "OK";
            }
        }
    }

    public class DriverPackage
    {
        public string InfPath { get; set; }
        public string InfFileName { get; set; }
        public string Provider { get; set; }
        public string ClassName { get; set; }
        public string DriverDate { get; set; }
        public string DriverVersion { get; set; }
        public string CatalogFile { get; set; }
        public List<string> SupportedHardwareIds { get; set; }
        public List<string> SupportedCompatibleIds { get; set; }
        public List<string> DeviceDescriptions { get; set; }
        public bool IsSigned { get; set; }

        public DriverPackage()
        {
            SupportedHardwareIds = new List<string>();
            SupportedCompatibleIds = new List<string>();
            DeviceDescriptions = new List<string>();
        }

        public override string ToString()
        {
            return string.Format("{0} [{1}] v{2} ({3})", InfFileName, Provider, DriverVersion, DriverDate);
        }
    }

    public class DriverMatchResult
    {
        public DriverPackage Package { get; set; }
        public int ConfidenceScore { get; set; } // 0 to 100
        public string MatchType { get; set; }   // Exact, Core, Compatible, Miracle
        public string MatchedId { get; set; }
        public string Notes { get; set; }
    }
}
