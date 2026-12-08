using System;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Small themed modal used for destructive confirmations and one-line
    /// prompts (new category, new customer). It replaces the plain
    /// MessageBox/InputBox popups so dialogs match the rest of the app.
    /// </summary>
    internal sealed class ConfirmDialogForm : Form
    {
        private readonly FieldBox input;
        private readonly RoundedButton confirm;
        private string result;

        private ConfirmDialogForm(
            string title,
            string message,
            string confirmText,
            bool danger,
            bool withInput,
            string initial)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = title;
            DoubleBuffered = true;

            const int width = 440;
            const int pad = 24;
            int inner = width - (pad * 2);

            Label lblMessage = new Label();
            lblMessage.AutoSize = false;
            lblMessage.BackColor = Color.Transparent;
            lblMessage.Font = Theme.SubtitleFont;
            lblMessage.ForeColor = Theme.Ink;
            lblMessage.TextAlign = ContentAlignment.TopLeft;
            lblMessage.UseMnemonic = false;
            lblMessage.Text = message ?? string.Empty;

            Size measured = TextRenderer.MeasureText(
                lblMessage.Text,
                lblMessage.Font,
                new Size(inner, int.MaxValue),
                TextFormatFlags.WordBreak);

            int messageHeight = Math.Max(24, measured.Height);
            int y = pad;

            lblMessage.SetBounds(pad, y, inner, messageHeight);
            y += messageHeight + 16;

            if (withInput)
            {
                input = new FieldBox();
                input.Compact = true;
                input.Caption = "Name";
                input.Text = initial ?? string.Empty;
                input.SetBounds(pad, y, inner, input.CurrentTotalHeight);
                y += input.CurrentTotalHeight + 16;
            }

            int buttonY = y + 8;

            RoundedButton cancel = new RoundedButton();
            cancel.Variant = ButtonVariant.Secondary;
            cancel.Text = "Cancel";
            cancel.CornerRadius = Theme.RadiusButton;
            cancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            confirm = new RoundedButton();
            confirm.Variant = ButtonVariant.Primary;
            confirm.Text = string.IsNullOrEmpty(confirmText) ? "OK" : confirmText;
            confirm.Icon = danger ? AppIcon.Trash : AppIcon.None;
            confirm.IconSize = 16;
            confirm.CornerRadius = Theme.RadiusButton;
            confirm.Click += ConfirmClick;

            int height = buttonY + 46 + pad;

            ClientSize = new Size(width, height);

            confirm.SetBounds(width - pad - 140, buttonY, 140, 46);
            cancel.SetBounds(width - pad - 140 - 12 - 110, buttonY, 110, 46);

            Controls.Add(lblMessage);
            if (input != null)
            {
                Controls.Add(input);
            }
            Controls.Add(cancel);
            Controls.Add(confirm);

            AcceptButton = confirm;
            CancelButton = cancel;

            if (input != null)
            {
                Shown += (s, e) => input.FocusInput();
            }
        }

        public static bool Confirm(
            IWin32Window owner,
            string title,
            string message,
            string confirmText,
            bool danger)
        {
            return ThemedDialog.Confirm(
                owner,
                title,
                message,
                string.IsNullOrEmpty(confirmText) ? "OK" : confirmText,
                "Cancel",
                danger);
        }

        public static string Prompt(
            IWin32Window owner,
            string title,
            string message,
            string initial)
        {
            using (ConfirmDialogForm dialog = new ConfirmDialogForm(
                title, message, "Save", false, true, initial))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.result : null;
            }
        }

        private void ConfirmClick(object sender, EventArgs e)
        {
            if (input != null)
            {
                string value = input.Text.Trim();

                if (value.Length == 0)
                {
                    input.IsInvalid = true;
                    input.FocusInput();
                    return;
                }

                result = value;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
