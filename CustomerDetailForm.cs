using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Customer detail: contact information, current utang balance and the full
    /// credit ledger. Payments, edits and deactivation all refresh from the
    /// database so the running balance always reflects committed rows.
    /// </summary>
    internal sealed class CustomerDetailForm : Form
    {
        private const int DialogWidth = 860;
        private const int DialogHeight = 720;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly CustomerRepository repository = new CustomerRepository();
        private readonly string performedBy;
        private readonly bool isAdmin;
        private readonly List<CreditLedgerEntry> ledger = new List<CreditLedgerEntry>();

        private Customer customer;

        private Label lblTitle;
        private Label lblStatus;
        private Label lblAddress;
        private Label lblNotes;
        private Label lblLimitValue;
        private Label lblBalanceValue;
        private Label lblAvailableValue;
        private CreditProgressBar creditBar;
        private Label lblActivity;
        private DataGridView grid;
        private Label lblNoLedger;
        private MessageStrip feedback;
        private RoundedButton btnRecordPayment;
        private RoundedButton btnEdit;
        private RoundedButton btnToggleActive;
        private RoundedButton btnDelete;

        public CustomerDetailForm(Customer customer, string performedBy, bool isAdmin)
        {
            this.customer = customer;
            this.performedBy = performedBy;
            this.isAdmin = isAdmin;

            BuildUi();
            LoadData();
        }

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
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = Theme.GreetingFont;
            lblTitle.ForeColor = Theme.Ink;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.BackColor = Color.Transparent;
            lblStatus.Font = Theme.SubtitleFont;
            lblStatus.ForeColor = Theme.InkMuted;
            lblStatus.TextAlign = ContentAlignment.TopLeft;
            lblStatus.UseMnemonic = false;

            lblAddress = new Label();
            lblAddress.AutoSize = false;
            lblAddress.BackColor = Color.Transparent;
            lblAddress.Font = Theme.CaptionFont;
            lblAddress.ForeColor = Theme.InkMuted;
            lblAddress.TextAlign = ContentAlignment.TopLeft;
            lblAddress.UseMnemonic = false;

            lblNotes = new Label();
            lblNotes.AutoSize = false;
            lblNotes.BackColor = Color.Transparent;
            lblNotes.Font = Theme.CaptionFont;
            lblNotes.ForeColor = Theme.InkMuted;
            lblNotes.TextAlign = ContentAlignment.TopLeft;
            lblNotes.UseMnemonic = false;

            int cardWidth = (InnerWidth - 24) / 3;

            CardSurface limitCard = CreateSummaryCard(
                Pad, 148, cardWidth, "Credit limit", out lblLimitValue);
            CardSurface balanceCard = CreateSummaryCard(
                Pad + cardWidth + 12,
                148,
                cardWidth,
                "Current balance",
                out lblBalanceValue);
            CardSurface availableCard = CreateSummaryCard(
                Pad + ((cardWidth + 12) * 2),
                148,
                cardWidth,
                "Available credit",
                out lblAvailableValue);

            lblBalanceValue.ForeColor = Theme.Primary;

            creditBar = new CreditProgressBar();
            creditBar.SetBounds(Pad, 246, InnerWidth, 8);

            lblActivity = new Label();
            lblActivity.AutoSize = false;
            lblActivity.BackColor = Color.Transparent;
            lblActivity.Font = Theme.CaptionFont;
            lblActivity.ForeColor = Theme.InkMuted;
            lblActivity.TextAlign = ContentAlignment.MiddleLeft;
            lblActivity.UseMnemonic = false;
            lblActivity.SetBounds(Pad, 258, InnerWidth, 20);

            Label ledgerTitle = new Label();
            ledgerTitle.AutoSize = false;
            ledgerTitle.BackColor = Color.Transparent;
            ledgerTitle.Font = Theme.CardTitleFont;
            ledgerTitle.ForeColor = Theme.Ink;
            ledgerTitle.TextAlign = ContentAlignment.MiddleLeft;
            ledgerTitle.Text = "Utang ledger";
            ledgerTitle.SetBounds(Pad, 286, 300, 24);

            grid = new DataGridView();
            ProductGridStyler.Style(grid);
            grid.RowTemplate.Height = 40;

            DataGridViewTextBoxColumn colDate = new DataGridViewTextBoxColumn();
            colDate.HeaderText = "Date";
            colDate.FillWeight = 12;
            colDate.MinimumWidth = 90;

            DataGridViewTextBoxColumn colType = new DataGridViewTextBoxColumn();
            colType.HeaderText = "Type";
            colType.FillWeight = 16;
            colType.MinimumWidth = 120;

            DataGridViewTextBoxColumn colReference = new DataGridViewTextBoxColumn();
            colReference.HeaderText = "Reference";
            colReference.FillWeight = 18;
            colReference.MinimumWidth = 108;

            DataGridViewTextBoxColumn colApproved = new DataGridViewTextBoxColumn();
            colApproved.HeaderText = "Approved by";
            colApproved.FillWeight = 13;
            colApproved.MinimumWidth = 100;

            DataGridViewTextBoxColumn colAmount = new DataGridViewTextBoxColumn();
            colAmount.HeaderText = "Amount";
            colAmount.FillWeight = 12;
            colAmount.MinimumWidth = 104;
            ProductGridStyler.AlignRight(colAmount);

            DataGridViewTextBoxColumn colRunning = new DataGridViewTextBoxColumn();
            colRunning.HeaderText = "Running balance";
            colRunning.FillWeight = 14;
            colRunning.MinimumWidth = 124;
            ProductGridStyler.AlignRight(colRunning);

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colDate, colType, colReference, colApproved, colAmount, colRunning
            });

            grid.SetBounds(Pad, 314, InnerWidth, 258);

            lblNoLedger = new Label();
            lblNoLedger.AutoSize = false;
            lblNoLedger.BackColor = Theme.Surface;
            lblNoLedger.Font = Theme.SubtitleFont;
            lblNoLedger.ForeColor = Theme.InkMuted;
            lblNoLedger.TextAlign = ContentAlignment.MiddleCenter;
            lblNoLedger.UseMnemonic = false;
            lblNoLedger.Text = "No utang or payments recorded yet.";
            lblNoLedger.SetBounds(Pad + 1, 314, InnerWidth - 2, 258);

            feedback = new MessageStrip();
            feedback.Clear();
            feedback.SetBounds(Pad, 584, InnerWidth, 44);

            btnEdit = new RoundedButton();
            btnEdit.Variant = ButtonVariant.Secondary;
            btnEdit.Text = "Edit";
            btnEdit.Icon = AppIcon.Pencil;
            btnEdit.IconSize = 15;
            btnEdit.CornerRadius = Theme.RadiusButton;
            btnEdit.Click += (s, e) => EditCustomer();

            btnToggleActive = new RoundedButton();
            btnToggleActive.Variant = ButtonVariant.Secondary;
            btnToggleActive.Text = "Mark inactive";
            btnToggleActive.CornerRadius = Theme.RadiusButton;
            btnToggleActive.Click += (s, e) => ToggleActive();

            btnDelete = new RoundedButton();
            btnDelete.Variant = ButtonVariant.Danger;
            btnDelete.Text = "Delete";
            btnDelete.Icon = AppIcon.Trash;
            btnDelete.IconSize = 15;
            btnDelete.CornerRadius = Theme.RadiusButton;
            btnDelete.Click += (s, e) => DeleteCustomer();

            btnRecordPayment = new RoundedButton();
            btnRecordPayment.Variant = ButtonVariant.Primary;
            btnRecordPayment.Text = "Record payment";
            btnRecordPayment.Icon = AppIcon.Wallet;
            btnRecordPayment.IconSize = 16;
            btnRecordPayment.CornerRadius = Theme.RadiusButton;
            btnRecordPayment.Click += (s, e) => RecordPayment();

            RoundedButton close = new RoundedButton();
            close.Variant = ButtonVariant.Secondary;
            close.Text = "Close";
            close.CornerRadius = Theme.RadiusButton;
            close.DialogResult = DialogResult.OK;

            lblTitle.SetBounds(Pad, 20, InnerWidth, 34);
            lblStatus.SetBounds(Pad + 1, 56, InnerWidth, 20);
            lblAddress.SetBounds(Pad + 1, 80, InnerWidth, 20);
            lblNotes.SetBounds(Pad + 1, 102, InnerWidth, 36);

            btnEdit.SetBounds(Pad, 644, 90, 46);
            btnToggleActive.SetBounds(Pad + 100, 644, 140, 46);
            btnDelete.SetBounds(Pad + 250, 644, 110, 46);

            close.SetBounds(DialogWidth - Pad - 120, 644, 120, 46);
            btnRecordPayment.SetBounds(
                DialogWidth - Pad - 120 - 12 - 168, 644, 168, 46);

            Controls.Add(lblTitle);
            Controls.Add(lblStatus);
            Controls.Add(lblAddress);
            Controls.Add(lblNotes);
            Controls.Add(limitCard);
            Controls.Add(balanceCard);
            Controls.Add(availableCard);
            Controls.Add(creditBar);
            Controls.Add(lblActivity);
            Controls.Add(ledgerTitle);
            Controls.Add(grid);
            Controls.Add(lblNoLedger);
            Controls.Add(feedback);
            Controls.Add(btnEdit);
            Controls.Add(btnToggleActive);
            Controls.Add(btnDelete);
            Controls.Add(btnRecordPayment);
            Controls.Add(close);

            AcceptButton = close;
            CancelButton = close;
        }

        private static CardSurface CreateSummaryCard(
            int x,
            int y,
            int width,
            string caption,
            out Label valueLabel)
        {
            CardSurface card = new CardSurface();
            card.SetBounds(x, y, width, 88);

            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.FieldLabelFont;
            label.ForeColor = Theme.InkMuted;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = caption;
            label.SetBounds(18, 12, width - 36, 20);

            valueLabel = new Label();
            valueLabel.AutoSize = false;
            valueLabel.BackColor = Color.Transparent;
            valueLabel.Font = Theme.DisplayFont;
            valueLabel.ForeColor = Theme.Ink;
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.Text = "\u2014";
            valueLabel.SetBounds(18, 34, width - 36, 36);

            card.Controls.Add(label);
            card.Controls.Add(valueLabel);

            return card;
        }

        // --- data -------------------------------------------------------------

        private void LoadData()
        {
            Customer fresh = repository.Get(customer.CustomerID);

            if (fresh == null)
            {
                feedback.SetMessage(MessageKind.Error, "That customer could not be found.");
                return;
            }

            customer = fresh;
            ledger.Clear();
            ledger.AddRange(repository.GetLedger(customer.CustomerID));

            Text = customer.Name + " - Customer";
            lblTitle.Text = customer.Name;

            string status = customer.IsActive ? "Active" : "Inactive";

            if (!string.IsNullOrWhiteSpace(customer.Phone))
            {
                status += "  \u00B7  " + PhoneHelper.Format(customer.Phone);
            }
            else
            {
                status += "  \u00B7  No phone on file";
            }

            lblStatus.Text = status;
            lblAddress.Text = string.IsNullOrWhiteSpace(customer.Address)
                ? "No address on file"
                : customer.Address;
            lblNotes.Text = string.IsNullOrWhiteSpace(customer.Notes)
                ? "No notes on file"
                : "Notes: " + customer.Notes;

            lblLimitValue.Text = Money.Format(customer.CreditLimit);
            lblBalanceValue.Text = Money.Format(customer.Outstanding);
            lblAvailableValue.Text = Money.Format(customer.AvailableCredit);
            lblAvailableValue.ForeColor = customer.AvailableCredit < 0m
                ? Theme.Danger
                : (customer.CreditUsage > 0.7m ? Theme.Accent : Theme.Success);

            creditBar.Usage = customer.CreditUsage;

            string purchase = customer.LastPurchase.HasValue
                ? customer.LastPurchase.Value.ToString("MMM d, yyyy")
                : "\u2014";
            string payment = customer.LastPayment.HasValue
                ? customer.LastPayment.Value.ToString("MMM d, yyyy")
                : "\u2014";

            lblActivity.Text =
                "Credit used " +
                Math.Round(customer.CreditUsage * 100m, 0).ToString("0") + "%" +
                "   \u00B7   Last purchase: " + purchase +
                "   \u00B7   Last payment: " + payment;

            btnRecordPayment.Enabled = customer.Outstanding > 0m;
            btnToggleActive.Text = customer.IsActive ? "Mark inactive" : "Mark active";
            btnDelete.Visible = isAdmin;

            RebuildLedger();
        }

        private void RebuildLedger()
        {
            grid.Rows.Clear();

            for (int i = 0; i < ledger.Count; i++)
            {
                CreditLedgerEntry entry = ledger[i];

                int index = grid.Rows.Add(
                    entry.EntryDate.ToString("MMM d, yyyy"),
                    entry.TypeLabel,
                    string.IsNullOrWhiteSpace(entry.Reference) ? "\u2014" : entry.Reference,
                    string.IsNullOrWhiteSpace(entry.ApprovedBy) ? "\u2014" : entry.ApprovedBy,
                    entry.AmountLabel,
                    Money.Format(entry.RunningBalance));

                grid.Rows[index].Cells[4].Style.ForeColor =
                    entry.IsPayment ? Theme.Success : Theme.Danger;
            }

            bool hasRows = ledger.Count > 0;

            grid.Visible = hasRows;
            lblNoLedger.Visible = !hasRows;
        }

        // --- actions ----------------------------------------------------------

        private void RecordPayment()
        {
            if (customer.Outstanding <= 0m)
            {
                feedback.SetMessage(
                    MessageKind.Info,
                    customer.Name + " has no outstanding balance.");
                return;
            }

            using (PaymentDialogForm dialog = new PaymentDialogForm(customer, performedBy))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                LoadData();
                feedback.SetMessage(
                    MessageKind.Success,
                    "Payment saved. " + customer.Name + " now owes " +
                    Money.Format(customer.Outstanding) + ".");

                if (dialog.Receipt != null)
                {
                    using (PaymentReceiptForm receipt = new PaymentReceiptForm(dialog.Receipt))
                    {
                        receipt.ShowDialog(this);
                    }
                }
            }
        }

        private void EditCustomer()
        {
            using (CustomerDialogForm dialog = new CustomerDialogForm(customer, isAdmin))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                LoadData();
                feedback.SetMessage(MessageKind.Success, dialog.SavedMessage);
            }
        }

        private void ToggleActive()
        {
            bool next = !customer.IsActive;

            string prompt = next
                ? "Mark " + customer.Name + " inactive? Their utang history stays on record, " +
                  "but they will no longer appear in the POS customer list."
                : "Mark " + customer.Name + " active again so they can be chosen in POS?";

            if (!ConfirmDialogForm.Confirm(
                this,
                next ? "Mark inactive" : "Mark active",
                prompt,
                next ? "Mark inactive" : "Mark active",
                false))
            {
                return;
            }

            try
            {
                repository.SetActive(customer.CustomerID, next);
                LoadData();
                feedback.SetMessage(
                    MessageKind.Success,
                    customer.Name + (next ? " is now inactive." : " is active again."));
            }
            catch (Exception ex)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Could not update the customer. " + ex.Message);
            }
        }

        private void DeleteCustomer()
        {
            if (!isAdmin)
            {
                return;
            }

            int entries;

            try
            {
                entries = repository.CountLedgerEntries(customer.CustomerID);
            }
            catch (Exception ex)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Could not check the customer's history. " + ex.Message);
                return;
            }

            if (entries > 0)
            {
                string prompt = customer.Name + " has " +
                                (entries == 1 ? "1 ledger entry" : entries + " ledger entries") +
                                " on record, so they can't be deleted. Mark this customer inactive instead?";

                if (!ConfirmDialogForm.Confirm(
                    this, "Customer has history", prompt, "Mark inactive", false))
                {
                    return;
                }

                try
                {
                    repository.SetActive(customer.CustomerID, false);
                    LoadData();
                    feedback.SetMessage(MessageKind.Success, customer.Name + " is now inactive.");
                }
                catch (Exception ex)
                {
                    feedback.SetMessage(
                        MessageKind.Error,
                        "Could not update the customer. " + ex.Message);
                }

                return;
            }

            string deletePrompt = "Delete \"" + customer.Name +
                                  "\" from your customer list? This cannot be undone.";

            if (!ConfirmDialogForm.Confirm(this, "Delete customer", deletePrompt, "Delete", true))
            {
                return;
            }

            try
            {
                if (repository.Delete(customer.CustomerID))
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    feedback.SetMessage(
                        MessageKind.Error,
                        "That customer could not be deleted because they now have ledger history.");
                }
            }
            catch (Exception ex)
            {
                feedback.SetMessage(MessageKind.Error, "Could not delete customer. " + ex.Message);
            }
        }
    }
}
