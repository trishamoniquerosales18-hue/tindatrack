using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Applies the Tindahan Warm palette to a native DataGridView and provides
    /// the small painted pieces (status pills and icon actions) that the
    /// products table draws inside its cells.
    /// </summary>
    internal static class ProductGridStyler
    {
        public static void Style(DataGridView grid)
        {
            grid.BackgroundColor = Theme.Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Theme.Border;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AllowUserToResizeColumns = false;
            grid.AllowUserToOrderColumns = false;
            grid.MultiSelect = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 44;
            grid.RowTemplate.Height = 52;

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.Sunken,
                ForeColor = Theme.InkMuted,
                SelectionBackColor = Theme.Sunken,
                SelectionForeColor = Theme.InkMuted,
                Font = Theme.FieldLabelFont,
                Padding = new Padding(12, 0, 0, 0),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                WrapMode = DataGridViewTriState.False
            };

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.Surface,
                ForeColor = Theme.Ink,
                SelectionBackColor = Theme.PrimaryTint,
                SelectionForeColor = Theme.Ink,
                Font = Theme.SubtitleFont,
                Padding = new Padding(12, 0, 0, 0),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                WrapMode = DataGridViewTriState.False
            };

            grid.RowTemplate.DefaultCellStyle = grid.DefaultCellStyle;
        }

        /// <summary>Right-aligns a column and gives its numbers breathing room.</summary>
        public static void AlignRight(DataGridViewColumn column)
        {
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.DefaultCellStyle.Padding = new Padding(0, 0, 16, 0);

            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Padding = new Padding(0, 0, 16, 0);
        }

        /// <summary>Paints a rounded status pill inside a cell rectangle.</summary>
        public static void PaintPill(
            Graphics g,
            Rectangle cell,
            string text,
            Color fill,
            Color ink)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            Size measured = TextRenderer.MeasureText(
                text,
                Theme.CaptionFont,
                Size.Empty,
                TextFormatFlags.NoPadding);

            int width = measured.Width + 18;
            int height = 22;
            Rectangle pill = new Rectangle(
                cell.X + 10,
                cell.Y + ((cell.Height - height) / 2),
                width,
                height);

            using (GraphicsPath path = Theme.RoundedPath(pill, height / 2f))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                g,
                text,
                Theme.CaptionFont,
                pill,
                ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        /// <summary>
        /// Paints one quiet icon button. Used for the edit and delete actions
        /// on each product row.
        /// </summary>
        public static void PaintIconButton(
            Graphics g,
            Rectangle bounds,
            AppIcon icon,
            Color ink,
            Color hoverFill,
            bool hovered)
        {
            if (hovered)
            {
                using (GraphicsPath path = Theme.RoundedPath(bounds, 9f))
                using (SolidBrush fill = new SolidBrush(hoverFill))
                {
                    g.FillPath(fill, path);
                }
            }

            float size = 15f;
            IconPainter.Draw(
                g,
                icon,
                new RectangleF(
                    bounds.X + ((bounds.Width - size) / 2f),
                    bounds.Y + ((bounds.Height - size) / 2f),
                    size,
                    size),
                ink,
                1.5f);
        }
    }
}
