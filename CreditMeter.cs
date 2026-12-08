using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Shared credit-limit wording and the small usage meter used by the
    /// customer list and detail panel. Green is comfortable, orange means the
    /// customer is above 70% of their limit, and red means they have reached it.
    /// </summary>
    internal static class CreditLimitMessage
    {
        public static string For(Customer customer, decimal saleTotal)
        {
            if (customer == null)
            {
                return string.Empty;
            }

            return For(
                customer.Name,
                customer.Outstanding,
                customer.CreditLimit,
                customer.Outstanding + saleTotal);
        }

        public static string For(
            string customerName,
            decimal owed,
            decimal limit,
            decimal projected)
        {
            return "Credit limit reached. " + customerName + " owes " +
                   Money.Format(owed) + ", limit is " + Money.Format(limit) +
                   ". This sale would make it " + Money.Format(projected) +
                   ". Ask for a payment first.";
        }
    }

    internal static class CreditMeter
    {
        public static Color ColourFor(decimal usage)
        {
            if (usage >= 1m)
            {
                return Theme.Danger;
            }

            return usage > 0.7m ? Theme.Accent : Theme.Success;
        }

        public static void Paint(Graphics g, Rectangle bounds, decimal usage)
        {
            if (g == null || bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;

            float radius = bounds.Height / 2f;

            using (GraphicsPath track = Theme.RoundedPath(bounds, radius))
            using (SolidBrush trackBrush = new SolidBrush(Theme.Border))
            {
                g.FillPath(trackBrush, track);
            }

            decimal clamped = usage < 0m ? 0m : (usage > 1m ? 1m : usage);
            int fillWidth = (int)Math.Round(bounds.Width * clamped);

            if (fillWidth <= 0)
            {
                return;
            }

            Rectangle fill = new Rectangle(bounds.X, bounds.Y, fillWidth, bounds.Height);

            using (GraphicsPath path = Theme.RoundedPath(fill, radius))
            using (SolidBrush brush = new SolidBrush(ColourFor(usage)))
            {
                g.FillPath(brush, path);
            }
        }
    }

    /// <summary>Thin usage bar shown under the customer detail credit cards.</summary>
    internal sealed class CreditProgressBar : Control
    {
        private decimal usage;

        public CreditProgressBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Height = 8;
        }

        public decimal Usage
        {
            get { return usage; }
            set
            {
                usage = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush backdrop = new SolidBrush(
                Parent != null ? Parent.BackColor : Theme.Surface))
            {
                e.Graphics.FillRectangle(backdrop, ClientRectangle);
            }

            CreditMeter.Paint(
                e.Graphics,
                new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                usage);
        }
    }
}
