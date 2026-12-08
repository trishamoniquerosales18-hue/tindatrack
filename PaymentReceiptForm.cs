using System;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>Small receipt shown after a payment commits.</summary>
    internal sealed class PaymentReceiptForm : Form
    {
        private const int DialogWidth = 440;
        private const int DialogHeight = 486;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        public PaymentReceiptForm(PaymentReceipt receipt)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Payment receipt";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            BuildUi(receipt);
        }

        private void BuildUi(PaymentReceipt receipt)
        {
            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Payment recorded";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.UseMnemonic = false;
            subtitle.Text = "The customer's balance and ledger are now up to date.";

            CardSurface card = new CardSurface();
            card.SetBounds(Pad, 92, InnerWidth, 320);

            Label customerCaption = CreateCaption("Customer", 20, 18, InnerWidth - 40);
            Label customerValue = CreateValue(
                receipt.CustomerName,
                20,
                38,
                InnerWidth - 40,
                24,
                Theme.CardTitleFont,
                Theme.Ink);

            Label amountCaption = CreateCaption("Amount paid", 20, 76, InnerWidth - 40);
            Label amountValue = CreateValue(
                Money.Format(receipt.Amount),
                20,
                96,
                InnerWidth - 40,
                40,
                Theme.DisplayFont,
                Theme.Success);

            Label dateCaption = CreateCaption("Date", 20, 148, 130);
            Label dateValue = CreateValue(
                receipt.PaidOn.ToString("MMM d, yyyy"),
                152,
                148,
                InnerWidth - 172,
                22,
                Theme.SubtitleFont,
                Theme.Ink);

            Label methodCaption = CreateCaption("Method", 20, 178, 130);
            Label methodValue = CreateValue(
                "Cash",
                152,
                178,
                InnerWidth - 172,
                22,
                Theme.SubtitleFont,
                Theme.Ink);

            Label balanceCaption = CreateCaption("New balance", 20, 208, 130);
            Label balanceValue = CreateValue(
                Money.Format(receipt.NewBalance),
                152,
                208,
                InnerWidth - 172,
                22,
                Theme.SubtitleFont,
                receipt.NewBalance > 0m ? Theme.Primary : Theme.Success);

            Label byCaption = CreateCaption("Recorded by", 20, 238, 130);
            Label byValue = CreateValue(
                string.IsNullOrWhiteSpace(receipt.PerformedBy) ? "Staff" : receipt.PerformedBy,
                152,
                238,
                InnerWidth - 172,
                22,
                Theme.SubtitleFont,
                Theme.Ink);

            Label noteCaption = CreateCaption("Note", 20, 268, 130);
            Label noteValue = CreateValue(
                string.IsNullOrWhiteSpace(receipt.Note) ? "\u2014" : receipt.Note,
                152,
                268,
                InnerWidth - 172,
                40,
                Theme.CaptionFont,
                Theme.InkMuted);

            card.Controls.Add(customerCaption);
            card.Controls.Add(customerValue);
            card.Controls.Add(amountCaption);
            card.Controls.Add(amountValue);
            card.Controls.Add(dateCaption);
            card.Controls.Add(dateValue);
            card.Controls.Add(methodCaption);
            card.Controls.Add(methodValue);
            card.Controls.Add(balanceCaption);
            card.Controls.Add(balanceValue);
            card.Controls.Add(byCaption);
            card.Controls.Add(byValue);
            card.Controls.Add(noteCaption);
            card.Controls.Add(noteValue);

            RoundedButton done = new RoundedButton();
            done.Variant = ButtonVariant.Primary;
            done.Text = "Done";
            done.CornerRadius = Theme.RadiusButton;
            done.DialogResult = DialogResult.OK;
            done.SetBounds(DialogWidth - Pad - 120, 428, 120, 46);

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(card);
            Controls.Add(done);

            AcceptButton = done;
            CancelButton = done;
        }

        private static Label CreateCaption(string text, int x, int y, int width)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.FieldLabelFont;
            label.ForeColor = Theme.InkMuted;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = text;
            label.SetBounds(x, y, width, 18);

            return label;
        }

        private static Label CreateValue(
            string text,
            int x,
            int y,
            int width,
            int height,
            Font font,
            Color colour)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = font;
            label.ForeColor = colour;
            label.TextAlign = ContentAlignment.TopLeft;
            label.UseMnemonic = false;
            label.Text = text;
            label.SetBounds(x, y, width, height);

            return label;
        }
    }
}
