using amsWF.Services;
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
    public partial class StudentControl : UserControl
    {
        private Color defaultColor = Color.FromArgb(37, 71, 141);
        private Color hoverColor = Color.FromArgb(26, 50, 99); // lighter/darker shade

        public StudentControl()
        {
            InitializeComponent();

            // Set default color
            //this.BackColor = Color.MediumSlateBlue;

            // Attach hover events
            this.MouseEnter += StudentControl_MouseEnter;
            this.MouseLeave += StudentControl_MouseLeave;

            // Optional: apply events to all child controls
            foreach (Control ctl in this.Controls)
            {
                ctl.MouseEnter += StudentControl_MouseEnter;
                ctl.MouseLeave += StudentControl_MouseLeave;
            }
        }

        // Properties to set student data
        public int Id
        {
            get => int.Parse(lblStudentId.Text);
            set => lblStudentId.Text = value.ToString();
        }


        public string StudentName
        {
            get => lblStudentName.Text;
            set => lblStudentName.Text = value;
        }

        public string LRNNo
        {
            get => lblLRN.Text;
            set => lblLRN.Text = value;
        }

        private void StudentControl_Load(object sender, EventArgs e)
        {

        }

        private void lblStudentId_Click(object sender, EventArgs e)
        {

        }


        private void StudentControl_MouseEnter(object sender, EventArgs e)
        {
            this.BackColor = hoverColor;
        }

        private void StudentControl_MouseLeave(object sender, EventArgs e)
        {
            this.BackColor = defaultColor;
        }

        public event Action<int, string, string> AddFingerprintClicked;

        private void btnAddFingerPrint_Click(object sender, EventArgs e)
        {
            // ✅ Only show Terms dialog if data is valid
            using (var dlg = new TermsOfUseDialog())
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    AddFingerprintClicked?.Invoke(
                        this.Id,
                        this.LRNNo,
                        this.StudentName
                    );
                } else
                {
                    StudentRegistration frm = new StudentRegistration();
                    frm.StudentLRN = "";
                    frm.StudentNameRegis = ""; // or set your LRN value
                }
            }

        }
    }
}
