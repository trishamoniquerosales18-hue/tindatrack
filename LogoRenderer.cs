using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Draws the TindaTrack brand mark (a tindahan awning over a tracking check)
    /// using GDI+ instead of a bitmap, so it stays sharp at any size or DPI.
    ///
    /// The geometry is authored in a 64x64 unit space and is mirrored by
    /// wwwroot/logo.svg and tools/Generate-BrandAssets.ps1 -- change all three
    /// together.
    /// </summary>
    internal static class LogoRenderer
    {
        /// <summary>Brand primary, #C2410C.</summary>
        public static readonly Color Primary = Color.FromArgb(194, 65, 12);

        private const float Unit = 64f;

        // Hairline mark, used from roughly 52px upward.
        private static readonly PointF[] StandardRoof = { new PointF(13f, 26f), new PointF(32f, 16f), new PointF(51f, 26f) };
        private static readonly PointF[] StandardCheck = { new PointF(20.5f, 43f), new PointF(27.5f, 50f), new PointF(43.5f, 34f) };
        private const float StandardRoofWidth = 4.5f;
        private const float StandardCheckWidth = 5f;
        private const float StandardRadius = 16f;

        // Heavier mark for mid sizes. The roof is pulled in so it does not
        // collide with the check once the strokes thicken.
        private static readonly PointF[] BoldRoof = { new PointF(12f, 24f), new PointF(32f, 12f), new PointF(52f, 24f) };
        private static readonly PointF[] BoldCheck = { new PointF(19f, 44f), new PointF(27f, 52f), new PointF(45f, 34f) };
        private const float BoldRoofWidth = 6f;
        private const float BoldCheckWidth = 7f;
        private const float BoldRadius = 14f;

        // At 20px and below the roof turns to mush, so the check stands alone.
        private static readonly PointF[] TinyCheck = { new PointF(19f, 32f), new PointF(28f, 41f), new PointF(45f, 23f) };
        private const float TinyCheckWidth = 11f;
        private const float TinyRadius = 14f;

        /// <summary>
        /// Paints the mark into <paramref name="bounds"/>, centred and scaled to fit.
        /// </summary>
        public static void Draw(Graphics g, RectangleF bounds)
        {
            if (g == null || bounds.Width <= 0f || bounds.Height <= 0f)
            {
                return;
            }

            float pixels = Math.Min(bounds.Width, bounds.Height);
            bool tiny = pixels <= 20f;
            bool bold = !tiny && pixels <= 52f;

            PointF[] roof = bold ? BoldRoof : StandardRoof;
            PointF[] check = tiny ? TinyCheck : (bold ? BoldCheck : StandardCheck);
            float roofWidth = bold ? BoldRoofWidth : StandardRoofWidth;
            float checkWidth = tiny ? TinyCheckWidth : (bold ? BoldCheckWidth : StandardCheckWidth);
            float radius = tiny ? TinyRadius : (bold ? BoldRadius : StandardRadius);

            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float scale = pixels / Unit;
                g.TranslateTransform(
                    bounds.X + (bounds.Width - Unit * scale) / 2f,
                    bounds.Y + (bounds.Height - Unit * scale) / 2f);
                g.ScaleTransform(scale, scale);

                using (GraphicsPath badge = RoundedRect(new RectangleF(0f, 0f, Unit, Unit), radius))
                using (var badgeBrush = new SolidBrush(Primary))
                {
                    g.FillPath(badgeBrush, badge);
                }

                if (!tiny)
                {
                    using (Pen roofPen = CreateStrokePen(roofWidth))
                    using (GraphicsPath roofPath = OpenPath(roof))
                    {
                        g.DrawPath(roofPen, roofPath);
                    }
                }

                using (Pen checkPen = CreateStrokePen(checkWidth))
                using (GraphicsPath checkPath = OpenPath(check))
                {
                    g.DrawPath(checkPen, checkPath);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        /// <summary>
        /// Renders the mark to a transparent bitmap. Caller owns the result.
        /// </summary>
        public static Bitmap Render(int size)
        {
            if (size <= 0)
            {
                throw new ArgumentOutOfRangeException("size");
            }

            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            bitmap.SetResolution(96f, 96f);

            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                Draw(g, new RectangleF(0f, 0f, size, size));
            }

            return bitmap;
        }

        private static Pen CreateStrokePen(float width)
        {
            return new Pen(Color.White, width)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
        }

        private static GraphicsPath OpenPath(PointF[] points)
        {
            var path = new GraphicsPath();
            path.AddLines(points);
            return path;
        }

        private static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// Lightweight control that paints <see cref="LogoRenderer"/> at its own size,
    /// so the mark never pixelates when the form is scaled.
    /// </summary>
    public sealed class LogoControl : Control
    {
        public LogoControl()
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

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LogoRenderer.Draw(e.Graphics, new RectangleF(0f, 0f, Width, Height));
        }
    }
}
