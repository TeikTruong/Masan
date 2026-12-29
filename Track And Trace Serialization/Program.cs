using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Velopack;

namespace TrackAndTraceSerialization
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            VelopackApp.Build().Run();
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "TrackAndTraceSerializationApp", out createdNew))
            {
                if (!createdNew)
                {
                    // Đã có instance đang chạy
                    MessageBox.Show("Ứng dụng đã được mở!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return; // thoát luôn
                }
                VelopackApp.Build().Run();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new frmMain());
            }
        }
    }
}
