using System;
using System.ComponentModel;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    // Same reasoning as LoginForm: the shell is code-built, so keep the WinForms
    // designer from re-serialising a stale InitializeComponent over it.
    [DesignerCategory("Code")]
    public partial class RegisterForm : AuthCardForm
    {
        private readonly FieldBox txtUsername;
        private readonly FieldBox txtPassword;
        private readonly FieldBox txtConfirm;
        private readonly UserRepository users = new UserRepository();

        public RegisterForm()
        {
            InitializeComponent();

            Text = "TindaTrack - Create account";
            Headline.Text = "Create your account";
            Subhead.Text = "One minute to set up, then you can start tracking.";
            Submit.Text = "Create account";

            txtUsername = new FieldBox(AppIcon.Person, false);
            txtUsername.Caption = "Username";
            txtUsername.Size = new Size(InnerWidth, FieldRowHeight);

            txtPassword = new FieldBox(AppIcon.Lock, true);
            txtPassword.Caption = "Password (at least 8 characters)";
            txtPassword.Size = new Size(InnerWidth, FieldRowHeight);

            txtConfirm = new FieldBox(AppIcon.Lock, true);
            txtConfirm.Caption = "Confirm password";
            txtConfirm.Size = new Size(InnerWidth, FieldRowHeight);

            txtUsername.TextChanged += OnFieldEdited;
            txtPassword.TextChanged += OnFieldEdited;
            txtConfirm.TextChanged += OnFieldEdited;

            Content.Controls.Add(txtUsername);
            Content.Controls.Add(txtPassword);
            Content.Controls.Add(txtConfirm);

            Submit.Click += btnCreateAccount_Click;
            AcceptButton = Submit;

            SetFooter("Already have an account?", "Sign in", linkSignIn_LinkClicked);

            ApplyLayout();
            CheckRegistrationOpen();
        }

        /// <summary>Username of the account that was just created, for the login form to prefill.</summary>
        public string CreatedUsername { get; private set; }

        protected override int ContentHeight
        {
            get { return (FieldRowHeight * 3) + (FieldRowGap * 2); }
        }

        protected override void LayoutContent()
        {
            int width = Content.Width;

            txtUsername.SetBounds(0, 0, width, FieldRowHeight);
            txtPassword.SetBounds(0, FieldRowHeight + FieldRowGap, width, FieldRowHeight);
            txtConfirm.SetBounds(0, (FieldRowHeight + FieldRowGap) * 2, width, FieldRowHeight);
        }

        private void OnFieldEdited(object sender, EventArgs e)
        {
            ClearMessage();
        }

        private bool HasAdmin()
        {
            return users.HasAdmin();
        }

        private void CheckRegistrationOpen()
        {
            try
            {
                if (HasAdmin())
                {
                    Submit.Enabled = false;
                    ShowMessage(
                        MessageKind.Error,
                        "An Admin already exists. New accounts are created in Settings > Users.");
                    return;
                }
            }
            catch
            {
                // The save path reports database errors with a clearer message.
                return;
            }

            Subhead.Text = "This first account becomes the store Admin.";
        }

        private void Fail(FieldBox field, string message)
        {
            field.IsInvalid = true;
            ShowMessage(MessageKind.Error, message);
            field.FocusInput();
        }

        private void btnCreateAccount_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;
            string confirm = txtConfirm.Text;

            if (username == "")
            {
                Fail(txtUsername, "Please choose a username.");
                return;
            }

            if (username.Length < 3)
            {
                Fail(txtUsername, "Usernames need at least 3 characters.");
                return;
            }

            if (password == "")
            {
                Fail(txtPassword, "Please choose a password.");
                return;
            }

            if (password.Length < 8)
            {
                Fail(txtPassword, "Passwords need at least 8 characters to keep your store safe.");
                return;
            }

            if (password != confirm)
            {
                Fail(txtConfirm, "Those passwords don't match yet. Please retype them.");
                return;
            }

            Submit.Enabled = false;

            try
            {
                bool hasAdmin;

                try
                {
                    hasAdmin = HasAdmin();
                }
                catch (Exception ex)
                {
                    ShowMessage(MessageKind.Error, "We couldn't reach the store database. " + ex.Message);
                    return;
                }

                if (hasAdmin)
                {
                    Submit.Enabled = false;
                    ShowMessage(
                        MessageKind.Error,
                        "An Admin already exists. New accounts are created in Settings > Users.");
                    return;
                }

                // The first account owns the store, so it becomes Admin. If a
                // legacy database has Staff rows but no Admin, the next public
                // account becomes the Admin so the store can be managed again.
                User user = new User();
                user.Username = username;
                user.Role = UserRoles.Admin;
                user.IsActive = true;

                try
                {
                    users.Insert(user, password);
                }
                catch (SqlException ex)
                {
                    if (ex.Number == 2627 || ex.Number == 2601)
                    {
                        Fail(txtUsername, "That username is already taken. Try another one.");
                    }
                    else
                    {
                        ShowMessage(MessageKind.Error, "We couldn't save your account. " + ex.Message);
                    }

                    return;
                }
                catch (Exception ex)
                {
                    ShowMessage(MessageKind.Error, "We couldn't save your account. " + ex.Message);
                    return;
                }

                CreatedUsername = username;
                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                if (!IsDisposed)
                {
                    Submit.Enabled = true;
                }
            }
        }

        private void linkSignIn_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            CloseWithFade();
        }
    }
}
