using System;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Adjusts stock for damage, expiry, loss or a recount. Adjustments never
    /// take stock below zero; a recount simply sets the exact counted amount.
    /// </summary>
    internal sealed class AdjustStockDialogForm : Form
    {
        private const int DialogWidth = 580;
        private const int DialogHeight = 500;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly Product product;
        private readonly string performedBy;
        private readonly InventoryRepository repository = new InventoryRepository();

        private SelectField reasonField;
        private FieldBox quantityField;
        private TextAreaField noteField;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public AdjustStockDialogForm(Product product, string performedBy)
        {
            this.product = product;
            this.performedBy = performedBy;

            BuildUi();
            UpdateHint();
        }

        /// <summary>Success text the inventory page shows after this dialog closes.</summary>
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
            Text = "Adjust stock";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Adjust stock";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.UseMnemonic = false;

            if (product != null)
            {
                string unit = string.IsNullOrWhiteSpace(product.Unit) ? "units" : product.Unit;
                subtitle.Text = product.ProductName + "  \u00B7  " +
                                product.CurrentStock + " " + unit + " on hand";
            }

            reasonField = new SelectField();
            reasonField.Caption = "Reason";
            reasonField.Placeholder = "Choose a reason";
            reasonField.SetItems(new string[]
            {
                "Damaged", "Expired", "Lost", "Recount", "Other"
            });
            reasonField.SelectedIndex = 0;
            reasonField.SelectedIndexChanged += (s, e) => UpdateHint();

            quantityField = CreateField("Quantity to remove");
            quantityField.Input.TextAlign = HorizontalAlignment.Right;
            quantityField.Input.KeyPress += InputParsing.AllowInteger;

            noteField = new TextAreaField();
            noteField.Caption = "Note (optional)";
            noteField.Input.MaxLength = 500;

            feedback = new MessageStrip();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Save adjustment";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveAdjustment();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            reasonField.SetBounds(Pad, 86, InnerWidth, SelectField.TotalHeight);
            quantityField.SetBounds(Pad, 160, InnerWidth, quantityField.CurrentTotalHeight);
            noteField.SetBounds(Pad, 234, InnerWidth, noteField.CurrentTotalHeight);

            feedback.SetBounds(Pad, 350, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 110, 410, 110, 50);
            saveButton.SetBounds(DialogWidth - Pad - 110 - 12 - 170, 410, 170, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(reasonField);
            Controls.Add(quantityField);
            Controls.Add(noteField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => quantityField.FocusInput();
        }

        private static FieldBox CreateField(string caption)
        {
            FieldBox field = new FieldBox(AppIcon.None, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private bool IsRecount
        {
            get { return reasonField.SelectedItem == "Recount"; }
        }

        private void UpdateHint()
        {
            if (feedback == null || product == null)
            {
                return;
            }

            string unit = string.IsNullOrWhiteSpace(product.Unit) ? "units" : product.Unit;

            if (IsRecount)
            {
                quantityField.Caption = "Counted stock";
                feedback.SetMessage(
                    MessageKind.Info,
                    "Enter the exact number counted. Current stock is " +
                    product.CurrentStock + " " + unit + ".");
            }
            else
            {
                quantityField.Caption = "Quantity to remove";
                feedback.SetMessage(
                    MessageKind.Info,
                    "This amount will be deducted from the " +
                    product.CurrentStock + " " + unit + " on hand.");
            }
        }

        private void SaveAdjustment()
        {
            if (product == null)
            {
                feedback.SetMessage(MessageKind.Error, "No product was selected.");
                return;
            }

            string reason = reasonField.SelectedItem;

            if (string.IsNullOrEmpty(reason))
            {
                feedback.SetMessage(MessageKind.Error, "Choose a reason for the adjustment.");
                reasonField.Focus();
                return;
            }

            int quantity;

            if (!InputParsing.TryInt(quantityField.Text, out quantity) || quantity < 0)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    IsRecount
                        ? "Enter the counted stock as a whole number."
                        : "Enter a quantity greater than zero.");
                quantityField.FocusInput();
                return;
            }

            if (!IsRecount && quantity <= 0)
            {
                feedback.SetMessage(MessageKind.Error, "Enter a quantity greater than zero.");
                quantityField.FocusInput();
                return;
            }

            if (!IsRecount && quantity > product.CurrentStock)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Only " + product.CurrentStock + " on hand. Enter a smaller quantity.");
                quantityField.FocusInput();
                return;
            }

            StockAdjustmentRequest request = new StockAdjustmentRequest();
            request.ProductID = product.ProductID;
            request.Reason = reason;
            request.Quantity = quantity;
            request.IsRecount = IsRecount;
            request.Note = noteField.Text.Trim();
            request.PerformedBy = performedBy;

            int delta;

            try
            {
                delta = repository.AdjustStock(request);
            }
            catch (Exception ex)
            {
                feedback.SetMessage(MessageKind.Error, ex.Message);
                return;
            }

            string unit = string.IsNullOrWhiteSpace(product.Unit) ? "units" : product.Unit;

            if (delta == 0)
            {
                SavedMessage = "Stock for " + product.ProductName + " is unchanged.";
            }
            else if (delta < 0)
            {
                SavedMessage = "Removed " + Math.Abs(delta) + " " + unit +
                               " from " + product.ProductName + " (" + reason + ").";
            }
            else
            {
                SavedMessage = "Stock for " + product.ProductName + " set to " +
                               (product.CurrentStock + delta) + " " + unit + ".";
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
