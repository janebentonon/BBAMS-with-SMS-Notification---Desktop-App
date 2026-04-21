using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace amsWF
{
    public partial class TermsOfUseDialog : Form
    {
        public TermsOfUseDialog()
        {
            InitializeComponent();
        }

        private void TermsOfUseDialog_Load(object sender, EventArgs e)
        {

        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void bunifuThinButton21_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void label2_Click(object sender, EventArgs e)
        {

        }

        private void btnclose_Click(object sender, EventArgs e)
        {
     
            StudentRegistration frm = new StudentRegistration();
            frm.StudentLRN = "";
            frm.StudentNameRegis = ""; // or set your LRN value
            this.Close();
        }
    }
}
