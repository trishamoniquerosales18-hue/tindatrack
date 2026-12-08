using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// A white rounded card that floats on the canvas colour. Corners are
    /// repainted with the canvas colour so the shape reads as cut out.
    /// </summary>
    public sealed class CardSurface : Panel
    {
        public CardSurface()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush canvas = new SolidBrush(Theme.Canvas))
            {
                g.FillRectangle(canvas, ClientRectangle);
            }

            RectangleF bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusCard))
            {
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                {
                    g.FillPath(fill, path);
                }

                using (Pen border = new Pen(Theme.Border, 1f))
                {
                    g.DrawPath(border, path);
                }
            }
        }
    }
}
