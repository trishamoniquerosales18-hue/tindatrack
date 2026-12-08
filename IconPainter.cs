using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TindaTrack
{
    public enum AppIcon
    {
        None,
        Person,
        Lock,
        Eye,
        EyeOff,
        Info,
        Warning,
        Check,
        Grid,
        Box,
        Cart,
        Layers,
        Truck,
        Wallet,
        Chart,
        Gear,
        Logout,
        Plus,
        Refresh,
        Search,
        Minus,
        Trash,
        Pencil,
        ChevronDown,
        Close,
        Question
    }

    /// <summary>
    /// Draws the small line icons used inside form fields and message strips.
    /// Everything is hand-drawn geometry on a 20x20 grid so there is no
    /// dependency on an icon font being installed.
    /// </summary>
    internal static class IconPainter
    {
        private const float Grid = 20f;

        public static void Draw(Graphics g, AppIcon icon, RectangleF box, Color color, float stroke)
        {
            if (g == null || icon == AppIcon.None || box.Width <= 0f || box.Height <= 0f)
            {
                return;
            }

            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float scale = Math.Min(box.Width, box.Height) / Grid;
                g.TranslateTransform(
                    box.X + (box.Width - Grid * scale) / 2f,
                    box.Y + (box.Height - Grid * scale) / 2f);
                g.ScaleTransform(scale, scale);

                using (Pen pen = new Pen(color, stroke)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                })
                using (SolidBrush brush = new SolidBrush(color))
                {
                    switch (icon)
                    {
                        case AppIcon.Person:
                            DrawPerson(g, pen);
                            break;
                        case AppIcon.Lock:
                            DrawLock(g, pen, brush);
                            break;
                        case AppIcon.Eye:
                            DrawEye(g, pen);
                            break;
                        case AppIcon.EyeOff:
                            DrawEye(g, pen);
                            g.DrawLine(pen, 4.2f, 4.2f, 15.8f, 15.8f);
                            break;
                        case AppIcon.Info:
                            DrawInfo(g, pen, brush);
                            break;
                        case AppIcon.Warning:
                            DrawWarning(g, pen, brush);
                            break;
                        case AppIcon.Check:
                            DrawCheck(g, pen);
                            break;
                        case AppIcon.Grid:
                            DrawGrid(g, pen);
                            break;
                        case AppIcon.Box:
                            DrawBox(g, pen);
                            break;
                        case AppIcon.Cart:
                            DrawCart(g, pen, brush);
                            break;
                        case AppIcon.Layers:
                            DrawLayers(g, pen);
                            break;
                        case AppIcon.Truck:
                            DrawTruck(g, pen);
                            break;
                        case AppIcon.Wallet:
                            DrawWallet(g, pen, brush);
                            break;
                        case AppIcon.Chart:
                            DrawChart(g, pen);
                            break;
                        case AppIcon.Gear:
                            DrawGear(g, pen);
                            break;
                        case AppIcon.Logout:
                            DrawLogout(g, pen);
                            break;
                        case AppIcon.Plus:
                            DrawPlus(g, pen);
                            break;
                        case AppIcon.Refresh:
                            DrawRefresh(g, pen);
                            break;
                        case AppIcon.Search:
                            DrawSearch(g, pen);
                            break;
                        case AppIcon.Minus:
                            DrawMinus(g, pen);
                            break;
                        case AppIcon.Trash:
                            DrawTrash(g, pen);
                            break;
                        case AppIcon.Pencil:
                            DrawPencil(g, pen);
                            break;
                        case AppIcon.ChevronDown:
                            DrawChevronDown(g, pen);
                            break;
                        case AppIcon.Close:
                            DrawClose(g, pen);
                            break;
                        case AppIcon.Question:
                            DrawQuestion(g, pen, brush);
                            break;
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static void DrawPerson(Graphics g, Pen pen)
        {
            g.DrawEllipse(pen, 7.3f, 3.1f, 5.4f, 5.4f);
            g.DrawArc(pen, 3.4f, 11.0f, 13.2f, 10.4f, 200f, 140f);
        }

        private static void DrawLock(Graphics g, Pen pen, SolidBrush brush)
        {
            g.DrawArc(pen, 6.8f, 2.4f, 6.4f, 6.4f, 180f, 180f);
            g.DrawLine(pen, 6.8f, 5.6f, 6.8f, 6.6f);
            g.DrawLine(pen, 13.2f, 5.6f, 13.2f, 6.6f);

            using (GraphicsPath body = Theme.RoundedPath(new RectangleF(4.2f, 6.4f, 11.6f, 9.4f), 2.6f))
            {
                g.DrawPath(pen, body);
            }

            g.FillEllipse(brush, 9.1f, 10.2f, 1.8f, 1.8f);
        }

        private static void DrawEye(Graphics g, Pen pen)
        {
            using (GraphicsPath almond = new GraphicsPath())
            {
                almond.AddBezier(2.6f, 10f, 5.4f, 5.9f, 14.6f, 5.9f, 17.4f, 10f);
                almond.AddBezier(17.4f, 10f, 14.6f, 14.1f, 5.4f, 14.1f, 2.6f, 10f);
                almond.CloseFigure();
                g.DrawPath(pen, almond);
            }

            g.DrawEllipse(pen, 8.1f, 8.1f, 3.8f, 3.8f);
        }

        private static void DrawInfo(Graphics g, Pen pen, SolidBrush brush)
        {
            g.DrawEllipse(pen, 2.2f, 2.2f, 15.6f, 15.6f);
            g.FillEllipse(brush, 9.1f, 5.6f, 1.8f, 1.8f);
            g.DrawLine(pen, 10f, 9.2f, 10f, 14.4f);
        }

        private static void DrawWarning(Graphics g, Pen pen, SolidBrush brush)
        {
            using (GraphicsPath triangle = new GraphicsPath())
            {
                triangle.AddLine(10f, 2.8f, 17.8f, 16.6f);
                triangle.AddLine(17.8f, 16.6f, 2.2f, 16.6f);
                triangle.CloseFigure();
                g.DrawPath(pen, triangle);
            }

            g.DrawLine(pen, 10f, 7.6f, 10f, 11.6f);
            g.FillEllipse(brush, 9.15f, 13.2f, 1.7f, 1.7f);
        }

        private static void DrawCheck(Graphics g, Pen pen)
        {
            g.DrawEllipse(pen, 2.2f, 2.2f, 15.6f, 15.6f);
            g.DrawLines(pen, new[] { new PointF(6.3f, 10.3f), new PointF(9.1f, 13.1f), new PointF(13.9f, 7.3f) });
        }

        private static void DrawGrid(Graphics g, Pen pen)
        {
            DrawTile(g, pen, 2.6f, 2.6f, 6.2f, 6.2f);
            DrawTile(g, pen, 11.2f, 2.6f, 6.2f, 6.2f);
            DrawTile(g, pen, 2.6f, 11.2f, 6.2f, 6.2f);
            DrawTile(g, pen, 11.2f, 11.2f, 6.2f, 6.2f);
        }

        private static void DrawTile(Graphics g, Pen pen, float x, float y, float width, float height)
        {
            using (GraphicsPath tile = Theme.RoundedPath(new RectangleF(x, y, width, height), 1.6f))
            {
                g.DrawPath(pen, tile);
            }
        }

        private static void DrawBox(Graphics g, Pen pen)
        {
            using (GraphicsPath lid = new GraphicsPath())
            {
                lid.AddLine(10f, 2.6f, 17.4f, 6.6f);
                lid.AddLine(17.4f, 6.6f, 10f, 10.6f);
                lid.AddLine(10f, 10.6f, 2.6f, 6.6f);
                lid.CloseFigure();
                g.DrawPath(pen, lid);
            }

            g.DrawLines(pen, new[]
            {
                new PointF(2.6f, 6.6f), new PointF(2.6f, 14f), new PointF(10f, 18f), new PointF(10f, 10.6f)
            });

            g.DrawLines(pen, new[]
            {
                new PointF(17.4f, 6.6f), new PointF(17.4f, 14f), new PointF(10f, 18f)
            });
        }

        private static void DrawCart(Graphics g, Pen pen, SolidBrush brush)
        {
            g.DrawLine(pen, 2.4f, 3.2f, 4.4f, 3.2f);
            g.DrawLine(pen, 4.4f, 3.2f, 6.6f, 12.4f);
            g.DrawLine(pen, 6.6f, 12.4f, 16.2f, 12.4f);
            g.DrawLine(pen, 16.2f, 12.4f, 17.6f, 6.4f);
            g.DrawLine(pen, 17.6f, 6.4f, 5.6f, 6.4f);

            g.FillEllipse(brush, 7.1f, 14.6f, 2.2f, 2.2f);
            g.FillEllipse(brush, 13.7f, 14.6f, 2.2f, 2.2f);
        }

        private static void DrawLayers(Graphics g, Pen pen)
        {
            g.DrawLines(pen, new[]
            {
                new PointF(10f, 2.6f), new PointF(17.2f, 6.4f), new PointF(10f, 10.2f),
                new PointF(2.8f, 6.4f), new PointF(10f, 2.6f)
            });

            g.DrawLines(pen, new[] { new PointF(2.8f, 10.4f), new PointF(10f, 14.2f), new PointF(17.2f, 10.4f) });
            g.DrawLines(pen, new[] { new PointF(2.8f, 13.8f), new PointF(10f, 17.6f), new PointF(17.2f, 13.8f) });
        }

        private static void DrawTruck(Graphics g, Pen pen)
        {
            using (GraphicsPath cargo = Theme.RoundedPath(new RectangleF(2.4f, 5.4f, 9.6f, 8.4f), 1.4f))
            {
                g.DrawPath(pen, cargo);
            }

            g.DrawLines(pen, new[]
            {
                new PointF(12f, 8.2f), new PointF(15.2f, 8.2f), new PointF(17.6f, 10.8f),
                new PointF(17.6f, 13.8f), new PointF(12f, 13.8f)
            });

            g.DrawEllipse(pen, 4.6f, 13.4f, 3.2f, 3.2f);
            g.DrawEllipse(pen, 13.2f, 13.4f, 3.2f, 3.2f);
        }

        private static void DrawWallet(Graphics g, Pen pen, SolidBrush brush)
        {
            using (GraphicsPath body = Theme.RoundedPath(new RectangleF(2.4f, 5.4f, 15.2f, 10.4f), 2.4f))
            {
                g.DrawPath(pen, body);
            }

            g.DrawLine(pen, 2.4f, 9.2f, 17.6f, 9.2f);
            g.FillEllipse(brush, 13.6f, 11.6f, 1.9f, 1.9f);
        }

        private static void DrawChart(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 2.6f, 17.2f, 17.4f, 17.2f);

            using (GraphicsPath bar = Theme.RoundedPath(new RectangleF(4f, 10.6f, 3.2f, 6.6f), 1.2f))
            {
                g.DrawPath(pen, bar);
            }

            using (GraphicsPath bar = Theme.RoundedPath(new RectangleF(8.4f, 5.4f, 3.2f, 11.8f), 1.2f))
            {
                g.DrawPath(pen, bar);
            }

            using (GraphicsPath bar = Theme.RoundedPath(new RectangleF(12.8f, 8f, 3.2f, 9.2f), 1.2f))
            {
                g.DrawPath(pen, bar);
            }
        }

        private static void DrawGear(Graphics g, Pen pen)
        {
            const float cx = 10f;
            const float cy = 10f;

            g.DrawEllipse(pen, 5.6f, 5.6f, 8.8f, 8.8f);
            g.DrawEllipse(pen, 7.9f, 7.9f, 4.2f, 4.2f);

            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0;
                float cos = (float)Math.Cos(angle);
                float sin = (float)Math.Sin(angle);

                g.DrawLine(
                    pen,
                    cx + (cos * 4.4f), cy + (sin * 4.4f),
                    cx + (cos * 7.4f), cy + (sin * 7.4f));
            }
        }

        private static void DrawLogout(Graphics g, Pen pen)
        {
            g.DrawLines(pen, new[]
            {
                new PointF(11f, 2.8f), new PointF(3.6f, 2.8f), new PointF(3.6f, 17.2f), new PointF(11f, 17.2f)
            });

            g.DrawLine(pen, 8.6f, 10f, 17.4f, 10f);
            g.DrawLines(pen, new[] { new PointF(14.6f, 7.2f), new PointF(17.4f, 10f), new PointF(14.6f, 12.8f) });
        }

        private static void DrawPlus(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 10f, 4.6f, 10f, 15.4f);
            g.DrawLine(pen, 4.6f, 10f, 15.4f, 10f);
        }

        private static void DrawRefresh(Graphics g, Pen pen)
        {
            g.DrawArc(pen, 3.4f, 3.4f, 13.2f, 13.2f, -50f, 280f);
            g.DrawLines(pen, new[] { new PointF(11.4f, 3.2f), new PointF(14.8f, 4.6f), new PointF(13.4f, 8f) });
        }

        private static void DrawSearch(Graphics g, Pen pen)
        {
            g.DrawEllipse(pen, 3.2f, 3.2f, 10.6f, 10.6f);
            g.DrawLine(pen, 12.4f, 12.4f, 17f, 17f);
        }

        private static void DrawMinus(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 5f, 10f, 15f, 10f);
        }

        private static void DrawTrash(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 3.6f, 5.8f, 16.4f, 5.8f);
            g.DrawLine(pen, 8f, 3.2f, 12f, 3.2f);
            g.DrawLine(pen, 8.4f, 3.2f, 7.8f, 5.8f);
            g.DrawLine(pen, 11.6f, 3.2f, 12.2f, 5.8f);

            using (GraphicsPath body = Theme.RoundedPath(new RectangleF(5.4f, 5.8f, 9.2f, 11f), 2f))
            {
                g.DrawPath(pen, body);
            }

            g.DrawLine(pen, 8.6f, 8.8f, 8.6f, 13.6f);
            g.DrawLine(pen, 11.4f, 8.8f, 11.4f, 13.6f);
        }

        private static void DrawPencil(Graphics g, Pen pen)
        {
            g.DrawLines(pen, new[]
            {
                new PointF(3.6f, 16.4f), new PointF(5.1f, 12.2f), new PointF(13.2f, 4.1f),
                new PointF(15.9f, 6.8f), new PointF(7.8f, 14.9f), new PointF(3.6f, 16.4f)
            });

            g.DrawLine(pen, 5.1f, 12.2f, 7.8f, 14.9f);
            g.DrawLine(pen, 12.1f, 5.2f, 14.8f, 7.9f);
        }

        private static void DrawChevronDown(Graphics g, Pen pen)
        {
            g.DrawLines(pen, new[] { new PointF(5.4f, 8f), new PointF(10f, 12.6f), new PointF(14.6f, 8f) });
        }

        private static void DrawClose(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 5.2f, 5.2f, 14.8f, 14.8f);
            g.DrawLine(pen, 14.8f, 5.2f, 5.2f, 14.8f);
        }

        private static void DrawQuestion(Graphics g, Pen pen, SolidBrush brush)
        {
            g.DrawEllipse(pen, 2.2f, 2.2f, 15.6f, 15.6f);

            using (GraphicsPath hook = new GraphicsPath())
            {
                hook.AddBezier(7.2f, 7.4f, 7.2f, 4.4f, 12.8f, 4.4f, 12.8f, 7.4f);
                hook.AddBezier(12.8f, 7.4f, 12.8f, 9.6f, 10f, 9.6f, 10f, 11.8f);
                g.DrawPath(pen, hook);
            }

            g.FillEllipse(brush, 9.1f, 13.6f, 1.8f, 1.8f);
        }
    }
}
