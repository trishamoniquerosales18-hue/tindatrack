using System;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace TindaTrack
{
    public partial class AdminSetupForm : Form
    {
        public AdminSetupForm()
        {
            InitializeComponent();
        }

        private void btnCreateAdmin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (username == "" || password == "")
            {
                ThemedDialog.Warning(
                    this,
                    "Missing Information",
                    "Please enter both username and password.");
                return;
            }

            if (username.Length < 3)
            {
                ThemedDialog.Warning(
                    this,
                    "Invalid Username",
                    "Usernames need at least 3 characters.");
                return;
            }

            if (password.Length < 8)
            {
                ThemedDialog.Warning(
                    this,
                    "Weak Password",
                    "Password must be at least 8 characters long.");
                return;
            }

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                try
                {
                    con.Open();

                    string checkAdmin =
                        "SELECT COUNT(*) FROM dbo.Users WHERE Role = 'Admin'";

                    using (SqlCommand checkCmd = new SqlCommand(checkAdmin, con))
                    {
                        int adminCount = (int)checkCmd.ExecuteScalar();

                        if (adminCount > 0)
                        {
                            ThemedDialog.Info(
                                this,
                                "Admin Already Registered",
                                "An Admin account already exists.");
                            return;
                        }
                    }

                    string passwordHash = PasswordHelper.HashPassword(password);

                    string query = @"INSERT INTO dbo.Users
                (Username, PasswordHash, Role, IsActive)
                VALUES (@Username, @PasswordHash, @Role, @IsActive)";

                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@Username", username);
                        cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
                        cmd.Parameters.AddWithValue("@Role", "Admin");
                        cmd.Parameters.AddWithValue("@IsActive", true);

                        cmd.ExecuteNonQuery();
                    }

                    ThemedDialog.Success(
                        this,
                        "Success",
                        "Admin account created successfully!");

                    this.Close();
                }
                catch (SqlException ex)
                {
                    if (ex.Number == 2627 || ex.Number == 2601)
                    {
                        ThemedDialog.Warning(
                            this,
                            "Duplicate Username",
                            "That username is already taken.");
                    }
                    else
                    {
                        ThemedDialog.Error(
                            this,
                            "Database error",
                            "Database error: " + ex.Message);
                    }
                }
                catch (Exception ex)
                {
                    ThemedDialog.Error(this, "Error", "Error: " + ex.Message);
                }
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
