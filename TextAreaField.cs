using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>Caption plus a rounded, multiline text box for notes.</summary>
    internal sealed class TextAreaField : Control
    {
        public const int CaptionHeight = 16;
        public const int CaptionGap = 6;
        public const int InputHeight = 78;
        public const int TotalHeight = CaptionHeight + CaptionGap + InputHeight;

        private readonly TextBox input;
        private string caption = string.Empty;
        private bool hovered;
        private bool invalid;

        public TextAreaField()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Size = new Size(340, TotalHeight);

            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.Font = Theme.InputFont;
            input.ForeColor = Theme.Ink;
            input.BackColor = Theme.Surface;
            input.Multiline = true;
            input.ScrollBars = ScrollBars.Vertical;
            input.AcceptsReturn = true;
            input.TextChanged += (s, e) =>
            {
                if (invalid)
                {
                    invalid = false;
                }

                Invalidate();
                OnTextChanged(EventArgs.Empty);
            };
            input.Enter += (s, e) => Invalidate();
            input.Leave += (s, e) => Invalidate();

            Controls.Add(input);
        }

        public string Caption
        {
            get { return caption; }
            set
            {
                caption = value ?? string.Empty;
                Invalidate();
            }
        }

        public int CurrentTotalHeight
        {
            get { return TotalHeight; }
        }

        public bool IsInvalid
        {
            get { return invalid; }
            set
            {
                if (invalid == value)
                {
                    return;
                }

                invalid = value;
                Invalidate();
            }
        }

        public TextBox Input
        {
            get { return input; }
        }

        public override string Text
        {
            get { return input == null ? string.Empty : input.Text; }
            set
            {
                if (input != null && input.Text != (value ?? string.Empty))
                {
                    input.Text = value ?? string.Empty;
                }
            }
        }

        public void FocusInput()
        {
            if (input != null)
            {
                input.Focus();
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

            input.SetBounds(
                12,
                CaptionHeight + CaptionGap + 8,
                Math.Max(20, Width - 24),
                Math.Max(20, InputHeight - 16));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Canvas))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            if (caption.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    caption,
                    Theme.FieldLabelFont,
                    new Rectangle(2, 0, Math.Max(10, Width - 4), CaptionHeight),
                    invalid ? Theme.Danger : Theme.InkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            RectangleF bounds = new RectangleF(
                0.5f,
                CaptionHeight + CaptionGap + 0.5f,
                Width - 1.5f,
                InputHeight - 1.5f);

            bool focused = input != null && input.Focused;
            Color border = invalid
                ? Theme.Danger
                : (focused ? Theme.Primary : (hovered ? Theme.BorderStrong : Theme.Border));

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusField))
            {
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                {
                    g.FillPath(fill, path);
                }

                using (Pen pen = new Pen(border, focused ? 1.7f : 1.1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
