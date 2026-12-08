using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// One of the dashboard summary cards: a tinted icon chip, a quiet title, a
    /// big number and a footnote. Shadows and the card surface come from Theme so
    /// every card on the page lines up with the rest of the design system.
    /// </summary>
    internal sealed class StatCard : Control
    {
        private const float Pad = 20f;
        private const float ChipSize = 40f;
        private const float ChipRadius = 12f;

        /// <summary>Height of the visible white surface, excluding the shadow margin.</summary>
        public const int BodyHeight = 140;

        /// <summary>Height to give the control so the shadow has room to breathe.</summary>
        public const int ControlHeight = BodyHeight + (Theme.ShadowPad * 2);

        private string titleText = string.Empty;
        private string valueText = string.Empty;
        private string noteText = string.Empty;
        private AppIcon icon = AppIcon.None;
        private Color accent = Theme.Primary;
        private Color tint = Theme.PrimaryTint;

        public StatCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Canvas;
            Font = Theme.CardTitleFont;
            TabStop = false;
        }

        public string Title
        {
            get { return titleText; }
            set
            {
                titleText = value ?? string.Empty;
                Invalidate();
            }
        }

        public string Value
        {
            get { return valueText; }
            set
            {
                valueText = value ?? string.Empty;
                Invalidate();
            }
        }

        /// <summary>Small line under the number, e.g. "3 transactions".</summary>
        public string Note
        {
            get { return noteText; }
            set
            {
                noteText = value ?? string.Empty;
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

        /// <summary>Colour of the glyph inside the chip.</summary>
        public Color Accent
        {
            get { return accent; }
            set
            {
                accent = value;
                Invalidate();
            }
        }

        /// <summary>Background of the chip.</summary>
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

            using (SolidBrush backdrop = new SolidBrush(BackColor))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            RectangleF body = new RectangleF(
                Theme.ShadowPad,
                Theme.ShadowPad,
                Width - (Theme.ShadowPad * 2),
                Height - (Theme.ShadowPad * 2));

            if (body.Width <= 2f || body.Height <= 2f)
            {
                return;
            }

            Theme.PaintShadow(g, body, Theme.RadiusCard, 5);
            Theme.PaintCard(g, body, Theme.RadiusCard);

            // Icon chip -------------------------------------------------------
            RectangleF chip = new RectangleF(body.X + Pad, body.Y + 18f, ChipSize, ChipSize);

            using (GraphicsPath chipPath = Theme.RoundedPath(chip, ChipRadius))
            using (SolidBrush chipBrush = new SolidBrush(tint))
            {
                g.FillPath(chipBrush, chipPath);
            }

            IconPainter.Draw(
                g,
                icon,
                RectangleF.Inflate(chip, -11f, -11f),
                accent,
                1.7f);

            // Title -----------------------------------------------------------
            Rectangle titleBounds = Rectangle.Round(new RectangleF(
                chip.Right + 12f,
                chip.Y,
                Math.Max(10f, body.Right - Pad - chip.Right - 12f),
                chip.Height));

            TextRenderer.DrawText(
                g,
                titleText,
                Theme.FieldLabelFont,
                titleBounds,
                Theme.InkMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            // Value -----------------------------------------------------------
            Rectangle valueBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 68f,
                Math.Max(10f, body.Width - (Pad * 2)),
                34f));

            TextRenderer.DrawText(
                g,
                valueText,
                Theme.DisplayFont,
                valueBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            // Footnote --------------------------------------------------------
            Rectangle noteBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 106f,
                Math.Max(10f, body.Width - (Pad * 2)),
                22f));

            TextRenderer.DrawText(
                g,
                noteText,
                Theme.CaptionFont,
                noteBounds,
                Theme.InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
