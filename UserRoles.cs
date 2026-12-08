using System;

namespace TindaTrack
{
    /// <summary>
    /// The only roles TindaTrack understands. The database CHECK constraint
    /// CK_Users_Role is kept in sync with these two values (see SQLQuery5.sql).
    /// </summary>
    public static class UserRoles
    {
        public const string Admin = "Admin";
        public const string Staff = "Staff";

        public static readonly string[] All = { Admin, Staff };

        public static bool IsValid(string role)
        {
            return string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, Staff, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAdmin(string role)
        {
            return string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Maps legacy or unexpected values to Staff so an old row can never
        /// break the role CHECK constraint again.
        /// </summary>
        public static string Normalize(string role)
        {
            return IsAdmin(role) ? Admin : Staff;
        }
    }
}
