using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// A tappable product tile for the POS grid: name, selling price and the
    /// remaining stock. Out-of-stock items are muted and cannot be clicked.
    /// </summary>
    internal sealed class ProductCard : Control
    {
        private const float Pad = 14f;
        private const int LowPillWidth = 50;
        private const int LowPillHeight = 18;

        private Product product;
        private bool hovered;
        private string highlightTerm = string.Empty;

        public ProductCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Canvas;
            Size = new Size(176, 118);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public Product Product
        {
            get { return product; }
            set
            {
                product = value;
                Cursor = IsOutOfStock ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        private bool IsOutOfStock
        {
            get { return product == null || product.CurrentStock <= 0; }
        }

        /// <summary>Search text whose matches are tinted in the product name.</summary>
        public string HighlightTerm
        {
            get { return highlightTerm; }
            set
            {
                highlightTerm = value ?? string.Empty;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (!IsOutOfStock)
            {
                hovered = true;
                Invalidate();
            }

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
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (SolidBrush backdrop = new SolidBrush(BackColor))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            RectangleF body = new RectangleF(2f, 2f, Width - 4f, Height - 4f);

            if (body.Width <= 4f || body.Height <= 4f)
            {
                return;
            }

            Theme.PaintShadow(g, body, Theme.RadiusCard, 3);

            bool outOfStock = IsOutOfStock;
            Color fill = outOfStock ? Theme.Sunken : Theme.Surface;
            Color border = outOfStock
                ? Theme.Border
                : (hovered ? Theme.Primary : Theme.Border);

            using (GraphicsPath path = Theme.RoundedPath(body, Theme.RadiusCard))
            {
                using (SolidBrush brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }

                using (Pen pen = new Pen(border, hovered && !outOfStock ? 1.6f : 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (product == null)
            {
                return;
            }

            Color ink = outOfStock ? Theme.InkFaint : Theme.Ink;
            Color muted = outOfStock ? Theme.InkFaint : Theme.InkMuted;

            Rectangle nameBounds = new Rectangle(
                (int)(body.X + Pad),
                (int)(body.Y + 12f),
                Math.Max(10, (int)(body.Width - (Pad * 2))),
                38);

            if (highlightTerm.Length > 0)
            {
                ProductSearch.DrawHighlightedWrappedText(
                    g,
                    product.ProductName,
                    Theme.InputFont,
                    nameBounds,
                    ink,
                    outOfStock ? ink : Theme.Primary,
                    outOfStock ? Theme.Sunken : Theme.AccentTint,
                    highlightTerm);
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    product.ProductName,
                    Theme.InputFont,
                    nameBounds,
                    ink,
                    TextFormatFlags.Left | TextFormatFlags.Top |
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding);
            }

            TextRenderer.DrawText(
                g,
                Money.Format(product.SellingPrice),
                Theme.DisplayFont,
                new Rectangle(
                    (int)(body.X + Pad),
                    (int)(body.Y + 54f),
                    Math.Max(10, (int)(body.Width - (Pad * 2))),
                    30),
                outOfStock ? Theme.InkFaint : Theme.Primary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle stockBounds = new Rectangle(
                (int)(body.X + Pad),
                (int)(body.Bottom - 32f),
                Math.Max(10, (int)(body.Width - (Pad * 2) - LowPillWidth - 8f)),
                20);

            TextRenderer.DrawText(
                g,
                outOfStock ? "Out of stock" : product.StockLabel,
                Theme.CaptionFont,
                stockBounds,
                outOfStock ? Theme.Danger : muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (!outOfStock && product.IsLowStock)
            {
                Rectangle pill = new Rectangle(
                    (int)(body.Right - Pad - LowPillWidth),
                    (int)(body.Bottom - 32f),
                    LowPillWidth,
                    LowPillHeight);

                using (GraphicsPath pillPath = Theme.RoundedPath(pill, LowPillHeight / 2f))
                using (SolidBrush pillBrush = new SolidBrush(Theme.DangerTint))
                {
                    g.FillPath(pillBrush, pillPath);
                }

                TextRenderer.DrawText(
                    g,
                    "Low",
                    Theme.CaptionFont,
                    pill,
                    Theme.Danger,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            }
        }
    }
}
