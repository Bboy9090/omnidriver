using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows.Forms;

namespace OmniDriver
{
    public static class AppConfig
    {
#if STORE_BUILD
        public const bool IsStoreEdition = true;
        public const string EditionName = "OmniDriver (Store Edition)";
        public const string EditionShortName = "Store Edition";
        public const string EditionTagline = "Certified Hardware Diagnostics & WHQL Driver Matcher • App Store Compliant";
        public const string WindowTitle = "OmniDriver — Certified Hardware Diagnostics & WHQL Driver Matcher (Store Edition)";
#else
        public const bool IsStoreEdition = false;
        public const string EditionName = "OmniDriver Technician Pro";
        public const string EditionShortName = "Technician Pro";
        public const string EditionTagline = "Precision Driver Discovery & Phone Repair Suite • UAT PRO & SamFw Ready";
        public const string WindowTitle = "OmniDriver Technician Pro — Precision Driver Finder & Flashing Router";
#endif

        public static bool IsElevated()
        {
            try
            {
                var id = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static void RelaunchElevated()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                Application.Exit();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Elevation was cancelled or failed: " + ex.Message, "OmniDriver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static bool TryLaunchTechnicianPro()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string proPath = Path.Combine(dir, "OmniDriver_Technician_Pro.exe");
            if (!File.Exists(proPath))
            {
                proPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "OmniDriver.exe");
            }
            if (!File.Exists(proPath))
            {
                proPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "OmniDriver_Technician_Pro.exe");
            }

            if (File.Exists(proPath))
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = proPath,
                        UseShellExecute = true,
                        Verb = "runas"
                    };
                    Process.Start(psi);
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not launch Technician Pro: " + ex.Message, "OmniDriver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            MessageBox.Show("OmniDriver Technician Pro executable not found.\r\nPlease ensure OmniDriver_Technician_Pro.exe is present.", "Technician Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
    }
}
