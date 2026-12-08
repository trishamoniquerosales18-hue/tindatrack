using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// The right-hand panel on the sign-in / create-account window.
    ///
    /// The illustration is pre-rendered from Assets/login-illustration.svg into
    /// four transparent PNG layers (base, coin, price tag, dashboard card). The
    /// PNGs are embedded resources, so the running app needs no SVG renderer.
    /// The three floating layers bob with a slow 20 fps timer; everything is
    /// drawn into an optimised double buffer so the panel never flickers.
    /// </summary>
    internal sealed class AuthIllustrationPanel : Control
    {
        private const string BaseResource = "TindaTrack.Assets.login-illustration-base.png";
        private const string CoinResource = "TindaTrack.Assets.login-illustration-coin.png";
        private const string TagResource = "TindaTrack.Assets.login-illustration-tag.png";
        private const string CardResource = "TindaTrack.Assets.login-illustration-card.png";

        private readonly Timer animator;
        private Bitmap baseImage;
        private Bitmap coinImage;
        private Bitmap tagImage;
        private Bitmap cardImage;
        private float phase;
        private bool imagesLoaded;

        public AuthIllustrationPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Canvas;
            TabStop = false;

            animator = new Timer();
            animator.Interval = 50; // 20 fps: gentle, very low CPU.
            animator.Tick += AnimatorTick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LoadImages();
            UpdateAnimator();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateAnimator();
        }

        private void UpdateAnimator()
        {
            if (animator == null || IsDisposed)
            {
                return;
            }

            if (Visible && IsHandleCreated)
            {
                if (!animator.Enabled)
                {
                    animator.Start();
                }
            }
            else
            {
                animator.Stop();
            }
        }

        private void LoadImages()
        {
            if (imagesLoaded)
            {
                return;
            }

            imagesLoaded = true;
            baseImage = LoadBitmap(BaseResource);
            coinImage = LoadBitmap(CoinResource);
            tagImage = LoadBitmap(TagResource);
            cardImage = LoadBitmap(CardResource);
        }

        private static Bitmap LoadBitmap(string resourceName)
        {
            try
            {
                Assembly assembly = typeof(AuthIllustrationPanel).Assembly;

                using (Stream stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    using (Bitmap loaded = new Bitmap(stream))
                    {
                        // Clone so the stream can be closed immediately.
                        return new Bitmap(loaded);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void AnimatorTick(object sender, EventArgs e)
        {
            phase += 0.035f;

            if (phase > (float)(Math.PI * 2d))
            {
                phase -= (float)(Math.PI * 2d);
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.CompositingMode = CompositingMode.SourceOver;

            if (baseImage == null)
            {
                PaintFallback(g);
                return;
            }

            RectangleF destination = Fit(baseImage.Size);

            // The PNG already contains the rounded gradient panel; the control
            // background fills the tiny transparent corner margin.
            using (SolidBrush background = new SolidBrush(Theme.Canvas))
            {
                g.FillRectangle(background, ClientRectangle);
            }

            DrawLayer(g, baseImage, destination, 0f);

            float unit = Math.Max(1f, destination.Height / 1120f);
            float coinOffset = (float)Math.Sin(phase) * 12f * unit;
            float tagOffset = (float)Math.Sin(phase + 2.1f) * 16f * unit;
            float cardOffset = (float)Math.Sin(phase + 4.2f) * 14f * unit;

            DrawLayer(g, coinImage, destination, coinOffset);
            DrawLayer(g, tagImage, destination, tagOffset);
            DrawLayer(g, cardImage, destination, cardOffset);
        }

        private static void DrawLayer(Graphics g, Bitmap image, RectangleF destination, float offsetY)
        {
            if (image == null)
            {
                return;
            }

            RectangleF target = destination;
            target.Offset(0f, offsetY);

            g.DrawImage(
                image,
                target,
                new RectangleF(0f, 0f, image.Width, image.Height),
                GraphicsUnit.Pixel);
        }

        private RectangleF Fit(Size imageSize)
        {
            float scale = Math.Min(
                ClientSize.Width / (float)imageSize.Width,
                ClientSize.Height / (float)imageSize.Height);

            float width = imageSize.Width * scale;
            float height = imageSize.Height * scale;

            return new RectangleF(
                (ClientSize.Width - width) / 2f,
                (ClientSize.Height - height) / 2f,
                width,
                height);
        }

        private void PaintFallback(Graphics g)
        {
            Rectangle bounds = ClientRectangle;

            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            using (LinearGradientBrush gradient = new LinearGradientBrush(
                bounds,
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(253, 248, 242),
                90f))
            {
                g.FillRectangle(gradient, bounds);
            }

            TextRenderer.DrawText(
                g,
                "Track your stock.\r\nGrow your tindahan.",
                Theme.GreetingFont,
                new Rectangle(24, bounds.Height - 120, bounds.Width - 48, 70),
                Theme.PrimaryPressed,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (animator != null)
                {
                    animator.Stop();
                    animator.Dispose();
                }

                if (baseImage != null)
                {
                    baseImage.Dispose();
                }

                if (coinImage != null)
                {
                    coinImage.Dispose();
                }

                if (tagImage != null)
                {
                    tagImage.Dispose();
                }

                if (cardImage != null)
                {
                    cardImage.Dispose();
                }
            }

            base.Dispose(disposing);
        }
    }
}
