using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace OmniDriver
{
    public class AppleDevConfig
    {
        public string AppleId { get; set; }
        public string TeamId { get; set; }
        public string KeyId { get; set; }
        public string IssuerId { get; set; }
        public string PrivateKeyPath { get; set; }
        public string CertPath { get; set; }
        public string AppSpecificPassword { get; set; }
        public string SystemBUID { get; set; }
        public bool IsEncryptedOnDisk { get; set; }

        public AppleDevConfig()
        {
            AppleId = "";
            TeamId = "";
            KeyId = "";
            IssuerId = "";
            PrivateKeyPath = "";
            CertPath = "";
            AppSpecificPassword = "";
            SystemBUID = "31280360-378007380230884200";
            IsEncryptedOnDisk = false;
        }
    }

    public class ApplePairedDevice
    {
        public string Identifier { get; set; }
        public string PlistPath { get; set; }
        public DateTime LastPaired { get; set; }
        public long FileSizeBytes { get; set; }
        public bool HasDeviceCert { get; set; }
        public bool HasEscrowBag { get; set; }
    }

    public class AppleDeveloperManager
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "apple_dev_config.json");
        private static readonly string DesktopConfigPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "apple_dev_config.json");
        private static readonly string LockdownPath = @"C:\ProgramData\Apple\Lockdown";
        private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("OmniDriver.AppleDev.DPAPI.Entropy.v2");

        public static AppleDevConfig LoadConfig()
        {
            var config = new AppleDevConfig();
            string targetPath = File.Exists(ConfigPath) ? ConfigPath : (File.Exists(DesktopConfigPath) ? DesktopConfigPath : null);

            try
            {
                if (targetPath != null && File.Exists(targetPath))
                {
                    string json = File.ReadAllText(targetPath);
                    config.AppleId = ExtractJsonValue(json, "AppleId");
                    config.TeamId = ExtractJsonValue(json, "TeamId");
                    config.KeyId = ExtractJsonValue(json, "KeyId");
                    config.IssuerId = ExtractJsonValue(json, "IssuerId");
                    config.PrivateKeyPath = DecryptIfNeeded(ExtractJsonValue(json, "PrivateKeyPath"));
                    config.CertPath = ExtractJsonValue(json, "CertPath");
                    config.AppSpecificPassword = DecryptIfNeeded(ExtractJsonValue(json, "AppSpecificPassword"));
                    config.SystemBUID = ExtractJsonValue(json, "SystemBUID");
                    config.IsEncryptedOnDisk = json.Contains("\"Encrypted\": true") || json.Contains("\"enc:");
                }
                else
                {
                    // Check environment variables as fallback
                    config.AppleId = Environment.GetEnvironmentVariable("APPLE_ID") ?? "";
                    config.TeamId = Environment.GetEnvironmentVariable("APPLE_TEAM_ID") ?? "";
                    config.KeyId = Environment.GetEnvironmentVariable("APP_STORE_CONNECT_KEY_ID") ?? "";
                    config.IssuerId = Environment.GetEnvironmentVariable("APP_STORE_CONNECT_ISSUER_ID") ?? "";
                    config.PrivateKeyPath = Environment.GetEnvironmentVariable("APPLE_PRIVATE_KEY_PATH") ?? "";
                }

                // Read SystemBUID if available from official Lockdown config
                string sysConfigPath = Path.Combine(LockdownPath, "SystemConfiguration.plist");
                if (File.Exists(sysConfigPath))
                {
                    string content = File.ReadAllText(sysConfigPath);
                    var match = Regex.Match(content, @"<key>SystemBUID</key>\s*<string>([^<]+)</string>");
                    if (match.Success)
                    {
                        config.SystemBUID = match.Groups[1].Value.Trim();
                    }
                }
            }
            catch
            {
                // return defaults
            }
            return config;
        }

        public static void SaveConfig(AppleDevConfig config)
        {
            if (config == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"_comment\": \"OmniDriver Apple Developer Credentials - Protected via Windows DPAPI\",");
            sb.AppendLine("  \"Encrypted\": true,");
            sb.AppendLine(string.Format("  \"AppleId\": \"{0}\",", EscapeJson(config.AppleId)));
            sb.AppendLine(string.Format("  \"TeamId\": \"{0}\",", EscapeJson(config.TeamId)));
            sb.AppendLine(string.Format("  \"KeyId\": \"{0}\",", EscapeJson(config.KeyId)));
            sb.AppendLine(string.Format("  \"IssuerId\": \"{0}\",", EscapeJson(config.IssuerId)));
            sb.AppendLine(string.Format("  \"PrivateKeyPath\": \"{0}\",", EscapeJson(EncryptString(config.PrivateKeyPath))));
            sb.AppendLine(string.Format("  \"CertPath\": \"{0}\",", EscapeJson(config.CertPath)));
            sb.AppendLine(string.Format("  \"AppSpecificPassword\": \"{0}\",", EscapeJson(EncryptString(config.AppSpecificPassword))));
            sb.AppendLine(string.Format("  \"SystemBUID\": \"{0}\"", EscapeJson(config.SystemBUID)));
            sb.AppendLine("}");

            string json = sb.ToString();
            try { File.WriteAllText(ConfigPath, json, Encoding.UTF8); } catch { }
            try { File.WriteAllText(DesktopConfigPath, json, Encoding.UTF8); } catch { }
            config.IsEncryptedOnDisk = true;
        }

        public static string EncryptString(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return "";
            try
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] cipherBytes = ProtectedData.Protect(plainBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
                return "enc:" + Convert.ToBase64String(cipherBytes);
            }
            catch
            {
                return plainText;
            }
        }

        public static string DecryptIfNeeded(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (!text.StartsWith("enc:")) return text;
            try
            {
                string b64 = text.Substring(4);
                byte[] cipherBytes = Convert.FromBase64String(b64);
                byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                return text;
            }
        }

        public static List<ApplePairedDevice> GetPairedDevices()
        {
            var list = new List<ApplePairedDevice>();
            if (!Directory.Exists(LockdownPath)) return list;

            try
            {
                foreach (var file in Directory.GetFiles(LockdownPath, "*.plist"))
                {
                    string fileName = Path.GetFileName(file);
                    if (fileName.Equals("SystemConfiguration.plist", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fi = new FileInfo(file);
                    string content = "";
                    try { content = File.ReadAllText(file); } catch { }

                    var dev = new ApplePairedDevice
                    {
                        Identifier = Path.GetFileNameWithoutExtension(file),
                        PlistPath = file,
                        LastPaired = fi.LastWriteTime,
                        FileSizeBytes = fi.Length,
                        HasDeviceCert = content.Contains("DeviceCertificate"),
                        HasEscrowBag = content.Contains("EscrowBag")
                    };
                    list.Add(dev);
                }
            }
            catch
            {
                // ignore
            }

            return list;
        }

        public static List<string> GetAppleDriverPackages()
        {
            var pkgs = new List<string>();

            // 1. Precision Touchpad
            string ptp = @"C:\Users\bj90-mbp\.gemini\antigravity\scratch\amtptp\drivers\amd64\AmtPtpDevice.inf";
            if (File.Exists(ptp)) pkgs.Add(ptp);

            // 2. Boot Camp
            string bc = @"C:\ProgramData\Apple\Installer Cache\Boot Camp 6.1.7748\BootCamp.msi";
            if (File.Exists(bc)) pkgs.Add(bc);

            // 3. Apple Mobile Device Support
            string mds = @"C:\Program Files\Common Files\Apple\Mobile Device Support\usbaapl64.inf";
            if (File.Exists(mds)) pkgs.Add(mds);

            // 4. SamFwTool Apple
            string samfwApple = @"C:\SamFwTool\data\drivers\apple\x64\usbaapl64.inf";
            if (File.Exists(samfwApple)) pkgs.Add(samfwApple);

            // 5. Driver Disc Apple
            string discApple = @"F:\Compiled Driver Disc (Full)\Apple\amd64\usbaapl64.inf";
            if (File.Exists(discApple)) pkgs.Add(discApple);

            return pkgs;
        }

        private static string ExtractJsonValue(string json, string key)
        {
            var match = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            if (match.Success) return match.Groups[1].Value.Replace("\\\\", "\\");
            return "";
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
