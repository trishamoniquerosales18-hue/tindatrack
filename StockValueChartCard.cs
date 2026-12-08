using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Reports chart showing how the value of stock on hand moved across the
    /// selected date range. Values are reconstructed from the movement ledger.
    /// </summary>
    internal sealed class StockValueChartCard : Control
    {
        private const float Pad = 22f;

        private readonly List<StockValuePoint> points = new List<StockValuePoint>();

        private string titleText = "Stock value over time";
        private string latestText = "\u20B10.00";

        public StockValueChartCard()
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

        public string Title
        {
            get { return titleText; }
            set
            {
                titleText = value ?? string.Empty;
                Invalidate();
            }
        }

        public void SetData(IEnumerable<StockValuePoint> source)
        {
            points.Clear();

            if (source != null)
            {
                foreach (StockValuePoint point in source)
                {
                    if (point != null)
                    {
                        points.Add(point);
                    }
                }
            }

            latestText = points.Count == 0
                ? Money.Format(0m)
                : Money.Format(points[points.Count - 1].Value);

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

            RectangleF plot = new RectangleF(
                body.X + Pad,
                body.Y + 82f,
                body.Width - (Pad * 2),
                body.Bottom - 40f - (body.Y + 82f));

            if (plot.Width <= 8f || plot.Height <= 8f)
            {
                return;
            }

            if (IsEmpty())
            {
                PaintEmptyState(g, plot);
                return;
            }

            PaintChart(g, plot);
        }

        private void PaintHeader(Graphics g, RectangleF body)
        {
            Rectangle titleBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 18f,
                Math.Max(10f, body.Width - (Pad * 2) - 150f),
                24f));

            TextRenderer.DrawText(
                g,
                titleText,
                Theme.CardTitleFont,
                titleBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle valueBounds = Rectangle.Round(new RectangleF(
                body.Right - Pad - 170f,
                body.Y + 16f,
                170f,
                24f));

            TextRenderer.DrawText(
                g,
                latestText,
                Theme.CardTitleFont,
                valueBounds,
                Theme.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle captionBounds = Rectangle.Round(new RectangleF(
                body.Right - Pad - 170f,
                body.Y + 40f,
                170f,
                18f));

            TextRenderer.DrawText(
                g,
                "value on hand",
                Theme.CaptionFont,
                captionBounds,
                Theme.InkFaint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private bool IsEmpty()
        {
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].Value > 0m)
                {
                    return false;
                }
            }

            return true;
        }

        private void PaintEmptyState(Graphics g, RectangleF plot)
        {
            Rectangle headline = Rectangle.Round(new RectangleF(
                plot.X,
                plot.Y + (plot.Height / 2f) - 22f,
                plot.Width,
                24f));

            TextRenderer.DrawText(
                g,
                "No stock value history yet",
                Theme.FieldLabelFont,
                headline,
                Theme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            Rectangle hint = Rectangle.Round(new RectangleF(
                plot.X,
                headline.Bottom + 4f,
                plot.Width,
                34f));

            TextRenderer.DrawText(
                g,
                "Stock In, sales and adjustments build this chart.",
                Theme.CaptionFont,
                hint,
                Theme.InkFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        private void PaintChart(Graphics g, RectangleF plot)
        {
            decimal max = 0m;

            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].Value > max)
                {
                    max = points[i].Value;
                }
            }

            if (max <= 0m)
            {
                max = 1m;
            }

            for (int i = 0; i <= 2; i++)
            {
                float ratio = i / 2f;
                float y = plot.Bottom - (plot.Height * ratio);

                using (Pen grid = new Pen(Theme.Border, 1f))
                {
                    grid.DashStyle = DashStyle.Dot;
                    g.DrawLine(grid, plot.X, y, plot.Right, y);
                }
            }

            Rectangle maxLabel = Rectangle.Round(new RectangleF(
                plot.X,
                plot.Y - 18f,
                plot.Width,
                16f));

            TextRenderer.DrawText(
                g,
                Money.Format(max),
                Theme.CaptionFont,
                maxLabel,
                Theme.InkFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            int count = points.Count;
            PointF[] dots = new PointF[count];

            for (int i = 0; i < count; i++)
            {
                float x = count == 1
                    ? plot.X + (plot.Width / 2f)
                    : plot.X + (plot.Width * i / (count - 1f));

                float y = plot.Bottom - (float)(points[i].Value / max) * plot.Height;
                dots[i] = new PointF(x, y);
            }

            if (count > 1)
            {
                using (GraphicsPath area = new GraphicsPath())
                {
                    area.AddLine(dots[0].X, plot.Bottom, dots[0].X, dots[0].Y);

                    for (int i = 1; i < count; i++)
                    {
                        area.AddLine(dots[i - 1], dots[i]);
                    }

                    area.AddLine(dots[count - 1].X, dots[count - 1].Y, dots[count - 1].X, plot.Bottom);
                    area.CloseFigure();

                    using (Brush fill = new LinearGradientBrush(
                        new RectangleF(plot.X, plot.Y, plot.Width, plot.Height),
                        Color.FromArgb(86, Theme.Primary),
                        Color.FromArgb(0, Theme.Primary),
                        LinearGradientMode.Vertical))
                    {
                        g.FillPath(fill, area);
                    }
                }

                using (Pen line = new Pen(Theme.Primary, 2.2f))
                {
                    line.LineJoin = LineJoin.Round;
                    g.DrawLines(line, dots);
                }
            }

            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                float size = last ? 9f : 6f;

                using (SolidBrush dot = new SolidBrush(last ? Theme.Primary : Theme.Surface))
                using (Pen edge = new Pen(Theme.Primary, 1.6f))
                {
                    RectangleF bounds = new RectangleF(
                        dots[i].X - (size / 2f),
                        dots[i].Y - (size / 2f),
                        size,
                        size);

                    g.FillEllipse(dot, bounds);
                    g.DrawEllipse(edge, bounds);
                }
            }

            PaintDateLabels(g, plot);
        }

        private void PaintDateLabels(Graphics g, RectangleF plot)
        {
            int count = points.Count;

            if (count == 0)
            {
                return;
            }

            if (count == 1)
            {
                Rectangle only = Rectangle.Round(new RectangleF(
                    plot.X,
                    plot.Bottom + 8f,
                    plot.Width,
                    18f));

                TextRenderer.DrawText(
                    g,
                    points[0].Day.ToString("MMM d", CultureInfo.InvariantCulture),
                    Theme.CaptionFont,
                    only,
                    Theme.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);

                return;
            }

            int middle = count / 2;

            DrawDateLabel(g, plot, points[0].Day, TextFormatFlags.Left);
            DrawDateLabel(g, plot, points[middle].Day, TextFormatFlags.HorizontalCenter);
            DrawDateLabel(g, plot, points[count - 1].Day, TextFormatFlags.Right);
        }

        private static void DrawDateLabel(Graphics g, RectangleF plot, DateTime day, TextFormatFlags align)
        {
            Rectangle bounds = Rectangle.Round(new RectangleF(
                plot.X,
                plot.Bottom + 8f,
                plot.Width,
                18f));

            TextRenderer.DrawText(
                g,
                day.ToString("MMM d", CultureInfo.InvariantCulture),
                Theme.CaptionFont,
                bounds,
                Theme.InkFaint,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
