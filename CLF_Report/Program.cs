using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CLF_Report
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // Tên ứng dụng của bạn
            string appName = Process.GetCurrentProcess().ProcessName;
            // Kiểm tra xem có bao nhiêu tiến trình đang chạy với tên ứng dụng này
            var processes = Process.GetProcessesByName(appName);
            // Nếu có nhiều hơn 1 tiến trình đang chạy (bao gồm tiến trình hiện tại), thoát ứng dụng
            if (processes.Length > 1) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (frmLoginApp loginForm = new frmLoginApp())
            {
                // Hiển thị form đăng nhập
                if (loginForm.ShowDialog() == DialogResult.OK)
                {

                    // Nếu đăng nhập thành công, mở form chính
                    Application.Run(new frmReportApp());
                }
                else
                {
                    // Đóng ứng dụng nếu đăng nhập thất bại hoặc bị hủy
                    Application.Exit();
                }
            }
        }
    }
}
