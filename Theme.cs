using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TindaTrack
{
    /// <summary>
    /// Single source of truth for the "Tindahan Warm" design tokens.
    /// Custom controls read colours and fonts from here instead of hard-coding them.
    /// </summary>
    internal static class Theme
    {
        // --- Surfaces -------------------------------------------------------
        public static readonly Color Canvas = Color.FromArgb(253, 248, 242);
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color Sunken = Color.FromArgb(250, 241, 230);
        public static readonly Color Border = Color.FromArgb(239, 224, 207);
        public static readonly Color BorderStrong = Color.FromArgb(224, 203, 180);

        // --- Text -----------------------------------------------------------
        public static readonly Color Ink = Color.FromArgb(43, 33, 24);
        public static readonly Color InkMuted = Color.FromArgb(122, 106, 92);
        public static readonly Color InkFaint = Color.FromArgb(168, 148, 132);

        // --- Brand ----------------------------------------------------------
        public static readonly Color Primary = Color.FromArgb(194, 65, 12);
        public static readonly Color PrimaryHover = Color.FromArgb(154, 52, 18);
        public static readonly Color PrimaryPressed = Color.FromArgb(124, 45, 18);
        public static readonly Color PrimaryTint = Color.FromArgb(255, 237, 213);
        public static readonly Color Accent = Color.FromArgb(245, 158, 11);
        public static readonly Color AccentTint = Color.FromArgb(254, 243, 199);

        // --- Status ---------------------------------------------------------
        public static readonly Color Danger = Color.FromArgb(185, 28, 28);
        public static readonly Color DangerTint = Color.FromArgb(254, 226, 226);
        public static readonly Color Success = Color.FromArgb(21, 128, 61);
        public static readonly Color SuccessTint = Color.FromArgb(220, 252, 231);
        public static readonly Color Info = Color.FromArgb(15, 118, 110);
        public static readonly Color InfoTint = Color.FromArgb(204, 251, 241);

        // --- Radii ----------------------------------------------------------
        public const int RadiusCard = 18;
        public const int RadiusField = 12;
        public const int RadiusButton = 14;
        public const int RadiusStrip = 12;

        /// <summary>
        /// Breathing room every shadowed card reserves around its visible body,
        /// so the soft drop shadow is never clipped by the control bounds.
        /// </summary>
        public const int ShadowPad = 6;

        // --- Type scale -----------------------------------------------------
        public static readonly Font BrandFont;
        public static readonly Font GreetingFont;
        public static readonly Font DisplayFont;
        public static readonly Font CardTitleFont;
        public static readonly Font SubtitleFont;
        public static readonly Font FieldLabelFont;
        public static readonly Font InputFont;
        public static readonly Font ButtonFont;
        public static readonly Font LinkFont;
        public static readonly Font CaptionFont;
        public static readonly Font GlyphFont;

        static Theme()
        {
            string semibold = PickFamily("Segoe UI Semibold", "Segoe UI");
            string regular = PickFamily("Segoe UI", "Microsoft Sans Serif");

            BrandFont = new Font(semibold, 22f, FontStyle.Regular);
            GreetingFont = new Font(semibold, 20f, FontStyle.Regular);
            DisplayFont = new Font(semibold, 17f, FontStyle.Regular);
            CardTitleFont = new Font(semibold, 12.5f, FontStyle.Regular);
            SubtitleFont = new Font(regular, 9.75f, FontStyle.Regular);
            FieldLabelFont = new Font(semibold, 9f, FontStyle.Regular);
            InputFont = new Font(regular, 10.5f, FontStyle.Regular);
            ButtonFont = new Font(semibold, 11f, FontStyle.Regular);
            LinkFont = new Font(regular, 9.5f, FontStyle.Regular);
            CaptionFont = new Font(regular, 8.25f, FontStyle.Regular);
            GlyphFont = new Font(semibold, 11f, FontStyle.Regular);
        }

        private static string PickFamily(string preferred, string fallback)
        {
            try
            {
                foreach (FontFamily family in FontFamily.Families)
                {
                    if (string.Equals(family.Name, preferred, StringComparison.OrdinalIgnoreCase))
                    {
                        return family.Name;
                    }
                }
            }
            catch (Exception)
            {
                // Font enumeration can fail in restricted environments; fall through.
            }

            return fallback;
        }

        /// <summary>
        /// Builds a rounded-rectangle path. Shared by every custom control so
        /// corners stay consistent.
        /// </summary>
        public static GraphicsPath RoundedPath(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();

            if (bounds.Width <= 0f || bounds.Height <= 0f)
            {
                return path;
            }

            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();

            return path;
        }

        /// <summary>
        /// Paints a white rounded card surface with its hairline border.
        /// Shared by the dashboard cards so they match the auth card exactly.
        /// </summary>
        public static void PaintCard(Graphics g, RectangleF bounds, float radius)
        {
            using (GraphicsPath path = RoundedPath(bounds, radius))
            {
                using (SolidBrush fill = new SolidBrush(Surface))
                {
                    g.FillPath(fill, path);
                }

                using (Pen pen = new Pen(Border, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        /// <summary>
        /// Paints a soft drop shadow behind a rounded rectangle, using stacked
        /// translucent layers (WinForms has no blur primitive).
        /// </summary>
        public static void PaintShadow(Graphics g, RectangleF bounds, float radius, int layers)
        {
            if (g == null || layers <= 0)
            {
                return;
            }

            for (int i = layers; i >= 1; i--)
            {
                RectangleF layer = RectangleF.Inflate(bounds, i, i);
                layer.Offset(0f, i * 0.55f);

                int alpha = (layers - i + 1) * 3 + 2;
                if (alpha > 26)
                {
                    alpha = 26;
                }

                using (GraphicsPath path = RoundedPath(layer, radius + i))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, 43, 33, 24)))
                {
                    g.FillPath(brush, path);
                }
            }
        }
    }
}
