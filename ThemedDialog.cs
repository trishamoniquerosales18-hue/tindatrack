using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// One reusable, app-styled message dialog. It replaces the plain Windows
    /// MessageBox popups with a rounded card, a soft overlay and a short
    /// fade-in, while keeping the usual Enter/Esc keyboard behaviour.
    /// </summary>
    internal sealed class ThemedDialog : Form
    {
        private const int DialogWidth = 420;
        private const int Pad = 28;
        private const int BadgeSize = 64;
        private const int ButtonHeight = 46;
        private const float CardRadius = 20f;

        private readonly Timer fadeTimer;
        private double fadeStep;

        private ThemedDialog(
            string title,
            string message,
            string primaryText,
            string secondaryText,
            bool danger,
            AppIcon icon,
            Color accent,
            Color tint)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = Theme.Surface;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = title;

            int inner = DialogWidth - (Pad * 2);
            int titleHeight = Measure(title, Theme.GreetingFont, inner, 34);
            int messageHeight = Measure(message, Theme.SubtitleFont, inner, 24);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Surface;
            root.Padding = new Padding(Pad, 24, Pad, 24);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, BadgeSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, titleHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, messageHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, ButtonHeight));

            DialogIconBadge badge = new DialogIconBadge();
            badge.Icon = icon;
            badge.Accent = accent;
            badge.Tint = tint;
            badge.Dock = DockStyle.Fill;
            badge.Margin = new Padding(0);
            root.Controls.Add(badge, 0, 0);

            Label lblTitle = CreateLabel(
                title, Theme.GreetingFont, Theme.Ink, ContentAlignment.MiddleCenter);
            root.Controls.Add(lblTitle, 0, 1);

            Label lblMessage = CreateLabel(
                message, Theme.SubtitleFont, Theme.InkMuted, ContentAlignment.TopCenter);
            lblMessage.AutoEllipsis = false;
            root.Controls.Add(lblMessage, 0, 2);

            TableLayoutPanel buttons = new TableLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.BackColor = Theme.Surface;
            buttons.ColumnCount = 2;
            buttons.RowCount = 1;
            buttons.Margin = new Padding(0);
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            RoundedButton secondary = null;

            if (!string.IsNullOrEmpty(secondaryText))
            {
                secondary = CreateButton(secondaryText, ButtonVariant.Secondary);
                secondary.Margin = new Padding(0, 0, 6, 0);
                secondary.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(secondary, 0, 0);
            }

            RoundedButton primary = CreateButton(
                primaryText,
                danger ? ButtonVariant.DangerSolid : ButtonVariant.Primary);
            primary.Margin = new Padding(secondary == null ? 0 : 6, 0, 0, 0);
            primary.DialogResult = DialogResult.OK;
            buttons.Controls.Add(primary, 1, 0);

            if (secondary == null)
            {
                buttons.SetColumnSpan(primary, 2);
            }

            root.Controls.Add(buttons, 0, 4);
            Controls.Add(root);

            AcceptButton = primary;
            CancelButton = secondary;

            primary.Click += (s, e) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };

            if (secondary != null)
            {
                secondary.Click += (s, e) =>
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                };
            }

            Shown += (s, e) =>
            {
                if (secondary != null)
                {
                    secondary.Focus();
                }
                else
                {
                    primary.Focus();
                }

                fadeStep = 0.12d;
                fadeTimer.Start();
            };

            Resize += (s, e) => ApplyRoundedRegion();

            int height = 24 + BadgeSize + titleHeight + messageHeight + 24 +
                         ButtonHeight + 24;
            ClientSize = new Size(DialogWidth, height);
            ApplyRoundedRegion();

            fadeTimer = new Timer();
            fadeTimer.Interval = 15;
            fadeTimer.Tick += FadeTick;
            Opacity = 0d;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        private static RoundedButton CreateButton(string text, ButtonVariant variant)
        {
            RoundedButton button = new RoundedButton();
            button.Variant = variant;
            button.Text = string.IsNullOrEmpty(text) ? "OK" : text;
            button.Icon = AppIcon.None;
            button.IconSize = 16;
            button.CornerRadius = Theme.RadiusButton;
            button.Dock = DockStyle.Fill;
            button.Font = Theme.ButtonFont;

            return button;
        }

        private static Label CreateLabel(
            string text,
            Font font,
            Color color,
            ContentAlignment align)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Theme.Surface;
            label.Font = font;
            label.ForeColor = color;
            label.TextAlign = align;
            label.UseMnemonic = false;
            label.Text = text ?? string.Empty;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0);

            return label;
        }

        private static int Measure(string text, Font font, int width, int minimum)
        {
            if (string.IsNullOrEmpty(text))
            {
                return minimum;
            }

            Size measured = TextRenderer.MeasureText(
                text,
                font,
                new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            return Math.Max(minimum, measured.Height + 4);
        }

        private void ApplyRoundedRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            using (GraphicsPath path = Theme.RoundedPath(
                new RectangleF(0f, 0f, Width, Height), CardRadius))
            {
                Region old = Region;
                Region = new Region(path);

                if (old != null)
                {
                    old.Dispose();
                }
            }
        }

        private void FadeTick(object sender, EventArgs e)
        {
            double next = Opacity + fadeStep;

            if (next >= 1d)
            {
                Opacity = 1d;
                fadeTimer.Stop();
            }
            else
            {
                Opacity = next;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (GraphicsPath path = Theme.RoundedPath(
                new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), CardRadius))
            using (Pen pen = new Pen(Theme.Border, 1f))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (fadeTimer != null)
            {
                fadeTimer.Stop();
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && fadeTimer != null)
            {
                fadeTimer.Stop();
                fadeTimer.Tick -= FadeTick;
                fadeTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        private DialogResult ShowOverlay(IWin32Window owner)
        {
            Form ownerForm = ResolveOwner(owner);

            if (ownerForm == null ||
                !ownerForm.IsHandleCreated ||
                ownerForm.WindowState == FormWindowState.Minimized)
            {
                StartPosition = FormStartPosition.CenterScreen;
                return ShowDialog();
            }

            using (OverlayForm overlay = new OverlayForm(ownerForm))
            {
                overlay.Show(ownerForm);

                try
                {
                    CenterOver(ownerForm);
                    return ShowDialog(ownerForm);
                }
                finally
                {
                    overlay.Close();
                }
            }
        }

        private void CenterOver(Form ownerForm)
        {
            Rectangle bounds = ownerForm.Bounds;

            Location = new Point(
                bounds.Left + ((bounds.Width - Width) / 2),
                bounds.Top + ((bounds.Height - Height) / 2));
        }

        private static Form ResolveOwner(IWin32Window owner)
        {
            Form form = owner as Form;

            if (form == null)
            {
                form = Form.ActiveForm;
            }

            if (form == null)
            {
                return null;
            }

            while (!form.TopLevel && form.Parent != null)
            {
                Form parent = form.Parent.FindForm();

                if (parent == null || parent == form)
                {
                    break;
                }

                form = parent;
            }

            return form;
        }

        public static bool Confirm(
            IWin32Window owner,
            string title,
            string message,
            string primaryText,
            string secondaryText,
            bool danger)
        {
            return Confirm(
                owner,
                title,
                message,
                primaryText,
                secondaryText,
                danger,
                danger ? AppIcon.Trash : AppIcon.Question);
        }

        public static bool Confirm(
            IWin32Window owner,
            string title,
            string message,
            string primaryText,
            string secondaryText,
            bool danger,
            AppIcon icon)
        {
            Color accent = danger ? Theme.Danger : Theme.Primary;
            Color tint = danger ? Theme.DangerTint : Theme.PrimaryTint;

            using (ThemedDialog dialog = new ThemedDialog(
                title, message, primaryText, secondaryText, danger, icon, accent, tint))
            {
                return dialog.ShowOverlay(owner) == DialogResult.OK;
            }
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            Show(owner, title, message, AppIcon.Info, Theme.Info, Theme.InfoTint);
        }

        public static void Success(IWin32Window owner, string title, string message)
        {
            Show(owner, title, message, AppIcon.Check, Theme.Success, Theme.SuccessTint);
        }

        public static void Warning(IWin32Window owner, string title, string message)
        {
            Show(owner, title, message, AppIcon.Warning, Theme.Accent, Theme.AccentTint);
        }

        public static void Error(IWin32Window owner, string title, string message)
        {
            Show(owner, title, message, AppIcon.Close, Theme.Danger, Theme.DangerTint);
        }

        private static void Show(
            IWin32Window owner,
            string title,
            string message,
            AppIcon icon,
            Color accent,
            Color tint)
        {
            using (ThemedDialog dialog = new ThemedDialog(
                title, message, "OK", null, false, icon, accent, tint))
            {
                dialog.ShowOverlay(owner);
            }
        }

        /// <summary>Circular tinted badge that holds the dialog's icon.</summary>
        private sealed class DialogIconBadge : Control
        {
            private AppIcon icon = AppIcon.Info;
            private Color accent = Theme.Primary;
            private Color tint = Theme.PrimaryTint;

            public DialogIconBadge()
            {
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);

                BackColor = Theme.Surface;
            }

            public AppIcon Icon
            {
                get { return icon; }
                set
                {
                    icon = value;
                    Invalidate();
                }
            }

            public Color Accent
            {
                get { return accent; }
                set
                {
                    accent = value;
                    Invalidate();
                }
            }

            public Color Tint
            {
                get { return tint; }
                set
                {
                    tint = value;
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (SolidBrush backdrop = new SolidBrush(Theme.Surface))
                {
                    g.FillRectangle(backdrop, ClientRectangle);
                }

                float size = Math.Min(Width, Height);
                float left = (Width - size) / 2f;
                float top = (Height - size) / 2f;
                RectangleF circle = new RectangleF(left, top, size, size);

                using (SolidBrush fill = new SolidBrush(tint))
                {
                    g.FillEllipse(fill, circle);
                }

                using (Pen edge = new Pen(Color.FromArgb(70, accent), 1.2f))
                {
                    g.DrawEllipse(edge, circle);
                }

                float glyph = size * 0.48f;
                IconPainter.Draw(
                    g,
                    icon,
                    new RectangleF(
                        left + ((size - glyph) / 2f),
                        top + ((size - glyph) / 2f),
                        glyph,
                        glyph),
                    accent,
                    1.7f);
            }
        }

        /// <summary>Dark layer that dims the owner window behind the card.</summary>
        private sealed class OverlayForm : Form
        {
            public OverlayForm(Form owner)
            {
                AutoScaleMode = AutoScaleMode.None;
                BackColor = Color.Black;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                Bounds = owner.Bounds;
                Opacity = 0.35d;
                DoubleBuffered = true;
            }

            protected override bool ShowWithoutActivation
            {
                get { return true; }
            }
        }
    }
}
