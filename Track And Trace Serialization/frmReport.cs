using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Forms;
using Guna.UI2.WinForms;
using Microsoft.Reporting.WebForms;
using Microsoft.Reporting.WinForms;
using OfficeOpenXml;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.StartPanel;

namespace TrackAndTraceSerialization
{
    public partial class frmReport : Form
    {
        private string sqlName = "Data Source=(local)\\SQLEXPRESS;Initial Catalog=Cholimex;Integrated Security=True";
        private DateTime dt_Start, dt_End;
        private DateTime dt_LogStart, dt_LogEnd;
        
        private DataTable dt = new DataTable();
        private DataTable dt1 = new DataTable();
        public frmReport()
        {
            InitializeComponent();
            
            InitializeTabs();
        }
        #region Tabcontrol
        private void InitializeTabs()
        {
            tabControl1.ItemSize = new Size(1, 1); // Hide tab headers
            List<Guna2Button> buttons = new List<Guna2Button> { btnShift, btnDetail, btnEventLog };
            //home page
            btnShift.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage1, buttons, btnShift);
            //main page
            btnDetail.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage2, buttons, btnDetail);
            btnEventLog.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage3, buttons, btnEventLog);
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
            frmMain mainForm = (frmMain)Application.OpenForms["frmMain"];
            sqlName = mainForm.sqlName;
            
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

        private void ExportExcel(DateTime startTime, DateTime endTime, string pass, string nr, string total, string wr)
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
                worksheet.Cells[1, 5].Value = $"NR: {nr}";
                worksheet.Cells[1, 6].Value = $"WR: {wr}";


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
                    new ReportParameter("pVersion",version),
                    new ReportParameter("pUsername", userinfor.Fullname)

                };
                report.SetParameters(p);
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
        public DataTable GetAuditLog(string starttime, string endtime)
        {
            try
            {
                DataTable dt = new DataTable();
                string query = "SELECT * FROM AuditTrail WHERE TimeStamp BETWEEN  @StartTime AND @EndTime order by Timestamp ASC;";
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

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Dispose();
            this.Close();
        }
    }
}
