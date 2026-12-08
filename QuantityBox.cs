using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Small rounded quantity field used by the POS cart. It accepts digits
    /// only, selects its text when focused, and reports commits on Enter or
    /// when focus leaves the field.
    /// </summary>
    internal sealed class QuantityBox : Control
    {
        private const int Radius = 9;
        private const int InnerPad = 6;

        private readonly TextBox input;
        private string committedText = "1";
        private bool sanitizing;

        public QuantityBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Theme.Sunken;
            Font = Theme.FieldLabelFont;
            Cursor = Cursors.IBeam;
            Size = new Size(56, 26);

            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.BackColor = Theme.Sunken;
            input.ForeColor = Theme.Ink;
            input.Font = Theme.FieldLabelFont;
            input.TextAlign = HorizontalAlignment.Center;
            input.MaxLength = 5;
            input.Text = "1";
            input.KeyPress += InputKeyPress;
            input.KeyDown += InputKeyDown;
            input.TextChanged += InputTextChanged;
            input.Enter += InputEnter;
            input.Leave += InputLeave;
            input.Click += InputClick;

            Controls.Add(input);
        }

        /// <summary>Raised when Enter is pressed or the field loses focus.</summary>
        public event EventHandler CommitRequested;

        /// <summary>Raised when Esc restores the last committed value.</summary>
        public event EventHandler CancelRequested;

        public override string Text
        {
            get { return input == null ? string.Empty : input.Text; }
            set
            {
                if (input == null)
                {
                    return;
                }

                string next = DigitsOnly(value);
                if (input.Text != next)
                {
                    input.Text = next;
                }
            }
        }

        public void SetValue(int value)
        {
            committedText = value.ToString();
            Text = committedText;
        }

        public void FocusInput()
        {
            if (input == null || IsDisposed || !IsHandleCreated || !Visible)
            {
                return;
            }

            input.Visible = true;
            input.Focus();
            input.SelectAll();
        }

        public void ResetToCommitted()
        {
            if (input == null)
            {
                return;
            }

            input.Text = committedText;
            input.SelectAll();
        }

        private void InputKeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar))
            {
                return;
            }

            if (e.KeyChar < '0' || e.KeyChar > '9')
            {
                e.Handled = true;
            }
        }

        private void InputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Raise(CommitRequested);

                if (!IsDisposed && input != null && input.Focused)
                {
                    input.SelectAll();
                }
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ResetToCommitted();
                Raise(CancelRequested);
            }
        }

        private void InputTextChanged(object sender, EventArgs e)
        {
            if (sanitizing || input == null)
            {
                return;
            }

            string digits = DigitsOnly(input.Text);

            if (digits == input.Text)
            {
                return;
            }

            int caret = Math.Min(input.SelectionStart, digits.Length);

            sanitizing = true;
            input.Text = digits;
            input.SelectionStart = caret;
            sanitizing = false;
        }

        private void InputEnter(object sender, EventArgs e)
        {
            input.SelectAll();
            Invalidate();
        }

        private void InputLeave(object sender, EventArgs e)
        {
            Invalidate();

            if (IsDisposed ||
                Disposing ||
                !IsHandleCreated ||
                !Visible ||
                Parent == null ||
                Parent.IsDisposed)
            {
                return;
            }

            Raise(CommitRequested);
        }

        private void InputClick(object sender, EventArgs e)
        {
            input.SelectAll();
        }

        private static string DigitsOnly(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c >= '0' && c <= '9')
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInput();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutInput();
        }

        private void LayoutInput()
        {
            if (input == null)
            {
                return;
            }

            int height = input.PreferredHeight;
            int width = Math.Max(20, Width - (InnerPad * 2));
            int top = Math.Max(0, (Height - height) / 2);

            input.SetBounds(InnerPad, top, width, height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (input != null && input.Visible)
            {
                input.Focus();
                input.SelectAll();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Color behind = Parent != null ? Parent.BackColor : Theme.Surface;

            using (SolidBrush backdrop = new SolidBrush(behind))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            RectangleF bounds = new RectangleF(
                0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Radius))
            {
                using (SolidBrush fill = new SolidBrush(Theme.Sunken))
                {
                    g.FillPath(fill, path);
                }

                Color border = input != null && input.Focused
                    ? Theme.Primary
                    : Theme.Border;

                using (Pen pen = new Pen(border, input != null && input.Focused ? 1.4f : 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
