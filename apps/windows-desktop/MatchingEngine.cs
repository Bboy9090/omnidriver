using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OmniDriver
{
    public class MatchingEngine
    {
        public static List<DriverMatchResult> FindMatches(DeviceItem device, List<DriverPackage> repository)
        {
            var matches = new List<DriverMatchResult>();
            if (device == null || repository == null) return matches;

            string targetDevId = (device.DeviceId ?? "").ToUpperInvariant();
            var targetHwIds = new List<string>();
            foreach (var h in device.HardwareIds)
                targetHwIds.Add(h.ToUpperInvariant());

            var targetCompIds = new List<string>();
            foreach (var c in device.CompatibleIds)
                targetCompIds.Add(c.ToUpperInvariant());

            // Extract vendor & product tokens (e.g. VID_05AC, PID_0340 or VEN_8086, DEV_A313)
            string targetVidPid = ExtractVidPid(targetDevId, targetHwIds);

            foreach (var pkg in repository)
            {
                int bestScore = 0;
                string matchType = "";
                string matchedId = "";
                string notes = "";

                // Tier 1: Exact Hardware ID Match (100%)
                foreach (var infHwId in pkg.SupportedHardwareIds)
                {
                    foreach (var devHwId in targetHwIds)
                    {
                        if (infHwId.Equals(devHwId, StringComparison.OrdinalIgnoreCase))
                        {
                            bestScore = 100;
                            matchType = "Exact Hardware ID Match";
                            matchedId = infHwId;
                            notes = "Full 100% exact hardware identifier match with device specification.";
                            break;
                        }
                    }
                    if (bestScore == 100) break;
                }

                // Tier 2: Core Device Match (VID/PID + Interface) (90-95%)
                if (bestScore < 90 && !string.IsNullOrEmpty(targetVidPid))
                {
                    foreach (var infHwId in pkg.SupportedHardwareIds)
                    {
                        if (infHwId.Contains(targetVidPid))
                        {
                            // Check if &MI_ (interface) matches
                            string devMi = ExtractMi(targetDevId, targetHwIds);
                            string infMi = ExtractMi(infHwId);

                            if (!string.IsNullOrEmpty(devMi) && devMi.Equals(infMi, StringComparison.OrdinalIgnoreCase))
                            {
                                bestScore = 95;
                                matchType = "Core Hardware ID + Interface Match";
                                matchedId = infHwId;
                                notes = string.Format("Matched Vendor/Product ({0}) and Sub-interface ({1}).", targetVidPid, devMi);
                                break;
                            }
                            else if (string.IsNullOrEmpty(devMi))
                            {
                                bestScore = 90;
                                matchType = "Core Hardware ID (VID/PID) Match";
                                matchedId = infHwId;
                                notes = string.Format("Matched Vendor/Product ({0}).", targetVidPid);
                                break;
                            }
                        }
                    }
                }

                // Tier 3: Compatible ID Match (75-85%)
                if (bestScore < 75)
                {
                    foreach (var infHwId in pkg.SupportedHardwareIds)
                    {
                        foreach (var devCompId in targetCompIds)
                        {
                            if (infHwId.Equals(devCompId, StringComparison.OrdinalIgnoreCase))
                            {
                                bestScore = 80;
                                matchType = "Compatible Protocol ID Match";
                                matchedId = infHwId;
                                notes = string.Format("Driver explicitly supports compatible protocol {0}.", devCompId);
                                break;
                            }
                        }
                        if (bestScore >= 75) break;
                    }
                }

                // Tier 4: "Miracle Pairing" Heuristic Match (60-70%)
                // For devices stuck in generic fallback or unknown state, check vendor + class + feature keywords
                if (bestScore < 60)
                {
                    bool vendorMatch = false;
                    string targetVendor = ExtractVendor(targetVidPid);
                    if (!string.IsNullOrEmpty(targetVendor))
                    {
                        foreach (var infHwId in pkg.SupportedHardwareIds)
                        {
                            if (infHwId.Contains(targetVendor))
                            {
                                vendorMatch = true;
                                break;
                            }
                        }
                    }

                    bool classMatch = false;
                    if (!string.IsNullOrEmpty(device.ClassName) && !string.IsNullOrEmpty(pkg.ClassName))
                    {
                        if (device.ClassName.Equals(pkg.ClassName, StringComparison.OrdinalIgnoreCase))
                            classMatch = true;
                    }

                    // Heuristic for trackpad / input devices:
                    bool inputHeuristic = false;
                    string devName = (device.Name ?? "").ToLowerInvariant();
                    if ((devName.Contains("trackpad") || devName.Contains("touch pad") || devName.Contains("mouse") ||
                         targetDevId.Contains("0340") || targetDevId.Contains("0265")) &&
                        (pkg.InfFileName.ToLowerInvariant().Contains("ptp") || pkg.InfFileName.ToLowerInvariant().Contains("trackpad") ||
                         pkg.InfFileName.ToLowerInvariant().Contains("amtptp")))
                    {
                        inputHeuristic = true;
                    }

                    if (vendorMatch && (classMatch || inputHeuristic))
                    {
                        bestScore = inputHeuristic ? 70 : 60;
                        matchType = "Miracle Pairing (Cross-Device Heuristic Match)";
                        matchedId = pkg.InfFileName;
                        notes = string.Format("Heuristically paired based on matching vendor ({0}), device family, and hardware capabilities.", targetVendor);
                    }
                }

                if (bestScore > 0)
                {
                    matches.Add(new DriverMatchResult
                    {
                        Package = pkg,
                        ConfidenceScore = bestScore,
                        MatchType = matchType,
                        MatchedId = matchedId,
                        Notes = notes
                    });
                }
            }

            // Sort: highest confidence first, then by driver date
            matches.Sort((a, b) =>
            {
                int cmp = b.ConfidenceScore.CompareTo(a.ConfidenceScore);
                if (cmp != 0) return cmp;
                return string.Compare(b.Package.DriverDate ?? "", a.Package.DriverDate ?? "", StringComparison.OrdinalIgnoreCase);
            });

            return matches;
        }

        private static string ExtractVidPid(string devId, List<string> hwIds)
        {
            var match = Regex.Match(devId, @"(VID_[0-9A-F]{4}&PID_[0-9A-F]{4}|VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4})", RegexOptions.IgnoreCase);
            if (match.Success) return match.Value.ToUpperInvariant();

            foreach (var hid in hwIds)
            {
                match = Regex.Match(hid, @"(VID_[0-9A-F]{4}&PID_[0-9A-F]{4}|VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4})", RegexOptions.IgnoreCase);
                if (match.Success) return match.Value.ToUpperInvariant();
            }
            return "";
        }

        private static string ExtractVendor(string vidPid)
        {
            var match = Regex.Match(vidPid, @"(VID_[0-9A-F]{4}|VEN_[0-9A-F]{4})", RegexOptions.IgnoreCase);
            if (match.Success) return match.Value.ToUpperInvariant();
            return "";
        }

        private static string ExtractMi(params object[] sources)
        {
            foreach (var src in sources)
            {
                if (src is string)
                {
                    var match = Regex.Match((string)src, @"MI_[0-9A-F]{2}", RegexOptions.IgnoreCase);
                    if (match.Success) return match.Value.ToUpperInvariant();
                }
                else if (src is List<string>)
                {
                    foreach (var s in (List<string>)src)
                    {
                        var match = Regex.Match(s, @"MI_[0-9A-F]{2}", RegexOptions.IgnoreCase);
                        if (match.Success) return match.Value.ToUpperInvariant();
                    }
                }
            }
            return "";
        }
    }
}
