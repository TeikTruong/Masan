using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Guna.UI2.WinForms;
using Microsoft.Reporting.WinForms;
using OfficeOpenXml;

namespace CLF_Report
{
    public partial class frmReportApp : Form
    {
        public string sqlName;
        private DateTime dt_Start, dt_End;
        private DateTime dt_LogStart, dt_LogEnd;
        private DataTable dt = new DataTable();
        private DataTable dt1 = new DataTable();
        public frmReportApp()
        {
            InitializeComponent();
            InitializeTabs();
        }
        #region Tabcontrol
        private void InitializeTabs()
        {
            tabControl1.ItemSize = new Size(1, 1); // Hide tab headers
            List<Guna2Button> buttons = new List<Guna2Button> { btnShift, btnDetail, btnMasterData, btnEventLog, btnUserManager };
            //home page
            btnShift.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage1, buttons, btnShift);
            //main page
            btnDetail.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage2, buttons, btnDetail);
            btnMasterData.Click += (s, e) => {SwitchTabAndUpdateButton(tabControl1, tabPage3, buttons, btnMasterData); LoadMasterData(); };
            btnEventLog.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage4, buttons, btnEventLog);
            btnUserManager.Click += (s, e) => { SwitchTabAndUpdateButton(tabControl1, tabPage5, buttons, btnUserManager); LoadUser(); };
            //setting page
            btnShift.PerformClick();
        }
        private void SwitchTabAndUpdateButton(TabControl tabControl, TabPage targetTab, List<Guna2Button> buttons, Guna2Button clickedButton)
        {
            // Chuyển TabPage
            tabControl.SelectedTab = targetTab;

            foreach (var btn in buttons)
            {
                if (btn == clickedButton)
                {
                    
                    btn.Checked = true; // Set the clicked button as checked
                }
                else
                {
                    btn.Checked = false; // Uncheck all other buttons
                }

            }
        }
        #endregion

        private void frmReport_Load(object sender, EventArgs e)
        {
            sqlName = userinfor.ConnectingString;
            lblUser.Text = userinfor.Role + " - " + userinfor.Fullname;
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            lblTimeNow.Text = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
        }

        private void dtpStart_ValueChanged(object sender, EventArgs e)
        {
            dt_Start = dtpStart.Value.Date + dtpTimeStart.Value.TimeOfDay;
        }

        private void dtpEnd_ValueChanged(object sender, EventArgs e)
        {
            dt_End = dtpEnd.Value.Date + dtpTimeEnd.Value.TimeOfDay;
        }

        private void btnReport_Click(object sender, EventArgs e)
        {
            dt_Start = dtpStart.Value.Date + dtpTimeStart.Value.TimeOfDay; dt_End = dtpEnd.Value.Date + dtpTimeEnd.Value.TimeOfDay;
            using (SqlConnection conn = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM RecordCode WHERE dateTime BETWEEN @startDate AND @endDate", conn))
            {
                cmd.Parameters.AddWithValue("@startDate", dt_Start);
                cmd.Parameters.AddWithValue("@endDate", dt_End);
                try
                {
                    conn.Open();
                    SqlDataAdapter da = new SqlDataAdapter(cmd);
                    dt.Rows.Clear(); // Clear previous data
                    da.Fill(dt);
                    Filter(dt);
                    if (dt.Rows.Count == 0)
                    {
                        MessageBox.Show("No data found for the selected date range.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    
                }
                finally
                {
                    conn.Close();
                }
            }
        }
        private void Filter(DataTable dt)
        {
            var filters = dt.AsEnumerable()
                                       .Select(row => row.Field<string>("productCode").ToString().Trim())
                                       .Distinct()
                                       .ToList();
            cbbFilter.Items.Clear();
            cbbFilter.Items.Add("All");
            cbbFilter.Items.AddRange(filters.ToArray());
            cbbFilter.SelectedIndex = 0;
        }

        private void cbbFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            string selectedValue = cbbFilter.SelectedItem.ToString();
            DisplayData(selectedValue);
        }
        private void DisplayData(string prodcode)
        {
            DataView dataView = dt.DefaultView;

            if (prodcode == "All")
            {
                // Hiển thị tất cả dữ liệu
                dataView.RowFilter = string.Empty;
            }
            else
            {
                // Lọc dữ liệu theo noOfBatch
                dataView.RowFilter = $"productCode = '{prodcode}'";
            }
            dgvHistory.Rows.Clear();
            int i = 1; // Biến đếm cho cột "No"
            int total = 0; int pass = 0; int fail = 0; int wrong = 0;
            foreach (DataRowView drv in dataView)
            {
                DataRow dr = drv.Row;
                int rowIndex = dgvHistory.Rows.Add();
                DataGridViewRow row = dgvHistory.Rows[rowIndex];

                // Gán dữ liệu vào các cột tương ứng
                row.Cells[0].Value = i; // Cột "No"
                row.Cells[1].Value = dr["dateTime"].ToString(); // Cột "DateTime"
                row.Cells[2].Value = dr["productCode"].ToString(); // Cột "Product Code"
                row.Cells[3].Value = dr["digitCode"].ToString();   // Cột "Digit Code"
                row.Cells[4].Value = dr["resultCode"].ToString();      // Cột "Result"
                row.Cells[5].Value = dr["status"].ToString();
                
                string status = dr["status"]?.ToString().Trim();
                if (status == "OK") pass++;
                else if (status == "NR") fail++;
                else if (status == "WR") wrong++;
                total++;
                i++;
            }
            lblTotal.Text = total.ToString();
            lblPass.Text = pass.ToString();
            lblNR.Text = fail.ToString();
            lblWR.Text = wrong.ToString();
        }

        private void ExportExcel(DateTime startTime, DateTime endTime, string pass, string NR, string total, string WR)
        {
            string path = "";
           
            if (dgvHistory.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "Excel Files|*.xlsx";
                saveFileDialog.Title = "Save Report as Excel File";
                saveFileDialog.FileName = $"Report Record Data {DateTime.Now:yyyy-MM-dd HH-mm-ss}.xlsx";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    path = saveFileDialog.FileName;
                }
                else
                {
                    return; // User cancelled the save dialog
                }
            }
            //ExcelPackage.License = new EPPlusLicense { LicenseContext = LicenseContext.NonCommercial };
            ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial; // Set the license context for EPPlus


            using (ExcelPackage excelPackage = new ExcelPackage())
            {
                var worksheet = excelPackage.Workbook.Worksheets.Add($"Report");
                //worksheet.Cells[1, 1].Value = "StartTime:";
                worksheet.Cells[1, 2].Value = "SatrtTime: " + startTime.ToString();
                //worksheet.Cells[2, 1].Value = "EndTime:";
                worksheet.Cells[2, 2].Value = "EndTime: " + endTime.ToString();
                worksheet.Cells[1, 3].Value = $"Total: {total}";
                worksheet.Cells[1, 4].Value = $"OK: {pass}";
                worksheet.Cells[1, 5].Value = $"NR: {NR}";
                worksheet.Cells[1, 6].Value = $"WR: {WR}";
                // Thêm tiêu đề
                worksheet.Cells[4, 1].Value = "No";
                worksheet.Cells[4, 2].Value = "DateTime";
                worksheet.Cells[4, 3].Value = "Produc Code";
                worksheet.Cells[4, 4].Value = "Digit Code";
                worksheet.Cells[4, 5].Value = "Result Code";
                worksheet.Cells[4, 6].Value = "Status";

                // Tô màu nền cho hàng tiêu đề
                using (var range = worksheet.Cells[4, 1, 4, 6])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                    range.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                }
                // Điền dữ liệu
                int row = 5;
                foreach (DataGridViewRow dgvRow in dgvHistory.Rows)
                {
                    if (!dgvRow.IsNewRow)
                    {
                        worksheet.Cells[row, 1].Value = dgvRow.Cells[0].Value?.ToString();
                        worksheet.Cells[row, 2].Value = dgvRow.Cells[1].Value?.ToString();
                        worksheet.Cells[row, 3].Value = dgvRow.Cells[2].Value?.ToString();
                        worksheet.Cells[row, 4].Value = dgvRow.Cells[3].Value?.ToString();
                        worksheet.Cells[row, 5].Value = dgvRow.Cells[4].Value?.ToString();
                        worksheet.Cells[row, 6].Value = dgvRow.Cells[5].Value?.ToString();
                        row++;
                    }
                }
                // Tự động căn chỉnh kích thước cột
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                try
                {
                    // Lưu file

                    File.WriteAllBytes(path, excelPackage.GetAsByteArray());
                    MessageBox.Show($"Excel file has been exported successfully to {path}", "Export Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error saving Excel file: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            ExportExcel(dt_Start, dt_End, lblPass.Text, lblNR.Text, lblTotal.Text, lblWR.Text);
        }
        LocalReport report;
        public void UpdateProcessDataImage(int id, PictureBox pictureBox2)
        {
            Image image = pictureBox2.Image;
            if (image == null)
            {
                MessageBox.Show("PictureBox2 chưa có hình ảnh để lưu!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            byte[] imageBytes = ImageToBytes(image);
          
            string query = "UPDATE ProcessData SET timestamp1 = @timestamp1, result1 = @result1, resultdata1 = @resultdata1, image1 = @image WHERE id = @id";
            using (SqlConnection conn = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand(query, conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.Add("@image", System.Data.SqlDbType.VarBinary).Value = imageBytes;
                cmd.Parameters.AddWithValue("@timestamp1", DateTime.Now.ToString());
                cmd.Parameters.AddWithValue("@result1", "WR");
                cmd.Parameters.AddWithValue("@resultdata1", "MKTGROUP");
                conn.Open();
                int rows = cmd.ExecuteNonQuery();
                conn.Close();

                if (rows > 0)
                    MessageBox.Show("Cập nhật hình ảnh thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show("Không tìm thấy dòng có ID = " + id, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        public byte[] ImageToBytes(Image img)
        {
            if (img == null) return null;

            using (MemoryStream ms = new MemoryStream())
            {
                // Lưu ảnh vào MemoryStream theo định dạng gốc (PNG, JPEG…)
                img.Save(ms, img.RawFormat);
                return ms.ToArray();
            }
        }
        private void btnShow_Click(object sender, EventArgs e)
        {
            DateTime start = dtpDateFrom1.Value.Date + dtpTimeFrom1.Value.TimeOfDay;
            DateTime end = dtpDateTo1.Value.Date + dtpTimeTo1.Value.TimeOfDay;
            using (SqlConnection conn = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM RecordData WHERE starttime BETWEEN @startDate AND @endDate", conn))
            {
                cmd.Parameters.AddWithValue("@startDate", start);
                cmd.Parameters.AddWithValue("@endDate", end);
                try
                {
                    conn.Open();
                    SqlDataAdapter da = new SqlDataAdapter(cmd);
                    dt1.Rows.Clear(); // Clear previous data
                    da.Fill(dt1);
                    DisplayData1();
                    if (dt1.Rows.Count == 0)
                    {
                        MessageBox.Show("No data found for the selected date range.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message);
                }
                finally
                {
                    conn.Close();
                }
            }
        }
        private void DisplayData1()
        {
            dgvCode.Rows.Clear();
            foreach (DataRow dr in dt1.Rows)
            {
                dgvCode.Rows.Add(
                    null, // cột 0 (nếu bạn để trống hoặc có checkbox)
                    dr["id"],
                    dr["starttime"],
                    dr["endtime"],
                    dr["productcode"],
                    dr["productname"],
                    dr["digitCode"],
                    dr["version"],
                    dr["lot"],
                    dr["total"],
                    dr["ok"],
                    dr["nr"],
                    dr["wr"],
                    dr["plant"],
                    dr["line"],
                    dr["startby"],
                    dr["endby"]
                );
            }

        }
        private void dgvCode_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.ColumnIndex == dgvCode.Columns["chkColumn"].Index && e.RowIndex >= 0)
            {
                foreach (DataGridViewRow row in dgvCode.Rows)
                {
                    if (row.Index != e.RowIndex)
                    {
                        row.Cells["chkColumn"].Value = false; // bỏ check mấy dòng khác
                    }
                    else
                    {
                        // Nếu dòng này đang được check thì bỏ check
                        bool isChecked = Convert.ToBoolean(row.Cells["chkColumn"].Value ?? false);
                        row.Cells["chkColumn"].Value = !isChecked;
                    }
                }
            }
        }
        private void dgvCode_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (dgvCode.IsCurrentCellDirty)
            {
                dgvCode.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }
        private void btnExportPDF_Click(object sender, EventArgs e)
        {
            DataGridViewRow selectedRow = null;

            foreach (DataGridViewRow row in dgvCode.Rows)
            {
                bool isChecked = Convert.ToBoolean(row.Cells["chkColumn"].Value ?? false);
                if (isChecked)
                {
                    selectedRow = row;
                    break; // chỉ cần 1 dòng vì bạn đã giới hạn chỉ check được 1 ô
                }
            }

            if (selectedRow == null)
            {
                MessageBox.Show("Select 1 Row to export!", "Information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Đọc dữ liệu từ dòng được check
            string id = selectedRow.Cells[1].Value?.ToString();
            string productCode = selectedRow.Cells[4].Value?.ToString();
            string lot = selectedRow.Cells[8].Value?.ToString();
            string productName = selectedRow.Cells[5].Value?.ToString();
            string startTime = selectedRow.Cells[2].Value?.ToString();
            string endTime = selectedRow.Cells[3].Value?.ToString();
            string digitCode = selectedRow.Cells[6].Value?.ToString();
            string version = selectedRow.Cells[7].Value?.ToString();
            string total = selectedRow.Cells[9].Value?.ToString();
            string ok = selectedRow.Cells[10].Value?.ToString();
            string nr = selectedRow.Cells[11].Value?.ToString();
            string wr = selectedRow.Cells[12].Value?.ToString();
            string site = selectedRow.Cells[13].Value?.ToString();
            string line = selectedRow.Cells[14].Value?.ToString();
            string startBy = selectedRow.Cells[15].Value?.ToString();
            string endBy = selectedRow.Cells[16].Value?.ToString();
            DataTable processData = GetProcessDataById(int.Parse(id));

            if (processData.Rows.Count < 0)
            {
                MessageBox.Show("No process data found for the selected record.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            DataTable dtlog = GetAuditLog(startTime, endTime);
            try
            {
                report = new LocalReport();
                string Path = AppDomain.CurrentDomain.BaseDirectory + @"CLF_Report.rdlc";
                report.ReportPath = Path;
                ReportParameter[] p =
                {
                    new ReportParameter("pLine", line),
                    new ReportParameter("pProdCode",productCode),
                    new ReportParameter("pProdname",productName),
                    new ReportParameter("pNoRead",nr),
                    new ReportParameter("pWrongCode",wr),
                    new ReportParameter("pPass",ok),
                    new ReportParameter("pTotal",total),
                    new ReportParameter("pLot",lot),
                    new ReportParameter("pStarttime",startTime),
                    new ReportParameter("pStoptime",endTime),
                    new ReportParameter("pDigitCode",digitCode),
                    new ReportParameter("pSite",site),
                    new ReportParameter("pStartby",startBy),
                    new ReportParameter("pStopby",endBy),
                    new ReportParameter("pVersion", version),
                    new ReportParameter("pUsername", userinfor.Fullname)

                };
                report.SetParameters(p);
                //DataTable dt = new DataTable();
                //dt.Columns.Add("image1", typeof(byte[]));
                //dt.Columns.Add("result1", typeof(string));
                //byte[] imageBytes = ImageToBytes(pictureBox2.Image);
                //dt.Rows.Add(imageBytes, "OK");
                ReportDataSource rds = new ReportDataSource("DataSet1", processData);
                ReportDataSource rds1 = new ReportDataSource("DataSet2", dtlog);
                report.DataSources.Clear();
                report.DataSources.Add(rds);
                report.DataSources.Add(rds1);
                // Hiển thị cửa sổ lưu
                SaveFileDialog saveFileDialog = new SaveFileDialog();
                saveFileDialog.Filter = "PDF files (*.pdf)|*.pdf";
                saveFileDialog.Title = "Save PDF File";
                saveFileDialog.FileName = $"Report {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")}.pdf";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    // Xuất báo cáo ra file PDF
                    Warning[] warnings;
                    string[] streamIds;
                    string mimeType, encoding, extension;

                    byte[] pdfContent = report.Render("PDF", null, out mimeType, out encoding, out extension, out streamIds, out warnings);

                    // Lưu vào file PDF
                    File.WriteAllBytes(saveFileDialog.FileName, pdfContent);
                    MessageBox.Show("Report export successfully");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        public DataTable GetProcessDataById(int id)
        {
            try
            {
                DataTable dt = new DataTable();
                string query = "SELECT * FROM ProcessData WHERE id = @id";
                using (SqlConnection con = new SqlConnection(sqlName))
                using (SqlCommand cmd = new SqlCommand(query, con))
                using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                {
                    con.Open();
                    cmd.Parameters.AddWithValue("@id", id);
                    da.Fill(dt);
                }

                return dt;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
                return null;
            }
        }
        public DataTable GetAuditLog(string starttime, string endtime)
        {
            try
            {
                DataTable dt = new DataTable();
                string query = "SELECT * FROM AuditTrail WHERE TimeStamp BETWEEN  @StartTime AND @EndTime ORDER BY TimeStamp ASC;";
                using (SqlConnection con = new SqlConnection(sqlName))
                using (SqlCommand cmd = new SqlCommand(query, con))
                using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                {
                    con.Open();
                    cmd.Parameters.AddWithValue("@StartTime", starttime);
                    cmd.Parameters.AddWithValue("@EndTime", endtime);
                    da.Fill(dt);
                }

                return dt;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
                return null;
            }
        }
        private void btnLogReport_Click(object sender, EventArgs e)
        {
            dt_LogStart = dtpLogDateFrom.Value.Date + dtpLogTimeFrom.Value.TimeOfDay;
            dt_LogEnd = dtpLogDateTo.Value.Date + dtpLogTimeTo.Value.TimeOfDay;

            // Use DateTime for parameters
            DataTable logTable = GetAuditLog(dt_LogStart.ToString("yyyy-MM-dd HH:mm:ss"), dt_LogEnd.ToString("yyyy-MM-dd HH:mm:ss"));

            if (logTable == null)
            {
                MessageBox.Show("Failed to retrieve log data.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (logTable.Rows.Count == 0)
            {
                MessageBox.Show("No log records found for the selected range.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dgvLog.Rows.Clear();
                return;
            }

            DisplayLog(logTable);
        }
        private void DisplayLog(DataTable dt)
        {
            dgvLog.Rows.Clear();
            int i = 1; // Biến đếm cho cột "No"
            foreach (DataRow dr in dt.Rows)
            {
                int rowIndex = dgvLog.Rows.Add();
                DataGridViewRow row = dgvLog.Rows[rowIndex];
                // Gán dữ liệu vào các cột tương ứng
                row.Cells[0].Value = i; // Cột "No"
                row.Cells[1].Value = dr["Timestamp"].ToString(); // Cột "DateTime"
                row.Cells[2].Value = dr["Username"].ToString(); // Cột "User"
                row.Cells[3].Value = dr["Action"].ToString();   // Cột "Action"
                row.Cells[4].Value = dr["Message"].ToString();      // Cột "Description"
                i++;
            }
        }

        private void btnLogExport_Click(object sender, EventArgs e)
        {
            ExportExcelLog(dt_LogStart, dt_LogEnd);
        }
        private void ExportExcelLog(DateTime startTime, DateTime endTime)
        {
            string path = "";

            if (dgvLog.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "Excel Files|*.xlsx";
                saveFileDialog.Title = "Save Report as Excel File";
                saveFileDialog.FileName = $"Report Event Log {DateTime.Now:yyyy-MM-dd HH-mm-ss}.xlsx";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    path = saveFileDialog.FileName;
                }
                else
                {
                    return; // User cancelled the save dialog
                }
            }
            ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial; // Set the license context for EPPlus


            using (ExcelPackage excelPackage = new ExcelPackage())
            {


                var worksheet = excelPackage.Workbook.Worksheets.Add($"Log");

                //worksheet.Cells[1, 1].Value = "StartTime:";
                worksheet.Cells[1, 2].Value = "SatrtTime: " + startTime.ToString();
                //worksheet.Cells[2, 1].Value = "EndTime:";
                worksheet.Cells[2, 2].Value = "EndTime: " + endTime.ToString();



                // Thêm tiêu đề
                worksheet.Cells[4, 1].Value = "No";
                worksheet.Cells[4, 2].Value = "Time Stamp";
                worksheet.Cells[4, 3].Value = "User Name";
                worksheet.Cells[4, 4].Value = "Action";
                worksheet.Cells[4, 5].Value = "Message";


                // Tô màu nền cho hàng tiêu đề
                using (var range = worksheet.Cells[4, 1, 4, 5])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                    range.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                }

                // Điền dữ liệu
                int row = 5;
                foreach (DataGridViewRow dgvRow in dgvLog.Rows)
                {
                    if (!dgvRow.IsNewRow)
                    {
                        worksheet.Cells[row, 1].Value = dgvRow.Cells[0].Value?.ToString();
                        worksheet.Cells[row, 2].Value = dgvRow.Cells[1].Value?.ToString();
                        worksheet.Cells[row, 3].Value = dgvRow.Cells[2].Value?.ToString();
                        worksheet.Cells[row, 4].Value = dgvRow.Cells[3].Value?.ToString();
                        worksheet.Cells[row, 5].Value = dgvRow.Cells[4].Value?.ToString();
                        row++;
                    }
                }


                // Tự động căn chỉnh kích thước cột
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                try
                {
                    // Lưu file

                    File.WriteAllBytes(path, excelPackage.GetAsByteArray());
                    MessageBox.Show($"Excel file has been exported successfully to {path}", "Export Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error saving Excel file: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
        #region Page Master Data
        public void LoadMasterData()
        {
            dgvMasterData.Rows.Clear();
            using (SqlConnection con = new SqlConnection(sqlName))
            using (SqlCommand cm = new SqlCommand("SELECT * FROM MasterData", con))
            {
                try
                {
                    con.Open();
                    using (SqlDataReader dr = cm.ExecuteReader())
                    {
                        if (!dr.HasRows) return;
                        int i = 1;
                        while (dr.Read())
                        {

                            int rowIndex = dgvMasterData.Rows.Add();
                            DataGridViewRow row = dgvMasterData.Rows[rowIndex];

                            // Gán dữ liệu từ cột 2 trở đi, bỏ qua cột 0 và 1 (ảnh + icon)
                            row.Cells[2].Value = i;
                            row.Cells[3].Value = dr["productCode"].ToString();
                            row.Cells[4].Value = dr["productName"].ToString();
                            row.Cells[5].Value = dr["digitCode"].ToString();
                            row.Cells[6].Value = dr["version"].ToString();
                            row.Cells[7].Value = dr["createat"].ToString();
                            row.Cells[8].Value = dr["createby"].ToString();
                            row.Cells[9].Value = dr["updateat"].ToString();
                            row.Cells[10].Value = dr["updateby"].ToString();
                            i++;
                        }
                    }
                }
                catch (Exception ex)
                {

                }
            }
        }
        private void dgvMasterData_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            string colName = dgvMasterData.Columns[e.ColumnIndex].Name;
            if (colName == "Edit")
            {
                MDModuleApp module = new MDModuleApp();
                module.txtProdCode.Text = dgvMasterData.Rows[e.RowIndex].Cells[3].Value?.ToString();
                module.txtProdName.Text = dgvMasterData.Rows[e.RowIndex].Cells[4].Value?.ToString();
                module.txtCode.Text = dgvMasterData.Rows[e.RowIndex].Cells[5].Value?.ToString();
                module.txtVersion.Text = dgvMasterData.Rows[e.RowIndex].Cells[6].Value?.ToString();

                module.btnSave.Enabled = false;
                module.btnUpdate.Enabled = true;
                module.btnDelete.Enabled = false;
                module.txtProdCode.Enabled = false;
                module.ShowDialog(this);
            }
            else if (colName == "Delete")
            {
                if (CustomMessageBox.Show("Do you wanna delete this record", "Delete Comfirm") == DialogResult.OK)
                {
                    string prodCode = dgvMasterData.Rows[e.RowIndex].Cells[3].Value.ToString();
                    using (SqlConnection con = new SqlConnection(sqlName))
                    using (SqlCommand cm = new SqlCommand("DELETE FROM MasterData WHERE productCode = @productCode", con))
                    {
                        cm.Parameters.AddWithValue("@productCode", prodCode);
                        try
                        {
                            con.Open();
                            cm.ExecuteNonQuery();
                            LoadMasterData();
                            AddLog("Delete Data", $"Deleted product with code: {prodCode}");
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Error deleting data: " + ex.Message);
                        }
                    }
                }
            }
        }
        private void btnRefresh_Click(object sender, EventArgs e)
        {
            LoadMasterData();
        }
        private void btnAddData_Click(object sender, EventArgs e)
        {
            MDModuleApp module = new MDModuleApp();
            module.btnSave.Enabled = true;
            module.btnUpdate.Enabled = false;
            module.ShowDialog(this);
        }
        private void btnDownload_Click(object sender, EventArgs e)
        {
            if (dgvMasterData.Rows.Count == 0)
            {
                MessageBox.Show("No data to export.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DataTable mdtable = CreateDataTableFromDataGridView(dgvMasterData);
            LocalReport report = new LocalReport();
            try
            {
                string Path = AppDomain.CurrentDomain.BaseDirectory + @"CLF_MasterData.rdlc";
                report.ReportPath = Path;
                ReportParameter[] p =
                {
                    new ReportParameter("pUsername", userinfor.Fullname)
                };
                report.SetParameters(p);
                ReportDataSource rds = new ReportDataSource("DataSet1", mdtable);
                report.DataSources.Clear();
                report.DataSources.Add(rds);
                // Hiển thị cửa sổ lưu
                SaveFileDialog saveFileDialog = new SaveFileDialog();
                saveFileDialog.Filter = "PDF files (*.pdf)|*.pdf";
                saveFileDialog.Title = "Save PDF File";
                saveFileDialog.FileName = $"Master Data {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")}.pdf";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    // Xuất báo cáo ra file PDF
                    Warning[] warnings;
                    string[] streamIds;
                    string mimeType, encoding, extension;

                    byte[] pdfContent = report.Render("PDF", null, out mimeType, out encoding, out extension, out streamIds, out warnings);

                    // Lưu vào file PDF
                    File.WriteAllBytes(saveFileDialog.FileName, pdfContent);
                    MessageBox.Show("Report exported successfully.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private DataTable CreateDataTableFromDataGridView(Guna2DataGridView dataGridView)
        {
            DataTable dataTable = new DataTable();

            // Thêm các cột vào DataTable
            foreach (DataGridViewColumn column in dataGridView.Columns)
            {
                if (column.Visible) // Chỉ thêm cột hiển thị
                {
                    dataTable.Columns.Add(column.Name, column.ValueType ?? typeof(string));
                }
            }

            // Thêm các hàng vào DataTable
            foreach (DataGridViewRow row in dataGridView.Rows)
            {
                if (!row.IsNewRow) // Bỏ qua dòng trống
                {
                    DataRow dataRow = dataTable.NewRow();
                    foreach (DataGridViewColumn column in dataGridView.Columns)
                    {
                        if (column.Visible) // Chỉ lấy dữ liệu từ các cột hiển thị
                        {
                            dataRow[column.Name] = row.Cells[column.Index].Value ?? DBNull.Value;
                        }
                    }
                    dataTable.Rows.Add(dataRow);
                }
            }

            return dataTable;
        }
        #endregion
        #region Page User Manager
        public void LoadUser()
        {
            dgvUser.Rows.Clear();
            using (SqlConnection con = new SqlConnection(sqlName))
            using (SqlCommand cm = new SqlCommand("SELECT * FROM Users where role != 'admin'", con))
            {
                try
                {
                    con.Open();
                    using (SqlDataReader dr = cm.ExecuteReader())
                    {
                        if (!dr.HasRows) return;
                        int i = 1;
                        while (dr.Read())
                        {

                            int rowIndex = dgvUser.Rows.Add();
                            DataGridViewRow row = dgvUser.Rows[rowIndex];

                            // Gán dữ liệu từ cột 2 trở đi, bỏ qua cột 0 và 1 (ảnh + icon)
                            row.Cells[2].Value = i;
                            row.Cells[3].Value = dr["username"].ToString();
                            row.Cells[4].Value = dr["password"].ToString();
                            row.Cells[5].Value = dr["fullname"].ToString();
                            row.Cells[6].Value = dr["userid"].ToString();
                            row.Cells[7].Value = dr["role"].ToString();
                            i++;
                        }
                    }
                }
                catch (Exception ex)
                {

                }
            }
        }
        private void dgvUser_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            string colName = dgvUser.Columns[e.ColumnIndex].HeaderText;
            if (colName == "Edit")
            {
                UserModuleForm module = new UserModuleForm();
                module.txtUsername.Text = dgvUser.Rows[e.RowIndex].Cells[3].Value.ToString();
                module.txtPass.Text = dgvUser.Rows[e.RowIndex].Cells[4].Value.ToString();
                module.txtFullname.Text = dgvUser.Rows[e.RowIndex].Cells[5].Value.ToString();
                var userid = dgvUser.Rows[e.RowIndex].Cells[6].Value.ToString();
                //if (module.cbbRole.Items.Contains(userid))
                //    module.cbbRole.SelectedIndex = module.cbbRole.Items.IndexOf(userid);
                module.cbbRole.SelectedItem = dgvUser.Rows[e.RowIndex].Cells[6].Value.ToString() + " - " + dgvUser.Rows[e.RowIndex].Cells[7].Value.ToString();
                module.btnSave.Enabled = false;
                module.btnUpdate.Enabled = true;
                module.btnDelete.Enabled = false;
                module.txtUsername.Enabled = false;
                module.Show(this);
            }
            else if (colName == "Delete")
            {
                if (CustomMessageBox.Show("Do you wanna delete this record", "Delete Comfirm") == DialogResult.OK)
                {
                    string username = dgvUser.Rows[e.RowIndex].Cells[3].Value.ToString();
                    using (SqlConnection con = new SqlConnection(sqlName))
                    using (SqlCommand cm = new SqlCommand("DELETE FROM Users WHERE username = @username", con))
                    {
                        cm.Parameters.AddWithValue("@username", username);
                        try
                        {
                            con.Open();
                            cm.ExecuteNonQuery();
                            LoadUser();
                            AddLog("Delete User", $"Deleted Username: {username}");
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Error deleting data: " + ex.Message);
                        }
                    }
                }
            }
        }
        private void btnAddUser_Click(object sender, EventArgs e)
        {
            UserModuleForm module = new UserModuleForm();
            module.btnSave.Enabled = true;
            module.btnUpdate.Enabled = false;
            module.Show(this);
        }
        private void btnRefreshUser_Click(object sender, EventArgs e)
        {
            LoadUser();
        }
        #endregion
        public void AddLog(string action, string message)
        {
            //AuditTrail.Log("AuditTrail", action, message, userinfor.Fullname, sqlName);
        }

        private void lblUser_TextChanged(object sender, EventArgs e)
        {
            foreach (Control ctrl in pnNav.Controls)
            {
                if (ctrl is Guna2Button btn)
                {
                    int tag = int.TryParse(btn.Tag?.ToString(), out int lv) ? lv : 0;
                    btn.Visible = userinfor.UserID >= tag ? true : false;
                }
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Dispose();
            this.Close();
        }
    }
}
