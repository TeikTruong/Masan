using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using Cognex.DataMan.SDK;
using Cognex.DataMan.SDK.Utils;
using Communication.Plc;
using Guna.UI2.WinForms;
using Newtonsoft.Json;
using Velopack;
using Velopack.Sources;

using Pen = System.Drawing.Pen;

namespace TrackAndTraceSerialization
{
    public partial class frmMain : Form
    {
        private const string RepoUrl = "https://github.com/TeikTruong/Masan";
        public string sqlName;
        public string syncPushPath;
        public Functions func = new Functions();
        public Config config = new Config();

        private bool b_UpdateBit_Old = false;
        private bool b_UpdateUI = false;
        private bool b_SensorCheck = false;
        private string dmr_read_result = "";
        private string result_status = "";
        private string ref_data = "";
        private bool b_UpdateControl = false;
        private Fx5U_Enet plc;
        private PLCTagOutput PLC_Output = new PLCTagOutput();
        private PLCTagInput PLC_Input = new PLCTagInput();
        private DataWatcher<ushort[]> _watcher = new DataWatcher<ushort[]>();
        private RunningInfor infor = new RunningInfor();
        public DataWatcher<double> _watchersw = new DataWatcher<double>();
        private DataWatcher<bool> _watcherSensor = new DataWatcher<bool>();
        #region initialize DataMan SDK
        private CancellationTokenSource cts = new CancellationTokenSource();
        private DataManSystem _system;
        private ISystemConnector _connector;
        private ResultCollector _results;
        private GuiLogger _logger;
        private SynchronizationContext _syncContext = null;
        private object _currentResultInfoSyncLock = new object();
        #endregion
        public VirtualKeyboardForm keyboardForm = new VirtualKeyboardForm();
        private Image dmr_image = null;
        private readonly object imageLock = new object();
        public bool IsLockScreen = false;
        private List<string> FailsafeChecks = new List<string>();
        private string challengetest = "9999999999";
        private string digitCode_Backup = "";
        private Stopwatch Stopwatch = new Stopwatch();
        public frmMain()
        {
            InitializeComponent();
            var verssion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(4);
            RunningLoader.CreateDefault();
            ConfigLoader.CreateDefault();
            InitializeTabs();
            _syncContext = SynchronizationContext.Current;
            _watcher.ValueChanged += (s, e) => UpdateUIs();
            config = ConfigLoader.Load();
            infor = RunningLoader.Load();
            _watchersw.ValueChanged += (s, e) => UpdateProcessTime();
            _watcherSensor.ValueChanged += (s, e) => UpdateSensorChecks();
            lblStatus.Text = "Version: " + verssion;
        }
        #region Check Update
        private async void btnCheck_Click(object sender, EventArgs e)
        {
            await CheckUpdateAsync();
        }
        private async Task CheckUpdateAsync()
        {
            btnCheck.Enabled = false;
            try
            {
                lblStatus.Text = "Đang kiểm tra....";
                await Task.Delay(1000); // Giả lập chờ 1 giây để thấy status
                var mgr = new UpdateManager(new GithubSource(RepoUrl, null, false));
                if (!mgr.IsInstalled)
                {
                    lblStatus.Text = "Chưa cài bằng Setup.exe nên không cập nhật.";
                    return;
                }

                lblStatus.Text = "Đang kiểm tra...";
                var update = await mgr.CheckForUpdatesAsync();
                if (update == null)
                {
                    lblStatus.Text = "Bạn đang dùng bản mới nhất.";
                    return;
                }

                await mgr.DownloadUpdatesAsync(update,
                    p => BeginInvoke((Action)(() => lblStatus.Text = "Đang tải... " + p + "%")));

                lblStatus.Text = "Đã tải bản " + update.TargetFullRelease.Version;
                if (MessageBox.Show(this, "Cập nhật và khởi động lại ngay?", "Có bản mới",
                        MessageBoxButtons.YesNo) == DialogResult.Yes)
                    mgr.ApplyUpdatesAndRestart(update);
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Lỗi cập nhật: " + ex.Message;
            }
            finally
            {
                btnCheck.Enabled = true;
            }
        }
        #endregion
        #region Tabcontrol
        private void InitializeTabs()
        {
            tabControl1.ItemSize = new Size(1, 1); // Hide tab headers
            List<Guna2Button> buttons = new List<Guna2Button> { btnHome, btnMain, btnUserManager, btnMasterData, btnAlarmView };
            //home page
            btnHome.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage1, buttons, btnHome);
            //main page
            btnMain.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage2, buttons, btnMain);
            //setting page
            btnUserManager.Click += (s, e) => { SwitchTabAndUpdateButton(tabControl1, tabPage3, buttons, btnUserManager); LoadUser(); };
            // config camera page
            btnMasterData.Click += (s, e) => { SwitchTabAndUpdateButton(tabControl1, tabPage4, buttons, btnMasterData); LoadMasterData(); };
            btnAlarmView.Click += (s, e) => SwitchTabAndUpdateButton(tabControl1, tabPage5, buttons, btnAlarmView);
            btnHome.PerformClick();
        }
        private void SwitchTabAndUpdateButton(TabControl tabControl, TabPage targetTab, List<Guna2Button> buttons, Guna2Button clickedButton)
        {
            // Chuyển TabPage
            tabControl.SelectedTab = targetTab;

            foreach (var btn in buttons)
            {
                if (btn == clickedButton)
                {
                    lblTitle.Text = btn.Text + " Page"; // Update the title label with the button text
                    btn.Checked = true; // Set the clicked button as checked
                }
                else
                {
                    btn.Checked = false; // Uncheck all other buttons
                }

            }
        }
        #endregion
        private void frmMain_Load(object sender, EventArgs e)
        {
            sqlName = config.ConnectionString;
            syncPushPath = config.SyncPushPath;
            lblUser.Text = "Operator - System";
            AddLog("Start up", "Application is Start Up");
            Task.Run(() =>
            {
                ConnectPLC();
                RunPLCWorker(cts.Token);
            });
            Task.Run(() => ConnectDataManSDK());
            //Ws_Connect(); 
            InitializeRunning();

        }
        #region Page Main
      
        private void InitializeRunning()
        {
            try
            {

                //if (infor.IsRunning)
                //{
                //    btnStart.Text = "Running";
                //    btnStart.FillColor = Color.FromArgb(106, 176, 35);
                //    txtLot.Text = infor.lotNo;
                //    txtSite.Text = infor.Site;
                //    txtLine.Text = infor.Line;
                //    cbbProdCode_DropDown(null, null);
                //    if (cbbProdCode.Items.Contains(infor.productCode))
                //        cbbProdCode.SelectedItem = infor.productCode;
                //    else
                //    {
                //        AddLog("Warning", "Saved product code not found in database.", false);
                //        return;
                //    }
                //    CheckProcessDataStatus(infor.reportID, stsRunChecks, stsTimedChecks, stsEndChecks);
                //    cbbProdCode.Enabled = false;
                //    txtLot.Enabled = false;
                //    txtSite.Enabled = false;
                //    txtLine.Enabled = false;
                //    btnTakeCheck.Enabled = true;
                //    btnUpdateCheck.Enabled = true;
                //    btnFailsafeCheck.Enabled = true;
                //}
                //else
                //{
                //    btnStart.Text = "Stopped";
                //    btnStart.FillColor = Color.FromArgb(215, 0, 0);
                //    cbbProdCode.Enabled = true;
                //    txtLot.Enabled = true;
                //    txtSite.Enabled = true;
                //    txtLine.Enabled = true;
                //    btnTakeCheck.Enabled = false;
                //    btnUpdateCheck.Enabled = false;
                //    btnFailsafeCheck.Enabled = false;
                //}
                //PLC_Output.StartSystem = infor.IsRunning; // System Start Ready
            }
            catch (Exception ex)
            {
            }
        }
        private void btnStart_Click(object sender, EventArgs e)
        {
            //if (!plc.IsConnected) return;
            if (!infor.IsRunning)
            {
                if (string.IsNullOrEmpty(lblDigitCode.Text.Trim()) || string.IsNullOrEmpty(txtLot.Text.Trim()) || string.IsNullOrEmpty(txtSite.Text) || string.IsNullOrEmpty(txtLine.Text))
                {
                    AddLog("Warning", "Please select product code before starting the system.", false);
                    CustomMessageBox.Show("Please select product code or enter lot no before starting the system.", "Warning");
                    return;
                }
                if (CustomMessageBox.Show("Product packed correctly with sleeve/packaging", "Operation set up checks") == DialogResult.OK) { AddLog("Operation set up checks", "Product packed correctly with sleeve/packaging"); }
                else return;
                infor.IsRunning = true;
                btnStart.Text = "Running";
                btnStart.FillColor = Color.FromArgb(106, 176, 35);

                Task.Run(async () =>
                {
                    PLC_Output.Rst_Counter = true;
                    await Task.Delay(50);
                    PLC_Output.Rst_Counter = false;
                });
                if (infor.digitCode == challengetest) // Test Mode
                {
                    infor.digitCode = digitCode_Backup;
                }
                DataTable dt = func.SQL_InsertReport(sqlName, "RecordData", infor.Site, DateTime.Now.ToString(), "", infor.Line, infor.productCode, infor.productName, infor.lotNo,
                                                0, 0, 0, infor.digitCode, 0, userinfor.Fullname, "", infor.Version);
                if (dt.Rows.Count > 0)
                {
                    infor.reportID = (int)dt.Rows[0]["id"];
                }
                else
                {
                    AddLog("Error", "Failed to create new report in database.", false);
                    CustomMessageBox.Show("Failed to create new report in database.", "Error");
                    infor.IsRunning = false;
                    btnStart.Text = "Stopped";
                    btnStart.FillColor = Color.FromArgb(215, 0, 0);
                    return;
                }

                AddLog("System", "System is Running");
                cbbProdCode.Enabled = false;
                txtLot.Enabled = false;
                txtSite.Enabled = false;
                txtLine.Enabled = false;
            
                btnFailsafeCheck.Enabled = true;
          

            }
            else //Finish System
            {
                if (!(CustomMessageBox.Show("Are you sure you want to finish the system?", "Stop Confirmation") == DialogResult.OK))
                {
                    return;
                }
                infor.IsRunning = false;
                btnStart.Text = "Stopped";
                btnStart.FillColor = Color.FromArgb(215, 0, 0);
                AddLog("System", "System is Stopped");
                func.SQL_UpdateReport(sqlName, "RecordData", infor.reportID, DateTime.Now.ToString(), (int)ToDouble(PLC_Input.WrongCode), (int)ToDouble(PLC_Input.Fail), (int)ToDouble(PLC_Input.Pass), (int)ToDouble(PLC_Input.Total), userinfor.Fullname);
                cbbProdCode.Enabled = true;
                txtLot.Enabled = true;
                txtSite.Enabled = true;
                txtLine.Enabled = true;
                btnFailsafeCheck.Enabled = false;
          
                FailsafeChecks.Clear();
                Change_ControlFSC(FailsafeChecks);
                infor.digitCode = digitCode_Backup;
            }
            PLC_Output.StartSystem = infor.IsRunning; // System Start Ready
            lblDigitCode.Text = infor.digitCode;
            //Update_ComponentInfor();
            try
            {
                RunningLoader.Save(infor);
            }
            catch { }
        }
        private void ConnectPLC()
        {
            var tag = Properties.Settings.Default;
            if (plc != null)
            {
                plc.Close();
                plc = null;
            }
            plc = new Fx5U_Enet();
            bool connect = plc.Connect(tag.PLCAddress, tag.Port);
            //bool connect = plc.Connect("192.168.10.10", 4000);
            SetPLCStatusUI(connect);
        }
        private async Task ReconnectPLC(CancellationToken token)
        {
            while (!plc.IsConnected && !token.IsCancellationRequested)
            {
                try
                {
                    plc.Close();
                    bool ok = plc.Connect(Properties.Settings.Default.PLCAddress, Properties.Settings.Default.Port);
                    if (ok)
                    {

                        SetPLCStatusUI(true);
                        break;
                    }
                    else
                    {
                        SetPLCStatusUI(false);
                    }
                }
                catch (Exception ex)
                {

                }
                await Task.Delay(5000, token);
            }
        }
        private async Task RunPLCWorker(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                Stopwatch.Restart();
                if (!plc.IsConnected)
                {
                    SetPLCStatusUI(false);
                    await ReconnectPLC(token);
                    SetPLCStatusUI(true);
                    continue;
                }
                PLC_Output.WF_Connected = true;
                if (FailsafeChecks.Count > 0) PLC_Output.Reserved[0] = true;
                else PLC_Output.Reserved[0] = false;
                ushort[] output = DataMapper.TargetToArrayUshort(PLC_Output, 40);
                if (!plc.MemoryAreaWrite(MemoryArea.D, 4100, 40, output)) continue;

                if (!plc.MemoryAreaRead(MemoryArea.D, 4000, 69, out ushort[] input)) continue;
                else
                {
                    DataMapper.ArrayUshortToTarget(PLC_Input, input);
                    ushort[] data = new ushort[16];
                    Array.Copy(PLC_Input.Ref_Data, 0, data, 0, 16);
                    ref_data = ConvertUshorttoString(PLC_Input.Ref_Len, data);
                    _watcher.Value = input; // Update watcher with new input values
                    if (b_UpdateControl)
                    {
                        //Update_ControlPanel();
                        b_UpdateControl = false;
                    }
                }
                if (PLC_Input.UpdateBit && !b_UpdateBit_Old)
                {
                    _ = Task.Run(() => Update_Require());
                }
                b_UpdateBit_Old = PLC_Input.UpdateBit;
                if ((ref_data != infor.digitCode))
                {
                    _ = Task.Run(async () =>
                    {
                        ushort[] code = WriteDatatoPLC(infor.digitCode);
                        Array.Copy(code, 0, PLC_Output.UserData, 0, code.Length);
                        PLC_Output.Set_UserData = true;
                        await Task.Delay(50);
                        PLC_Output.Set_UserData = false;
                    });

                }

                bool sensorcheck = PLC_Input.CameraResult == 16 ? true : false;
                if (sensorcheck && !b_SensorCheck)
                {
                    UpdateSensorChecks();
                }
                b_SensorCheck = sensorcheck;
                //watch.Stop();
                await Task.Delay(10, token);
                Stopwatch.Stop();
                _watchersw.Value = Stopwatch.Elapsed.TotalMilliseconds; // Update process time
            }
        }
        private void UpdateUIs()
        {
            if (IsDisposed || Disposing)
                return;

            if (InvokeRequired)
            {
                try
                {
                    Invoke((Action)UpdateUI);
                }
                catch (ObjectDisposedException)
                {
                    // Form is disposed, ignore or log as needed
                }
                catch (InvalidOperationException)
                {
                    // Handle or log if needed
                }
            }
            else
            {
                UpdateUI();
            }
        }
        private void UpdateUI()
        {
            if (IsDisposed || Disposing)
                return;
            //Control Panel Display
            ChangeStatusButton((object)btnActiveCamera, PLC_Input.TriggerReady);
            ChangeStatusButton((object)btnActivePusher, PLC_Input.RejectReady);
            ChangeStatusButton((object)btnActivePusher, PLC_Input.ConveyorRunning);
            if (!b_ChangeParameter)
            {
                txtDelayCamera.Text = PLC_Input.DelayCamera.ToString();
                //txtDelayPusher.Text = PLC_Input.DelayReject.ToString();
            }
            btnRstAlarm.FillColor = PLC_Input.Alarm ? Color.Crimson : Color.White;
            //Statistical Display
            lblTotal.Text = ToDouble(PLC_Input.Total).ToString(); lblPass.Text = ToDouble(PLC_Input.Pass).ToString(); lblNR.Text = ToDouble(PLC_Input.Fail).ToString(); lblWR.Text = ToDouble(PLC_Input.WrongCode).ToString();
            if (b_UpdateUI)
            {
                b_UpdateUI = false;
                if (result_status == "OK")
                {
                    lblStsResult.Text = "OK"; lblStsResult.ForeColor = Color.FromArgb(106, 176, 35);
                    picStsResult.Image = Properties.Resources.check_circle;
                }
                else if (result_status == "NR")
                {
                    lblStsResult.Text = "NR"; lblStsResult.ForeColor = Color.FromArgb(220, 20, 60);
                    picStsResult.Image = Properties.Resources.circle_xmark;
                }
                else if (result_status == "WR")
                {
                    lblStsResult.Text = "WR"; lblStsResult.ForeColor = Color.FromArgb(220, 20, 60);
                    picStsResult.Image = Properties.Resources.circle_xmark;
                }
                else
                {
                    lblStsResult.Text = "Abnormal"; lblStsResult.ForeColor = Color.FromArgb(220, 20, 60);
                    picStsResult.Image = Properties.Resources.circle_xmark;
                }
                lblResult.Text = dmr_read_result;
            }
            //lblResult.Text = dmr_read_result;
            //lblprocesstime.Text = Stopwatch.ElapsedMilliseconds.ToString("F2") + " ms";
        }
        private void UpdateProcessTime()
        {
            if (IsDisposed || Disposing)
                return;
            if (InvokeRequired)
            {
                try
                {
                    Invoke((Action)(() =>
                    {
                        lblprocesstime.Text = _watchersw.Value.ToString("F2") + " ms";
                    }));
                }
                catch (ObjectDisposedException)
                {
                    // Form is disposed, ignore or log as needed
                }
                catch (InvalidOperationException)
                {
                    // Handle or log if needed
                }
            }
            else
            {
                lblprocesstime.Text = _watchersw.Value.ToString("F2") + " ms";
            }
        }
        private void UpdateSensorChecks()
        {
            if (IsDisposed || Disposing)
                return;
            if (InvokeRequired)
            {
                try
                {
                    Invoke((Action)(() =>
                    {

                        lblStsResult.Text = "ERR"; lblStsResult.ForeColor = Color.FromArgb(220, 20, 60);
                        picStsResult.Image = Properties.Resources.circle_xmark;
                        lblResult.Text = "Sensor Checks Fail";
                    }));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                { }

            }
            else
            {

                lblStsResult.Text = "ERR"; lblStsResult.ForeColor = Color.FromArgb(220, 20, 60);
                picStsResult.Image = Properties.Resources.circle_xmark;
                lblResult.Text = "Sensor Checks Fail";
            }
        }
        private void ChangeStatusButton(object sender, bool status)
        {
            if (sender is Guna2Button button)
            {
                button.FillColor = status ? Color.FromArgb(106, 176, 35) : Color.Crimson;
                button.Text = status ? "ON" : "OFF";
            }
        }
        private void StsPLC(bool status)
        {
            stsConnect.FillColor = status ? Color.FromArgb(106, 176, 35) : Color.FromArgb(215, 0, 0);
            lblStsConnect.Text = status ? "PLC is connected" : "PLC is disconnected";
            //Update_ControlPanel();
        }
        private void SetPLCStatusUI(bool status)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() =>
                {
                    // Add the logic to update the UI here
                    StsPLC(status);
                }));
            }
            else
            {
                // Directly update the UI if Invoke is not required
                StsPLC(status);
            }
        }
        private void Update_Require()
        {
            switch (PLC_Input.CameraResult)
            {
                case 1:
                    result_status = "OK";
                    break;
                case 2:
                    result_status = "NR";
                    break;
                case 4:
                    result_status = "WR";
                    break;

                default:
                    result_status = "Abnormal";
                    break;
            }

            ushort[] code = new ushort[16];
            Array.Copy(PLC_Input.InspectionData, 1, code, 0, 16);
            dmr_read_result = ConvertUshorttoString(PLC_Input.InspectionData[0], code);
            //Update_Result(dmr_read_result, result_status);
            //Update_Statistical();

            if (infor.productCode == null || infor.digitCode == null)
            {
                AddLog("Error", "Missing required information for result update.", false);
                return;
            }
            using (SqlConnection con = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand("INSERT INTO RecordCode (productCode, digitCode, resultCode, status) VALUES (@productCode, @digitCode, @resultCode, @status)", con))
            {
                cmd.Parameters.AddWithValue("@productCode", infor.productCode);
                cmd.Parameters.AddWithValue("@digitCode", infor.digitCode);
                cmd.Parameters.AddWithValue("@resultCode", dmr_read_result);
                cmd.Parameters.AddWithValue("@status", result_status);
                try
                {
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
                catch (Exception ex)
                {
                    AddLog("Error", "Failed to insert result data: " + ex.Message, false);
                }
                finally
                {
                    con.Close();
                }
            }
            b_UpdateUI = true;
            UpdateUIs();
        }
  
        private async void btnActiveCamera_Click(object sender, EventArgs e)
        {
            PLC_Output.TriggerEnable = true;
            await Task.Delay(100);
            PLC_Output.TriggerEnable = false;
            b_UpdateControl = true;
        }
        private async void btnActivePusher_Click(object sender, EventArgs e)
        {
            PLC_Output.RejectEnable = true;
            await Task.Delay(100);
            PLC_Output.RejectEnable = false;
            b_UpdateControl = true;
        }
       
        private async void btnReset_Click(object sender, EventArgs e)
        {
            if (CustomMessageBox.Show("Are you sure to reset Statistical?", "Reset Statistic") != DialogResult.OK) return;

            AddLog("Reset Statistic", "Statistical is Reset");
            PLC_Output.Rst_Counter = true;
            await Task.Delay(100);
            PLC_Output.Rst_Counter = false;
        }
        private async void btnRstAlarm_Click(object sender, EventArgs e)
        {
            if (!PLC_Input.Alarm) return;
            string message = ""; string action = "";
            switch (PLC_Input.CameraResult)
            {
                case 16:

                    if (FailsafeChecks.Contains("sensorcheck"))
                    {
                        action = "Failsafe Checks";
                        message = "Reset Sensor Check Test Alarm";
                        //FailsafeChecks.Remove("sensorcheck");
                        Change_ControlFSC(FailsafeChecks);
                    }
                    else
                    {
                        action = "Reset Alarm";
                        message = "The Sensor is Covered";
                    }
                    break;
                case 2:
                    ;
                    if (FailsafeChecks.Contains("noread"))
                    {
                        action = "Failsafe Checks";
                        //FailsafeChecks.Remove("noread");
                        Change_ControlFSC(FailsafeChecks);
                    }
                    else
                        action = "Reset Alarm";
                    if (CustomMessageBox.Show("Confirm Alarm:\r\n - Yes, No Read Alarm\r\n - No, Wrong Read Alarm", "Reset Alarm") == DialogResult.OK)
                    {
                        message = "Reset No Read Alarm";
                    }
                    else message = "Reset Wrong Read Alarm";
                    break;
                case 4:
                    message = "Reset Wrong Read Alarm";
                    if (FailsafeChecks.Contains("wrongread"))
                    {
                        action = "Failsafe Checks";
                        //FailsafeChecks.Remove("wrongread");
                        Change_ControlFSC(FailsafeChecks);
                    }
                    else action = "Reset Alarm";
                    break;

                default:
                    message = "Reset Unknown Alarm";
                    break;
            }
            PLC_Output.Rst_Alarm = true;
            await Task.Delay(50);
            PLC_Output.Rst_Alarm = false;
            AddLog(action, message);
        }
        private async void Change_ControlFSC(List<string> failsafeChecks)
        {
            if (failsafeChecks.Count == 0)
            {
                infor.digitCode = digitCode_Backup;
                ushort[] code = WriteDatatoPLC(infor.digitCode);
                Array.Copy(code, 0, PLC_Output.UserData, 0, code.Length);
                PLC_Output.Set_UserData = true;
                await Task.Delay(50);
                PLC_Output.Set_UserData = false;
                lblDigitCode.Text = infor.digitCode;
                btnFailsafeCheck.FillColor = Color.White;
            }
            else
            {
                btnFailsafeCheck.FillColor = Color.Crimson;
            }
        }
        private void btnFailsafeCheck_Click(object sender, EventArgs e)
        {
            if (FailsafeChecks.Count > 0)
            {
                if (!(CustomMessageBox.Show("Do you want to finish FSC", "Clear Failsafe Checks") == DialogResult.OK))
                {
                    return;
                }
                AddLog("Failsafe Checks", "Failsafe Checks are finished");
                //AddLog("Failsafe Checks", "Product packed correctly with sleeve/packaging");
                infor.digitCode = digitCode_Backup;
                FailsafeChecks.Clear();
                //if ((CustomMessageBox.Show("Do you want to reset the counter?", "Reset Counter") == DialogResult.OK))
                //{
                //    Task.Run(async () =>
                //    {
                //    PLC_Output.Rst_Counter = true;
                //    await Task.Delay(50);
                //    PLC_Output.Rst_Counter = false;
                //    });
                //}
            }
            else
            {
                FailsafeChecks.Add("wrongread");
                FailsafeChecks.Add("noread");
                FailsafeChecks.Add("sensorcheck");
                AddLog("Failsafe Checks", "Failsafe Checks are active");
                digitCode_Backup = infor.digitCode;
                infor.digitCode = challengetest;
            }
            ushort[] code = WriteDatatoPLC(infor.digitCode);
            Array.Copy(code, 0, PLC_Output.UserData, 0, code.Length);
            Task.Run(async () =>
            {
                PLC_Output.Set_UserData = true;
                await Task.Delay(50);
                PLC_Output.Set_UserData = false;
            });
            lblDigitCode.Text = infor.digitCode;
            Change_ControlFSC(FailsafeChecks);
        }
        private async void btnExit_Click(object sender, EventArgs e)
        {
            if (!(CustomMessageBox.Show("Are you sure you want to exit?", "Exit Confirmation") == DialogResult.OK))
            {
                return;
            }
            AddLog("Shutdown", "Application is Shutdown");
            cts.Cancel();
            plc?.Close();
          
            Application.Exit();
        }
        private void EnqueueUIUpdate(Action updateAction)
        {
            if (InvokeRequired)
            {
                BeginInvoke(updateAction);
            }
            else
            {
                updateAction();
            }
        }
        private void cbbProdCode_DropDown(object sender, EventArgs e)
        {
            using (SqlConnection con = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand("SELECT productCode FROM MasterData", con))
            {
                try
                {
                    con.Open();
                    SqlDataReader reader = cmd.ExecuteReader();
                    cbbProdCode.Items.Clear();
                    while (reader.Read())
                    {
                        cbbProdCode.Items.Add(reader["productCode"].ToString());
                    }
                }
                catch (Exception ex)
                {
                    AddLog("Error", "Failed to load product codes: " + ex.Message, false);
                }
                finally
                {
                    con.Close();
                }
            }
        }
        private async void cbbProdCode_SelectedIndexChanged(object sender, EventArgs e)
        {
            infor.productCode = cbbProdCode.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(infor.productCode)) return;
            using (SqlConnection con = new SqlConnection(sqlName))
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM MasterData WHERE productCode = @productCode", con))
            {
                cmd.Parameters.AddWithValue("@productCode", infor.productCode);
                try
                {
                    con.Open();
                    var reader = cmd.ExecuteReader();
                    if (reader.Read())
                    {
                        infor.productCode = reader["productCode"] as string ?? "";
                        infor.productName = reader["productName"] as string ?? "";
                        infor.digitCode = reader["digitCode"] as string ?? "";
                        infor.Version = reader["version"] as string ?? "";
                        infor.delay_time = reader["delaytime"] != DBNull.Value ? Convert.ToInt32(reader["delaytime"]) : 0;

                        lblProdName.Text = infor.productName;
                        lblDigitCode.Text = infor.digitCode;
                        lblVersion.Text = infor.Version;
                        if (infor.productCode != Properties.Settings.Default.productCode)
                            txtLot.Text = txtSite.Text = txtLine.Text = "";
                        //Update_ComponentInfor();
                    }
                }
                catch (Exception ex)
                {
                    AddLog("Error", "Failed to load product information: " + ex.Message, false);
                }

            }
            ushort[] code = WriteDatatoPLC(infor.digitCode);
            Array.Copy(code, 0, PLC_Output.UserData, 0, code.Length);
            PLC_Output.Set_UserData = true;
            await Task.Delay(50);
            PLC_Output.Set_UserData = false;
            Properties.Settings.Default.productCode = infor.productCode;
            Properties.Settings.Default.Save();

        }
        private void txtDelayCamera_KeyPress(object sender, KeyPressEventArgs e)
        {
            b_ChangeParameter = true;
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && (e.KeyChar != '.'))
            {
                e.Handled = true;
            }

            if ((e.KeyChar == '.') && ((sender as TextBox).Text.IndexOf('.') > -1))
            {
                e.Handled = true;
            }
        }
        private async void btnApply_Click(object sender, EventArgs e)
        {
            int delaycamera = 0;
            if (ushort.TryParse(txtDelayCamera.Text, out ushort delayCamera))
            {
                PLC_Output.DelayCamera = delayCamera;
                delaycamera = (int)delayCamera;
                PLC_Output.SetTime = true;
                await Task.Delay(50);
                PLC_Output.SetTime = false;
            }
            else
            {
                AddLog("Error", "Invalid input for delay values. Please enter valid numbers.", false);
                return;
            }
            b_ChangeParameter = false;
            _ = Task.Run(() =>
            {
                using (SqlConnection con = new SqlConnection(sqlName))
                using (SqlCommand cmd = new SqlCommand("UPDATE MasterData SET delaytime=@delaytime WHERE productCode=@productCode", con))
                {
                    cmd.Parameters.AddWithValue("@productCode", infor.productCode);
                    cmd.Parameters.AddWithValue("@delaytime", delaycamera);
                    try
                    {
                        con.Open();
                        int rowsAffected = cmd.ExecuteNonQuery();
                        if (rowsAffected > 0)
                        {
                            AddLog("Update Parameter", $"Updated new delay parameters to {infor.productCode} successfully: {delaycamera.ToString()}", false);
                            infor.delay_time = delaycamera;
                            //Update_ComponentInfor();
                        }
                        else
                        {
                            AddLog("Error", "No rows were updated. Please check the product code.", false);
                        }
                    }
                    catch (Exception ex)
                    {
                        AddLog("Error", "Failed to update delay parameters: " + ex.Message, false);
                    }
                }
            });
        }
        private void txtDelayCamera_Enter(object sender, EventArgs e)
        {
            ShowKeyboardForControl(sender as Control);
        }

        #region Connect DataMan SDK
        private bool _DMRisConnected = false;
        private async Task ConnectDataManSDK()
        {
            while (!_DMRisConnected)
            {
                try
                {
                    IPAddress ip = IPAddress.Parse("192.168.0.5");
                    int port = 23;
                    EthSystemConnector conn = new EthSystemConnector(ip, port);
                    conn.UserName = "admin"; // Replace with your username
                    conn.Password = ""; // Replace with your password
                    _connector = conn;

                    _system = new DataManSystem(_connector);
                    _system.DefaultTimeout = 5000;
                    // Subscribe to events that are signalled when the system is connected / disconnected.
                    _system.SystemConnected += new SystemConnectedHandler(OnSystemConnected);
                    _system.SystemDisconnected += new SystemDisconnectedHandler(OnSystemDisconnected);
                    _system.SystemWentOnline += new SystemWentOnlineHandler(OnSystemWentOnline);
                    _system.SystemWentOffline += new SystemWentOfflineHandler(OnSystemWentOffline);
                    _system.KeepAliveResponseMissed += new KeepAliveResponseMissedHandler(OnKeepAliveResponseMissed);
                    _system.BinaryDataTransferProgress += new BinaryDataTransferProgressHandler(OnBinaryDataTransferProgress);
                    _system.OffProtocolByteReceived += new OffProtocolByteReceivedHandler(OffProtocolByteReceived);
                    _system.AutomaticResponseArrived += new AutomaticResponseArrivedHandler(AutomaticResponseArrived);

                    // Subscribe to events that are signalled when the device sends auto-responses.
                    ResultTypes requested_result_types = ResultTypes.ReadXml | ResultTypes.Image | ResultTypes.ImageGraphics;
                    _results = new ResultCollector(_system, requested_result_types);
                    _results.ComplexResultCompleted += Results_ComplexResultCompleted;
                    _results.SimpleResultDropped += Results_SimpleResultDropped;

                    //_system.SetKeepAliveOptions(cbEnableKeepAlive.Checked, 3000, 1000);

                    _system.Connect();
                    _DMRisConnected = true;
                    try
                    {
                        _system.SetResultTypes(requested_result_types);
                        _system.SetKeepAliveOptions(true, 3000, 1000);
                    }
                    catch
                    { }
                }
                catch (Exception ex)
                {
                    CleanupConnection();
                    Invoke(new Action(() =>
                    {
                        stsDMR.FillColor = Color.FromArgb(215, 0, 0);
                        lblStsDMR.Text = "DMR is disconnected";
                        //MessageBox.Show("Error connecting to DataMan: " + ex.Message, "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                    await Task.Delay(500); // Wait before retrying connection
                }
            }
        }
        private void Results_ComplexResultCompleted(object sender, ComplexResult e)
        {
            _syncContext.Post(
                delegate
                {
                    ShowResult(e);
                },
                null);
        }

        private void Results_SimpleResultDropped(object sender, SimpleResult e)
        {
            _syncContext.Post(
                delegate
                {
                    //ReportDroppedResult(e);
                },
                null);
        }
        #region Device Events

        private void OnSystemConnected(object sender, EventArgs args)
        {
            _syncContext.Post(
                delegate
                {
                    stsDMR.FillColor = Color.FromArgb(106, 176, 35);
                    lblStsDMR.Text = "DMR is connected";
                    //Do something with the system nnected event
                },
                null);
            _DMRisConnected = true;
            //Update_ControlPanel();
        }

        private async void OnSystemDisconnected(object sender, EventArgs args)
        {
            // Update UI synchronously on the UI thread
            _syncContext.Post(_ =>
            {
                stsDMR.FillColor = Color.FromArgb(215, 0, 0);
                lblStsDMR.Text = "DMR is disconnected";
                //AddListItem("System disconnected");
            }, null);
            _DMRisConnected = false;
            //Update_ControlPanel();
            // Perform async reconnect outside the UI update
            CleanupConnection();
            await ConnectDataManSDK();
            // Additional logic for reconnecting can go here
        }

        private async void OnKeepAliveResponseMissed(object sender, EventArgs args)
        {
            _syncContext.Post(
                delegate
                {
                    AddLog("KeepAliveResponseMissed", "Keep alive response missed, system may be offline or unreachable.", false);
                    stsDMR.FillColor = Color.FromArgb(215, 0, 0);
                    lblStsDMR.Text = "DMR is disconnected";
                },
                null);
            _DMRisConnected = false;
            //Update_ControlPanel();
            // Perform async reconnect outside the UI update
            CleanupConnection();
            await ConnectDataManSDK();
        }

        private void OnSystemWentOnline(object sender, EventArgs args)
        {
            _syncContext.Post(
                delegate
                {
                    //AddListItem("System went online");
                },
                null);
        }

        private void OnSystemWentOffline(object sender, EventArgs args)
        {
            _syncContext.Post(
                delegate
                {
                    //AddListItem("System went offline");
                },
                null);
        }

        private void OnBinaryDataTransferProgress(object sender, BinaryDataTransferProgressEventArgs args)
        {
            //Log("OnBinaryDataTransferProgress", string.Format("{0}: {1}% of {2} bytes (Type={3}, Id={4})", args.Direction == TransferDirection.Incoming ? "Receiving" : "Sending", args.TotalDataSize > 0 ? (int)(100 * (args.BytesTransferred / (double)args.TotalDataSize)) : -1, args.TotalDataSize, args.ResultType.ToString(), args.ResponseId));
        }

        private void OffProtocolByteReceived(object sender, OffProtocolByteReceivedEventArgs args)
        {
            //Log("OffProtocolByteReceived", string.Format("{0}", (char)args.Byte));
        }

        private void AutomaticResponseArrived(object sender, AutomaticResponseArrivedEventArgs args)
        {
            //Log("AutomaticResponseArrived", string.Format("Type={0}, Id={1}, Data={2} bytes", args.DataType.ToString(), args.ResponseId, args.Data != null ? args.Data.Length : 0));
            _syncContext.Post(delegate
            {


            }, null);
        }
        private void Log(string function, string message)
        {
            if (_logger != null)
                _logger.Log(function, message);
        }

        #endregion
        #region Auxiliary Methods

        private void CleanupConnection()
        {
            if (null != _system)
            {
                _system.SystemConnected -= OnSystemConnected;
                _system.SystemDisconnected -= OnSystemDisconnected;
                _system.SystemWentOnline -= OnSystemWentOnline;
                _system.SystemWentOffline -= OnSystemWentOffline;
                _system.KeepAliveResponseMissed -= OnKeepAliveResponseMissed;
                _system.BinaryDataTransferProgress -= OnBinaryDataTransferProgress;
                _system.OffProtocolByteReceived -= OffProtocolByteReceived;
                _system.AutomaticResponseArrived -= AutomaticResponseArrived;
            }

            _connector = null;
            _system = null;
        }

        private void OnLiveImageArrived(IAsyncResult result)
        {
            try
            {
                Image image = _system.EndGetLiveImage(result);

                _syncContext.Post(
                    delegate
                    {
                        //    Size image_size = Gui.FitImageInControl(image.Size, pictureBox3.Size);
                        //    Image fitted_image = Gui.ResizeImageToBitmap(image, image_size);
                        //    pictureBox3.Image = fitted_image;
                        //    pictureBox3.Invalidate();
                        //    //if (cbLiveDisplay.Checked)
                        //    //{
                        //    _system.BeginGetLiveImage(
                        //        ImageFormat.jpeg,
                        //        ImageSize.Sixteenth,
                        //        ImageQuality.Medium,
                        //        OnLiveImageArrived,
                        //        null);
                        //    //}
                    },
                null);
            }
            catch
            {
            }
        }

        private string GetReadStringFromResultXml(string resultXml)
        {
            try
            {
                XmlDocument doc = new XmlDocument();

                doc.LoadXml(resultXml);

                XmlNode full_string_node = doc.SelectSingleNode("result/general/full_string");

                if (full_string_node != null && _system != null && _system.State == Cognex.DataMan.SDK.ConnectionState.Connected)
                {
                    XmlAttribute encoding = full_string_node.Attributes["encoding"];
                    if (encoding != null && encoding.InnerText == "base64")
                    {
                        if (!string.IsNullOrEmpty(full_string_node.InnerText))
                        {
                            byte[] code = Convert.FromBase64String(full_string_node.InnerText);
                            return _system.Encoding.GetString(code, 0, code.Length);
                        }
                        else
                        {
                            return "";
                        }
                    }

                    return full_string_node.InnerText;
                }
            }
            catch
            {
            }

            return "";
        }

        private void ShowResult(ComplexResult complexResult)
        {
            List<Image> images = new List<Image>();
            List<string> image_graphics = new List<string>();
            string read_result = null;
            int result_id = -1;
            ResultTypes collected_results = ResultTypes.None;

            // Take a reference or copy values from the locked result info object. This is done
            // so that the lock is used only for a short period of time.
            lock (_currentResultInfoSyncLock)
            {
                foreach (var simple_result in complexResult.SimpleResults)
                {
                    collected_results |= simple_result.Id.Type;

                    switch (simple_result.Id.Type)
                    {
                        case ResultTypes.Image:
                            Image image = ImageArrivedEventArgs.GetImageFromImageBytes(simple_result.Data);
                            if (image != null)
                                images.Add(image);
                            break;

                        case ResultTypes.ImageGraphics:
                            image_graphics.Add(simple_result.GetDataAsString());
                            break;

                        case ResultTypes.ReadXml:
                            read_result = GetReadStringFromResultXml(simple_result.GetDataAsString());
                            result_id = simple_result.Id.Id;
                            break;

                        case ResultTypes.ReadString:
                            read_result = simple_result.GetDataAsString();
                            result_id = simple_result.Id.Id;
                            break;

                    }
                }
            }

            //AddListItem(string.Format("Complex result arrived: resultId = {0}, read result = {1}", result_id, read_result));
            //Log("Complex result contains", string.Format("{0}", collected_results.ToString()));

            if (images.Count > 0)
            {
                Image first_image = images[0];

                Size image_size = Gui.FitImageInControl(first_image.Size, picResultImage.Size);
                Image fitted_image = Gui.ResizeImageToBitmap(first_image, image_size);

                if (image_graphics.Count > 0)
                {
                    using (Graphics g = Graphics.FromImage(fitted_image))
                    {
                        Rectangle codeBounds = new Rectangle(0, 0, image_size.Width, image_size.Height);
                        foreach (var graphics in image_graphics)
                        {
                            ResultGraphics rg = GraphicsResultParser.Parse(graphics, codeBounds);
                            ResultGraphicsRenderer.PaintResults(g, rg);

                        }
                    }
                }

                // Marshal về UI thread và gán
                if (picResultImage.Image != null)
                {
                    var image = picResultImage.Image;
                    picResultImage.Image = null;
                    image.Dispose();
                }

                picResultImage.Image = fitted_image;
                picResultImage.Invalidate();

            }

            if (read_result == null) return;

        }

        #endregion
        #endregion
        #endregion
        private Thread t1;
        private void btnReport_Click(object sender, EventArgs e)
        {
            t1 = new Thread(() =>
            {
                try
                {
                    Application.Run(new frmReport());
                }
                catch (Exception ex)
                {
                    AddLog("Error", "Failed to open report form: " + ex.Message, false);
                }
            });
            t1.ApartmentState = ApartmentState.STA; // Set the thread to single-threaded apartment state
            t1.Start();
        }
        #region //Setup Virtual Keyboard
        private void TextBox_DoubleClick(object sender, EventArgs e)
        {
            ShowKeyboardForControl(sender as Control);
        }


        public void ShowKeyboardForControl(Control control)
        {
            if (control == null) return;

            // Recreate the keyboard form if it was disposed
            if (keyboardForm == null || keyboardForm.IsDisposed)
                keyboardForm = new VirtualKeyboardForm();
            if (keyboardForm.TargetControl != null && keyboardForm.TargetControl != control)
            {
                keyboardForm.TargetControl = null;
            }
            keyboardForm.TargetControl = control;

            control.Focus();
            var form = this.FindForm();
            int x = form.Left + (form.Width - keyboardForm.Width) / 2;
            int y = form.Top + (form.Height - keyboardForm.Height);

            // Hiện keyboard nếu chưa hiện
            if (!keyboardForm.Visible)
            {
                keyboardForm.StartPosition = FormStartPosition.Manual;
                keyboardForm.Location = new Point(
                    x, y
                );
                keyboardForm.Show(this);
            }
        }
        #endregion
        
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
                            row.Cells[3].Value = dr["productCode"] as string ?? "";
                            row.Cells[4].Value = dr["productName"] as string ?? "";
                            row.Cells[5].Value = dr["digitCode"] as string ?? "";
                            row.Cells[6].Value = dr["version"] as string ?? "";
                            row.Cells[7].Value = dr["createat"] != DBNull.Value ? ((DateTime)dr["createat"]).ToString("yyyy-MM-dd HH:mm:ss") : "";
                            row.Cells[8].Value = dr["createby"] as string ?? "";
                            row.Cells[9].Value = dr["updateat"] != DBNull.Value ? ((DateTime)dr["updateat"]).ToString("yyyy-MM-dd HH:mm:ss") : "";
                            row.Cells[10].Value = dr["updateby"] as string ?? "";
                            row.Cells[11].Value = dr["reason"] as string ?? "";
                            row.Cells[12].Value = dr["delaytime"] != DBNull.Value ? (int)dr["delaytime"] : 0;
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
                MDModule module = new MDModule();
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
                            AddLog("Delete Data", $"Deleted product with code: {prodCode}", false);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Error deleting data: " + ex.Message);
                        }
                    }
                }
            }
        }
        private void btnAddData_Click(object sender, EventArgs e)
        {
            MDModule module = new MDModule();
            module.btnSave.Enabled = true;
            module.btnUpdate.Enabled = false;
            module.ShowDialog(this);
        }
        private void btnDownload_Click(object sender, EventArgs e)
        {
            //if (dgvMasterData.Rows.Count == 0)
            //{
            //    MessageBox.Show("No data to export.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            //    return;
            //}
            //DataTable mdtable = CreateDataTableFromDataGridView(dgvMasterData);
            //LocalReport report = new LocalReport();
            //try
            //{
            //    string Path = AppDomain.CurrentDomain.BaseDirectory + @"CLF_MasterData.rdlc";
            //    report.ReportPath = Path;
            //    ReportParameter[] p =
            //    {
            //        new ReportParameter("pUsername", userinfor.Fullname)
            //    };
            //    report.SetParameters(p);
            //    ReportDataSource rds = new ReportDataSource("DataSet1", mdtable);
            //    report.DataSources.Clear();
            //    report.DataSources.Add(rds);
            //    // Hiển thị cửa sổ lưu
            //    SaveFileDialog saveFileDialog = new SaveFileDialog();
            //    saveFileDialog.Filter = "PDF files (*.pdf)|*.pdf";
            //    saveFileDialog.Title = "Save PDF File";
            //    saveFileDialog.FileName = $"Master Data {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")}.pdf";
            //    if (saveFileDialog.ShowDialog() == DialogResult.OK)
            //    {
            //        // Xuất báo cáo ra file PDF
            //        Warning[] warnings;
            //        string[] streamIds;
            //        string mimeType, encoding, extension;

            //        byte[] pdfContent = report.Render("PDF", null, out mimeType, out encoding, out extension, out streamIds, out warnings);

            //        // Lưu vào file PDF
            //        File.WriteAllBytes(saveFileDialog.FileName, pdfContent);
            //        MessageBox.Show("Report exported successfully.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            //    }
            //}
            //catch (Exception ex)
            //{
            //    MessageBox.Show(ex.Message);
            //}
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
                            //AddLog("Delete User", $"Deleted Username: {username}");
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
        private void btnKeyboard_Click(object sender, EventArgs e)
        {
            var active = this.ActiveControl;
            ShowKeyboardForControl(active);
        }
        public void AddLog(string action, string message, bool addlog = true)
        {
            if (listViewLog.InvokeRequired)
            {
                listViewLog.BeginInvoke(new Action(() => AddLog(action, message, false)));
                return;
            }
            if (addlog)
                AuditTrail.Log("AuditTrail", action, message, userinfor.Fullname, sqlName);

            var item = new ListViewItem(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy"));
            item.SubItems.Add(action);
            item.SubItems.Add(message);
            item.SubItems.Add(lblUser.Text);
            //item.ForeColor = color;
            listViewLog.Items.Add(item);

            // Giới hạn số lượng log (ví dụ 1000 dòng)
            if (listViewLog.Items.Count > 50)
                listViewLog.Items.RemoveAt(0);

            // Tự động scroll xuống dòng cuối
            listViewLog.EnsureVisible(listViewLog.Items.Count - 1);
            // Save log ra file
            SaveLogToFile(action, message);
        }
        private void SaveLogToFile(string action, string message)
        {
            string folderPath = Path.Combine(Application.StartupPath, "Logs");
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            string filePath = Path.Combine(folderPath, $"{DateTime.Now:yyyy-MM-dd}.log");
            string fullMessage = $"[{DateTime.Now:HH:mm:ss dd.MM.yyyy}] Action: {action}  Message: {message} by {lblUser.Text}";
            File.AppendAllText(filePath, fullMessage + Environment.NewLine);
        }
        public static bool ToBool(int inputushort, int bitposition)
        {
            return (((int)(inputushort >> bitposition) & (true ? 1u : 0u)) != 0) ? true : false;
        }
        public static ushort ToInt(ushort input, int bitposition, bool value)
        {
            ushort result;
            ushort mask;
            if (value)
            {
                mask = (ushort)(1 << bitposition);
                result = (ushort)(input | mask);
            }
            else
            {
                mask = (ushort)~(1 << bitposition);
                result = (ushort)(input & mask);
            }
            return result;
        }
        public static double ToDouble(ushort[] ushortdata)
        {
            // Chuyển đổi từ mảng ushort[2] thành mảng byte[4]
            byte[] byteArray = new byte[4];
            Buffer.BlockCopy(ushortdata, 0, byteArray, 0, 4); // 4 là tổng số byte của 2 phần tử ushort

            // Chuyển đổi từ mảng byte[4] thành double
            double result = BitConverter.ToInt32(byteArray, 0);
            return result;
        }
        public static double ToDouble(ushort[] data, bool bigEndian = true)
        {
            var offset = 0;
            if (data == null || data.Length < offset + 2)
                throw new ArgumentException("Dữ liệu không đủ 2 phần tử để ghép Int32");

            if (bigEndian)
            {
                // data[offset] = high word, data[offset+1] = low word
                return (data[offset] << 16) | data[offset + 1];
            }
            else
            {
                // data[offset] = low word, data[offset+1] = high word
                return (data[offset + 1] << 16) | data[offset];
            }
        }
        public static string ConvertUshorttoString(ushort Length, ushort[] Data)
        {
            if (Length > 32) Length = 32;
            // Tạo mảng char có độ dài bằng Length
            char[] charArray = new char[Length];
            int len = Length / 2;

            // Chuyển từng giá trị ushort thành 2 ký tự ASCII và lưu vào mảng char
            for (int i = 0; i < len; i++)
            {
                // Tách giá trị ushort thành 2 byte
                byte highByte = (byte)(Data[i] >> 8); // byte cao
                byte lowByte = (byte)(Data[i] & 0xFF); // byte thấp

                // Chuyển mỗi byte thành ký tự ASCII
                charArray[i * 2] = (char)lowByte;
                charArray[i * 2 + 1] = (char)highByte;
            }

            // Kiểm tra nếu Length là số lẻ
            if (Length % 2 != 0)
            {
                // Lấy byte thấp của phần tử ushort cuối cùng và lưu vào mảng char
                byte lowByte = (byte)(Data[len] & 0xFF); // byte thấp
                charArray[Length - 1] = (char)lowByte;
            }

            // Tạo chuỗi từ mảng char
            return new string(charArray);
        }
        public ushort[] WriteDatatoPLC(string code)// 1 ushort length
        {
            if (string.IsNullOrEmpty(code))
            {
                ushort[] Zerodata = new ushort[16];
                return Zerodata;
            }
            ushort[] Array_DataTarget;
            ushort[] Data_Target;
            ushort[] Zero = new ushort[] { 0 };
            ushort[] Array_Barcode = code.ToCharArray().Select(c => (ushort)c).ToArray();
            if ((code.Length % 2) == 1)
            {
                Data_Target = new ushort[code.Length + Zero.Length];
                Array_Barcode.CopyTo(Data_Target, 0);
                Zero.CopyTo(Data_Target, Array_Barcode.Length);
            }
            else
                Data_Target = code.ToCharArray().Select(c => (ushort)c).ToArray();
            Array_DataTarget = new ushort[Data_Target.Length / 2 + 1];
            Array_DataTarget[0] = (ushort)code.Length;
            for (int i = 0; i < Array_DataTarget.Length - 1; i++)
            {
                Array_DataTarget[i + 1] = (ushort)(Data_Target[2 * i + 1] * 256 + Data_Target[2 * i]);
            }
            return Array_DataTarget;
        }
        frmLogin frm;
        private void btnLogin_Click(object sender, EventArgs e)
        {
            if (frm == null || frm.IsDisposed)
            {
                frm = new frmLogin();
                frm.FormClosed += (s, args) => { frm = null; }; // Set frm to null when closed
            }
            if (!frm.Visible)
            {
                frm.Show(this);
            }
            else
            {
                frm.BringToFront();
            }
        }
        private void lblUser_TextChanged(object sender, EventArgs e)
        {
            foreach (Control ctl in pnNav.Controls)
            {
                if (ctl is Guna2Button)
                {
                    Guna2Button btn = (Guna2Button)ctl;
                    int tag = int.TryParse(btn.Tag.ToString(), out int tagvalue) ? tagvalue : 0;
                    if (userinfor.UserID >= tag)
                    {
                        btn.Visible = true;
                        btn.Enabled = true;
                    }
                    else { btn.Visible = false; }
                }
            }
            if (userinfor.UserID == 2)
            {
               cbbProdCode.Enabled = btnStart.Enabled =
                    btnFailsafeCheck.Enabled = txtLot.Enabled = txtSite.Enabled = txtLine.Enabled = btnReset.Enabled
                    = btnActiveCamera.Enabled = txtDelayCamera.Enabled = btnApply.Enabled = btnLockScreen.Enabled = false;
            }
            else if (userinfor.UserID > 2)
            {
                if (infor.IsRunning)
                {
                    btnFailsafeCheck.Enabled = true;
                    txtLot.Enabled = txtSite.Enabled = txtLine.Enabled = cbbProdCode.Enabled = false;
                    
                }
                else
                {
                    cbbProdCode.Enabled =
                    btnFailsafeCheck.Enabled = txtLot.Enabled = txtSite.Enabled = txtLine.Enabled = btnReset.Enabled
                    = true;
                }
                btnStart.Enabled = btnActiveCamera.Enabled = txtDelayCamera.Enabled = btnApply.Enabled = btnLockScreen.Enabled = true;
            }
        }
        #region Set Decoder ROI
        private void GET_DECODER_ROI()
        {
            try
            {
                string payload = _system.SendCommand("GET DECODER.ROI").PayLoad;

                List<string> data = payload.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                if (data.Count == 4)
                {
                    int left = int.Parse(data[0]);
                    int right = int.Parse(data[1]);
                    int top = int.Parse(data[2]);
                    int bottom = int.Parse(data[3]);
                    float scaleX = (float)picResultImage.Width / 1440;
                    float scaleY = (float)picResultImage.Height / 1080;
                    rect = new Rectangle((int)(left * scaleX), (int)(top * scaleY), (int)(Math.Abs(right - left) * scaleX), (int)(Math.Abs(bottom - top) * scaleY));
                    picResultImage.Invalidate();
                    //pictureBox3_Paint(sender, (PaintEventArgs) e);
                }
            }
            catch
            {

            }
        }
        private bool isDrawing = false;
        private bool isResizing = false;
        private Point startPoint;
        private Rectangle rect = Rectangle.Empty;
        private int resizeHandleSize = 15; // Kích thước tay cầm điều chỉnh
        private int selectedHandle = -1; // Chỉ số tay cầm được chọn (-1 nếu không chọn)
        private bool b_ChangeParameter;

        private int GetResizeHandle(Point p)
        {
            if (new Rectangle(rect.X - resizeHandleSize / 2, rect.Y - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize).Contains(p)) return 0; // Top-left
            if (new Rectangle(rect.Right - resizeHandleSize / 2, rect.Y - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize).Contains(p)) return 1; // Top-right
            if (new Rectangle(rect.X - resizeHandleSize / 2, rect.Bottom - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize).Contains(p)) return 2; // Bottom-left
            if (new Rectangle(rect.Right - resizeHandleSize / 2, rect.Bottom - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize).Contains(p)) return 3; // Bottom-right
            return -1;
        }

        private void ResizeRectangle(Point p)
        {
            switch (selectedHandle)
            {
                case 0: // Top-left
                    rect.X = Math.Min(p.X, rect.Right - 1);
                    rect.Y = Math.Min(p.Y, rect.Bottom - 1);
                    rect.Width = Math.Max(rect.Right - rect.X, 1);
                    rect.Height = Math.Max(rect.Bottom - rect.Y, 1);
                    break;
                case 1: // Top-right
                    rect.Y = Math.Min(p.Y, rect.Bottom - 1);
                    rect.Width = Math.Max(p.X - rect.X, 1);
                    rect.Height = Math.Max(rect.Bottom - rect.Y, 1);
                    break;
                case 2: // Bottom-left
                    rect.X = Math.Min(p.X, rect.Right - 1);
                    rect.Width = Math.Max(rect.Right - rect.X, 1);
                    rect.Height = Math.Max(p.Y - rect.Y, 1);
                    break;
                case 3: // Bottom-right
                    rect.Width = Math.Max(p.X - rect.X, 1);
                    rect.Height = Math.Max(p.Y - rect.Y, 1);
                    break;
            }
        }

        private Cursor GetResizeCursor(int handle)
        {
            switch (handle)
            {
                case 0: return Cursors.SizeNWSE; // Top-left
                case 1: return Cursors.SizeNESW; // Top-right
                case 2: return Cursors.SizeNESW; // Bottom-left
                case 3: return Cursors.SizeNWSE; // Bottom-right
                default: return Cursors.Default;
            }
        }
        private void DisplayOriginalCoordinates()
        {
            if (rect != Rectangle.Empty)
            {
                // Tính tỷ lệ giữa kích thước PictureBox và hình ảnh gốc
                float scaleX = (float)1440 / picResultImage.Width;
                float scaleY = (float)1080 / picResultImage.Height;

                // Chuyển đổi tọa độ từ PictureBox sang hình ảnh gốc
                int originalLeft = (int)(rect.Left * scaleX);
                int originalTop = (int)(rect.Top * scaleY);
                int originalRight = (int)(rect.Right * scaleX);
                int originalBottom = (int)(rect.Bottom * scaleY);
                originalLeft = Round8(originalLeft);
                originalRight = Round8(originalRight);
                originalTop = Round8(originalTop);
                originalBottom = Round8(originalBottom);
                _system.SendCommand("SET DECODER.ROI " + originalLeft.ToString() + " " + originalRight.ToString() + " " + originalTop.ToString() + " " + originalBottom.ToString());
            }
        }
        private int Round8(int value)
        {
            return ((value + 4) / 8) * 8; // Làm tròn lên đến số gần nhất chia hết cho 8
        }
        private void picResultImage_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (rect.Contains(e.Location) && !isDrawing)
                {
                    // Kiểm tra tay cầm nào được chọn để điều chỉnh
                    selectedHandle = GetResizeHandle(e.Location);
                    if (selectedHandle >= 0)
                    {
                        isResizing = true;
                    }
                }
                else
                {
                    isDrawing = true;
                    startPoint = e.Location;
                    rect = new Rectangle(e.X, e.Y, 0, 0);
                }
            }

        }

        private void picResultImage_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDrawing)
            {
                int x = Math.Min(startPoint.X, e.X);
                int y = Math.Min(startPoint.Y, e.Y);
                int width = Math.Abs(e.X - startPoint.X);
                int height = Math.Abs(e.Y - startPoint.Y);
                rect = new Rectangle(x, y, width, height);
                picResultImage.Invalidate();
            }
            else if (isResizing && selectedHandle >= 0)
            {
                ResizeRectangle(e.Location);
                picResultImage.Invalidate();
            }
            else if (rect != Rectangle.Empty && rect.Contains(e.Location))
            {
                // Thay đổi con trỏ chuột khi di chuột qua tay cầm
                picResultImage.Cursor = GetResizeCursor(GetResizeHandle(e.Location));
            }
            else
            {
                picResultImage.Cursor = Cursors.Default;
            }
        }

        private void picResultImage_MouseUp(object sender, MouseEventArgs e)
        {
            if (isDrawing)
            {
                isDrawing = false;
                if (rect.Width > 0 && rect.Height > 0)
                {
                    DisplayOriginalCoordinates();

                }
            }
            else if (isResizing)
            {
                isResizing = false;
                DisplayOriginalCoordinates();
                selectedHandle = -1;
            }
        }

        private void picResultImage_Paint(object sender, PaintEventArgs e)
        {

            if (rect != Rectangle.Empty)
            {
                using (Pen pen = new Pen(Color.Blue, 1))
                {
                    e.Graphics.DrawRectangle(pen, rect);
                }

                // Vẽ tay cầm điều chỉnh (4 góc)
                using (SolidBrush brush = new SolidBrush(Color.Blue))
                {
                    // Góc trên trái
                    e.Graphics.FillRectangle(brush, rect.X - resizeHandleSize / 2, rect.Y - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize);
                    // Góc trên phải
                    e.Graphics.FillRectangle(brush, rect.Right - resizeHandleSize / 2, rect.Y - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize);
                    // Góc dưới trái
                    e.Graphics.FillRectangle(brush, rect.X - resizeHandleSize / 2, rect.Bottom - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize);
                    // Góc dưới phải
                    e.Graphics.FillRectangle(brush, rect.Right - resizeHandleSize / 2, rect.Bottom - resizeHandleSize / 2, resizeHandleSize, resizeHandleSize);
                }
            }
        }







        #endregion

        private void timer1_Tick(object sender, EventArgs e)
        {
            lblRealTime.Text = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
        }

        private void txtLot_TextChanged(object sender, EventArgs e)
        {
            infor.lotNo = txtLot.Text;
        }

        private void txtLot_Enter(object sender, EventArgs e)
        {
            ShowKeyboardForControl(sender as Control);
        }

        private void btnLockScreen_Click(object sender, EventArgs e)
        {
            if (!IsLockScreen)
            {
                IsLockScreen = true;
                btnStart.Enabled = btnActiveCamera.Enabled = btnReset.Enabled = btnFailsafeCheck.Enabled = false;
                foreach (Control ctl in pnNav.Controls)
                {
                    if (ctl is Guna2Button)
                    {
                        Guna2Button btn = (Guna2Button)ctl;
                        int tag = int.TryParse(btn.Tag.ToString(), out int tagvalue) ? tagvalue : 0;
                        if (tag > 2)
                            btn.Enabled = false;
                    }
                }
                btnLockScreen.Text = "Unlock Screen";
            }
            else
            {
                frmLogin frm = new frmLogin();
                frm.txtUsername.Text = userinfor.Username;
                //frm.txtUsername.Enabled = false;
                frm.IsUnlock = true;
                if (frm.ShowDialog(this) == DialogResult.OK)
                {
                    IsLockScreen = false;
                    btnStart.Enabled = btnActiveCamera.Enabled = btnReset.Enabled = true;
                    if (infor.IsRunning) { btnFailsafeCheck.Enabled = true; }
                    foreach (Control ctl in pnNav.Controls)
                    {
                        if (ctl is Guna2Button)
                        {
                            Guna2Button btn = (Guna2Button)ctl;
                            int tag = int.TryParse(btn.Tag.ToString(), out int tagvalue) ? tagvalue : 0;
                            if (tag > 2) btn.Enabled = true;
                        }
                    }
                    btnLockScreen.Text = "Lock Screen";
                }
            }
        }
        private void txtSite_TextChanged(object sender, EventArgs e)
        {
            infor.Site = txtSite.Text;
        }

        private void txtLine_TextChanged(object sender, EventArgs e)
        {
            infor.Line = txtLine.Text;
        }

        
    }

}
