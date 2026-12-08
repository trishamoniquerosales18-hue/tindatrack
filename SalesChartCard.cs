using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Seven-day sales bar chart. Deliberately simple: one bar per day, a
    /// baseline, day initials and an honest empty state when nothing has been
    /// sold yet. Bars grow in once when the data arrives.
    /// </summary>
    internal sealed class SalesChartCard : Control
    {
        private const float Pad = 22f;
        private const int FrameMs = 16;
        private const float GrowStep = 0.13f;

        private readonly List<SalesDay> days = new List<SalesDay>();
        private readonly Timer grower;

        private string titleText = "Last 7 days";
        private string totalText = "\u20B10.00";
        private string totalCaption = "this week";
        private float grow = 1f;
        private bool growPending;

        public SalesChartCard()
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

            grower = new Timer();
            grower.Interval = FrameMs;
            grower.Tick += OnGrowTick;
        }

        public void SetData(DashboardSnapshot snapshot)
        {
            days.Clear();

            if (snapshot != null)
            {
                days.AddRange(snapshot.Week);
                totalText = Money.Format(snapshot.WeekTotal);
            }

            grow = 0f;
            growPending = true;

            if (IsHandleCreated && Visible)
            {
                grower.Start();
            }

            Invalidate();
        }

        private void OnGrowTick(object sender, EventArgs e)
        {
            grow += GrowStep;

            if (grow >= 1f)
            {
                grow = 1f;
                grower.Stop();
            }

            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            if (growPending && Visible)
            {
                grower.Start();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);

            if (Visible && growPending && grow < 1f && IsHandleCreated)
            {
                grower.Start();
            }
            else if (!Visible)
            {
                grower.Stop();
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

            PaintHeader(g, body);

            RectangleF plot = new RectangleF(
                body.X + Pad,
                body.Y + 76f,
                body.Width - (Pad * 2),
                body.Bottom - 38f - (body.Y + 76f));

            if (plot.Width <= 8f || plot.Height <= 8f)
            {
                return;
            }

            if (IsEmpty())
            {
                PaintEmptyState(g, plot);
                return;
            }

            PaintBars(g, plot);
        }

        private void PaintHeader(Graphics g, RectangleF body)
        {
            Rectangle titleBounds = Rectangle.Round(new RectangleF(
                body.X + Pad,
                body.Y + 20f,
                Math.Max(10f, body.Width - (Pad * 2) - 150f),
                26f));

            TextRenderer.DrawText(
                g,
                titleText,
                Theme.CardTitleFont,
                titleBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle totalBounds = Rectangle.Round(new RectangleF(
                body.Right - Pad - 160f,
                body.Y + 18f,
                160f,
                24f));

            TextRenderer.DrawText(
                g,
                totalText,
                Theme.CardTitleFont,
                totalBounds,
                Theme.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            Rectangle captionBounds = Rectangle.Round(new RectangleF(
                body.Right - Pad - 160f,
                body.Y + 42f,
                160f,
                18f));

            TextRenderer.DrawText(
                g,
                totalCaption,
                Theme.CaptionFont,
                captionBounds,
                Theme.InkFaint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private bool IsEmpty()
        {
            for (int i = 0; i < days.Count; i++)
            {
                if (days[i].Amount > 0m)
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
                "No sales recorded yet",
                Theme.FieldLabelFont,
                headline,
                Theme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            Rectangle hint = Rectangle.Round(new RectangleF(
                plot.X,
                headline.Bottom + 4f,
                plot.Width,
                20f));

            TextRenderer.DrawText(
                g,
                "Record your first sale and this chart fills in.",
                Theme.CaptionFont,
                hint,
                Theme.InkFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private void PaintBars(Graphics g, RectangleF plot)
        {
            decimal max = 0m;

            for (int i = 0; i < days.Count; i++)
            {
                if (days[i].Amount > max)
                {
                    max = days[i].Amount;
                }
            }

            if (max <= 0m)
            {
                max = 1m;
            }

            using (Pen baseline = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(baseline, plot.X, plot.Bottom, plot.Right, plot.Bottom);
            }

            float slot = plot.Width / days.Count;
            float barWidth = Math.Min(30f, slot * 0.46f);
            float headroom = 18f;
            float usable = Math.Max(10f, plot.Height - headroom);

            for (int i = 0; i < days.Count; i++)
            {
                bool today = i == days.Count - 1;
                float share = (float)(days[i].Amount / max);
                float height = Math.Max(4f, share * usable) * grow;

                float x = plot.X + (slot * i) + ((slot - barWidth) / 2f);
                RectangleF bar = new RectangleF(x, plot.Bottom - height, barWidth, height);

                if (bar.Height > 1.5f)
                {
                    using (GraphicsPath barPath = BarPath(bar, 6f))
                    using (Brush fill = new LinearGradientBrush(
                        bar,
                        today ? Color.FromArgb(251, 146, 60) : Color.FromArgb(150, 251, 146, 60),
                        today ? Theme.Primary : Color.FromArgb(150, 194, 65, 12),
                        LinearGradientMode.Vertical))
                    {
                        g.FillPath(fill, barPath);
                    }
                }

                Rectangle labelBounds = Rectangle.Round(new RectangleF(
                    plot.X + (slot * i),
                    plot.Bottom + 8f,
                    slot,
                    18f));

                TextRenderer.DrawText(
                    g,
                    DayLabel(days[i].Day),
                    Theme.CaptionFont,
                    labelBounds,
                    today ? Theme.Primary : Theme.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            }
        }

        private static string DayLabel(DateTime day)
        {
            string label = day.ToString("ddd", CultureInfo.InvariantCulture);

            return label.Length > 2 ? label.Substring(0, 2) : label;
        }

        private static GraphicsPath BarPath(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));

            if (diameter <= 1f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270f, 90f);
            path.AddLine(bounds.Right, bounds.Y + diameter, bounds.Right, bounds.Bottom);
            path.AddLine(bounds.Right, bounds.Bottom, bounds.X, bounds.Bottom);
            path.AddLine(bounds.X, bounds.Bottom, bounds.X, bounds.Y + diameter);
            path.CloseFigure();

            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && grower != null)
            {
                grower.Stop();
                grower.Tick -= OnGrowTick;
                grower.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
