using amsWF.Data;
using amsWF.Helper;
using amsWF.Services;
using DPFP;
using DPFP.Capture;
using DPFP.Processing;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace amsWF
{
    public partial class Form1 : Form, DPFP.Capture.EventHandler
    {
        private Capture _capture;
        private DPFP.Sample _lastSample;
        private DPFP.Verification.Verification _verificator = new DPFP.Verification.Verification();
        private Dictionary<int, DPFP.Template> _studentTemplates;
        private System.Windows.Forms.Timer nameClearTimer;
        private DateTime attendanceTime = new DateTime();
        
        // ✅ CREATE SERVICES ONCE AT FORM LEVEL - NOT IN OnComplete
        private readonly SmsLogService _smsLogService;
        private readonly HuaweiSmsService _smsService;
        private DeviceStatus _lastGsmStatus = DeviceStatus.Checking;

        private bool _gsmReady = false;
        private DateTime _lastGsmCheck = DateTime.MinValue;

        // 🔥 Prevent duplicate scan per student
        private Dictionary<int, DateTime> _lastScanTimes = new Dictionary<int, DateTime>();

        // cooldown in seconds
        private const int SCAN_COOLDOWN_SECONDS = 15;

        private async Task<bool> EnsureGsmReadyAsync()
        {
            // ✅ Only check every 1 hour (or change to minutes)
            if ((DateTime.Now - _lastGsmCheck).TotalMinutes < 60 && _gsmReady)
                return true;

            _lastGsmCheck = DateTime.Now;

            try
            {
                UpdateGsmStatus(DeviceStatus.Checking);

                bool isConnected = await _smsService.CheckConnectionAsync();

                if (!isConnected)
                {
                    await _smsService.ReconnectAsync();
                    isConnected = await _smsService.CheckConnectionAsync();
                }

                _gsmReady = isConnected;

                UpdateGsmStatus(isConnected ? DeviceStatus.Connected : DeviceStatus.Disconnected);

                return isConnected;
            }
            catch
            {
                _gsmReady = false;
                UpdateGsmStatus(DeviceStatus.Error);
                return false;
            }
        }

        private bool IsScanAllowed(int studentId)
        {
            DateTime now = ServerDateTimeHelper.GetServerDateTime();

            if (_lastScanTimes.ContainsKey(studentId))
            {
                double seconds = (now - _lastScanTimes[studentId]).TotalMinutes;

                if (seconds < SCAN_COOLDOWN_SECONDS)
                {
                    lblstdName.Invoke(new Action(() => lblstdName.Text = $"Logout is not allowed yet. You must wait at least 15 minutes after logging in before logging out."));
                    return false; // ⛔ blocked
                }
            }

            // ✅ update last scan time
            _lastScanTimes[studentId] = now;
            return true;
        }

        public enum DeviceStatus
        {
            Checking,
            Connected,
            Disconnected,
            Error
        }

        private void UpdateFingerprintStatus(DeviceStatus status)
        {
            string text;
            Color color;

            switch (status)
            {
                case DeviceStatus.Connected:
                    text = "Fingerprint Scanner: Connected";
                    color = Color.Green;
                    break;

                case DeviceStatus.Disconnected:
                    text = "Fingerprint Scanner: Disconnected";
                    color = Color.Red;
                    break;

                case DeviceStatus.Error:
                    text = "Fingerprint Scanner: Error";
                    color = Color.DarkRed;
                    break;

                default:
                    text = "Fingerprint Scanner: Checking...";
                    color = Color.Gray;
                    break;
            }

            SetLabel(lblFingerprintStatus, text, color);
        }

        private void UpdateGsmStatus(DeviceStatus status)
        {
            string text;
            Color color;

            switch (status)
            {
                case DeviceStatus.Connected:
                    text = "Huawei GSM Stick: Connected";
                    color = Color.Green;
                    break;

                case DeviceStatus.Disconnected:
                    text = "Huawei GSM Stick: Disconnected";
                    color = Color.Red;
                    break;

                case DeviceStatus.Error:
                    text = "Huawei GSM Stick: Error";
                    color = Color.DarkRed;
                    break;

                default:
                    text = "Huawei GSM Stick: Checking...";
                    color = Color.Gray;
                    break;
            }

            SetLabel(lblGsmStatus, text, color);
        }

        private void SetLabel(Label label, string text, Color color)
        {
            if (label.InvokeRequired)
            {
                label.Invoke(new Action(() =>
                {
                    label.Text = text;
                    label.ForeColor = color;
                }));
            }
            else
            {
                label.Text = text;
                label.ForeColor = color;
            }
        }

        public Form1()
        {
            string aa = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            InitializeComponent();
            Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");
            // Services
            _smsLogService = new SmsLogService();
            _smsService = new HuaweiSmsService();

            // Hook events
            this.Load += Form1_Load;
        }

        private void InitTimers()
        {
            // Clock timer
            timerServerTime = new System.Windows.Forms.Timer();
            timerServerTime.Interval = 1000;
            timerServerTime.Tick += TimerServerTime_Tick;
            timerServerTime.Start();

            // Name clear timer
            nameClearTimer = new System.Windows.Forms.Timer();
            nameClearTimer.Interval = 8000;
            nameClearTimer.Tick += clearnametime_Tick;
        }

        private void InitClock()
        {
            UpdateServerTimeUI();
        }

        private void UpdateServerTimeUI()
        {
            try
            {
                DateTime serverTime = ServerDateTimeHelper.GetServerDateTime();

                lblTime.Text = serverTime.ToString("hh:mm:ss");
                lblDate.Text = serverTime.ToString("dddd, d MMMM yyyy");
            }
            catch
            {
                DateTime localTime = DateTime.Now;

                lblTime.Text = localTime.ToString("hh:mm:ss");
                lblDate.Text = localTime.ToString("dddd, d MMMM yyyy");
            }
        }



        //public Form1()
        //{
        //    string aa = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        //    InitializeComponent();

        //    // ✅ INITIALIZE SERVICES ONCE IN CONSTRUCTOR
        //    _smsLogService = new SmsLogService();
        //    _smsService = new HuaweiSmsService();

        //    _studentTemplates = LoadFingerprints();

        //    InitFingerprint();
        //    timerServerTime = new System.Windows.Forms.Timer();
        //    timerServerTime.Interval = 1000; // 1 second
        //    timerServerTime.Tick += TimerServerTime_Tick;
        //    timerServerTime.Start();

        //    // Initial update
        //    lblTime.Text = ServerDateTimeHelper.GetServerDateTime()
        //        .ToString("HH:mm:ss");

        //    lblDate.Text = ServerDateTimeHelper.GetServerDateTime()
        //        .ToLongDateString();

        //    string videoPath = @"C:\Users\HP_02\source\repos\amsWF\bin\Debug\funnyvideo\FUNNYv1.mp4";
        //    axWindowsMediaPlayer1.URL = videoPath;
        //    axWindowsMediaPlayer1.Ctlcontrols.play();

        //    nameClearTimer = new System.Windows.Forms.Timer();
        //    nameClearTimer.Interval = 3000; // 3 seconds
        //    nameClearTimer.Tick += clearnametime_Tick;

        //    this.Load += Form1_Load;

        //    UpdateFingerprintStatus(DeviceStatus.Checking);
        //    UpdateGsmStatus(DeviceStatus.Checking);

        //    gsmStatusTimer = new System.Windows.Forms.Timer();
        //    gsmStatusTimer.Interval = 5000;
        //    gsmStatusTimer.Tick += async (s, e) => await UpdateGsmStatusAsync();
        //    gsmStatusTimer.Start();
        //    _ = UpdateGsmStatusAsync();
        //}

        public void RestartCapture()
        {
            try
            {
                if (_capture != null)
                {
                    _capture.StartCapture();
                    SetStatus("Fingerprint reader ready...");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error restarting fingerprint: " + ex.Message);
            }
        }

        private void InitFingerprint()
        {
            try
            {
                UpdateFingerprintStatus(DeviceStatus.Checking);

                _capture = new Capture();

                if (_capture != null)
                {
                    _capture.EventHandler = this;
                    _capture.StartCapture();

                    UpdateFingerprintStatus(DeviceStatus.Connected);
                    SetStatus("Fingerprint reader ready...");
                }
                else
                {
                    UpdateFingerprintStatus(DeviceStatus.Error);
                }
            }
            catch
            {
                UpdateFingerprintStatus(DeviceStatus.Error);
            }
        }

        private void ProcessSample(DPFP.Sample sample, bool goodQuality = true)
        {
            var convert = new SampleConversion();
            Bitmap bitmap = null;

            convert.ConvertToPicture(sample, ref bitmap);

            if (bitmap == null)
                return;

            // Draw overlay if needed
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                if (!goodQuality)
                {
                    using (Brush brush = new SolidBrush(Color.FromArgb(120, Color.Red)))
                    {
                        g.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);
                    }

                    using (Font font = new Font("Arial", 14, FontStyle.Bold))
                    using (Brush textBrush = new SolidBrush(Color.White))
                    {
                        g.DrawString("Poor Quality", font, textBrush, new PointF(10, 10));
                    }
                    pictureBoxFingerprint.Image = Properties.Resources.securityWhite;
                    SetFingerprintImage(bitmap, false);
                }
                else
                {
                    using (Font font = new Font("Arial", 12, FontStyle.Bold))
                    using (Brush textBrush = new SolidBrush(Color.LimeGreen))
                    {
                        g.DrawString("Good Quality", font, textBrush, new PointF(10, 10));
                    }
                    SetFingerprintImage(bitmap, true);
                }
            }

            // ✅ ALWAYS show the fingerprint image
          
        }

        #region Thread-Safe UI Helpers


        private void SetFingerprintImage(Bitmap bitmap, bool isVerified = false)
        {
       
            if (pictureBoxFingerprint.InvokeRequired)
            {
                pictureBoxFingerprint.Invoke(new Action(() =>
                {
                    pictureBoxFingerprint.Image?.Dispose();
                    if (isVerified)
                    {
                        pictureBoxFingerprint.Image = Properties.Resources.securityGreen;
                    }
                    else
                    {
                        pictureBoxFingerprint.Image = Properties.Resources.securityWhite;
                    }
                }));
            }
            else
            {
                pictureBoxFingerprint.Image?.Dispose();
                if (isVerified)
                {
                    pictureBoxFingerprint.Image = Properties.Resources.securityGreen;
                }
                else
                {
                    pictureBoxFingerprint.Image = Properties.Resources.securityWhite;
                }
            }
        }

        #endregion

        #region DPFP EventHandler Implementation

        public void OnComplete(object Capture, string ReaderSerialNumber, DPFP.Sample Sample)
        {
            _lastSample = Sample;
            SetStatus("Fingerprint captured!");
           
            ProcessSample(Sample);

            DPFP.FeatureSet features = ExtractFeatures(Sample, DataPurpose.Verification);
            if (features == null)
            {
                SetStatus("Poor quality. Try again.", Color.Red);
                RestartCapture(); // ✅ REQUIRED
                return;
            }

            foreach (var kvp in _studentTemplates)
            {
                var result = new DPFP.Verification.Verification.Result();
                _verificator.Verify(features, kvp.Value, ref result);

                if (result.Verified)
                {
                    int studentId = kvp.Key;

                    // ✅ 1️⃣ GET PARENT INFO FIRST (before any checks)
                    var parentInfo = GetParentInfo(studentId);
                    string studentName = parentInfo.StudentName;
                    DateTime serverTime = ServerDateTimeHelper.GetServerDateTime();

                    // ✅ 2️⃣ CHECK ATTENDANCE STATUS BEFORE RECORDING
                    var attendanceStatus = CheckAttendanceStatus(studentId);

                    // ⛔ BLOCK: Already has both Time In and Time Out for today
                    if (attendanceStatus.HasTimeIn && attendanceStatus.HasTimeOut)
                    {
                        // ✅ Retrieve and display existing times
                        var existingTimes = GetTodayAttendanceTimes(studentId);
                        
                        lblHi.Invoke(new Action(() => lblHi.Text = $"Hi {studentName.ToUpper()}"));
                        lblstdName.Invoke(new Action(() => lblstdName.Text = "You have already completed Time In and Time Out for today."));
                        lblTimeIn.Invoke(new Action(() => lblTimeIn.Text = existingTimes.TimeIn?.ToString("hh:mm tt") ?? "--"));
                        lblTimeOut.Invoke(new Action(() => lblTimeOut.Text = existingTimes.TimeOut?.ToString("hh:mm tt") ?? "--"));
                        
                        SetStatus("Attendance already complete for today.", Color.Orange);
                        nameClearTimer.Start(); // ✅ Start timer to clear after 8 seconds
                        RestartCapture();
                        return;
                    }

                    // ⛔ 3️⃣ CHECK COOLDOWN (15 minutes between Time In and Time Out)
                    if (!IsScanAllowed(studentId))
                    {
                        lblHi.Invoke(new Action(() => lblHi.Text = $"Hi {studentName.ToUpper()}"));
                        lblstdName.Invoke(new Action(() => lblstdName.Text = "Logout is not allowed yet. You must wait at least 15 minutes after logging in before logging out."));
                        SetStatus("Please wait before scanning again...", Color.Orange);
                        nameClearTimer.Start(); // ✅ Start timer to clear after 8 seconds
                        RestartCapture();
                        return;
                    }

                    // ✅ 4️⃣ NOW RECORD ATTENDANCE
                    var attendanceResult = RecordAttendance(studentId);
                    int attendanceId = attendanceResult.AttendanceId;
                    string action = attendanceResult.Action.ToLower();
                    
                    attendanceTime = serverTime;

                    // ✅ 5️⃣ DISPLAY SUCCESS MESSAGE
                    lblHi.Invoke(new Action(() => lblHi.Text = $"Hi {studentName.ToUpper()}"));
                    lblstdName.Invoke(new Action(() => lblstdName.Text = $"Your {action} has been recorded successfully."));

                    SetStatus("Attendance Recorded!", Color.Green);
                    nameClearTimer.Start();

                    // ✅ 6️⃣ SEND SMS IN BACKGROUND
                    if (!string.IsNullOrEmpty(parentInfo.ParentNo))
                    {
                        string msg;
                        if (action == "time in")
                        {
                            msg = $"Good day! This is to inform you that {studentName} arrived safely at school at {serverTime:hh:mm tt}.";
                        }
                        else // Time Out
                        {
                            msg = $"Greetings of Peace! This is to inform you that {studentName} left the school at {serverTime:hh:mm tt}. Please expect his/her arrival home shortly. Thank you.";
                        }

                        Task.Run(async () =>
                        {
                            int logId = _smsLogService.CreatePendingLog(
                                attendanceId,
                                parentInfo.ParentName,
                                parentInfo.ParentNo,
                                msg,
                                action);
                            try
                            {
                                if (!await EnsureGsmReadyAsync())
                                {
                                    System.Diagnostics.Debug.WriteLine("GSM not ready");
                                    _smsLogService.MarkFailed(logId, "GSM not ready");
                                    return;
                                }
                                string response = await _smsService.SendSms(parentInfo.ParentNo, msg);
                                if (HuaweiSmsService.IsSuccessResponse(response))
                                    _smsLogService.MarkSent(logId, response);
                                else
                                    _smsLogService.MarkFailed(logId, response);
                            }
                            catch (Exception ex)
                            {
                                _smsLogService.MarkFailed(logId, ex.Message);
                                System.Diagnostics.Debug.WriteLine($"SMS Error: {ex.Message}");
                            }
                        });
                    }

                    RestartCapture(); // ✅ REQUIRED
                    return;
                }
            }

            // ❌ No match
            if (lblstdName.InvokeRequired)
            {
                lblstdName.Invoke(new Action(() => lblstdName.Text = "Not found"));
                lblHi.Invoke(new Action(() => lblHi.Text = ""));
                lblWarningmsg.Invoke(new Action(() => lblWarningmsg.Text = ""));
                pictureBoxFingerprint.Invoke(new Action(() => pictureBoxFingerprint.Image = Properties.Resources.securityWhite));
                lblTimeIn.Invoke(new Action(() => lblTimeIn.Text = "--"));
                lblTimeOut.Invoke(new Action(() => lblTimeOut.Text = "--"));
            }
            else
            {
                lblstdName.Text = "Not found";
                lblHi.Text = "";
                lblWarningmsg.Text = "";
                lblTimeIn.Text = "";
                lblTimeOut.Text = "--";
                pictureBoxFingerprint.Image = Properties.Resources.securityWhite;
            }
            
            SetStatus("Fingerprint not recognized.", Color.Red);
            RestartCapture(); // ✅ REQUIRED
        }

        private void SetStatus(string text, Color? color = null)
        {
            Color finalColor = color ?? Color.Gray;

            if (lblStatus.InvokeRequired)
            {
                lblStatus.Invoke(new Action(() =>
                {
                    lblStatus.Text = text;
                    lblStatus.BackColor = finalColor;
                }));
            }
            else
            {
                lblStatus.Text = text;
                lblStatus.BackColor = finalColor;
            }
        }

        private FeatureSet ExtractFeatures(Sample sample, DataPurpose purpose)
        {
            try
            {
                FeatureExtraction extractor = new FeatureExtraction();
                CaptureFeedback feedback = CaptureFeedback.None;
                FeatureSet features = new FeatureSet();

                extractor.CreateFeatureSet(sample, purpose, ref feedback, ref features);

                return feedback == CaptureFeedback.Good ? features : null;
            }
            catch
            {
                return null;
            }
        }


        private string GetStudentNameById(int id)
        {
            using (var con = DBContext.GetConnection())
            {
                string query = "SELECT CONCAT(Lastname, ', ', Firstname, ' ', COALESCE(MiddleName, '')) AS StudentName FROM Students WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    con.Open();
                    return cmd.ExecuteScalar()?.ToString() ?? "Unknown";
                }
            }
        }


        public void OnFingerGone(object Capture, string ReaderSerialNumber)
        {
            SetStatus("Finger removed.");

        }


        public void OnFingerTouch(object Capture, string ReaderSerialNumber) =>
            SetStatus("Finger touched.");

        public void OnReaderConnect(object Capture, string ReaderSerialNumber)
        {
            UpdateFingerprintStatus(DeviceStatus.Connected);
            SetStatus("Reader connected.");
        }

        public void OnReaderDisconnect(object Capture, string ReaderSerialNumber)
        {
            UpdateFingerprintStatus(DeviceStatus.Disconnected);
            SetStatus("Reader disconnected.");

            Task.Delay(3000).ContinueWith(t => RestartCapture());
        }


        public void OnSampleQuality(object Capture, string ReaderSerialNumber, CaptureFeedback CaptureFeedback)
        {
            bool good = CaptureFeedback == CaptureFeedback.Good;
            SetStatus(good ? "Good quality" : "Poor quality");

            // Update PictureBox with quality overlay if last sample exists
            if (_lastSample != null)
            {
                ProcessSample(_lastSample, good);
            }
        }

        #endregion

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_capture != null)
            {
                _capture.StopCapture();
                _capture.Dispose();
            }
            
            // ✅ DISPOSE SMS SERVICE IF NEEDED
            if (_smsService is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        // Optional: Form Load method if wired in Designer
        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                UpdateFingerprintStatus(DeviceStatus.Checking);
                UpdateGsmStatus(DeviceStatus.Checking);
                // Load data
                _studentTemplates = LoadFingerprints();

                // Init hardware
                InitFingerprint();

                // Init UI
                InitClock();
                InitTimers();
                LoadVideos();

                // Initial time display
                UpdateServerTimeUI();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Initialization Error: " + ex.Message);
            }
        }
        // Load and play videos from bin\Debug\funnyvideo
        private void LoadVideos()
        {
            string basePath = AppDomain.CurrentDomain.BaseDirectory;
            string videoFolder = Path.Combine(basePath, "funnyvideo");

            if (!Directory.Exists(videoFolder))
                return;

            string[] videoFiles = Directory.GetFiles(videoFolder, "*.mp4");

            if (videoFiles.Length == 0)
                return;

            var player = axWindowsMediaPlayer1;

            player.Ctlcontrols.stop();

            var playlist = player.playlistCollection.newPlaylist("FunnyVideos");

            foreach (var file in videoFiles)
            {
                playlist.appendItem(player.newMedia(file));
            }

            player.currentPlaylist = playlist;
            player.settings.setMode("loop", true);
            player.settings.setMode("shuffle", true);
            player.uiMode = "none";
            player.stretchToFit = true;
            player.settings.mute = true;

            player.Ctlcontrols.play();
        }
        private void TimerServerTime_Tick(object sender, EventArgs e)
        {
            try
            {
                DateTime serverTime = ServerDateTimeHelper.GetServerDateTime();

                lblTime.Text = serverTime.ToString("hh:mm:ss");
                lblDate.Text = serverTime.ToString("dddd, d MMMM yyyy");
            }
            catch
            {
                // Fallback to PC time if SQL Server is unavailable
                DateTime localTime = DateTime.Now;
                lblTime.Text = localTime.ToString("hh:mm:ss");
                lblDate.Text = localTime.ToString("dddd, d MMMM yyyy");
            }
        }

        private void btnStudent_Click(object sender, EventArgs e)
        {
 
        }

        private Dictionary<int, DPFP.Template> LoadFingerprints()
        {
            var templates = new Dictionary<int, DPFP.Template>();

            using (var con = DBContext.GetConnection())
            {
                string query = "SELECT Id, FingerPrintTemplate FROM Students WHERE FingerPrintTemplate IS NOT NULL";
                using (var cmd = new SqlCommand(query, con))
                {
                    con.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int studentId = reader.GetInt32(0);
                            byte[] data = reader["FingerPrintTemplate"] as byte[];
                            if (data != null && data.Length > 0)
                            {
                                try
                                {
                                    DPFP.Template template = new DPFP.Template();
                                    template.DeSerialize(data);
                                    templates.Add(studentId, template);
                                }
                                catch { /* ignore invalid templates */ }
                            }
                        }
                    }
                }
            }

            return templates;
        }

        private void pictureBoxFingerprint_Click(object sender, EventArgs e)
        {

        }

        private void lblstdName_Click(object sender, EventArgs e)
        {

        }

        private void btnclose_Click(object sender, EventArgs e)
        {
            // Stop and dispose the capture if it exists
            if (_capture != null)
            {
                _capture.StopCapture();
                _capture.Dispose();
            }
            axWindowsMediaPlayer1.Ctlcontrols.stop();
            axWindowsMediaPlayer1.close();

            this.Close();
        }

        private void clearnametime_Tick(object sender, EventArgs e)
        {
            nameClearTimer.Stop();

            // Clear student name
            if (lblstdName.InvokeRequired)
            {
                lblstdName.Invoke(new Action(() => lblstdName.Text = ""));
                lblHi.Invoke(new Action(() => lblHi.Text = ""));
                lblWarningmsg.Invoke(new Action(() => lblWarningmsg.Text = ""));
                pictureBoxFingerprint.Invoke(new Action(() => pictureBoxFingerprint.Image = Properties.Resources.securityWhite));
            }
            else
            {
                lblstdName.Text = "";
                lblHi.Text = "";
                lblWarningmsg.Text = "";
                pictureBoxFingerprint.Image = Properties.Resources.securityWhite; ;
            }
           

            // Clear attendance time
            //if (lblAttendanceTime.InvokeRequired)
            //    lblAttendanceTime.Invoke(new Action(() => lblAttendanceTime.Text = "--"));
            //else
            //    lblAttendanceTime.Text = "--";

            //if (lblTimeStatus.InvokeRequired)
            //    lblTimeStatus.Invoke(new Action(() => lblTimeStatus.Text = ""));
            //else
            //    lblTimeStatus.Text = "";


            SetLabelText(lblTimeOut, "--");
            SetLabelText(lblTimeIn, "--");

            // Clear image
            if (pictureBoxFingerprint.InvokeRequired)
                pictureBoxFingerprint.Invoke(new Action(() => pictureBoxFingerprint.Image = Properties.Resources.securityWhite));
            else
               pictureBoxFingerprint.Image = Properties.Resources.securityWhite;
              SetStatus("Fingerprint reader ready...", Color.FromArgb(73, 184, 41));
        }

        private (int AttendanceId, string Action) RecordAttendance(int studentId)
        {
            DateTime serverTime = ServerDateTimeHelper.GetServerDateTime();
            using (var con = DBContext.GetConnection())
            {
                con.Open();

                // ✅ COUNT SEPARATE TIME IN AND TIME OUT RECORDS FOR TODAY (with Time Out)
                string queryCount = @"
                    SELECT 
                        COUNT(CASE WHEN IsTimeIn = 1 THEN 1 END) AS TimeInCount,
                        COUNT(CASE WHEN IsTimeIn = 0 THEN 1 END) AS TimeOutCount,
                        MAX(CASE WHEN IsTimeIn = 1 THEN DateRecorded END) AS LastTimeIn,
                        MAX(CASE WHEN IsTimeIn = 0 THEN DateRecorded END) AS LastTimeOut
                    FROM StudentAttendances
                    WHERE StudentId = @StudentId
                      AND CAST(DateRecorded AS DATE) = CAST(GETDATE() AS DATE)
                ";

                int timeInCount = 0;
                int timeOutCount = 0;
                DateTime? lastTimeIn = null;
                DateTime? lastTimeOut = null;

                using (var cmd = new SqlCommand(queryCount, con))
                {
                    cmd.Parameters.AddWithValue("@StudentId", studentId);

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            timeInCount = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                            timeOutCount = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                            lastTimeIn = reader.IsDBNull(2) ? (DateTime?)null : reader.GetDateTime(2);
                            lastTimeOut = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3);
                        }
                    }
                }

                // ✅ SAFETY CHECK: Prevent recording if already complete
                if (timeInCount > 0 && timeOutCount > 0)
                {
                    // ✅ Display existing times on UI
                    SetLabelText(lblTimeIn, lastTimeIn.HasValue ? lastTimeIn.Value.ToString("hh:mm tt") : "--");
                    SetLabelText(lblTimeOut, lastTimeOut.HasValue ? lastTimeOut.Value.ToString("hh:mm tt") : "--");
                    throw new InvalidOperationException("Student already has both Time In and Time Out for today.");
                }

                // ✅ DETERMINE ACTION
                bool isTimeIn;
                string action;

                if (timeInCount == 0)
                {
                    // First scan of the day = Time In
                    isTimeIn = true;
                    action = "Time In";
                    SetLabelText(lblTimeIn, serverTime.ToString("hh:mm tt"));
                    SetLabelText(lblTimeOut, "--");
                }
                else if (timeInCount == 1 && timeOutCount == 0)
                {
                    // Has Time In, no Time Out = Time Out
                    isTimeIn = false;
                    action = "Time Out";
                    SetLabelText(lblTimeIn, lastTimeIn.HasValue ? lastTimeIn.Value.ToString("hh:mm tt") : "--");
                    SetLabelText(lblTimeOut, serverTime.ToString("hh:mm tt"));
                }
                else
                {
                    throw new InvalidOperationException("Invalid attendance state.");
                }

                // ✅ INSERT THE NEW ATTENDANCE RECORD
                string queryInsert = @"
                    INSERT INTO StudentAttendances (StudentId, IsTimeIn, DateRecorded)
                    OUTPUT INSERTED.Id
                    VALUES (@StudentId, @IsTimeIn, @DateRecorded)
                ";

                int attendanceId;

                using (var cmd = new SqlCommand(queryInsert, con))
                {
                    cmd.Parameters.AddWithValue("@StudentId", studentId);
                    cmd.Parameters.AddWithValue("@IsTimeIn", isTimeIn);
                    cmd.Parameters.AddWithValue("@DateRecorded", serverTime);

                    attendanceId = (int)cmd.ExecuteScalar();
                }

                return (attendanceId, action);
            }
        }

        /// <summary>
        /// Check if student already has Time In and/or Time Out for today
        /// </summary>
        private (bool HasTimeIn, bool HasTimeOut) CheckAttendanceStatus(int studentId)
        {
            using (var con = DBContext.GetConnection())
            {
                string query = @"
                    SELECT 
                        COUNT(CASE WHEN IsTimeIn = 1 THEN 1 END) AS HasTimeIn,
                        COUNT(CASE WHEN IsTimeIn = 0 THEN 1 END) AS HasTimeOut
                    FROM StudentAttendances
                    WHERE StudentId = @StudentId
                      AND CAST(DateRecorded AS DATE) = CAST(GETDATE() AS DATE)
                ";

                using (var cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@StudentId", studentId);
                    con.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            bool hasTimeIn = reader.GetInt32(0) > 0;
                            bool hasTimeOut = reader.GetInt32(1) > 0;
                            return (hasTimeIn, hasTimeOut);
                        }
                    }
                }
            }

            return (false, false);
        }

        /// <summary>
        /// Get today's Time In and Time Out times for display
        /// </summary>
        private (DateTime? TimeIn, DateTime? TimeOut) GetTodayAttendanceTimes(int studentId)
        {
            using (var con = DBContext.GetConnection())
            {
                string query = @"
                    SELECT 
                        MAX(CASE WHEN IsTimeIn = 1 THEN DateRecorded END) AS TimeIn,
                        MAX(CASE WHEN IsTimeIn = 0 THEN DateRecorded END) AS TimeOut
                    FROM StudentAttendances
                    WHERE StudentId = @StudentId
                      AND CAST(DateRecorded AS DATE) = CAST(GETDATE() AS DATE)
                ";

                using (var cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@StudentId", studentId);
                    con.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            DateTime? timeIn = reader.IsDBNull(0) ? (DateTime?)null : reader.GetDateTime(0);
                            DateTime? timeOut = reader.IsDBNull(1) ? (DateTime?)null : reader.GetDateTime(1);
                            return (timeIn, timeOut);
                        }
                    }
                }
            }

            return (null, null);
        }

        private (string ParentNo, String StudentName, String ParentName, String Firstname) GetParentInfo(int studentId)
        {
            using (var con = DBContext.GetConnection())
            {
                string q = @"SELECT 
                        CONCAT(Lastname, ', ', Firstname) AS StudentName,
                        Firstname,
                        ParentContactNo,
                        ParentName
                     FROM Students
                     WHERE Id = @Id";

                using (var cmd = new SqlCommand(q, con))
                {
                    cmd.Parameters.AddWithValue("@Id", studentId);
                    con.Open();

                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            return (
                                r["ParentContactNo"].ToString(),
                                r["StudentName"].ToString(),
                                r["ParentName"].ToString(),
                                r["Firstname"].ToString()
                            );
                        }
                    }
                }
            }

            return (null, null, null, null);
        }

        private void SetLabelText(Label label, string text)
        {
            if (label.InvokeRequired)
                label.Invoke(new Action(() => label.Text = text));
            else
                label.Text = text;
        }

        private bool _isCheckingGsm = false;
        private async Task UpdateGsmStatusAsync()
        {
            if (_isCheckingGsm)
                return;

            _isCheckingGsm = true;

            try
            {
                bool isConnected = await _smsService.CheckConnectionAsync();

                DeviceStatus newStatus = isConnected
                    ? DeviceStatus.Connected
                    : DeviceStatus.Disconnected;

                // ✅ Only update UI if changed
                if (newStatus != _lastGsmStatus)
                {
                    UpdateGsmStatus(newStatus);
                    _lastGsmStatus = newStatus;
                }

                // ✅ Reconnect only when it becomes disconnected
                if (!isConnected && _lastGsmStatus != DeviceStatus.Connected)
                {
                    await Task.Delay(1000);
                    await _smsService.ReconnectAsync();
                }
            }
            catch (Exception ex)
            {
                if (_lastGsmStatus != DeviceStatus.Error)
                {
                    UpdateGsmStatus(DeviceStatus.Error);
                    _lastGsmStatus = DeviceStatus.Error;
                }

                System.Diagnostics.Debug.WriteLine("GSM Error: " + ex.Message);
            }
            finally
            {
                _isCheckingGsm = false;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                // Stop timers
                nameClearTimer?.Stop();
                timerServerTime?.Stop();

                // Dispose fingerprint
                if (_capture != null)
                {
                    _capture.StopCapture();
                    _capture.Dispose();
                }

                // Dispose SMS service
                _smsService?.Dispose();

                // Stop video
                axWindowsMediaPlayer1?.Ctlcontrols.stop();
                axWindowsMediaPlayer1?.close();
            }
            catch { }

            base.OnFormClosing(e);
        }


        private void lblFingerprintStatus_Click(object sender, EventArgs e)
        {

        }

        private void lblGsmStatus_Click(object sender, EventArgs e)
        {

        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }

        private void button2_Click(object sender, EventArgs e)
        {
            ViewAttendance attendance = new ViewAttendance();
            attendance.ShowDialog();
        }

        private void panel3_Paint(object sender, PaintEventArgs e)
        {

        }

        private void lblHi_Click(object sender, EventArgs e)
        {

        }

        private void lblWarningmsg_Click(object sender, EventArgs e)
        {

        }

        private void panel4_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
