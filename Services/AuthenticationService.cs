using System;
using System.Data.SqlClient;
using System.Security.Cryptography;
using amsWF.Data;
using amsWF.Models;

namespace amsWF.Services
{
    public class AuthenticationService
    {
        // Constants matching your web application's PasswordHasher
        private const int SaltSize = 16; // 128 bits
        private const int KeySize = 32;  // 256 bits
        private const int Iterations = 10000;

        /// <summary>
        /// Authenticate user with username and password
        /// Uses PBKDF2 (RFC 2898) password hashing - compatible with web application
        /// </summary>
        /// <param name="username">Username</param>
        /// <param name="password">Plain text password</param>
        /// <returns>User object if authentication is successful, null otherwise</returns>
        public User Authenticate(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return null;

            using (var con = DBContext.GetConnection())
            {
                string query = @"
                    SELECT Id, Username, Password, FullName, Role, IsActive, CreatedAt, LastLoginAt
                    FROM Users
                    WHERE Username = @Username AND IsActive = 1
                ";

                using (var cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Username", username);
                    
                    con.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string storedPassword = reader.GetString(2);
                            
                            // Verify password using PBKDF2 (RFC 2898) - same as web application
                            bool passwordMatch = VerifyPassword(password, storedPassword);

                            if (passwordMatch)
                            {
                                var user = new User
                                {
                                    Id = reader.GetInt32(0),
                                    Username = reader.GetString(1),
                                    Password = storedPassword,
                                    FullName = reader.IsDBNull(3) ? username : reader.GetString(3),
                                    Role = reader.IsDBNull(4) ? "User" : reader.GetString(4),
                                    IsActive = reader.GetBoolean(5),
                                    CreatedAt = reader.GetDateTime(6),
                                    LastLoginAt = reader.IsDBNull(7) ? (DateTime?)null : reader.GetDateTime(7)
                                };

                                return user;
                            }
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Update the last login time for a user
        /// </summary>
        public void UpdateLastLogin(int userId)
        {
            using (var con = DBContext.GetConnection())
            {
                string query = @"
                    UPDATE Users
                    SET LastLoginAt = GETDATE()
                    WHERE Id = @UserId
                ";

                using (var cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Verify password using PBKDF2 (RFC 2898) - compatible with your web application
        /// Format: Base64(salt + hash) - salt is first 16 bytes, hash is remaining 32 bytes
        /// </summary>
        private bool VerifyPassword(string password, string hashedPassword)
        {
            if (string.IsNullOrEmpty(password))
                return false;

            if (string.IsNullOrEmpty(hashedPassword))
                return false;

            try
            {
                // Extract the bytes from Base64
                byte[] hashBytes = Convert.FromBase64String(hashedPassword);

                // Extract salt (first 16 bytes)
                byte[] salt = new byte[SaltSize];
                Array.Copy(hashBytes, 0, salt, 0, SaltSize);

                // Compute hash of provided password with the same salt and iterations
                using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations))
                {
                    byte[] hash = pbkdf2.GetBytes(KeySize);

                    // Compare the computed hash with stored hash (bytes after salt)
                    for (int i = 0; i < KeySize; i++)
                    {
                        if (hashBytes[i + SaltSize] != hash[i])
                            return false;
                    }

                    return true;
                }
            }
            catch
            {
                // If any error occurs during verification, deny access
                return false;
            }
        }
    }
}
