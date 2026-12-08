using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// All user-account reads and writes. Admin-protection rules live here so
    /// every screen (Settings, registration, password reset) follows the same
    /// "never remove the last Admin" rule.
    /// </summary>
    internal sealed class UserRepository
    {
        public List<User> GetAll()
        {
            List<User> users = new List<User>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
SELECT UserID, Username, PasswordHash, Role, IsActive, CreatedAt
FROM dbo.Users
ORDER BY Username";

                using (SqlCommand cmd = new SqlCommand(query, con))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        users.Add(ReadUser(reader));
                    }
                }
            }

            return users;
        }

        public User FindByUsername(string username)
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
SELECT UserID, Username, PasswordHash, Role, IsActive, CreatedAt
FROM dbo.Users
WHERE Username = @Username";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Username", username ?? string.Empty);

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        return reader.Read() ? ReadUser(reader) : null;
                    }
                }
            }
        }

        /// <summary>
        /// Verifies a username/password pair for an over-limit override. Only an
        /// active Admin can approve one; Staff credentials always return null.
        /// </summary>
        public User AuthenticateAdmin(string username, string password)
        {
            User user = FindByUsername((username ?? string.Empty).Trim());

            if (user == null || !user.IsActive || !user.IsAdmin)
            {
                return null;
            }

            return PasswordHelper.VerifyPassword(password ?? string.Empty, user.PasswordHash)
                ? user
                : null;
        }

        public int Count()
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Users", con))
                {
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        /// <summary>True when at least one Admin row exists, active or not.</summary>
        public bool HasAdmin()
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM dbo.Users WHERE Role = @Role", con))
                {
                    cmd.Parameters.AddWithValue("@Role", UserRoles.Admin);
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public int CountOtherActiveAdmins(int excludeUserId)
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
SELECT COUNT(*)
FROM dbo.Users
WHERE Role = @Role
  AND IsActive = 1
  AND UserID <> @UserID";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Role", UserRoles.Admin);
                    cmd.Parameters.AddWithValue("@UserID", excludeUserId);
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        public int Insert(User user, string password)
        {
            if (user == null)
            {
                throw new ArgumentNullException("user");
            }

            string role = UserRoles.Normalize(user.Role);
            string hash = PasswordHelper.HashPassword(password ?? string.Empty);

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
INSERT INTO dbo.Users (Username, PasswordHash, Role, IsActive)
OUTPUT INSERTED.UserID
VALUES (@Username, @PasswordHash, @Role, @IsActive)";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Username", (user.Username ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@PasswordHash", hash);
                    cmd.Parameters.AddWithValue("@Role", role);
                    cmd.Parameters.AddWithValue("@IsActive", user.IsActive);

                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        /// <summary>
        /// Updates username, role and active state. Throws when the change would
        /// demote or deactivate the last remaining active Admin.
        /// </summary>
        public void Update(User user)
        {
            if (user == null)
            {
                throw new ArgumentNullException("user");
            }

            User current = GetById(user.UserID);
            if (current == null)
            {
                throw new InvalidOperationException("That account no longer exists.");
            }

            string role = UserRoles.Normalize(user.Role);

            // Only an active Admin can be the store's last way in, so only an
            // active Admin needs protecting here. An inactive Admin row may be
            // demoted or renamed, which also unblocks public registration.
            if (UserRoles.IsAdmin(current.Role) && current.IsActive &&
                (!UserRoles.IsAdmin(role) || !user.IsActive) &&
                CountOtherActiveAdmins(user.UserID) == 0)
            {
                throw new InvalidOperationException(
                    "TindaTrack needs at least one active Admin. Add or promote another Admin first.");
            }

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
UPDATE dbo.Users
SET Username = @Username,
    Role = @Role,
    IsActive = @IsActive
WHERE UserID = @UserID";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@Username", (user.Username ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@Role", role);
                    cmd.Parameters.AddWithValue("@IsActive", user.IsActive);
                    cmd.Parameters.AddWithValue("@UserID", user.UserID);

                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void SetPassword(int userId, string passwordHash)
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "UPDATE dbo.Users SET PasswordHash = @PasswordHash WHERE UserID = @UserID", con))
                {
                    cmd.Parameters.AddWithValue("@PasswordHash", passwordHash ?? string.Empty);
                    cmd.Parameters.AddWithValue("@UserID", userId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void ResetPassword(int userId, string password)
        {
            SetPassword(userId, PasswordHelper.HashPassword(password ?? string.Empty));
        }

        public void SetActive(int userId, bool active)
        {
            User current = GetById(userId);
            if (current == null)
            {
                throw new InvalidOperationException("That account no longer exists.");
            }

            if (UserRoles.IsAdmin(current.Role) && !active &&
                CountOtherActiveAdmins(userId) == 0)
            {
                throw new InvalidOperationException(
                    "TindaTrack needs at least one active Admin. Promote another Admin before deactivating this one.");
            }

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "UPDATE dbo.Users SET IsActive = @IsActive WHERE UserID = @UserID", con))
                {
                    cmd.Parameters.AddWithValue("@IsActive", active);
                    cmd.Parameters.AddWithValue("@UserID", userId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void Delete(int userId)
        {
            User current = GetById(userId);
            if (current == null)
            {
                return;
            }

            if (UserRoles.IsAdmin(current.Role) && current.IsActive &&
                CountOtherActiveAdmins(userId) == 0)
            {
                throw new InvalidOperationException(
                    "TindaTrack needs at least one active Admin. Promote another Admin before deleting this one.");
            }

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "DELETE FROM dbo.Users WHERE UserID = @UserID", con))
                {
                    cmd.Parameters.AddWithValue("@UserID", userId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private User GetById(int userId)
        {
            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string query = @"
SELECT UserID, Username, PasswordHash, Role, IsActive, CreatedAt
FROM dbo.Users
WHERE UserID = @UserID";

                using (SqlCommand cmd = new SqlCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@UserID", userId);

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        return reader.Read() ? ReadUser(reader) : null;
                    }
                }
            }
        }

        private static User ReadUser(SqlDataReader reader)
        {
            User user = new User();
            user.UserID = Convert.ToInt32(reader["UserID"]);
            user.Username = Convert.ToString(reader["Username"]);
            user.PasswordHash = Convert.ToString(reader["PasswordHash"]);
            user.Role = UserRoles.Normalize(Convert.ToString(reader["Role"]));
            user.IsActive = Convert.ToBoolean(reader["IsActive"]);
            user.CreatedAt = Convert.ToDateTime(reader["CreatedAt"]);

            return user;
        }
    }
}
