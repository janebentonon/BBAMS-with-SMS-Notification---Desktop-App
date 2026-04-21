using amsWF.Data;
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

namespace amsWF
{
    public partial class ViewAttendance : Form
    {
        public ViewAttendance()
        {
            InitializeComponent();
        }

        private void ViewAttendance_Load(object sender, EventArgs e)
        {
            LoadData();
        }
        private void LoadData()
        {
            using (var con = DBContext.GetConnection())
            {
                con.Open();

                string query = @"
                    SELECT 
                        CONCAT(s.Lastname, ', ', s.Firstname, ' ', COALESCE(s.MiddleName, '')) AS StudentName,
                        s.LRNNo,
                        CAST(sa.DateRecorded AS DATE) AS AttendanceDate,
                        MIN(CASE WHEN sa.IsTimeIn = 1 THEN sa.DateRecorded END) AS TimeIn,
                        MAX(CASE WHEN sa.IsTimeIn = 0 THEN sa.DateRecorded END) AS TimeOut
                    FROM Students s
                    LEFT JOIN StudentAttendances sa 
                        ON s.Id = sa.StudentId
                    WHERE sa.DateRecorded >= CAST(GETDATE() AS DATE)
                      AND sa.DateRecorded < DATEADD(DAY, 1, CAST(GETDATE() AS DATE))
                    GROUP BY 
                        CONCAT(s.Lastname, ', ', s.Firstname, ' ', COALESCE(s.MiddleName, '')),
                        s.LRNNo,
                        CAST(sa.DateRecorded AS DATE)
                    ORDER BY StudentName";

                using (var da = new SqlDataAdapter(query, con))
                {
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dataGridView1.DataSource = dt;

                    // Enable custom header styling
                    dataGridView1.EnableHeadersVisualStyles = false;

                    // Header background color
                    dataGridView1.ColumnHeadersDefaultCellStyle.BackColor = Color.Navy;

                    // Header text color
                    dataGridView1.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;

                    dataGridView1.ColumnHeadersDefaultCellStyle.Alignment =
                        DataGridViewContentAlignment.MiddleCenter;


                    dataGridView1.ColumnHeadersHeight = 50;


                    dataGridView1.BorderStyle = BorderStyle.None;
                    dataGridView1.AlternatingRowsDefaultCellStyle.BackColor = Color.AliceBlue;
                    dataGridView1.DefaultCellStyle.SelectionBackColor = Color.SteelBlue;
                    dataGridView1.DefaultCellStyle.SelectionForeColor = Color.White;
                    dataGridView1.RowHeadersVisible = false;
                    dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                }
            }

            // Format time columns
            if (dataGridView1.Columns["TimeIn"] != null)
                dataGridView1.Columns["TimeIn"].DefaultCellStyle.Format = "hh:mm tt";

            if (dataGridView1.Columns["TimeOut"] != null)
                dataGridView1.Columns["TimeOut"].DefaultCellStyle.Format = "hh:mm tt";
        }

        private void btnclose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
