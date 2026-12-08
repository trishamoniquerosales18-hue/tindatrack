using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// One form row: a small caption stacked above a rounded input that carries a
    /// leading icon and an optional reveal-password toggle.
    ///
    /// The editor is a real, borderless TextBox so the caret, selection, clipboard
    /// and IME behaviour stay native. The caption is painted by this control rather
    /// than with a native cue banner (EM_SETCUEBANNER), which does not render on
    /// every Windows build.
    /// </summary>
    internal sealed class FieldBox : Control
    {
        public const int CaptionHeight = 18;
        public const int CaptionGap = 6;
        public const int InputHeight = 50;
        public const int TotalHeight = CaptionHeight + CaptionGap + InputHeight;

        /// <summary>Smaller variant used inside dense dialogs and side panels.</summary>
        public const int CompactCaptionHeight = 16;
        public const int CompactInputHeight = 42;
        public const int CompactTotalHeight = CompactCaptionHeight + CaptionGap + CompactInputHeight;

        private const int IconColumn = 42;
        private const int RevealColumn = 38;
        private const int RightPad = 12;
        private const float IconSize = 19f;
        private const float EyeSize = 17f;

        private readonly TextBox input;
        private readonly bool canRevealPassword;
        private bool hovered;
        private bool revealed;
        private bool invalid;
        private bool compact;
        private int captionHeight = CaptionHeight;
        private int inputHeight = InputHeight;
        private string caption = string.Empty;

        public FieldBox() : this(AppIcon.None, false)
        {
        }

        public FieldBox(AppIcon icon, bool isPassword)
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            Icon = icon;
            canRevealPassword = isPassword;
            BackColor = Color.Transparent;
            TabStop = false;
            Size = new Size(340, TotalHeight);
            Cursor = Cursors.IBeam;

            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.Font = Theme.InputFont;
            input.ForeColor = Theme.Ink;
            input.BackColor = Theme.Surface;
            input.TabStop = true;
            input.UseSystemPasswordChar = isPassword;
            input.TextChanged += OnInputTextChanged;
            input.Enter += OnInputFocusChanged;
            input.Leave += OnInputFocusChanged;

            Controls.Add(input);
        }

        /// <summary>Leading glyph drawn inside the input.</summary>
        public AppIcon Icon { get; set; }

        /// <summary>Small label stacked above the input.</summary>
        public string Caption
        {
            get { return caption; }
            set
            {
                caption = value ?? string.Empty;
                Invalidate();
            }
        }

        /// <summary>Switches the row to the red "needs attention" treatment.</summary>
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

        /// <summary>
        /// Shrinks the caption and input so more rows fit in a dialog. Existing
        /// auth screens keep the roomy default.
        /// </summary>
        public bool Compact
        {
            get { return compact; }
            set
            {
                if (compact == value)
                {
                    return;
                }

                compact = value;
                captionHeight = value ? CompactCaptionHeight : CaptionHeight;
                inputHeight = value ? CompactInputHeight : InputHeight;
                Height = CurrentTotalHeight;
                LayoutInput();
                Invalidate();
            }
        }

        /// <summary>Height this row needs, respecting <see cref="Compact"/>.</summary>
        public int CurrentTotalHeight
        {
            get { return captionHeight + CaptionGap + inputHeight; }
        }

        /// <summary>The hosted editor, for settings the wrapper does not forward.</summary>
        public TextBox Input
        {
            get { return input; }
        }

        public override string Text
        {
            get { return input == null ? string.Empty : input.Text; }
            set
            {
                if (input == null)
                {
                    return;
                }

                string next = value ?? string.Empty;
                if (input.Text != next)
                {
                    input.Text = next;
                }
            }
        }

        public void Clear()
        {
            Text = string.Empty;
        }

        public void FocusInput()
        {
            if (input != null)
            {
                input.Focus();
                input.SelectAll();
            }
        }

        private int InputTop
        {
            get { return captionHeight + CaptionGap; }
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

            int left = IconColumn;
            int right = canRevealPassword ? RevealColumn + RightPad : RightPad;
            int width = Math.Max(20, Width - left - right);
            int height = input.PreferredHeight;
            int top = InputTop + Math.Max(0, (inputHeight - height) / 2);

            input.SetBounds(left, top, width, height);
        }

        private void OnInputTextChanged(object sender, EventArgs e)
        {
            if (invalid)
            {
                invalid = false;
            }

            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        private void OnInputFocusChanged(object sender, EventArgs e)
        {
            Invalidate();
        }

        private void ToggleReveal()
        {
            revealed = !revealed;
            input.UseSystemPasswordChar = !revealed;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            FocusInput();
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            bool inInput = e.Y >= InputTop;

            if (inInput && canRevealPassword && e.X >= Width - RevealColumn)
            {
                ToggleReveal();
                return;
            }

            FocusInput();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Surface))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            if (caption.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    caption,
                    Theme.FieldLabelFont,
                    new Rectangle(2, 0, Math.Max(10, Width - 4), captionHeight),
                    invalid ? Theme.Danger : Theme.InkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            bool focused = input != null && input.Focused;

            Color border;
            Color glyph;
            if (invalid)
            {
                border = Theme.Danger;
                glyph = Theme.Danger;
            }
            else if (focused)
            {
                border = Theme.Primary;
                glyph = Theme.Primary;
            }
            else
            {
                border = hovered ? Theme.BorderStrong : Theme.Border;
                glyph = Theme.InkFaint;
            }

            RectangleF bounds = new RectangleF(0.5f, InputTop + 0.5f, Width - 1.5f, inputHeight - 1.5f);
            float eyeCenterY = InputTop + (inputHeight / 2f);

            if (focused)
            {
                using (GraphicsPath ring = Theme.RoundedPath(RectangleF.Inflate(bounds, 2f, 2f), Theme.RadiusField + 2f))
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(30, border)))
                {
                    g.FillPath(glow, ring);
                }
            }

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

            if (Icon != AppIcon.None)
            {
                IconPainter.Draw(
                    g,
                    Icon,
                    new RectangleF(14f, eyeCenterY - (IconSize / 2f), IconSize, IconSize),
                    glyph,
                    1.5f);
            }

            if (canRevealPassword && !string.IsNullOrEmpty(Text))
            {
                IconPainter.Draw(
                    g,
                    revealed ? AppIcon.EyeOff : AppIcon.Eye,
                    new RectangleF(Width - RevealColumn + 8f, eyeCenterY - (EyeSize / 2f), EyeSize, EyeSize),
                    hovered ? Theme.InkMuted : Theme.InkFaint,
                    1.4f);
            }
        }
    }
}
