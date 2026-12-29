using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CLF_Report
{
    public partial class frmLoginApp : Form
    {
        //private frmMain frmmain;
        public string sqlName = "";
        private SqlConnection Con;
        
        public frmLoginApp()
        {
            InitializeComponent();
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            string s_Username = txtUsername.Text.Trim();
            string s_Password = txtPassword.Text.Trim();

            if (string.IsNullOrEmpty(s_Username) || string.IsNullOrEmpty(s_Password))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string query = "SELECT * FROM Users WHERE username = @Username AND password = @Password";

            try
            {
                using (SqlConnection con = new SqlConnection(sqlName))
                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Username", s_Username);
                    cmd.Parameters.AddWithValue("@Password", s_Password); // Nên hash mật khẩu trong thực tế

                    con.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            userinfor.Username = reader.GetString(reader.GetOrdinal("username"));
                            userinfor.UserID = reader.GetInt32(reader.GetOrdinal("userid"));
                            userinfor.Fullname = reader.GetString(reader.GetOrdinal("fullname"));
                            userinfor.Role = reader.GetString(reader.GetOrdinal("role"));
                            //frmmain.lblUser.Text = userinfor.Role + " - " + userinfor.Fullname;
                            if(userinfor.UserID > 2)
                            {
                                this.DialogResult = DialogResult.OK;
                                userinfor.ConnectingString = sqlName;
                                this.Close();
                            }    
                            else
                            {
                                lblMessage.Text = "You do not have permission to access this application.";
                                
                            }    
                        }
                        else
                        {
                            lblMessage.Text = "Username or password is incorrect.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                lblMessage.Text = "Login Fail";
                txtUsername.Clear();
                txtPassword.Clear();
            }

            
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private void frmLogin_Load(object sender, EventArgs e)
        {
            var tag = Properties.Settings.Default;
            txtServer.Text = tag.Server;
            txtDatabase.Text = tag.Database;
            txtSQLUser.Text = tag.UserID;
            txtSQLPW.Text = tag.Password;
            sqlName = $"Data Source={txtServer.Text};Initial Catalog={txtDatabase.Text};User ID={txtSQLUser.Text};Password={txtSQLPW.Text};Encrypt=True;TrustServerCertificate=True";
        }
        private void btnCheckConnection_Click(object sender, EventArgs e)
        {
            sqlName = $"Data Source={txtServer.Text};Initial Catalog={txtDatabase.Text};User ID={txtSQLUser.Text};Password={txtSQLPW.Text};Encrypt=True;TrustServerCertificate=True";
            bool isValid = new Functions().IsConnectionStringValid(sqlName);
            if (isValid)
            {
                Properties.Settings.Default.Server = txtServer.Text;
                Properties.Settings.Default.Database = txtDatabase.Text;
                Properties.Settings.Default.UserID = txtSQLUser.Text;
                Properties.Settings.Default.Password = txtSQLPW.Text;
                Properties.Settings.Default.Save();
                lblStsSQL.Text = "Connection successful.";
                lblStsSQL.ForeColor = Color.FromArgb(79, 210, 79);
            }
            else
            {
                lblStsSQL.Text = "Connection failed. Please check your settings.";
                lblStsSQL.ForeColor = Color.FromArgb(220, 20, 60);
            }
        }

        private void txtUsername_KeyPress(object sender, KeyPressEventArgs e)
        {
            if(e.KeyChar.Equals(Convert.ToChar(13)))
            {
           
                btnOK_Click(sender, e);
            }
        }

        
    }
}
