using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace amsWF.Data
{
    internal class DBContext
    {
        public static SqlConnection GetConnection()
        {
            return new SqlConnection(
                Program.Configuration.GetConnectionString("DefaultConnection")
            );
        }
    }
}
