using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    public enum MessageKind
    {
        None,
        Error,
        Success,
        Info
    }

    /// <summary>
    /// Inline feedback strip that replaces the old modal MessageBox popups.
    /// Sits inside the card so the message appears next to what caused it.
    /// </summary>
    public sealed class MessageStrip : Control
    {
        private const int PadX = 14;
        private const int PadY = 12;
        private const float IconSize = 18f;
        private const int IconGap = 10;
        private const int MinHeight = 44;

        private MessageKind kind = MessageKind.None;

        public MessageStrip()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Font = Theme.SubtitleFont;
            ForeColor = Theme.Ink;
            Visible = false;
            TabStop = false;
        }

        public MessageKind Kind
        {
            get { return kind; }
        }

        public void SetMessage(MessageKind newKind, string text)
        {
            kind = newKind;
            Text = text ?? string.Empty;

            if (kind == MessageKind.None || Text.Length == 0)
            {
                kind = MessageKind.None;
                Text = string.Empty;
                Visible = false;
                return;
            }

            Visible = true;
            Height = MeasureHeight();
            Invalidate();
        }

        public void Clear()
        {
            kind = MessageKind.None;
            Text = string.Empty;
            Visible = false;
        }

        private int MeasureHeight()
        {
            int textWidth = Math.Max(60, Width - (PadX * 2) - (int)IconSize - IconGap);

            Size measured = TextRenderer.MeasureText(
                Text,
                Font,
                new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            return Math.Max(MinHeight, measured.Height + (PadY * 2));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (kind != MessageKind.None && Text.Length > 0)
            {
                Height = MeasureHeight();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Surface))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            Color tint;
            Color edge;
            Color ink;
            AppIcon glyph;

            switch (kind)
            {
                case MessageKind.Error:
                    tint = Theme.DangerTint;
                    edge = Color.FromArgb(252, 202, 202);
                    ink = Theme.Danger;
                    glyph = AppIcon.Warning;
                    break;

                case MessageKind.Success:
                    tint = Theme.SuccessTint;
                    edge = Color.FromArgb(187, 247, 208);
                    ink = Theme.Success;
                    glyph = AppIcon.Check;
                    break;

                default:
                    tint = Theme.InfoTint;
                    edge = Color.FromArgb(153, 246, 228);
                    ink = Theme.Info;
                    glyph = AppIcon.Info;
                    break;
            }

            RectangleF bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusStrip))
            {
                using (SolidBrush fill = new SolidBrush(tint))
                {
                    g.FillPath(fill, path);
                }

                using (Pen pen = new Pen(edge, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            IconPainter.Draw(
                g,
                glyph,
                new RectangleF(PadX, (Height - IconSize) / 2f, IconSize, IconSize),
                ink,
                1.5f);

            Rectangle textBounds = new Rectangle(
                PadX + (int)IconSize + IconGap,
                PadY,
                Width - (PadX * 2) - (int)IconSize - IconGap,
                Height - (PadY * 2));

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                textBounds,
                ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}
