using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    // The layout is built in code by AuthCardForm, so the WinForms designer must
    // not open this form: it cannot represent the shell and would re-serialise a
    // stale InitializeComponent over it. DesignerCategory("Code") makes Visual
    // Studio open the code file instead.
    [DesignerCategory("Code")]
    public partial class LoginForm : AuthCardForm
    {
        private readonly FieldBox txtUsername;
        private readonly FieldBox txtPassword;
        private readonly UserRepository users = new UserRepository();

        public LoginForm()
        {
            InitializeComponent();

            Text = "TindaTrack - Sign in";
            Headline.Text = "Welcome back";
            Subhead.Text = "Sign in to get your tindahan in order.";
            Submit.Text = "Sign in";

            txtUsername = new FieldBox(AppIcon.Person, false);
            txtUsername.Caption = "Username";
            txtUsername.Size = new Size(InnerWidth, FieldRowHeight);

            txtPassword = new FieldBox(AppIcon.Lock, true);
            txtPassword.Caption = "Password";
            txtPassword.Size = new Size(InnerWidth, FieldRowHeight);

            txtUsername.TextChanged += OnFieldEdited;
            txtPassword.TextChanged += OnFieldEdited;

            Content.Controls.Add(txtUsername);
            Content.Controls.Add(txtPassword);

            Submit.Click += btnLogin_Click;
            AcceptButton = Submit;

            RefreshAccountLink();
            ApplyLayout();
        }

        protected override int ContentHeight
        {
            get { return (FieldRowHeight * 2) + FieldRowGap; }
        }

        protected override void LayoutContent()
        {
            int width = Content.Width;

            txtUsername.SetBounds(0, 0, width, FieldRowHeight);
            txtPassword.SetBounds(0, FieldRowHeight + FieldRowGap, width, FieldRowHeight);
        }

        private void OnFieldEdited(object sender, EventArgs e)
        {
            ClearMessage();
        }

        /// <summary>
        /// The public Create account link is only useful while the store has no
        /// Admin yet. Once an Admin exists, staff accounts come from
        /// Settings &gt; Users instead.
        /// </summary>
        private void RefreshAccountLink()
        {
            bool hasAdmin;

            try
            {
                hasAdmin = users.HasAdmin();
            }
            catch
            {
                // If the database is unreachable, keep the link so a fresh
                // install can still create its first Admin once it is fixed.
                hasAdmin = false;
            }

            if (hasAdmin)
            {
                SetFooter("New staff accounts are created by an Admin.", string.Empty, null);
            }
            else
            {
                SetFooter("New here?", "Create an account", linkCreateAccount_LinkClicked);
            }
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (username == "" || password == "")
            {
                ShowMessage(MessageKind.Error, "Please enter your username and password.");
                return;
            }

            Submit.Enabled = false;

            try
            {
                User user;

                try
                {
                    user = users.FindByUsername(username);
                }
                catch (Exception ex)
                {
                    ShowMessage(MessageKind.Error, "We couldn't reach the store database. " + ex.Message);
                    return;
                }

                if (user == null)
                {
                    txtUsername.IsInvalid = true;
                    ShowMessage(MessageKind.Error, "We couldn't find an account with that username.");
                    txtUsername.FocusInput();
                    return;
                }

                if (!user.IsActive)
                {
                    txtUsername.IsInvalid = true;
                    ShowMessage(MessageKind.Error, "That account is deactivated. Ask an Admin to reactivate it.");
                    txtUsername.FocusInput();
                    return;
                }

                if (!PasswordHelper.VerifyPassword(password, user.PasswordHash))
                {
                    txtPassword.IsInvalid = true;
                    ShowMessage(MessageKind.Error, "That password doesn't match. Please try again.");
                    txtPassword.FocusInput();
                    return;
                }

                // Upgrade a legacy PBKDF2 hash the first time it is used.
                if (PasswordHelper.IsLegacyHash(user.PasswordHash))
                {
                    try
                    {
                        users.SetPassword(user.UserID, PasswordHelper.HashPassword(password));
                    }
                    catch
                    {
                        // A failed upgrade must not block a valid sign-in.
                    }
                }

                MainForm main = new MainForm(user.Username, user.Role);

                main.SignOut += (s, args) =>
                {
                    txtPassword.Clear();
                    txtPassword.IsInvalid = false;
                    ShowMessage(MessageKind.Success, "You have been signed out.");
                    txtPassword.FocusInput();
                    RefreshAccountLink();
                    Show();
                    Activate();
                    BeginFadeIn();
                };

                main.FormClosed += (s, args) =>
                {
                    if (!main.SignedOut)
                    {
                        Close();
                    }
                };

                main.Show();
                Hide();
            }
            catch (PasswordHashingException)
            {
                ShowMessage(MessageKind.Error, PasswordHelper.UnavailableMessage);
            }
            finally
            {
                if (!IsDisposed)
                {
                    Submit.Enabled = true;
                }
            }
        }

        private void linkCreateAccount_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            bool hasAdmin;

            try
            {
                hasAdmin = users.HasAdmin();
            }
            catch (Exception ex)
            {
                ShowMessage(MessageKind.Error, "We couldn't reach the store database. " + ex.Message);
                return;
            }

            if (hasAdmin)
            {
                RefreshAccountLink();
                ShowMessage(MessageKind.Error, "An Admin already exists. New accounts are created in Settings > Users.");
                return;
            }

            Hide();

            try
            {
                using (RegisterForm register = new RegisterForm())
                {
                    if (register.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    txtUsername.Text = register.CreatedUsername;
                    txtPassword.Clear();
                    txtUsername.IsInvalid = false;
                    txtPassword.IsInvalid = false;

                    ShowMessage(MessageKind.Success, "Your Admin account is ready. Please sign in.");
                    txtPassword.FocusInput();
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    Show();
                    Activate();
                    BeginFadeIn();
                    RefreshAccountLink();
                }
            }
        }
    }
}
