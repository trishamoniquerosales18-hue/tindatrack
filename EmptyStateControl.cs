using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>A centred icon and message for empty grids and lists.</summary>
    internal sealed class EmptyStateControl : Control
    {
        private string message = string.Empty;
        private string hint = string.Empty;
        private AppIcon icon = AppIcon.Box;
        private Color accent = Theme.InkFaint;
        private Color tint = Theme.Sunken;

        public EmptyStateControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            TabStop = false;
        }

        public string Message
        {
            get { return message; }
            set
            {
                message = value ?? string.Empty;
                Invalidate();
            }
        }

        public string Hint
        {
            get { return hint; }
            set
            {
                hint = value ?? string.Empty;
                Invalidate();
            }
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

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Surface))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            int centreX = Width / 2;
            int centreY = Height / 2;

            const int circle = 66;
            Rectangle chip = new Rectangle(centreX - (circle / 2), centreY - 76, circle, circle);

            using (SolidBrush fill = new SolidBrush(tint))
            {
                g.FillEllipse(fill, chip);
            }

            IconPainter.Draw(
                g,
                icon,
                new RectangleF(chip.X + 18f, chip.Y + 18f, 30f, 30f),
                accent,
                1.6f);

            TextRenderer.DrawText(
                g,
                message,
                Theme.CardTitleFont,
                new Rectangle(20, chip.Bottom + 16, Math.Max(40, Width - 40), 28),
                Theme.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            if (hint.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    hint,
                    Theme.SubtitleFont,
                    new Rectangle(20, chip.Bottom + 46, Math.Max(40, Width - 40), 40),
                    Theme.InkMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
        }
    }
}
