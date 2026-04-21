using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using amsWF.Services;
using amsWF.Models;

namespace amsWF
{
    public partial class LoginForm : Form
    {
        private AuthenticationService _authService;
        private Button btnDiagnostic; // Add diagnostic button field

        public LoginForm()
        {
            InitializeComponent();
            _authService = new AuthenticationService();
            
            // ✅ ADD DIAGNOSTIC BUTTON PROGRAMMATICALLY
            AddDiagnosticButton();
        }

        private void AddDiagnosticButton()
        {
            // Create diagnostic button
            btnDiagnostic = new Button();
            btnDiagnostic.BackColor = System.Drawing.Color.FromArgb(255, 128, 0); // Orange
            btnDiagnostic.FlatAppearance.BorderSize = 0;
            btnDiagnostic.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnDiagnostic.ForeColor = System.Drawing.Color.White;
            btnDiagnostic.Location = new System.Drawing.Point(405, 391);
            btnDiagnostic.Name = "btnDiagnostic";
            btnDiagnostic.Size = new System.Drawing.Size(333, 46);
            btnDiagnostic.TabIndex = 12;
            btnDiagnostic.Text = "🔧 SMS Diagnostic Test";
            btnDiagnostic.UseVisualStyleBackColor = false;
            btnDiagnostic.Click += new System.EventHandler(this.btnDiagnostic_Click);
            
            // Add to form
            this.Controls.Add(btnDiagnostic);
        }

        private void LoginForm_Load(object sender, EventArgs e)
        {
            // Set focus to username textbox
            txtuserName.Focus();
            
            // Allow Enter key to trigger login
            this.AcceptButton = btnLogin;
        }

        private void btnclose_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            // Get credentials
            string username = txtuserName.Text.Trim();
            string password = txtPassword.Text;

            // Validate input
            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show(
                    "Please enter your username.", 
                    "Login Failed", 
                    MessageBoxButtons.OK, 
                    MessageBoxIcon.Warning
                );
                txtuserName.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show(
                    "Please enter your password.", 
                    "Login Failed", 
                    MessageBoxButtons.OK, 
                    MessageBoxIcon.Warning
                );
                txtPassword.Focus();
                return;
            }

            // Disable login button to prevent multiple clicks
            btnLogin.Enabled = false;
            btnLogin.Text = "Logging in...";

            try
            {
                // Authenticate user against existing Users table from web application
                User user = _authService.Authenticate(username, password);

                if (user != null)
                {
                    // Store current user globally
                    CurrentUser.User = user;

                    // Update last login time
                    _authService.UpdateLastLogin(user.Id);


                    StudentRegistration frm = new StudentRegistration();
                    frm.Show();

                    // When Form1 closes, close the entire application
                    frm.FormClosed += (s, args) =>
                    {
                        CurrentUser.Logout(); // Clear user session
                        this.Close();
                        Application.Exit();
                    };
                    // Show Terms of Use dialog before opening registration
        
                    // Hide login form
                    //this.Hide();
                }
                else
                {
                    // Authentication failed
                    MessageBox.Show(
                        "Invalid username or password.\n\nPlease check your credentials and try again.", 
                        "Login Failed", 
                        MessageBoxButtons.OK, 
                        MessageBoxIcon.Error
                    );

                    // Clear password field
                    txtPassword.Text = string.Empty;
                    txtPassword.Focus();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"An error occurred during login:\n{ex.Message}", 
                    "Error", 
                    MessageBoxButtons.OK, 
                    MessageBoxIcon.Error
                );
            }
            finally
            {
                // Re-enable login button
                btnLogin.Enabled = true;
                btnLogin.Text = "Login";
            }
        }

        private void btnAttendance_Click(object sender, EventArgs e)
        {
            Form1 frm = new Form1();
            frm.Show();

            // Hide login form
            //this.Hide();

            // When Form1 closes, close the entire application
            frm.FormClosed += (s, args) =>
            {
                CurrentUser.Logout(); // Clear user session
                this.Close();
                Application.Exit();
            };
        }

        private void btnDiagnostic_Click(object sender, EventArgs e)
        {
            DiagnosticTestForm frm = new DiagnosticTestForm();
            frm.ShowDialog();
        }

        private void label3_Click(object sender, EventArgs e)
        {

        }

        private void label1_Click(object sender, EventArgs e)
        {

        }
    }
}
