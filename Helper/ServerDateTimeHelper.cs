using amsWF.Data;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace amsWF.Helper
{
    internal class ServerDateTimeHelper : DBContext
    {
        public static DateTime GetServerDateTime()
        {
            try
            {

                // Use your DBContext to get a connection
                using (SqlConnection con = GetConnection())
                {
                    con.Open();

                    using (SqlCommand cmd = new SqlCommand("SELECT GETDATE()", con))
                    {
                        return (DateTime)cmd.ExecuteScalar();
                    }
                }

            }
            catch (Exception ex)
            {
                // Optional: Log the exception
                // For now, fallback to local PC time
                return DateTime.Now;
            }
        }
    }
}
