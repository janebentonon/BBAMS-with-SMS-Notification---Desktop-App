using System;
using System.Data.SqlClient;
using amsWF.Data;

namespace amsWF.Services
{
    public class SmsLogService
    {
        /// <summary>
        /// Create SMS log with Pending status before sending
        /// </summary>
        public int CreatePendingLog(
            int attendanceId,
            string recipientName,
            string recipientNumber,
            string messageBody,
            string messageType)
        {
            try
            {
                using (var con = DBContext.GetConnection())
                {
                    string query = @"
INSERT INTO SmsLogs
(
    StudentAttendanceId,
    RecipientName,
    RecipientPhoneNumber,
    MessageBody,
    MessageType,
    Status,
    Provider,
    CreatedAt,
    RetryCount
)
OUTPUT INSERTED.Id
VALUES
(
    @AttendanceId,
    @RecipientName,
    @RecipientNumber,
    @MessageBody,
    @MessageType,
    'Pending',
    'HuaweiE3372',
    GETDATE(),
    0
)";

                    using (var cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@AttendanceId", attendanceId);
                        cmd.Parameters.AddWithValue("@RecipientName", recipientName ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@RecipientNumber", recipientNumber);
                        cmd.Parameters.AddWithValue("@MessageBody", messageBody);
                        cmd.Parameters.AddWithValue("@MessageType", messageType);

                        con.Open();
                        return (int)cmd.ExecuteScalar();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"CreatePendingLog Error: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Mark SMS as successfully sent
        /// </summary>
        public void MarkSent(int smsLogId, string providerResponse)
        {
            try
            {
                using (var con = DBContext.GetConnection())
                {
                    string query = @"
UPDATE SmsLogs
SET
    Status = 'Sent',
    ProviderResponse = @Response,
    SentAt = GETDATE()
WHERE Id = @Id";

                    using (var cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@Id", smsLogId);
                        cmd.Parameters.AddWithValue("@Response", providerResponse ?? (object)DBNull.Value);

                        con.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                // Log but don't rethrow - SMS was sent successfully
                System.Diagnostics.Debug.WriteLine($"MarkSent Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Mark SMS as failed and increment retry count
        /// </summary>
        public void MarkFailed(int smsLogId, string errorMessage)
        {
            try
            {
                using (var con = DBContext.GetConnection())
                {
                    string query = @"
UPDATE SmsLogs
SET
    Status = 'Failed',
    ErrorMessage = @ErrorMessage,
    RetryCount = RetryCount + 1
WHERE Id = @Id";

                    using (var cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@Id", smsLogId);
                        cmd.Parameters.AddWithValue("@ErrorMessage", errorMessage ?? (object)DBNull.Value);

                        con.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                // Log but don't rethrow - we're already handling a failure
                System.Diagnostics.Debug.WriteLine($"MarkFailed Error: {ex.Message}");
            }
        }
    }
}
