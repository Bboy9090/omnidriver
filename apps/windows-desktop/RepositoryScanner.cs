using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OmniDriver
{
    public class RepositoryScanner
    {
        public static List<DriverPackage> ScanRepository(string rootPath, Action<string> logCallback = null, Action<int, int> progressCallback = null)
        {
            var packages = new List<DriverPackage>();
            if (!Directory.Exists(rootPath))
            {
                if (logCallback != null) logCallback("Directory not found: " + rootPath);
                return packages;
            }

            if (logCallback != null) logCallback("Searching for .INF driver files in: " + rootPath);

            string[] infFiles = new string[0];
            try
            {
                infFiles = Directory.GetFiles(rootPath, "*.inf", SearchOption.AllDirectories);
            }
            catch (Exception ex)
            {
                if (logCallback != null) logCallback("Directory scan warning: " + ex.Message);
            }

            if (logCallback != null) logCallback(string.Format("Found {0} INF files. Parsing packages...", infFiles.Length));

            for (int i = 0; i < infFiles.Length; i++)
            {
                string file = infFiles[i];
                if (progressCallback != null && i % 10 == 0)
                {
                    progressCallback(i + 1, infFiles.Length);
                }

                try
                {
                    var pkg = ParseInfFile(file);
                    if (pkg != null && (pkg.SupportedHardwareIds.Count > 0 || pkg.SupportedCompatibleIds.Count > 0))
                    {
                        packages.Add(pkg);
                    }
                }
                catch
                {
                    // Ignore parse errors on individual files
                }
            }

            if (progressCallback != null) progressCallback(infFiles.Length, infFiles.Length);
            if (logCallback != null) logCallback(string.Format("Indexed {0} valid driver packages from {1}", packages.Count, rootPath));
            return packages;
        }

        public static DriverPackage ParseInfFile(string filePath)
        {
            if (!File.Exists(filePath)) return null;

            string content = "";
            try
            {
                // Windows INFs can be ANSI, UTF-8, or UTF-16 LE
                byte[] raw = File.ReadAllBytes(filePath);
                if (raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE)
                    content = Encoding.Unicode.GetString(raw);
                else
                    content = Encoding.Default.GetString(raw);
            }
            catch
            {
                return null;
            }

            var pkg = new DriverPackage();
            pkg.InfPath = filePath;
            pkg.InfFileName = Path.GetFileName(filePath);

            var stringsMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sections = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            string currentSection = "";
            using (var reader = new StringReader(content))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith(";"))
                        continue;

                    // Strip inline comment
                    int semi = line.IndexOf(';');
                    if (semi >= 0)
                        line = line.Substring(0, semi).Trim();

                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        currentSection = line.Substring(1, line.Length - 2).Trim();
                        if (!sections.ContainsKey(currentSection))
                            sections[currentSection] = new List<string>();
                        continue;
                    }

                    if (!string.IsNullOrEmpty(currentSection))
                    {
                        if (!sections.ContainsKey(currentSection))
                            sections[currentSection] = new List<string>();
                        sections[currentSection].Add(line);
                    }
                }
            }

            // Parse [Strings] section
            foreach (var kvp in sections)
            {
                if (kvp.Key.StartsWith("Strings", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var sline in kvp.Value)
                    {
                        int eq = sline.IndexOf('=');
                        if (eq > 0)
                        {
                            string k = sline.Substring(0, eq).Trim().Trim('%');
                            string v = sline.Substring(eq + 1).Trim().Trim('"');
                            stringsMap[k] = v;
                        }
                    }
                }
            }

            // Parse [Version]
            if (sections.ContainsKey("Version"))
            {
                foreach (var vline in sections["Version"])
                {
                    int eq = vline.IndexOf('=');
                    if (eq > 0)
                    {
                        string k = vline.Substring(0, eq).Trim();
                        string v = vline.Substring(eq + 1).Trim().Trim('"');

                        if (k.Equals("Provider", StringComparison.OrdinalIgnoreCase))
                            pkg.Provider = ResolveString(v, stringsMap);
                        else if (k.Equals("Class", StringComparison.OrdinalIgnoreCase))
                            pkg.ClassName = ResolveString(v, stringsMap);
                        else if (k.Equals("CatalogFile", StringComparison.OrdinalIgnoreCase))
                            pkg.CatalogFile = v;
                        else if (k.Equals("DriverVer", StringComparison.OrdinalIgnoreCase))
                        {
                            string[] parts = v.Split(',');
                            if (parts.Length > 0) pkg.DriverDate = parts[0].Trim();
                            if (parts.Length > 1) pkg.DriverVersion = parts[1].Trim();
                        }
                    }
                }
            }

            // Parse models / hardware IDs
            foreach (var kvp in sections)
            {
                string sName = kvp.Key;
                // Exclude known non-model sections
                if (sName.Equals("Version", StringComparison.OrdinalIgnoreCase) ||
                    sName.StartsWith("Strings", StringComparison.OrdinalIgnoreCase) ||
                    sName.EndsWith(".Services", StringComparison.OrdinalIgnoreCase) ||
                    sName.EndsWith(".HW", StringComparison.OrdinalIgnoreCase) ||
                    sName.EndsWith(".Wdf", StringComparison.OrdinalIgnoreCase) ||
                    sName.Equals("SourceDisksFiles", StringComparison.OrdinalIgnoreCase) ||
                    sName.Equals("SourceDisksNames", StringComparison.OrdinalIgnoreCase) ||
                    sName.Equals("DestinationDirs", StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var line in kvp.Value)
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        string descToken = line.Substring(0, eq).Trim();
                        string right = line.Substring(eq + 1).Trim();

                        string resolvedDesc = ResolveString(descToken, stringsMap);
                        if (!string.IsNullOrEmpty(resolvedDesc) && !pkg.DeviceDescriptions.Contains(resolvedDesc))
                            pkg.DeviceDescriptions.Add(resolvedDesc);

                        string[] tokens = right.Split(',');
                        // Format: InstallSection, DeviceId, [CompatibleId...]
                        for (int t = 1; t < tokens.Length; t++)
                        {
                            string id = tokens[t].Trim().ToUpperInvariant();
                            if (string.IsNullOrEmpty(id)) continue;

                            if (id.Contains("VID_") || id.Contains("VEN_") || id.Contains("HID_") ||
                                id.Contains("USB\\") || id.Contains("PCI\\") || id.Contains("ACPI\\") ||
                                id.Contains("BTHENUM\\") || id.Contains("SPI\\"))
                            {
                                if (!pkg.SupportedHardwareIds.Contains(id))
                                    pkg.SupportedHardwareIds.Add(id);
                            }
                            else if (id.Contains("REV_") || id.Contains("&MI_") || id.Contains("CLASS_"))
                            {
                                if (!pkg.SupportedCompatibleIds.Contains(id))
                                    pkg.SupportedCompatibleIds.Add(id);
                            }
                        }
                    }
                }
            }

            return pkg;
        }

        private static string ResolveString(string val, Dictionary<string, string> map)
        {
            if (string.IsNullOrEmpty(val)) return "";
            val = val.Trim();
            if (val.StartsWith("%") && val.EndsWith("%") && val.Length > 2)
            {
                string key = val.Substring(1, val.Length - 2);
                if (map.ContainsKey(key))
                    return map[key];
            }
            return val.Trim('"');
        }
    }
}
