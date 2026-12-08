using System;
using System.Globalization;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Records one payment against a customer's utang. The amount is checked
    /// against the live ledger balance inside the repository transaction, so a
    /// payment can never take a customer below zero.
    /// </summary>
    internal sealed class PaymentDialogForm : Form
    {
        private const int DialogWidth = 560;
        private const int DialogHeight = 520;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);
        private const int HalfWidth = (InnerWidth - 16) / 2;

        private readonly Customer customer;
        private readonly CustomerRepository repository = new CustomerRepository();
        private readonly string performedBy;

        private FieldBox amountField;
        private DateField dateField;
        private SelectField methodField;
        private TextAreaField noteField;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public PaymentDialogForm(Customer customer, string performedBy)
        {
            this.customer = customer;
            this.performedBy = performedBy;

            BuildUi();
        }

        /// <summary>Set after the payment commits so the caller can show a receipt.</summary>
        public PaymentReceipt Receipt { get; private set; }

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
            Text = "Record payment";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Record a payment";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.UseMnemonic = false;
            subtitle.Text = customer.Name + "  \u00B7  Balance " + Money.Format(customer.Outstanding);

            amountField = new FieldBox(AppIcon.Wallet, false);
            amountField.Compact = true;
            amountField.Caption = "Payment amount (\u20B1)";
            amountField.Input.MaxLength = 20;
            amountField.Input.KeyPress += AmountKeyPress;

            dateField = new DateField();
            dateField.Caption = "Payment date";
            dateField.Value = DateTime.Today;
            dateField.MaxDate = DateTime.Today;

            methodField = new SelectField();
            methodField.Caption = "Payment method";
            methodField.Placeholder = "Select...";
            methodField.SetItems(new[] { "Cash" });
            methodField.SelectedIndex = 0;

            noteField = new TextAreaField();
            noteField.Caption = "Note (optional)";
            noteField.Input.MaxLength = 500;

            feedback = new MessageStrip();
            feedback.Clear();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Save payment";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SavePayment();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            amountField.SetBounds(Pad, 86, InnerWidth, amountField.CurrentTotalHeight);
            dateField.SetBounds(Pad, 156, HalfWidth, DateField.TotalHeight);
            methodField.SetBounds(
                Pad + HalfWidth + 16, 156, HalfWidth, SelectField.TotalHeight);
            noteField.SetBounds(Pad, 226, InnerWidth, noteField.CurrentTotalHeight);

            feedback.SetBounds(Pad, 338, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 120, 430, 120, 50);
            saveButton.SetBounds(
                DialogWidth - Pad - 120 - 12 - 168, 430, 168, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(amountField);
            Controls.Add(dateField);
            Controls.Add(methodField);
            Controls.Add(noteField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => amountField.FocusInput();
        }

        private static void AmountKeyPress(object sender, KeyPressEventArgs e)
        {
            TextBox box = sender as TextBox;

            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            if ((e.KeyChar == '.' || e.KeyChar == ',') &&
                box != null && box.Text.IndexOf('.') < 0 && box.Text.IndexOf(',') < 0)
            {
                return;
            }

            e.Handled = true;
        }

        private void SavePayment()
        {
            feedback.Clear();
            amountField.IsInvalid = false;

            decimal amount;

            if (!TryParseMoney(amountField.Text, out amount) || amount <= 0m)
            {
                ShowError("Enter a payment amount greater than zero.", amountField);
                return;
            }

            if (amount > customer.Outstanding)
            {
                ShowError(
                    "Payment cannot be more than the balance of " +
                    Money.Format(customer.Outstanding) + ".",
                    amountField);
                return;
            }

            try
            {
                Receipt = repository.RecordPayment(
                    customer.CustomerID,
                    amount,
                    dateField.Value.Date,
                    noteField.Text.Trim(),
                    performedBy);
            }
            catch (InvalidOperationException ex)
            {
                ShowError(ex.Message, amountField);
                return;
            }
            catch (Exception ex)
            {
                ShowError("Could not save the payment. " + ex.Message, null);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private static bool TryParseMoney(string text, out decimal value)
        {
            string cleaned = (text ?? string.Empty)
                .Replace("\u20B1", string.Empty)
                .Replace(",", string.Empty)
                .Trim();

            return decimal.TryParse(
                cleaned,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out value);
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
