using amsWF.Data;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using DPFP;
using DPFP.Capture;
using DPFP.Gui;
using DPFP.Processing;
using System.IO;

namespace amsWF
{
    public partial class StudentRegistration : Form, DPFP.Capture.EventHandler
    {
        private Capture _capture;
        private DPFP.Sample _lastSample;

        private int currentPage = 1;
        private int totalRecords = 0;
        private int totalPages = 0;
        private int _selectedStudentId;

        private Enrollment _enrollment;
        private Template _template;
        private bool _studentSelected = false;
        private bool _fingerprintReady = false;
        private Template _enrolledTemplate;


        public string StudentLRN
        {
            get { return lblFormStudentLRN.Text; }
            set { lblFormStudentLRN.Text = value; }
        }
        public string StudentNameRegis
        {
            get { return lblFormStudentName.Text; }
            set { lblFormStudentName.Text = value; }
        }
        private int pageSize
        {
            get
            {
                if (int.TryParse(cbLimit.SelectedItem?.ToString(), out int size))
                    return size;
                return 10; // default
            }
        }
        public StudentRegistration()
        {
            InitializeComponent();
        }

        private void LoadSections()
        {
            DataTable dt = new DataTable();

            using (SqlConnection con = DBContext.GetConnection())
            {
                string query = "SELECT Name FROM Sections WHERE IsActive = 1 ORDER BY Name";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }
            }

            // Add "All" option at the top
            DataRow allRow = dt.NewRow();
            allRow["Name"] = "All";
            dt.Rows.InsertAt(allRow, 0); // Insert at the first position

            // Add "No Section" option after "All"
            DataRow noSectionRow = dt.NewRow();
            noSectionRow["Name"] = "No Section";
            dt.Rows.InsertAt(noSectionRow, 1);

            cbSection.DisplayMember = "Name"; // What is shown
            cbSection.ValueMember = "Name";   // The actual value for filtering
            cbSection.DataSource = dt;

            cbSection.SelectedIndex = 0; // Select "All" by default
        }


        private DataTable GetStudents(int pageSize, string searchName = "", string section = "")
        {
            DataTable dt = new DataTable();
            using (SqlConnection con = DBContext.GetConnection())
            {
                string query = @"
            SELECT TOP (@PageSize)
                   Id, LRNNo, CONCAT(Lastname, ', ', Firstname, ' ', COALESCE(MiddleName, '')) AS StudentName, Section
            FROM Students
            WHERE IsActive = 1
              AND (@SearchName = ''
                   OR Lastname LIKE '%' + @SearchName + '%'
                   OR Firstname LIKE '%' + @SearchName + '%')
        ";
                if (section == "No Section")
                {
                    query += " AND (Section IS NULL OR LTRIM(RTRIM(Section)) = '')";
                }
                else if (!string.IsNullOrEmpty(section) && section != "All")
                {
                    query += " AND Section = @Section";
                }
                // If section is "All" or empty, do not add any section filter
                query += " ORDER BY Id;";
                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@PageSize", pageSize);
                    cmd.Parameters.AddWithValue("@SearchName", searchName);
                    if (!string.IsNullOrEmpty(section) && section != "All" && section != "No Section")
                        cmd.Parameters.AddWithValue("@Section", section);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }
            }
            return dt;
        }

        private int GetTotalStudents(string searchName = "", string section = "")
        {
            using (SqlConnection con = DBContext.GetConnection())
            {
                string query = @"
                    SELECT COUNT(*)
                    FROM Students
                    WHERE IsActive = 1
                      AND (@SearchName = '' 
                           OR Lastname LIKE '%' + @SearchName + '%' 
                           OR Firstname LIKE '%' + @SearchName + '%')
                ";

                if (section == "No Section")
                {
                    query += " AND (Section IS NULL OR LTRIM(RTRIM(Section)) = '')";
                }
                else if (!string.IsNullOrEmpty(section) && section != "All")
                {
                    query += " AND Section = @Section";
                }
                // If section is "All" or empty, do not add any section filter

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@SearchName", searchName);
                    if (!string.IsNullOrEmpty(section) && section != "All" && section != "No Section")
                        cmd.Parameters.AddWithValue("@Section", section);
                    con.Open();
                    return (int)cmd.ExecuteScalar();
                }
            }
        }

        private void LoadStudents()
        {
            string searchName = txtStudentName.Text.Trim();
            string section = "";
            bool filterNoSection = false;
            bool filterAll = false;

            // Only filter by section if a specific section is selected
            if (cbSection.SelectedItem != null)
            {
                DataRowView drv = cbSection.SelectedItem as DataRowView;
                if (drv != null)
                {
                    string selectedSection = drv["Name"].ToString();
                    if (selectedSection == "All")
                    {
                        filterAll = true;
                    }
                    else if (selectedSection == "No Section")
                    {
                        filterNoSection = true;
                    }
                    else
                    {
                        section = selectedSection; // Use selected section
                    }
                    // else section remains empty => show all sections
                }
            }

            studentflowLayoutPanel.Controls.Clear();

            // If "All" is selected in the combobox
            if (filterAll)
            {
                totalRecords = GetTotalStudents(searchName, "All");
                lblTotalPage.Text = $"Total Students: {totalRecords}";

                DataTable dt = GetStudents(pageSize, searchName, "All");
                foreach (DataRow row in dt.Rows)
                {
                    StudentControl sc = new StudentControl();

                    sc.Id = Convert.ToInt32(row["Id"]);
                    sc.StudentName = row["StudentName"].ToString();
                    sc.LRNNo = row["LRNNo"].ToString();

                    sc.AddFingerprintClicked += OnAddFingerprintClicked;

                    studentflowLayoutPanel.Controls.Add(sc);
                }
                return;
            }

            // Get total matching students
            totalRecords = GetTotalStudents(searchName, filterNoSection ? "No Section" : section);
            lblTotalPage.Text = $"Total Students: {totalRecords}";

            // Load top N students
            DataTable dtFiltered = filterNoSection
                ? GetStudents(pageSize, searchName, "No Section")
                : GetStudents(pageSize, searchName, section);

            foreach (DataRow row in dtFiltered.Rows)
            {
                StudentControl sc = new StudentControl();

                sc.Id = Convert.ToInt32(row["Id"]);
                sc.StudentName = row["StudentName"].ToString();
                sc.LRNNo = row["LRNNo"].ToString();

                sc.AddFingerprintClicked += OnAddFingerprintClicked;

                studentflowLayoutPanel.Controls.Add(sc);
            }
        }



        private void OnAddFingerprintClicked(int studentId, string lrn, string studentName)
        {
            _selectedStudentId = studentId;

            lblFormStudentLRN.Text = lrn;
            lblFormStudentName.Text = studentName;

            _studentSelected = true;
            _fingerprintReady = false;   // reset if new student

            UpdateSaveButtonState();
            // ✅ START capture only now
            _enrollment.Clear();
            _capture.StartCapture();
            SetStatus("Student selected. Place finger on the reader.");
        }

        private void cbLimit_SelectedIndexChanged(object sender, EventArgs e)
        {
            currentPage = 1; // reset to first page
            LoadStudents();
        }

        private void SetStatus(string text)
        {
            if (lblStatus.InvokeRequired)
            {
                lblStatus.Invoke(new Action(() => lblStatus.Text = text));

                if (text == "Reader connected.")
                {
                    lblStatus.BackColor = Color.Green;
                }
                else if (text == "Reader disconnected.")
                {
                    lblStatus.BackColor = Color.Orange;
                }
                else if (text == "Fingerprint captured!")
                {
                    lblStatus.BackColor = Color.Gray;
                }
                else if (text == "Good quality")
                {
                    lblStatus.BackColor = Color.Blue;
                }
                else if (text == "Poor quality")
                {
                    lblStatus.BackColor = Color.Red;
                }
                else
                {
                    lblStatus.BackColor = Color.Gray;
                }
            }
            else
            {
                lblStatus.Text = text;
                lblStatus.BackColor = Color.Green;
            }

        }


        private void InitFingerprint()
        {
            try
            {
                _capture = new Capture();
                _enrollment = new Enrollment(); // 👈 IMPORTANT

                if (_capture == null)
                {
                    SetStatus("No fingerprint reader found.");
                    return;
                }

                _capture.EventHandler = this;
                //_capture.StartCapture();

                SetStatus("Place finger on the reader...");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to start fingerprint acquisition.\n" + ex.Message);
            }
        }



        private void ProcessSample(DPFP.Sample sample, bool goodQuality = true)
        {
            var convert = new SampleConversion();
            Bitmap bitmap = null;
            convert.ConvertToPicture(sample, ref bitmap);

            if (!goodQuality && bitmap != null)
            {
                // Draw red overlay for poor quality
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    using (Brush brush = new SolidBrush(Color.FromArgb(120, Color.Red)))
                    {
                        g.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);
                      }
                    using (Font font = new Font("Arial", 16, FontStyle.Bold))
                    using (Brush textBrush = new SolidBrush(Color.White))
                    {
                        g.DrawString("Poor Quality", font, textBrush, new PointF(10, 10));
                    }
                }
            }

            SetFingerprintImage(bitmap);
        }

        private void SetFingerprintImage(Bitmap bitmap)
        {
            if (pictureBoxFingerprint.InvokeRequired)
                pictureBoxFingerprint.Invoke(new Action(() => pictureBoxFingerprint.Image = bitmap));
            else
                pictureBoxFingerprint.Image = bitmap;
        }


        public void OnComplete(object Capture, string ReaderSerialNumber, DPFP.Sample Sample)
        {
            if (_selectedStudentId <= 0)
            {
                SetStatusSafe("Select a student before scanning.");
                return;
            }
            _lastSample = Sample;

            // Use safe UI update
            SetStatusSafe("Fingerprint captured");
            ProcessSample(Sample);

            FeatureSet features = ExtractFeatures(Sample, DataPurpose.Enrollment);
            if (features == null)
            {
                SetStatusSafe("Poor quality. Try again.");
                return;
            }

            try
            {
                _enrollment.AddFeatures(features);
            }
            catch
            {
                SetStatusSafe("Enrollment failed.");
                return;
            }

            SetStatusSafe($"Good fingerprint. Remaining samples: {_enrollment.FeaturesNeeded}");

            if (_enrollment.TemplateStatus == Enrollment.Status.Ready)
            {
                _enrolledTemplate = _enrollment.Template;
                _fingerprintReady = true;

                // Safe UI update for Save button
                if (btnSave.InvokeRequired)
                    btnSave.Invoke(new Action(() => UpdateSaveButtonState()));
                else
                    UpdateSaveButtonState();

                SetStatusSafe("Enrollment complete. Click SAVE to store.");

                _capture.StopCapture();
            }
            else if (_enrollment.TemplateStatus == Enrollment.Status.Failed)
            {
                _enrollment.Clear();
                _enrolledTemplate = null;
                _fingerprintReady = false;

                if (btnSave.InvokeRequired)
                    btnSave.Invoke(new Action(() => UpdateSaveButtonState()));
                else
                    UpdateSaveButtonState();

                SetStatusSafe("Enrollment failed. Restarting...");
            }
        }


        public void OnFingerGone(object Capture, string ReaderSerialNumber) =>
            SetStatus("Finger removed.");

        public void OnFingerTouch(object Capture, string ReaderSerialNumber) =>
            SetStatus("Finger touched.");

        public void OnReaderConnect(object Capture, string ReaderSerialNumber) =>
            SetStatus("Reader connected.");

        public void OnReaderDisconnect(object Capture, string ReaderSerialNumber) =>
            SetStatus("Reader disconnected.");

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

        private void StudentRegistration_Load(object sender, EventArgs e)
        {
            btnSave.Enabled = false;
            InitFingerprint();

            // Load your ComboBox items first
            cbLimit.Items.Add("10");
            cbLimit.Items.Add("25");
            cbLimit.Items.Add("50");
            cbLimit.Items.Add("100");

            // Select the first item
            if (cbLimit.Items.Count > 0)
                cbLimit.SelectedIndex = 0;
            LoadSections();
            LoadStudents();
       
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (_capture != null)
                {
                    _capture.StopCapture();
                    _capture.EventHandler = null;
                }
            }
            catch { }

            base.OnFormClosing(e);
        }

        private FeatureSet ExtractFeatures(Sample sample, DataPurpose purpose)
        {
            FeatureExtraction extractor = new FeatureExtraction();
            CaptureFeedback feedback = CaptureFeedback.None;

            FeatureSet features = new FeatureSet();

            extractor.CreateFeatureSet(
                sample,
                purpose,
                ref feedback,
                ref features
            );

            if (feedback == CaptureFeedback.Good)
                return features;

            return null;
        }


        private void SaveFingerprintToDatabase(int studentId, Template template)
        {
            if (template == null) return;

            // Convert template to byte[]
            byte[] fingerprintData;
            using (MemoryStream ms = new MemoryStream())
            {
                template.Serialize(ms);
                fingerprintData = ms.ToArray();
            }

            using (SqlConnection con = DBContext.GetConnection())
            {
                string query = @"
            UPDATE Students
            SET FingerprintTemplate = @Template,
                FingerprintRegisteredOn = @RegisteredOn
            WHERE Id = @StudentId";  // StudentId = PK in Students table

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.Add("@StudentId", SqlDbType.Int).Value = studentId;
                    cmd.Parameters.Add("@Template", SqlDbType.VarBinary).Value = fingerprintData;
                    cmd.Parameters.Add("@RegisteredOn", SqlDbType.DateTime).Value = DateTime.Now;

                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            pictureBoxFingerprint.Image = null;

        }



        private void btnSave_Click(object sender, EventArgs e)
        {
            SaveFingerprintToDatabase(_selectedStudentId, _enrolledTemplate);

            MessageBox.Show("Fingerprint saved successfully!");

            // RESET STATE
            _fingerprintReady = false;
            _studentSelected = false;
            _enrolledTemplate = null;

            UpdateSaveButtonState();

            lblFormStudentLRN.Text = "-";
            lblFormStudentName.Text = "-";

            _enrollment.Clear();
            _capture.StartCapture();

            SetStatus("Ready for next enrollment");
        }

        private void UpdateSaveButtonState()
        {
            btnSave.Enabled = _studentSelected && _fingerprintReady;
        }

        private void EnableSaveButtonSafe(bool enabled)
        {
            if (btnSave.InvokeRequired)
            {
                btnSave.Invoke(new Action(() => btnSave.Enabled = enabled));
            }
            else
            {
                btnSave.Enabled = enabled;
            }
        }

        private void SetStatusSafe(string text)
        {
            if (lblStatus.InvokeRequired)
            {
                lblStatus.Invoke(new Action(() => SetStatus(text)));
            }
            else
            {
                SetStatus(text);
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            // Stop and dispose the capture if it exists
            if (_capture != null)
            {
                _capture.StopCapture();
                _capture.Dispose();
            }
            this.Close();
        }

        private void label16_Click(object sender, EventArgs e)
        {

        }

        private void label17_Click(object sender, EventArgs e)
        {

        }

        private void bunifuMetroTextbox5_OnValueChanged(object sender, EventArgs e)
        {

        }

        private void label14_Click(object sender, EventArgs e)
        {

        }

        private void label15_Click(object sender, EventArgs e)
        {

        }

        private void bunifuMetroTextbox4_OnValueChanged(object sender, EventArgs e)
        {

        }

        private void label13_Click(object sender, EventArgs e)
        {

        }

        private void label12_Click(object sender, EventArgs e)
        {

        }

        private void label11_Click(object sender, EventArgs e)
        {

        }

        private void label10_Click(object sender, EventArgs e)
        {

        }

        private void label9_Click(object sender, EventArgs e)
        {

        }

        private void label8_Click(object sender, EventArgs e)
        {

        }

        private void bunifuMetroTextbox3_OnValueChanged(object sender, EventArgs e)
        {

        }

        private void bunifuMetroTextbox2_OnValueChanged(object sender, EventArgs e)
        {

        }

        private void bunifuMetroTextbox1_OnValueChanged(object sender, EventArgs e)
        {

        }

        private void txtStudentName_OnValueChanged(object sender, EventArgs e)
        {
            LoadStudents();
        }

        private void cbSection_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadStudents();
        }
    }
}
