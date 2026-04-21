using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace amsWF
{
    public partial class DiagnosticTestForm : Form
    {
        private const string BaseUrl = "http://192.168.8.1";
        
        public DiagnosticTestForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.btnTestConnection = new System.Windows.Forms.Button();
            this.btnSendTestSms = new System.Windows.Forms.Button();
            this.txtPhone = new System.Windows.Forms.TextBox();
            this.txtResults = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // btnTestConnection
            // 
            this.btnTestConnection.Location = new System.Drawing.Point(12, 12);
            this.btnTestConnection.Name = "btnTestConnection";
            this.btnTestConnection.Size = new System.Drawing.Size(150, 30);
            this.btnTestConnection.TabIndex = 0;
            this.btnTestConnection.Text = "1. Test Connection";
            this.btnTestConnection.UseVisualStyleBackColor = true;
            this.btnTestConnection.Click += new System.EventHandler(this.btnTestConnection_Click);
            // 
            // btnSendTestSms
            // 
            this.btnSendTestSms.Location = new System.Drawing.Point(12, 102);
            this.btnSendTestSms.Name = "btnSendTestSms";
            this.btnSendTestSms.Size = new System.Drawing.Size(150, 30);
            this.btnSendTestSms.TabIndex = 1;
            this.btnSendTestSms.Text = "2. Send Test SMS";
            this.btnSendTestSms.UseVisualStyleBackColor = true;
            this.btnSendTestSms.Click += new System.EventHandler(this.btnSendTestSms_Click);
            // 
            // txtPhone
            // 
            this.txtPhone.Location = new System.Drawing.Point(12, 74);
            this.txtPhone.Name = "txtPhone";
            this.txtPhone.Size = new System.Drawing.Size(150, 22);
            this.txtPhone.TabIndex = 2;
            this.txtPhone.Text = "09055562005";
            // 
            // txtResults
            // 
            this.txtResults.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.txtResults.Font = new System.Drawing.Font("Consolas", 9F);
            this.txtResults.Location = new System.Drawing.Point(180, 12);
            this.txtResults.Multiline = true;
            this.txtResults.Name = "txtResults";
            this.txtResults.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            this.txtResults.Size = new System.Drawing.Size(592, 437);
            this.txtResults.TabIndex = 3;
            this.txtResults.WordWrap = false;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(9, 55);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(100, 16);
            this.label1.TabIndex = 4;
            this.label1.Text = "Phone Number:";
            // 
            // DiagnosticTestForm
            // 
            this.ClientSize = new System.Drawing.Size(784, 461);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.txtResults);
            this.Controls.Add(this.txtPhone);
            this.Controls.Add(this.btnSendTestSms);
            this.Controls.Add(this.btnTestConnection);
            this.Name = "DiagnosticTestForm";
            this.Text = "Huawei E3372s-153 Diagnostic Test";
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        private Button btnTestConnection;
        private Button btnSendTestSms;
        private TextBox txtPhone;
        private TextBox txtResults;
        private Label label1;

        private void Log(string message)
        {
            if (txtResults.InvokeRequired)
            {
                txtResults.Invoke(new Action(() =>
                {
                    txtResults.AppendText(DateTime.Now.ToString("HH:mm:ss") + " - " + message + Environment.NewLine);
                }));
            }
            else
            {
                txtResults.AppendText(DateTime.Now.ToString("HH:mm:ss") + " - " + message + Environment.NewLine);
            }
        }

        private async void btnTestConnection_Click(object sender, EventArgs e)
        {
            Log("====== TEST 1: Connection Test ======");
            
            try
            {
                using (var client = new HttpClient())
                {
                    client.BaseAddress = new Uri(BaseUrl);
                    client.Timeout = TimeSpan.FromSeconds(5);

                    var response = await client.GetAsync("/");
                    
                    if (response.IsSuccessStatusCode)
                    {
                        Log("✅ SUCCESS: Modem is reachable at " + BaseUrl);
                        Log("Status Code: " + response.StatusCode);
                    }
                    else
                    {
                        Log("❌ FAILED: Status Code " + response.StatusCode);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("❌ ERROR: " + ex.Message);
                Log("SOLUTION: Check if modem is connected and accessible at " + BaseUrl);
            }
            
            Log("");
        }

        private async void btnSendTestSms_Click(object sender, EventArgs e)
        {
            Log("====== TEST 2: Send Test SMS ======");
            
            var phone = txtPhone.Text.Trim();
            if (string.IsNullOrEmpty(phone))
            {
                Log("❌ ERROR: Please enter a phone number");
                return;
            }
            
            Log("Phone: " + phone);
            
            try
            {
                var smsService = new amsWF.Services.HuaweiSmsService();
                var response = await smsService.SendSms(phone, "Test SMS from diagnostic tool - " + DateTime.Now.ToString("HH:mm:ss"));
                
                Log("Response:");
                Log(response);
                
                if (amsWF.Services.HuaweiSmsService.IsSuccessResponse(response))
                {
                    Log("✅ SUCCESS: SMS sent!");
                }
                else
                {
                    Log("❌ FAILED: SMS not sent");
                    
                    // Try to parse error
                    try
                    {
                        var doc = new XmlDocument();
                        doc.LoadXml(response);
                        var errorCode = doc.SelectSingleNode("//code")?.InnerText;
                        var errorMsg = doc.SelectSingleNode("//message")?.InnerText;
                        
                        Log("Error Code: " + errorCode);
                        Log("Error Message: " + errorMsg);
                        
                        // Provide solution
                        switch (errorCode)
                        {
                            case "125002":
                                Log("SOLUTION: Token validation failed. Check modem firmware or try accessing web interface.");
                                break;
                            case "113018":
                                Log("SOLUTION: System busy. Wait a few seconds and try again.");
                                break;
                            case "113053":
                                Log("SOLUTION: System error. Check SIM card and signal strength.");
                                break;
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Log("❌ ERROR: " + ex.Message);
            }
            
            Log("");
        }
    }
}
