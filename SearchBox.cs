using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Rounded search field with a leading magnifier and a painted placeholder.
    /// The native TextBox is only shown while it has focus or text so the
    /// placeholder can sit underneath without a grey rectangle over it.
    /// </summary>
    internal sealed class SearchBox : Control
    {
        private const int IconColumn = 42;
        private const int RightPad = 14;
        private const int ClearSize = 22;
        private const int ClearGap = 6;
        private const float IconSize = 18f;

        private readonly TextBox input;
        private bool hovered;
        private bool clearHovered;
        private bool invalid;
        private string placeholder = "Search...";

        public SearchBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Font = Theme.InputFont;
            Size = new Size(320, 42);
            Cursor = Cursors.IBeam;

            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.Font = Theme.InputFont;
            input.ForeColor = Theme.Ink;
            input.BackColor = Theme.Surface;
            input.Visible = false;
            input.TextChanged += OnInputTextChanged;
            input.Enter += OnInputFocusChanged;
            input.Leave += OnInputFocusChanged;

            Controls.Add(input);
        }

        public string Placeholder
        {
            get { return placeholder; }
            set
            {
                placeholder = value ?? string.Empty;
                Invalidate();
            }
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
            if (input == null)
            {
                return;
            }

            input.Visible = true;
            input.Focus();
            input.SelectAll();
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
            int clearSpace = HasClearButton ? ClearSize + ClearGap : 0;
            int width = Math.Max(20, Width - IconColumn - RightPad - clearSpace);
            int top = Math.Max(0, (Height - height) / 2);

            input.SetBounds(IconColumn, top, width, height);
        }

        private bool HasClearButton
        {
            get { return input != null && input.Text.Length > 0; }
        }

        private Rectangle ClearBounds
        {
            get
            {
                int x = Width - RightPad - ClearSize;
                int y = (Height - ClearSize) / 2;

                return new Rectangle(x, y, ClearSize, ClearSize);
            }
        }

        private void OnInputTextChanged(object sender, EventArgs e)
        {
            if (invalid)
            {
                invalid = false;
            }

            if (!HasClearButton)
            {
                clearHovered = false;
                Cursor = Cursors.IBeam;
            }

            LayoutInput();
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        private void OnInputFocusChanged(object sender, EventArgs e)
        {
            if (input.Focused)
            {
                input.Visible = true;
            }
            else if (input.Text.Length == 0)
            {
                input.Visible = false;
            }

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
            clearHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool overClear = HasClearButton && ClearBounds.Contains(e.Location);

            if (overClear != clearHovered)
            {
                clearHovered = overClear;
                Cursor = overClear ? Cursors.Hand : Cursors.IBeam;
                Invalidate();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (HasClearButton && ClearBounds.Contains(e.Location))
            {
                Clear();
                FocusInput();
                base.OnMouseDown(e);
                return;
            }

            FocusInput();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Canvas))
            {
                g.FillRectangle(backdrop, ClientRectangle);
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

            RectangleF bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            if (focused)
            {
                using (GraphicsPath ring = Theme.RoundedPath(
                    RectangleF.Inflate(bounds, 2f, 2f), Theme.RadiusField + 2f))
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

            IconPainter.Draw(
                g,
                AppIcon.Search,
                new RectangleF(14f, (Height - IconSize) / 2f, IconSize, IconSize),
                glyph,
                1.5f);

            if (input != null && !focused && input.Text.Length == 0 && placeholder.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    placeholder,
                    Theme.InputFont,
                    new Rectangle(IconColumn, 0, Math.Max(10, Width - IconColumn - RightPad), Height),
                    Theme.InkFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            if (HasClearButton)
            {
                Rectangle clear = ClearBounds;

                if (clearHovered)
                {
                    using (SolidBrush fill = new SolidBrush(Theme.Sunken))
                    {
                        g.FillEllipse(fill, clear);
                    }
                }

                float glyphSize = 10f;
                IconPainter.Draw(
                    g,
                    AppIcon.Close,
                    new RectangleF(
                        clear.X + ((clear.Width - glyphSize) / 2f),
                        clear.Y + ((clear.Height - glyphSize) / 2f),
                        glyphSize,
                        glyphSize),
                    clearHovered ? Theme.Primary : Theme.InkMuted,
                    1.6f);
            }
        }
    }
}
