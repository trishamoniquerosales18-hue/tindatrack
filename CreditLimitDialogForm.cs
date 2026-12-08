using System;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    internal enum CreditLimitChoice
    {
        Cancel,
        RecordPayment,
        Override
    }

    /// <summary>
    /// Shown by POS when an utang sale would cross the customer's credit limit.
    /// The cashier can record a payment first or ask an Admin to approve the
    /// over-limit sale with their username and password.
    /// </summary>
    internal sealed class CreditLimitDialogForm : Form
    {
        private const int DialogWidth = 560;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly Customer customer;
        private readonly decimal saleTotal;
        private readonly string signedInUser;
        private readonly bool signedInIsAdmin;

        public CreditLimitDialogForm(
            Customer customer,
            decimal saleTotal,
            string signedInUser,
            bool signedInIsAdmin)
        {
            this.customer = customer;
            this.saleTotal = saleTotal;
            this.signedInUser = signedInUser;
            this.signedInIsAdmin = signedInIsAdmin;

            Choice = CreditLimitChoice.Cancel;

            BuildUi();
        }

        public CreditLimitChoice Choice { get; private set; }

        public string ApprovedBy { get; private set; }

        private void BuildUi()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Credit limit reached";
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Credit limit reached";

            Label message = new Label();
            message.AutoSize = false;
            message.BackColor = Color.Transparent;
            message.Font = Theme.SubtitleFont;
            message.ForeColor = Theme.Ink;
            message.TextAlign = ContentAlignment.TopLeft;
            message.UseMnemonic = false;
            message.Text = CreditLimitMessage.For(customer, saleTotal);

            Size measured = TextRenderer.MeasureText(
                message.Text,
                message.Font,
                new Size(InnerWidth, int.MaxValue),
                TextFormatFlags.WordBreak);

            int messageHeight = Math.Max(48, measured.Height);
            int buttonY = 20 + 32 + 16 + messageHeight + 20;

            RoundedButton paymentButton = new RoundedButton();
            paymentButton.Variant = ButtonVariant.Primary;
            paymentButton.Text = "Record payment now";
            paymentButton.Icon = AppIcon.Wallet;
            paymentButton.IconSize = 16;
            paymentButton.CornerRadius = Theme.RadiusButton;
            paymentButton.Click += (s, e) =>
            {
                Choice = CreditLimitChoice.RecordPayment;
                DialogResult = DialogResult.OK;
                Close();
            };

            RoundedButton overrideButton = new RoundedButton();
            overrideButton.Variant = ButtonVariant.Secondary;
            overrideButton.Text = "Admin override";
            overrideButton.Icon = AppIcon.Lock;
            overrideButton.IconSize = 15;
            overrideButton.CornerRadius = Theme.RadiusButton;
            overrideButton.Click += (s, e) => ApproveOverride();

            RoundedButton cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.Click += (s, e) =>
            {
                Choice = CreditLimitChoice.Cancel;
                DialogResult = DialogResult.Cancel;
                Close();
            };

            ClientSize = new Size(DialogWidth, buttonY + 46 + Pad);

            title.SetBounds(Pad, 20, InnerWidth, 32);
            message.SetBounds(Pad, 68, InnerWidth, messageHeight);

            paymentButton.SetBounds(Pad, buttonY, 190, 46);
            overrideButton.SetBounds(Pad + 200, buttonY, 160, 46);
            cancelButton.SetBounds(Pad + 370, buttonY, InnerWidth - 370, 46);

            Controls.Add(title);
            Controls.Add(message);
            Controls.Add(paymentButton);
            Controls.Add(overrideButton);
            Controls.Add(cancelButton);

            AcceptButton = paymentButton;
            CancelButton = cancelButton;
        }

        private void ApproveOverride()
        {
            using (AdminOverrideDialogForm dialog = new AdminOverrideDialogForm(
                signedInIsAdmin ? signedInUser : null))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ApprovedBy = dialog.ApprovedBy;
                Choice = CreditLimitChoice.Override;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }

    /// <summary>
    /// Second step of an over-limit sale: verifies that an active Admin
    /// approved it. The ledger stores the approving username.
    /// </summary>
    internal sealed class AdminOverrideDialogForm : Form
    {
        private const int DialogWidth = 480;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly UserRepository users = new UserRepository();

        private FieldBox usernameField;
        private FieldBox passwordField;
        private MessageStrip feedback;
        private RoundedButton approveButton;
        private RoundedButton cancelButton;

        public AdminOverrideDialogForm(string suggestedUsername)
        {
            SuggestedUsername = suggestedUsername;
            BuildUi();
        }

        public string SuggestedUsername { get; private set; }

        public string ApprovedBy { get; private set; }

        private void BuildUi()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Admin override";
            ClientSize = new Size(DialogWidth, 372);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Admin override";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.UseMnemonic = false;
            subtitle.Text = "An active Admin must approve this over-limit utang.";

            usernameField = new FieldBox(AppIcon.Person, false);
            usernameField.Compact = true;
            usernameField.Caption = "Admin username";
            usernameField.Input.MaxLength = 50;

            passwordField = new FieldBox(AppIcon.Lock, true);
            passwordField.Compact = true;
            passwordField.Caption = "Admin password";
            passwordField.Input.MaxLength = 100;

            feedback = new MessageStrip();
            feedback.Clear();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            approveButton = new RoundedButton();
            approveButton.Variant = ButtonVariant.Primary;
            approveButton.Text = "Approve override";
            approveButton.Icon = AppIcon.Check;
            approveButton.IconSize = 16;
            approveButton.CornerRadius = Theme.RadiusButton;
            approveButton.Click += (s, e) => Approve();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad, 56, InnerWidth, 24);
            usernameField.SetBounds(
                Pad, 92, InnerWidth, usernameField.CurrentTotalHeight);
            passwordField.SetBounds(
                Pad, 162, InnerWidth, passwordField.CurrentTotalHeight);
            feedback.SetBounds(Pad, 238, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 110, 302, 110, 46);
            approveButton.SetBounds(
                DialogWidth - Pad - 110 - 12 - 178, 302, 178, 46);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(usernameField);
            Controls.Add(passwordField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(approveButton);

            AcceptButton = approveButton;
            CancelButton = cancelButton;

            Shown += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(SuggestedUsername))
                {
                    usernameField.FocusInput();
                }
                else
                {
                    usernameField.Text = SuggestedUsername;
                    passwordField.FocusInput();
                }
            };
        }

        private void Approve()
        {
            feedback.Clear();
            usernameField.IsInvalid = false;
            passwordField.IsInvalid = false;

            string username = usernameField.Text.Trim();
            string password = passwordField.Text;

            if (username.Length == 0)
            {
                usernameField.IsInvalid = true;
                feedback.SetMessage(MessageKind.Error, "Enter the Admin's username.");
                usernameField.FocusInput();
                return;
            }

            if (password.Length == 0)
            {
                passwordField.IsInvalid = true;
                feedback.SetMessage(MessageKind.Error, "Enter the Admin's password.");
                passwordField.FocusInput();
                return;
            }

            try
            {
                User admin = users.AuthenticateAdmin(username, password);

                if (admin == null)
                {
                    passwordField.IsInvalid = true;
                    feedback.SetMessage(
                        MessageKind.Error,
                        "That username and password don't match an active Admin.");
                    passwordField.FocusInput();
                    return;
                }

                ApprovedBy = admin.Username;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (PasswordHashingException ex)
            {
                feedback.SetMessage(MessageKind.Error, ex.Message);
            }
            catch (Exception ex)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Could not verify the Admin. " + ex.Message);
            }
        }
    }
}
