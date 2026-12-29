using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TrackAndTraceSerialization
{
    public partial class CustomMessageBox : Form
    {
        // Enum để xác định các nút
        public enum MessageBoxButtons
        {
            OK,
            OKCancel,
            YesNo,
            YesNoCancel
        }

        // Enum để xác định biểu tượng
        public enum MessageBoxIcon
        {
            None,
            Information,
            Warning,
            Error,
            Question
        }
   
        // Kết quả trả về của MessageBox
        public DialogResult Result { get; private set; }

        public CustomMessageBox(string message, string title)
        {
            InitializeComponent();

            // Thiết lập tiêu đề và nội dung
            this.Text = title;
            lblTitle.Text = title;
            lblMessage.Text = message;
            btnOK.Click += (sender, e) => { Result = DialogResult.OK; this.Close(); };
            btnCancel.Click += (sender, e) => { Result = DialogResult.No; this.Close(); };
            btnExit.Click += (sender, e) => { Result = DialogResult.Abort; this.Close(); };
            // Đặt vị trí giữa màn hình
            this.StartPosition = FormStartPosition.CenterParent;
        }
        private void SetIcon(MessageBoxIcon icon)
        {
            switch (icon)
            {
                case MessageBoxIcon.Information:
                    picIcon.Image = SystemIcons.Information.ToBitmap();
                    break;
                case MessageBoxIcon.Warning:
                    picIcon.Image = SystemIcons.Warning.ToBitmap();
                    break;
                case MessageBoxIcon.Error:
                    picIcon.Image = SystemIcons.Error.ToBitmap();
                    break;
                case MessageBoxIcon.Question:
                    picIcon.Image = SystemIcons.Question.ToBitmap();
                    break;
                default:
                    picIcon.Visible = false;
                    break;
            }
        }
        public static DialogResult Show(string message, string title)
        {
            using (var msgBox = new CustomMessageBox(message, title))
            {
                msgBox.ShowDialog();
                return msgBox.Result;
            }
        }
    }
}
