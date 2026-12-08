using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    public enum ButtonVariant
    {
        /// <summary>Solid brand fill. The one call to action on a screen.</summary>
        Primary,

        /// <summary>Quiet outlined button for secondary actions.</summary>
        Secondary,

        /// <summary>Text-only button for tertiary actions.</summary>
        Ghost,

        /// <summary>Sidebar navigation item: flat, highlights when active.</summary>
        Nav,

        /// <summary>Pill-shaped filter chip; use <see cref="Active"/> for the selected chip.</summary>
        Chip,

        /// <summary>
        /// Pill-shaped filter chip that fills with the brand colour when
        /// <see cref="Active"/>. Used by the POS category row and the customer
        /// credit filters so the selected option stands out clearly.
        /// </summary>
        ChipFilter,

        /// <summary>Quiet destructive action rendered in the danger colour.</summary>
        Danger,

        /// <summary>Solid destructive action for the final step of a delete flow.</summary>
        DangerSolid
    }

    /// <summary>
    /// The single button used across the app: rounded corners, animated
    /// hover/press states, an optional leading icon and a spinner for work in
    /// progress.
    ///
    /// Derives from Button so AcceptButton, DialogResult and keyboard activation
    /// keep working unchanged.
    /// </summary>
    public sealed class RoundedButton : Button
    {
        private const int FrameMs = 16;
        private const float ColourEase = 0.28f;
        private const float SpinStep = 8f;
        private const int SettleTolerance = 2;

        private readonly Timer animator;

        private Color currentFill;
        private Color currentBorder;
        private Color currentText;
        private Color targetFill;
        private Color targetBorder;
        private Color targetText;

        private ButtonVariant variant;
        private bool primed;
        private bool hovered;
        private bool pressed;
        private bool isActive;
        private bool loading;
        private float spin;

        public RoundedButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Theme.Surface;
            ForeColor = Color.White;
            Font = Theme.ButtonFont;
            Cursor = Cursors.Hand;

            variant = ButtonVariant.Primary;
            CornerRadius = Theme.RadiusButton;
            Icon = AppIcon.None;
            IconSize = 17;

            animator = new Timer();
            animator.Interval = FrameMs;
            animator.Tick += OnFrame;

            SyncTargets();
        }

        [DefaultValue(ButtonVariant.Primary)]
        public ButtonVariant Variant
        {
            get { return variant; }
            set
            {
                if (variant == value)
                {
                    return;
                }

                variant = value;
                SyncTargets();
            }
        }

        [DefaultValue(0)]
        public int CornerRadius { get; set; }

        /// <summary>Marks the current item in a Nav group.</summary>
        [DefaultValue(false)]
        public bool Active
        {
            get { return isActive; }
            set
            {
                if (isActive == value)
                {
                    return;
                }

                isActive = value;
                SyncTargets();
            }
        }

        /// <summary>Swaps the caption for a spinner and ignores clicks until cleared.</summary>
        [DefaultValue(false)]
        public bool IsLoading
        {
            get { return loading; }
            set
            {
                if (loading == value)
                {
                    return;
                }

                loading = value;
                Cursor = loading ? Cursors.WaitCursor : Cursors.Hand;
                SyncTargets();
                Invalidate();
            }
        }

        public AppIcon Icon { get; set; }

        [DefaultValue(17)]
        public int IconSize { get; set; }

        // --- animation ------------------------------------------------------

        private void SyncTargets()
        {
            if (animator == null)
            {
                return;
            }

            Color fill;
            Color border;
            Color text;
            ResolveColours(out fill, out border, out text);

            targetFill = fill;
            targetBorder = border;
            targetText = text;

            if (!primed)
            {
                primed = true;
                currentFill = fill;
                currentBorder = border;
                currentText = text;
            }

            bool needsFrames =
                loading ||
                currentFill != targetFill ||
                currentBorder != targetBorder ||
                currentText != targetText;

            if (needsFrames && !animator.Enabled)
            {
                animator.Start();
            }
        }

        private void OnFrame(object sender, EventArgs e)
        {
            bool busy = false;

            busy |= StepColour(ref currentFill, targetFill);
            busy |= StepColour(ref currentBorder, targetBorder);
            busy |= StepColour(ref currentText, targetText);

            if (loading)
            {
                spin = (spin + SpinStep) % 360f;
                busy = true;
            }

            if (busy)
            {
                Invalidate();
            }
            else
            {
                animator.Stop();
            }
        }

        private static bool StepColour(ref Color current, Color target)
        {
            if (current.ToArgb() == target.ToArgb())
            {
                return false;
            }

            int a = Step(current.A, target.A);
            int r = Step(current.R, target.R);
            int g = Step(current.G, target.G);
            int b = Step(current.B, target.B);

            bool arrived =
                Math.Abs(a - target.A) <= SettleTolerance &&
                Math.Abs(r - target.R) <= SettleTolerance &&
                Math.Abs(g - target.G) <= SettleTolerance &&
                Math.Abs(b - target.B) <= SettleTolerance;

            current = arrived ? target : Color.FromArgb(a, r, g, b);
            return !arrived;
        }

        private static int Step(int from, int to)
        {
            int delta = to - from;
            if (delta == 0)
            {
                return to;
            }

            int move = (int)Math.Round(delta * (double)ColourEase);
            if (move == 0)
            {
                move = Math.Sign(delta);
            }

            return from + move;
        }

        private void ResolveColours(out Color fill, out Color border, out Color text)
        {
            if (!Enabled)
            {
                fill = variant == ButtonVariant.Nav ? Color.Transparent : Theme.Sunken;
                border = variant == ButtonVariant.Nav ? Color.Transparent : Theme.Border;
                text = Theme.InkFaint;
                return;
            }

            switch (variant)
            {
                case ButtonVariant.Secondary:
                    fill = hovered || pressed ? Theme.Sunken : Theme.Surface;
                    border = hovered || pressed ? Theme.BorderStrong : Theme.Border;
                    text = Theme.Ink;
                    return;

                case ButtonVariant.Ghost:
                    fill = pressed
                        ? Theme.PrimaryTint
                        : (hovered ? Color.FromArgb(255, 247, 237) : Color.Transparent);
                    border = Color.Transparent;
                    text = Theme.Primary;
                    return;

                case ButtonVariant.Nav:
                    if (isActive)
                    {
                        fill = Theme.PrimaryTint;
                        border = Color.Transparent;
                        text = Theme.Primary;
                    }
                    else if (pressed || hovered)
                    {
                        fill = Theme.Sunken;
                        border = Color.Transparent;
                        text = Theme.Ink;
                    }
                    else
                    {
                        fill = Color.Transparent;
                        border = Color.Transparent;
                        text = Theme.InkMuted;
                    }

                    return;

                case ButtonVariant.Chip:
                    if (isActive)
                    {
                        fill = Theme.PrimaryTint;
                        border = Theme.Primary;
                        text = Theme.Primary;
                    }
                    else if (pressed || hovered)
                    {
                        fill = Theme.Sunken;
                        border = Theme.BorderStrong;
                        text = Theme.Ink;
                    }
                    else
                    {
                        fill = Theme.Surface;
                        border = Theme.Border;
                        text = Theme.InkMuted;
                    }

                    return;

                case ButtonVariant.ChipFilter:
                    if (isActive)
                    {
                        fill = Theme.Primary;
                        border = Theme.Primary;
                        text = Color.White;
                    }
                    else if (pressed || hovered)
                    {
                        fill = Theme.PrimaryTint;
                        border = Theme.Primary;
                        text = Theme.Primary;
                    }
                    else
                    {
                        fill = Theme.Sunken;
                        border = Theme.BorderStrong;
                        text = Theme.InkMuted;
                    }

                    return;

                case ButtonVariant.Danger:
                    fill = pressed || hovered ? Theme.DangerTint : Color.Transparent;
                    border = Color.Transparent;
                    text = Theme.Danger;
                    return;

                case ButtonVariant.DangerSolid:
                    fill = pressed
                        ? ControlPaint.Dark(Theme.Danger, 0.18f)
                        : (hovered ? ControlPaint.Dark(Theme.Danger, 0.08f) : Theme.Danger);
                    border = fill;
                    text = Color.White;
                    return;

                default:
                    fill = pressed ? Theme.PrimaryPressed : (hovered ? Theme.PrimaryHover : Theme.Primary);
                    border = fill;
                    text = Color.White;
                    return;
            }
        }

        // --- painting -------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // Paint the surroundings first so rounded corners blend with whatever
            // sits behind the button.
            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Canvas))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            RectangleF bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, CornerRadius))
            {
                if (currentFill.A > 0)
                {
                    using (SolidBrush brush = new SolidBrush(currentFill))
                    {
                        g.FillPath(brush, path);
                    }
                }

                if (currentBorder.A > 0)
                {
                    using (Pen pen = new Pen(currentBorder, 1.2f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            if (Focused && Enabled && ShowFocusCues && !loading)
            {
                RectangleF ring = RectangleF.Inflate(bounds, -2.5f, -2.5f);
                using (GraphicsPath path = Theme.RoundedPath(ring, Math.Max(2f, CornerRadius - 2f)))
                using (Pen pen = new Pen(Color.FromArgb(110, Theme.Accent), 2f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (loading)
            {
                PaintSpinner(g);
                return;
            }

            PaintContent(g);
        }

        private void PaintSpinner(Graphics g)
        {
            float size = Math.Min(18f, Math.Min(Width, Height) - 14f);
            if (size < 8f)
            {
                size = 8f;
            }

            RectangleF rect = new RectangleF(
                (Width - size) / 2f,
                (Height - size) / 2f,
                size,
                size);

            using (Pen track = new Pen(Color.FromArgb(70, currentText), 2.4f))
            {
                g.DrawEllipse(track, rect);
            }

            using (Pen arc = new Pen(currentText, 2.4f))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, rect, spin, 100f);
            }
        }

        private void PaintContent(Graphics g)
        {
            Rectangle content = new Rectangle(
                Padding.Left,
                Padding.Top,
                Width - Padding.Horizontal,
                Height - Padding.Vertical);

            if (Icon != AppIcon.None)
            {
                float size = IconSize;
                IconPainter.Draw(
                    g,
                    Icon,
                    new RectangleF(content.X + 2f, content.Y + ((content.Height - size) / 2f), size, size),
                    currentText,
                    1.5f);

                content.X += (int)size + 10;
                content.Width -= (int)size + 10;
            }

            if (content.Width <= 0 || string.IsNullOrEmpty(Text))
            {
                return;
            }

            TextRenderer.DrawText(g, Text, Font, content, currentText, FlagsFor(TextAlign));
        }

        private static TextFormatFlags FlagsFor(ContentAlignment align)
        {
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

            switch (align)
            {
                case ContentAlignment.MiddleLeft:
                case ContentAlignment.TopLeft:
                case ContentAlignment.BottomLeft:
                    flags |= TextFormatFlags.Left;
                    break;
                case ContentAlignment.MiddleRight:
                case ContentAlignment.TopRight:
                case ContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Right;
                    break;
                default:
                    flags |= TextFormatFlags.HorizontalCenter;
                    break;
            }

            switch (align)
            {
                case ContentAlignment.TopLeft:
                case ContentAlignment.TopCenter:
                case ContentAlignment.TopRight:
                    flags |= TextFormatFlags.Top;
                    break;
                case ContentAlignment.BottomLeft:
                case ContentAlignment.BottomCenter:
                case ContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Bottom;
                    break;
                default:
                    flags |= TextFormatFlags.VerticalCenter;
                    break;
            }

            return flags;
        }

        // --- input ----------------------------------------------------------

        protected override void OnClick(EventArgs e)
        {
            if (loading)
            {
                return;
            }

            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            SyncTargets();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            pressed = false;
            SyncTargets();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            pressed = true;
            SyncTargets();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            pressed = false;
            SyncTargets();
            base.OnMouseUp(mevent);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            SyncTargets();
            base.OnEnabledChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && animator != null)
            {
                animator.Stop();
                animator.Tick -= OnFrame;
                animator.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
