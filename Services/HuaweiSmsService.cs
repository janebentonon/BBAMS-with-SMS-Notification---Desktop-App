using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace amsWF.Services
{
    public class HuaweiSmsService : IDisposable
    {
        private const string BaseUrl = "http://192.168.8.1";

        private readonly HttpClient _client;

        private string _token = "";
        private bool _sessionInitialized = false;

        public HuaweiSmsService()
        {
            _client = new HttpClient();
            _client.Timeout = TimeSpan.FromSeconds(10); // ✅ prevent hang
        }

        // ===================== PUBLIC =====================
        public async Task<string> SendSms(string number, string message)
        {
            try
            {
                number = ToHuaweiNumber(number);
                message = CleanSms(message);

                // Retry logic (3 attempts)
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        await EnsureSession();

                        var response = await SendSmsInternal(number, message);

                        if (IsSuccessResponse(response))
                            return response;

                        // Force session re-init for next try if not successful
                        _sessionInitialized = false;
                        await Task.Delay(1000);
                    }
                    catch
                    {
                        _sessionInitialized = false;
                        await Task.Delay(1000);
                    }
                }

                return "ERROR: Failed after retries";
            }
            catch (Exception ex)
            {
                return "ERROR: " + ex.Message;
            }
        }

        // ===================== CONNECTION =====================
        public async Task<bool> CheckConnectionAsync()
        {

            try
            {
                var res = await _client.GetAsync(BaseUrl + "/api/monitoring/status");
                var xml = await res.Content.ReadAsStringAsync();

                return xml.Contains("<ConnectionStatus>") &&
                       !xml.Contains("NoService");
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> ReconnectAsync()
        {
            try
            {
                _sessionInitialized = false;
                await EnsureSession();
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ===================== SESSION =====================
        private async Task EnsureSession()
        {
            if (!_sessionInitialized)
            {
                await OpenSession();
                await GetToken();
                _sessionInitialized = true;
            }
        }

        private async Task OpenSession()
        {
            await _client.GetAsync(BaseUrl + "/html/index.html");
        }

        private async Task GetToken()
        {
            var res = await _client.GetAsync(BaseUrl + "/html/smsinbox.html");
            var html = await res.Content.ReadAsStringAsync();

            var match = Regex.Match(html, "<meta name=\"csrf_token\" content=\"([^\"]+)\"");
            if (match.Success)
            {
                _token = match.Groups[1].Value;
            }
            else
            {
                throw new Exception("CSRF token not found");
            }
        }

        // ===================== SMS =====================
        private async Task<string> SendSmsInternal(string number, string message)
        {
            string xml = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<request>
    <Index>-1</Index>
    <Phones>
        <Phone>{number}</Phone>
    </Phones>
    <Sca></Sca>
    <Content>{message}</Content>
    <Length>{Encoding.UTF8.GetByteCount(message)}</Length>
    <Reserved>1</Reserved>
    <Date>{DateTime.Now:yyyy-MM-dd HH:mm:ss}</Date>
</request>";

            var req = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "/api/sms/send-sms");
            req.Content = new StringContent(xml, Encoding.UTF8, "text/xml");

            req.Headers.Add("__RequestVerificationToken", _token);
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");

            var res = await _client.SendAsync(req);
            var responseBody = await res.Content.ReadAsStringAsync();

            return responseBody;
        }

        // ===================== HELPERS =====================
        private string ToHuaweiNumber(string number)
        {
            number = number.Trim().Replace(" ", "").Replace("-", "").Replace("+", "");

            if (number.StartsWith("09"))
                number = "63" + number.Substring(1);

            if (!number.StartsWith("63") || number.Length != 12)
                throw new Exception("Invalid PH number");

            return number;
        }

        private string CleanSms(string msg)
        {
            return msg.Replace("’", "'")
                      .Replace("“", "\"")
                      .Replace("”", "\"")
                      .Replace("–", "-")
                      .Replace("—", "-");
        }

        // ===================== RESPONSE =====================
        public static bool IsSuccessResponse(string response)
        {
            if (string.IsNullOrEmpty(response) || response.StartsWith("ERROR:"))
                return false;

            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(response);

                var okNode = doc.SelectSingleNode("//response");
                return okNode != null &&
                       okNode.InnerText.Trim().ToUpper() == "OK";
            }
            catch
            {
                return false;
            }
        }

        // ===================== DISPOSE =====================
        public void Dispose()
        {
            _client.Dispose();
        }
    }
}