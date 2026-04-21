using amsWF.Models;

namespace amsWF.Services
{
    /// <summary>
    /// Stores the currently logged-in user information
    /// Accessible throughout the application
    /// </summary>
    public static class CurrentUser
    {
        /// <summary>
        /// Currently logged-in user
        /// </summary>
        public static User User { get; set; }

        /// <summary>
        /// Check if user is logged in
        /// </summary>
        public static bool IsLoggedIn => User != null;

        /// <summary>
        /// Check if current user is admin
        /// </summary>
        public static bool IsAdmin => User != null && User.Role == "Admin";

        /// <summary>
        /// Get current user's display name
        /// </summary>
        public static string DisplayName => User?.FullName ?? "Guest";

        /// <summary>
        /// Clear current user (logout)
        /// </summary>
        public static void Logout()
        {
            User = null;
        }
    }
}
