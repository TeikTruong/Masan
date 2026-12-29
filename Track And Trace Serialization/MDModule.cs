using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Data.SqlClient;
using System.Runtime.InteropServices;

namespace TrackAndTraceSerialization
{
    public partial class MDModule : Form
    {
        string sqlName;
        private frmMain frm;
        public MDModule()
        {
            InitializeComponent();
        }

        private void pictureBoxClose_Click(object sender, EventArgs e)
        {
            this.Dispose();
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            try
            {
                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(txtProdCode.Text))
                {
                    lblStatus.Text = "Kindly enter Product Code."; lblStatus.ForeColor = Color.FromArgb(253, 176, 36);
                    return;
                }

                using (SqlConnection con = new SqlConnection(sqlName))  
                using (SqlCommand cm = new SqlCommand("INSERT INTO MasterData (productCode, productName, digitCode, version, createby) VALUES (@productCode, @productName, @digitCode, @version, @createby)", con))
                {
                    cm.Parameters.AddWithValue("@productCode", txtProdCode.Text.Trim());
                    cm.Parameters.AddWithValue("@productName", txtProdName.Text.Trim());
                    cm.Parameters.AddWithValue("@digitCode", txtCode.Text.Trim());
                    cm.Parameters.AddWithValue("@version", txtVersion.Text.Trim());
                    cm.Parameters.AddWithValue("@createby", userinfor.Fullname);

                    con.Open();
                    int rowsInserted = cm.ExecuteNonQuery();
                    
                    if (rowsInserted > 0)
                    {
                        lblStatus.Text = "Add record success."; lblStatus.ForeColor = Color.FromArgb(79, 210, 79);
                        frm.AddLog("Add Master Data", $"Add new Master Data: {txtProdCode.Text} - {txtProdName.Text}", false);
                        frm.LoadMasterData();
                        this.Dispose(); // hoặc gọi hàm làm mới form
                    }
                    else
                    {
                        lblStatus.Text = "Failed to add record."; lblStatus.ForeColor = Color.FromArgb(220, 20, 60);
                    }
                }

                //frm_user frm = (frm_user)Application.OpenForms["frm_user"];
                //frm.LoadUser();
            }
            catch (Exception ex)
            {

                MessageBox.Show(ex.Message);
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            Clear();
            btnSave.Enabled = true;
            btnUpdate.Enabled = false;
        }

        public void Clear()
        {
            txtProdCode.Clear();
            txtProdName.Clear();
            txtVersion.Clear();
            txtCode.Clear();
            
        }

        private async void btnUpdate_Click(object sender, EventArgs e)
        {
            try
            {
                if (CustomMessageBox.Show("Do you wanna Update Data", "Update ") == DialogResult.OK)
                {
                    using (SqlConnection con = new SqlConnection(sqlName))
                    {
                        using (SqlCommand cm = new SqlCommand("UPDATE MasterData SET productName = @productName, digitCode = @digitCode, version = @version, updateby = @updateby, updateat = @updateat WHERE productCode = @productCode", con))
                        {
                            cm.Parameters.AddWithValue("@productCode", txtProdCode.Text.Trim());
                            cm.Parameters.AddWithValue("@productName", txtProdName.Text.Trim());
                            cm.Parameters.AddWithValue("@digitCode", txtCode.Text.Trim());
                            cm.Parameters.AddWithValue("@version", txtVersion.Text.Trim());
                            cm.Parameters.AddWithValue("@updateat", DateTime.Now);
                            cm.Parameters.AddWithValue("@updateby", userinfor.Fullname);
                            con.Open();
                            int rowsAffected = cm.ExecuteNonQuery();


                            if (rowsAffected > 0)
                            {
                                frm.LoadMasterData();
                                lblStatus.Text = "Update successful."; lblStatus.ForeColor = Color.FromArgb(79, 210, 79);
                                frm.AddLog("Update Master Data", $"Update Master Data: {txtProdCode.Text} - {txtProdName.Text}", false);
                                await Task.Delay(2000);
                                this.Dispose();
                            }
                            else
                            {
                                lblStatus.Text = "No record found to update."; lblStatus.ForeColor = Color.FromArgb(220, 20, 60);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi: " + ex.Message);
               
            }
        }

        private void UserModuleForm_Load(object sender, EventArgs e)
        {
            frm = (frmMain)Application.OpenForms["frmMain"];
            sqlName = frm.sqlName;
            
        }

        private void txtProdCode_Enter(object sender, EventArgs e)
        {
            frm.ShowKeyboardForControl(sender as Control);
        }
    }
}
