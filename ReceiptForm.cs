using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// The receipt shown right after a sale commits. It summarises the lines,
    /// payment method and any products that fell to their reorder level.
    /// </summary>
    internal sealed class ReceiptForm : Form
    {
        public ReceiptForm(SaleResult sale)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Receipt";
            ClientSize = new Size(480, 712);
            DoubleBuffered = true;

            CardSurface card = new CardSurface();
            card.SetBounds(12, 12, 456, 688);

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Sale complete";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Sale #" + sale.SaleID + "  \u00B7  " +
                            sale.When.ToString("d MMM yyyy, h:mm tt");

            MessageStrip success = new MessageStrip();
            success.SetBounds(24, 84, 408, 44);
            success.SetMessage(MessageKind.Success, "Sale recorded. Stock has been updated.");

            Panel linesPanel = new Panel();
            linesPanel.BackColor = Theme.Surface;
            linesPanel.AutoScroll = true;
            linesPanel.SetBounds(24, 140, 408, 220);

            int y = 6;

            for (int i = 0; i < sale.Lines.Count; i++)
            {
                SaleLineResult line = sale.Lines[i];

                Label name = new Label();
                name.AutoSize = false;
                name.AutoEllipsis = true;
                name.BackColor = Theme.Surface;
                name.Font = Theme.SubtitleFont;
                name.ForeColor = Theme.Ink;
                name.TextAlign = ContentAlignment.MiddleLeft;
                name.UseMnemonic = false;
                name.Text = line.Name;
                name.SetBounds(4, y, 214, 28);

                Label quantity = new Label();
                quantity.AutoSize = false;
                quantity.BackColor = Theme.Surface;
                quantity.Font = Theme.CaptionFont;
                quantity.ForeColor = Theme.InkMuted;
                quantity.TextAlign = ContentAlignment.MiddleLeft;
                quantity.UseMnemonic = false;
                quantity.Text = line.Quantity + " x " + Money.Format(line.UnitPrice);
                quantity.SetBounds(218, y, 96, 28);

                Label amount = new Label();
                amount.AutoSize = false;
                amount.BackColor = Theme.Surface;
                amount.Font = Theme.SubtitleFont;
                amount.ForeColor = Theme.Ink;
                amount.TextAlign = ContentAlignment.MiddleRight;
                amount.UseMnemonic = false;
                amount.Text = Money.Format(line.LineTotal);
                amount.SetBounds(314, y, 90, 28);

                linesPanel.Controls.Add(name);
                linesPanel.Controls.Add(quantity);
                linesPanel.Controls.Add(amount);

                y += 32;
            }

            linesPanel.AutoScrollMinSize = new Size(0, y + 6);

            Label totalCaption = new Label();
            totalCaption.AutoSize = false;
            totalCaption.BackColor = Color.Transparent;
            totalCaption.Font = Theme.FieldLabelFont;
            totalCaption.ForeColor = Theme.InkMuted;
            totalCaption.TextAlign = ContentAlignment.MiddleLeft;
            totalCaption.Text = "TOTAL";

            Label totalValue = new Label();
            totalValue.AutoSize = false;
            totalValue.BackColor = Color.Transparent;
            totalValue.Font = Theme.GreetingFont;
            totalValue.ForeColor = Theme.Primary;
            totalValue.TextAlign = ContentAlignment.MiddleRight;
            totalValue.Text = Money.Format(sale.Total);

            totalCaption.SetBounds(24, 372, 150, 22);
            totalValue.SetBounds(24, 392, 408, 38);

            AddRow(card, "Cashier", sale.Cashier ?? string.Empty, 438);
            AddRow(card, "Payment", sale.Payment == PaymentMethod.Utang
                ? "Utang \u00B7 " + (sale.CustomerName ?? string.Empty)
                : "Cash", 464);

            if (sale.Payment == PaymentMethod.Cash)
            {
                AddRow(card, "Cash received", Money.Format(sale.AmountReceived), 490);
                AddRow(card, "Change", Money.Format(sale.Change), 516);
            }
            else
            {
                AddRow(card, "Outstanding", Money.Format(sale.CustomerOutstanding), 490);
                AddRow(card, "Charged to utang", Money.Format(sale.Total), 516);
            }

            MessageStrip lowStock = new MessageStrip();
            lowStock.SetBounds(24, 546, 408, 44);

            if (sale.LowStock.Count > 0)
            {
                lowStock.SetMessage(MessageKind.Error, BuildLowStockText(sale));

                // Keep the warning from growing into the button if several
                // product names wrap; the full list is on the Products page.
                if (lowStock.Height > 62)
                {
                    lowStock.Height = 62;
                }
            }
            else
            {
                lowStock.Clear();
            }

            RoundedButton close = new RoundedButton();
            close.Variant = ButtonVariant.Primary;
            close.Text = "New sale";
            close.Icon = AppIcon.Cart;
            close.IconSize = 16;
            close.CornerRadius = Theme.RadiusButton;
            close.DialogResult = DialogResult.OK;
            close.SetBounds(24, 620, 408, 52);

            card.Controls.Add(title);
            card.Controls.Add(subtitle);
            card.Controls.Add(success);
            card.Controls.Add(linesPanel);
            card.Controls.Add(totalCaption);
            card.Controls.Add(totalValue);
            card.Controls.Add(lowStock);
            card.Controls.Add(close);

            Controls.Add(card);

            AcceptButton = close;

            title.SetBounds(24, 20, 408, 32);
            subtitle.SetBounds(25, 56, 408, 20);
        }

        private static void AddRow(CardSurface card, string caption, string value, int top)
        {
            Label left = new Label();
            left.AutoSize = false;
            left.BackColor = Color.Transparent;
            left.Font = Theme.CaptionFont;
            left.ForeColor = Theme.InkMuted;
            left.TextAlign = ContentAlignment.MiddleLeft;
            left.UseMnemonic = false;
            left.Text = caption;
            left.SetBounds(24, top, 150, 24);

            Label right = new Label();
            right.AutoSize = false;
            right.BackColor = Color.Transparent;
            right.Font = Theme.SubtitleFont;
            right.ForeColor = Theme.Ink;
            right.TextAlign = ContentAlignment.MiddleRight;
            right.UseMnemonic = false;
            right.Text = value;
            right.SetBounds(174, top, 258, 24);

            card.Controls.Add(left);
            card.Controls.Add(right);
        }

        private static string BuildLowStockText(SaleResult sale)
        {
            StringBuilder builder = new StringBuilder("Low stock: ");
            int shown = Math.Min(3, sale.LowStock.Count);

            for (int i = 0; i < shown; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                Product product = sale.LowStock[i];
                builder.Append(product.ProductName);
                builder.Append(" (");
                builder.Append(product.CurrentStock);
                builder.Append(" left)");
            }

            int remaining = sale.LowStock.Count - shown;

            if (remaining > 0)
            {
                builder.Append(" and ");
                builder.Append(remaining);
                builder.Append(" more");
            }

            return builder.ToString();
        }
    }
}
