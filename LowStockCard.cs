using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    internal sealed class LowStockReorderEventArgs : EventArgs
    {
        public LowStockReorderEventArgs(LowStockItem item)
        {
            Item = item;
        }

        public LowStockItem Item { get; private set; }
    }

    /// <summary>
    /// Dashboard card that lists products at or below their reorder level and
    /// offers a one-click Reorder action that opens Stock In with the product
    /// already selected.
    /// </summary>
    internal sealed class LowStockCard : Control
    {
        private const float Pad = 22f;
        private const int RowHeight = 46;
        private const int HeaderHeight = 70;
        private const int ReorderWidth = 76;
        private const int ReorderHeight = 28;

        private readonly List<LowStockItem> items = new List<LowStockItem>();

        private string titleText = "Low stock alerts";
        private int hoverRow = -1;
        private bool hoverReorder;

        public LowStockCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Canvas;
            TabStop = false;
        }

        public event EventHandler<LowStockReorderEventArgs> ReorderRequested;

        public string Title
        {
            get { return titleText; }
            set
            {
                titleText = value ?? string.Empty;
                Invalidate();
            }
        }

        public void SetItems(IEnumerable<LowStockItem> source)
        {
            items.Clear();

            if (source != null)
            {
                foreach (LowStockItem item in source)
                {
                    if (item != null)
                    {
                        items.Add(item);
                    }
                }
            }

            hoverRow = -1;
            hoverReorder = false;
            Invalidate();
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

            PaintHeader(g, body);

            RectangleF list = new RectangleF(
                body.X + Pad,
                body.Y + HeaderHeight,
                body.Width - (Pad * 2),
                body.Bottom - 14f - (body.Y + HeaderHeight));

            if (list.Height <= 4f)
            {
                return;
            }

            if (items.Count == 0)
            {
                PaintEmptyState(g, list);
                return;
            }

            int visible = Math.Min(
                items.Count,
                Math.Max(1, (int)(list.Height / RowHeight)));

            for (int i = 0; i < visible; i++)
            {
                PaintRow(g, list, items[i], list.Y + (i * RowHeight), i == visible - 1);
            }
        }

        private void PaintHeader(Graphics g, RectangleF body)
        {
            Rectangle titleBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 18f,
                Math.Max(10f, body.Width - (Pad * 2)),
                24f));

            TextRenderer.DrawText(
                g,
                titleText,
                Theme.CardTitleFont,
                titleBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            string caption = items.Count == 0
                ? "Nothing needs restocking"
                : (items.Count == 1
                    ? "1 product at reorder level"
                    : items.Count + " products at reorder level");

            Rectangle captionBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 42f,
                Math.Max(10f, body.Width - (Pad * 2)),
                18f));

            TextRenderer.DrawText(
                g,
                caption,
                Theme.CaptionFont,
                captionBounds,
                items.Count == 0 ? Theme.InkFaint : Theme.Primary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private void PaintRow(Graphics g, RectangleF list, LowStockItem item, float top, bool isLast)
        {
            bool hot = items.IndexOf(item) == hoverRow;

            if (hot)
            {
                RectangleF glow = new RectangleF(
                    list.X - 8f,
                    top + 1f,
                    list.Width + 16f,
                    RowHeight - 2f);

                using (GraphicsPath path = Theme.RoundedPath(glow, 10f))
                using (SolidBrush fill = new SolidBrush(Theme.Sunken))
                {
                    g.FillPath(fill, path);
                }
            }

            float textWidth = Math.Max(24f, list.Width - ReorderWidth - 12f);

            Rectangle nameBounds = Rectangle.Round(new RectangleF(
                list.X,
                top + 5f,
                textWidth,
                18f));

            TextRenderer.DrawText(
                g,
                item.ProductName,
                Theme.FieldLabelFont,
                nameBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            string meta = item.StockLabel;

            if (!string.IsNullOrWhiteSpace(item.SupplierName))
            {
                meta += "  \u00B7  " + item.SupplierName;
            }

            Rectangle metaBounds = Rectangle.Round(new RectangleF(
                list.X,
                top + 24f,
                textWidth,
                16f));

            TextRenderer.DrawText(
                g,
                meta,
                Theme.CaptionFont,
                metaBounds,
                item.CurrentStock <= 0 ? Theme.Danger : Theme.InkMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle button = new Rectangle(
                (int)(list.Right - ReorderWidth),
                (int)(top + ((RowHeight - ReorderHeight) / 2f)),
                ReorderWidth,
                ReorderHeight);

            bool hotButton = hot && hoverReorder;

            using (GraphicsPath path = Theme.RoundedPath(button, 9f))
            {
                using (SolidBrush fill = new SolidBrush(hotButton ? Theme.Primary : Theme.PrimaryTint))
                {
                    g.FillPath(fill, path);
                }
            }

            TextRenderer.DrawText(
                g,
                "Reorder",
                Theme.CaptionFont,
                button,
                hotButton ? Color.White : Theme.Primary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            if (isLast)
            {
                return;
            }

            using (Pen divider = new Pen(Theme.Border, 1f))
            {
                float y = top + RowHeight - 0.5f;
                g.DrawLine(divider, list.X, y, list.Right, y);
            }
        }

        private void PaintEmptyState(Graphics g, RectangleF list)
        {
            Rectangle headline = Rectangle.Round(new RectangleF(
                list.X,
                list.Y + (list.Height / 2f) - 22f,
                list.Width,
                24f));

            TextRenderer.DrawText(
                g,
                "Everything is well stocked",
                Theme.FieldLabelFont,
                headline,
                Theme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            Rectangle hint = Rectangle.Round(new RectangleF(
                list.X,
                headline.Bottom + 4f,
                list.Width,
                34f));

            TextRenderer.DrawText(
                g,
                "Products at or below their reorder level will appear here.",
                Theme.CaptionFont,
                hint,
                Theme.InkFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int row = RowAt(e.Location);
            bool overButton = row >= 0 && ReorderBounds(row).Contains(e.Location);

            if (row == hoverRow && overButton == hoverReorder)
            {
                return;
            }

            hoverRow = row;
            hoverReorder = overButton;
            Cursor = overButton ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (hoverRow != -1 || hoverReorder)
            {
                hoverRow = -1;
                hoverReorder = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            int row = RowAt(e.Location);

            if (row < 0 || !ReorderBounds(row).Contains(e.Location))
            {
                return;
            }

            EventHandler<LowStockReorderEventArgs> handler = ReorderRequested;

            if (handler != null)
            {
                handler(this, new LowStockReorderEventArgs(items[row]));
            }
        }

        private int RowAt(Point location)
        {
            RectangleF body = new RectangleF(
                Theme.ShadowPad,
                Theme.ShadowPad,
                Width - (Theme.ShadowPad * 2),
                Height - (Theme.ShadowPad * 2));

            float top = body.Y + HeaderHeight;

            if (location.Y < top)
            {
                return -1;
            }

            int row = (int)((location.Y - top) / RowHeight);
            int visible = Math.Min(items.Count, Math.Max(1, (int)((body.Bottom - 14f - top) / RowHeight)));

            return row >= 0 && row < visible ? row : -1;
        }

        private Rectangle ReorderBounds(int row)
        {
            RectangleF body = new RectangleF(
                Theme.ShadowPad,
                Theme.ShadowPad,
                Width - (Theme.ShadowPad * 2),
                Height - (Theme.ShadowPad * 2));

            float listRight = body.Right - Pad;
            float top = body.Y + HeaderHeight + (row * RowHeight);

            return new Rectangle(
                (int)(listRight - ReorderWidth),
                (int)(top + ((RowHeight - ReorderHeight) / 2f)),
                ReorderWidth,
                ReorderHeight);
        }
    }
}
