using System;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Add/edit customer dialog. Names are unique, phone numbers are optional
    /// but must look like a Philippine mobile/landline number, and balances are
    /// never edited here because they are derived from the credit ledger.
    /// </summary>
    internal sealed class CustomerDialogForm : Form
    {
        private const int DialogWidth = 640;
        private const int DialogHeight = 544;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);
        private const int HalfWidth = (InnerWidth - 16) / 2;

        private readonly Customer editing;
        private readonly bool isAdmin;
        private readonly CustomerRepository repository = new CustomerRepository();

        private FieldBox nameField;
        private FieldBox phoneField;
        private FieldBox addressField;
        private FieldBox creditLimitField;
        private Label creditLimitHint;
        private TextAreaField notesField;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public CustomerDialogForm(bool isAdmin) : this(null, isAdmin)
        {
        }

        public CustomerDialogForm(Customer customer, bool isAdmin)
        {
            editing = customer;
            this.isAdmin = isAdmin;

            BuildUi();
            LoadData();
        }

        /// <summary>Success text the customer list shows after this dialog closes.</summary>
        public string SavedMessage { get; private set; }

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
            Text = editing == null ? "Add customer" : "Edit customer";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = editing == null ? "Add a customer" : "Edit customer";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Names must be unique so utang is always credited to the right suki.";

            nameField = CreateField("Customer name");
            nameField.Input.MaxLength = 100;

            phoneField = CreateField("Phone number (optional)");
            phoneField.Input.MaxLength = 20;
            phoneField.Input.KeyPress += PhoneKeyPress;

            addressField = CreateField("Address (optional)");
            addressField.Input.MaxLength = 200;

            creditLimitField = new FieldBox(AppIcon.Wallet, false);
            creditLimitField.Compact = true;
            creditLimitField.Caption = "Credit limit (\u20B1)";
            creditLimitField.Input.MaxLength = 14;
            creditLimitField.Input.TextAlign = HorizontalAlignment.Right;
            creditLimitField.Input.KeyPress += InputParsing.AllowDecimal;
            creditLimitField.Input.ReadOnly = !isAdmin;
            creditLimitField.Input.TabStop = isAdmin;

            creditLimitHint = new Label();
            creditLimitHint.AutoSize = false;
            creditLimitHint.BackColor = Color.Transparent;
            creditLimitHint.Font = Theme.CaptionFont;
            creditLimitHint.ForeColor = Theme.InkMuted;
            creditLimitHint.TextAlign = ContentAlignment.TopLeft;
            creditLimitHint.UseMnemonic = false;
            creditLimitHint.Text = isAdmin
                ? "Required. Available credit is this limit minus what the customer owes. Set 0 to stop new utang."
                : "Only an Admin can change the credit limit.";

            notesField = new TextAreaField();
            notesField.Caption = "Notes (optional)";
            notesField.Input.MaxLength = 500;

            feedback = new MessageStrip();
            feedback.Clear();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = editing == null ? "Add customer" : "Save changes";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveCustomer();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            nameField.SetBounds(Pad, 86, InnerWidth, nameField.CurrentTotalHeight);
            phoneField.SetBounds(Pad, 156, HalfWidth, phoneField.CurrentTotalHeight);
            addressField.SetBounds(
                Pad + HalfWidth + 16, 156, HalfWidth, addressField.CurrentTotalHeight);
            creditLimitField.SetBounds(
                Pad, 226, HalfWidth, creditLimitField.CurrentTotalHeight);
            creditLimitHint.SetBounds(
                Pad + HalfWidth + 16,
                248,
                HalfWidth,
                44);
            notesField.SetBounds(Pad, 296, InnerWidth, notesField.CurrentTotalHeight);

            feedback.SetBounds(Pad, 406, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 120, 466, 120, 50);
            saveButton.SetBounds(
                DialogWidth - Pad - 120 - 12 - 168, 466, 168, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(nameField);
            Controls.Add(phoneField);
            Controls.Add(addressField);
            Controls.Add(creditLimitField);
            Controls.Add(creditLimitHint);
            Controls.Add(notesField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => nameField.FocusInput();
        }

        private static FieldBox CreateField(string caption)
        {
            FieldBox field = new FieldBox(AppIcon.None, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private static void PhoneKeyPress(object sender, KeyPressEventArgs e)
        {
            TextBox box = sender as TextBox;

            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            if (e.KeyChar == '+' && box != null && box.SelectionStart == 0 &&
                box.Text.IndexOf('+') < 0)
            {
                return;
            }

            e.Handled = true;
        }

        private void LoadData()
        {
            decimal limit = editing == null
                ? Customer.DefaultCreditLimit
                : editing.CreditLimit;

            creditLimitField.Text = limit.ToString("N2", CultureInfo.CurrentCulture);

            if (editing == null)
            {
                return;
            }

            nameField.Text = editing.Name;
            phoneField.Text = string.IsNullOrWhiteSpace(editing.Phone)
                ? string.Empty
                : PhoneHelper.Format(editing.Phone);
            addressField.Text = editing.Address;
            notesField.Text = editing.Notes;
        }

        private void SaveCustomer()
        {
            feedback.Clear();

            string name = nameField.Text.Trim();

            if (name.Length == 0)
            {
                ShowError("Enter the customer's name.", nameField);
                return;
            }

            string phone = string.Empty;

            if (!string.IsNullOrWhiteSpace(phoneField.Text))
            {
                if (!PhoneHelper.TryNormalize(phoneField.Text, out phone))
                {
                    ShowError(
                        "Enter a valid PH phone number, like 0917 123 4567.",
                        phoneField);
                    return;
                }
            }

            decimal creditLimit = editing == null
                ? Customer.DefaultCreditLimit
                : editing.CreditLimit;

            if (isAdmin)
            {
                string limitText = creditLimitField.Text.Trim();

                if (limitText.Length == 0)
                {
                    ShowError("Enter a credit limit of 0 or more.", creditLimitField);
                    return;
                }

                if (!InputParsing.TryMoney(limitText, out creditLimit) || creditLimit < 0m)
                {
                    ShowError("Enter a credit limit of 0 or more.", creditLimitField);
                    return;
                }
            }

            int excludeId = editing == null ? 0 : editing.CustomerID;

            try
            {
                if (repository.NameExists(name, excludeId))
                {
                    ShowError("A customer with that name already exists.", nameField);
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowError("Could not check the customer name. " + ex.Message, nameField);
                return;
            }

            Customer customer = editing ?? new Customer();
            customer.Name = name;
            customer.Phone = phone;
            customer.Address = addressField.Text.Trim();
            customer.Notes = notesField.Text.Trim();
            customer.CreditLimit = creditLimit;
            customer.IsActive = editing == null || editing.IsActive;

            try
            {
                if (editing == null)
                {
                    customer.CustomerID = repository.Insert(customer);
                    SavedMessage = name + " added. You can now record utang for them.";
                }
                else
                {
                    repository.Update(customer);
                    SavedMessage = name + " updated.";
                }
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2627 || ex.Number == 2601)
                {
                    ShowError("A customer with that name already exists.", nameField);
                }
                else
                {
                    ShowError("Could not save the customer. " + ex.Message, null);
                }

                return;
            }
            catch (Exception ex)
            {
                ShowError("Could not save the customer. " + ex.Message, null);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowError(string text, FieldBox field)
        {
            feedback.SetMessage(MessageKind.Error, text);

            if (field != null)
            {
                field.IsInvalid = true;
                field.FocusInput();
            }
        }
    }
}
