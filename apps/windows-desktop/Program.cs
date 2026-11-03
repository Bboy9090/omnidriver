using System;
using System.Windows.Forms;

namespace OmniDriver
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

#if !STORE_BUILD
            // Technician Pro requires administrative elevation for kernel PnP driver staging & USB filter purging
            if (!AppConfig.IsElevated())
            {
                AppConfig.RelaunchElevated();
                return;
            }
#endif

            Application.Run(new MainForm());
        }
    }
}
