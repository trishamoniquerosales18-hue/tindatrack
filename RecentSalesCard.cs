using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// The newest sales, painted as rows instead of a DataGridView so the card
    /// keeps the same rounded, soft-shadowed look as the rest of the dashboard.
    /// </summary>
    internal sealed class RecentSalesCard : Control
    {
        private const float Pad = 22f;
        private const int RowHeight = 44;
        private const int HeaderHeight = 62;

        private readonly List<TransactionRow> rows = new List<TransactionRow>();

        private string titleText = "Recent transactions";
        private string subtitleText = string.Empty;

        public RecentSalesCard()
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

        public void SetData(DashboardSnapshot snapshot)
        {
            rows.Clear();

            if (snapshot != null)
            {
                rows.AddRange(snapshot.Recent);
            }

            if (rows.Count == 0)
            {
                subtitleText = "Nothing recorded yet";
            }
            else if (rows.Count == 1)
            {
                subtitleText = "1 latest sale";
            }
            else
            {
                subtitleText = rows.Count + " latest sales";
            }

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
                body.Bottom - 18f - (body.Y + HeaderHeight));

            if (list.Width <= 40f || list.Height <= RowHeight)
            {
                return;
            }

            if (rows.Count == 0)
            {
                PaintEmptyState(g, list);
                return;
            }

            int visible = Math.Min(rows.Count, Math.Max(1, (int)(list.Height / RowHeight)));

            for (int i = 0; i < visible; i++)
            {
                float top = list.Y + (i * RowHeight);
                PaintRow(g, list, rows[i], top, i == visible - 1);
            }
        }

        private void PaintHeader(Graphics g, RectangleF body)
        {
            Rectangle titleBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 20f,
                Math.Max(10f, body.Width - (Pad * 2)),
                26f));

            TextRenderer.DrawText(
                g,
                titleText,
                Theme.CardTitleFont,
                titleBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (subtitleText.Length == 0)
            {
                return;
            }

            Rectangle subtitleBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 44f,
                Math.Max(10f, body.Width - (Pad * 2)),
                18f));

            TextRenderer.DrawText(
                g,
                subtitleText,
                Theme.CaptionFont,
                subtitleBounds,
                Theme.InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private void PaintRow(Graphics g, RectangleF list, TransactionRow row, float top, bool isLast)
        {
            const float AmountWidth = 96f;
            float textWidth = Math.Max(20f, list.Width - AmountWidth - 12f);

            Rectangle primaryBounds = Rectangle.Round(new RectangleF(
                list.X,
                top + 6f,
                textWidth,
                18f));

            TextRenderer.DrawText(
                g,
                string.IsNullOrEmpty(row.Customer) ? "Walk-in" : row.Customer,
                Theme.FieldLabelFont,
                primaryBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle metaBounds = Rectangle.Round(new RectangleF(
                list.X,
                top + 24f,
                textWidth,
                16f));

            TextRenderer.DrawText(
                g,
                BuildMeta(row),
                Theme.CaptionFont,
                metaBounds,
                Theme.InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle amountBounds = Rectangle.Round(new RectangleF(
                list.Right - AmountWidth,
                top + 6f,
                AmountWidth,
                18f));

            TextRenderer.DrawText(
                g,
                Money.Format(row.Amount),
                Theme.FieldLabelFont,
                amountBounds,
                Theme.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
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
                "No transactions yet",
                Theme.FieldLabelFont,
                headline,
                Theme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            Rectangle hint = Rectangle.Round(new RectangleF(
                list.X,
                headline.Bottom + 4f,
                list.Width,
                20f));

            TextRenderer.DrawText(
                g,
                "Sales you record will show up here.",
                Theme.CaptionFont,
                hint,
                Theme.InkFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private static string BuildMeta(TransactionRow row)
        {
            string when = row.When.Date == DateTime.Today
                ? row.When.ToString("h:mm tt")
                : row.When.ToString("MMM d, h:mm tt");

            string payment = string.IsNullOrEmpty(row.PaymentType) ? "Cash" : row.PaymentType;
            string items = row.ItemCount == 1 ? "1 item" : row.ItemCount + " items";

            return when + "  \u00B7  " + payment + "  \u00B7  " + items;
        }
    }
}
