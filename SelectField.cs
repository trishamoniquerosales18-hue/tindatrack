using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// A rounded, fully themed dropdown. WinForms' ComboBox cannot be painted
    /// consistently across Windows versions, so the list opens in a small
    /// ToolStripDropDown that uses the same palette as the rest of the app.
    /// </summary>
    internal sealed class SelectField : Control
    {
        public const int CaptionHeight = 16;
        public const int CaptionGap = 6;
        public const int InputHeight = 42;
        public const int TotalHeight = CaptionHeight + CaptionGap + InputHeight;

        private const int ItemHeight = 32;
        private const float ChevronSize = 14f;

        private readonly List<string> items = new List<string>();

        private string caption = string.Empty;
        private string placeholder = "Select...";
        private int selectedIndex = -1;
        private bool hovered;
        private bool invalid;
        private bool open;
        private bool compact;
        private int hoverIndex = -1;
        private ToolStripDropDown dropDown;
        private ListBox listBox;

        public SelectField()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Font = Theme.InputFont;
            Size = new Size(320, TotalHeight);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public event EventHandler SelectedIndexChanged;

        public string Caption
        {
            get { return caption; }
            set
            {
                caption = value ?? string.Empty;
                Invalidate();
            }
        }

        public string Placeholder
        {
            get { return placeholder; }
            set
            {
                placeholder = value ?? string.Empty;
                Invalidate();
            }
        }

        /// <summary>
        /// Hides the caption and keeps only the field itself, for dense toolbars
        /// such as the product filter bar.
        /// </summary>
        public bool Compact
        {
            get { return compact; }
            set
            {
                if (compact == value)
                {
                    return;
                }

                compact = value;
                Height = value ? InputHeight : TotalHeight;
                Invalidate();
            }
        }

        public int CurrentTotalHeight
        {
            get { return compact ? InputHeight : TotalHeight; }
        }

        public bool IsInvalid
        {
            get { return invalid; }
            set
            {
                if (invalid == value)
                {
                    return;
                }

                invalid = value;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int next = value >= 0 && value < items.Count ? value : -1;

                if (selectedIndex == next)
                {
                    return;
                }

                selectedIndex = next;
                Invalidate();

                EventHandler handler = SelectedIndexChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        public string SelectedItem
        {
            get
            {
                return selectedIndex >= 0 && selectedIndex < items.Count
                    ? items[selectedIndex]
                    : null;
            }
        }

        public void SetItems(IEnumerable<string> values)
        {
            string previous = SelectedItem;

            items.Clear();

            if (values != null)
            {
                foreach (string value in values)
                {
                    if (!string.IsNullOrWhiteSpace(value) && !items.Contains(value))
                    {
                        items.Add(value);
                    }
                }
            }

            selectedIndex = previous == null ? -1 : items.IndexOf(previous);
            Invalidate();
        }

        public void SelectItem(string value)
        {
            SelectedIndex = string.IsNullOrWhiteSpace(value) ? -1 : items.IndexOf(value);
        }

        private Rectangle FieldBounds
        {
            get
            {
                return new Rectangle(
                    0,
                    compact ? 0 : CaptionHeight + CaptionGap,
                    Math.Max(1, Width),
                    InputHeight);
            }
        }

        private void OpenDropDown()
        {
            if (!Enabled || items.Count == 0 || open)
            {
                return;
            }

            CloseDropDown();

            listBox = new ListBox();
            listBox.BorderStyle = BorderStyle.None;
            listBox.DrawMode = DrawMode.OwnerDrawFixed;
            listBox.ItemHeight = ItemHeight;
            listBox.IntegralHeight = false;
            listBox.BackColor = Theme.Surface;
            listBox.ForeColor = Theme.Ink;
            listBox.Font = Theme.InputFont;
            listBox.Items.AddRange(items.ToArray());
            listBox.SelectedIndex = selectedIndex;

            listBox.DrawItem += ListBoxDrawItem;
            listBox.MouseMove += ListBoxMouseMove;
            listBox.MouseLeave += ListBoxMouseLeave;
            listBox.Click += ListBoxClick;
            listBox.KeyDown += ListBoxKeyDown;

            int height = Math.Min(240, (items.Count * ItemHeight) + 4);

            ToolStripControlHost host = new ToolStripControlHost(listBox);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = new Size(Width, height);

            dropDown = new ToolStripDropDown();
            dropDown.Padding = Padding.Empty;
            dropDown.Margin = Padding.Empty;
            dropDown.AutoSize = false;
            dropDown.DropShadowEnabled = true;
            dropDown.BackColor = Theme.Surface;
            dropDown.Items.Add(host);
            dropDown.Size = new Size(Width, height);
            dropDown.Closed += DropDownClosed;

            open = true;
            Invalidate();
            dropDown.Show(this, new Point(0, Height), ToolStripDropDownDirection.BelowRight);
        }

        private void CloseDropDown()
        {
            ToolStripDropDown closing = dropDown;
            dropDown = null;
            listBox = null;
            open = false;

            if (closing != null)
            {
                closing.Close();
                closing.Dispose();
            }

            Invalidate();
        }

        private void DropDownClosed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            open = false;
            Invalidate();
        }

        private void ListBoxDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= items.Count)
            {
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hot = e.Index == hoverIndex;

            Color back = selected
                ? Theme.PrimaryTint
                : (hot ? Theme.Sunken : Theme.Surface);

            using (SolidBrush brush = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            TextRenderer.DrawText(
                e.Graphics,
                items[e.Index],
                Theme.InputFont,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height),
                selected ? Theme.Primary : Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private void ListBoxMouseMove(object sender, MouseEventArgs e)
        {
            int index = listBox == null ? -1 : listBox.IndexFromPoint(e.Location);

            if (hoverIndex != index)
            {
                hoverIndex = index;
                listBox.Invalidate();
            }
        }

        private void ListBoxMouseLeave(object sender, EventArgs e)
        {
            hoverIndex = -1;

            if (listBox != null)
            {
                listBox.Invalidate();
            }
        }

        private void ListBoxClick(object sender, EventArgs e)
        {
            if (listBox != null && listBox.SelectedIndex >= 0)
            {
                SelectedIndex = listBox.SelectedIndex;
                CloseDropDown();
            }
        }

        private void ListBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && listBox != null && listBox.SelectedIndex >= 0)
            {
                SelectedIndex = listBox.SelectedIndex;
                CloseDropDown();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                CloseDropDown();
                e.Handled = true;
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            OpenDropDown();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down)
            {
                OpenDropDown();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && open)
            {
                CloseDropDown();
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Surface))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            if (!compact && caption.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    caption,
                    Theme.FieldLabelFont,
                    new Rectangle(2, 0, Math.Max(10, Width - 4), CaptionHeight),
                    invalid ? Theme.Danger : Theme.InkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            Rectangle field = FieldBounds;

            Color border;
            Color textColour;
            Color chevron;

            if (!Enabled)
            {
                border = Theme.Border;
                textColour = Theme.InkFaint;
                chevron = Theme.InkFaint;
            }
            else if (invalid)
            {
                border = Theme.Danger;
                textColour = Theme.Ink;
                chevron = Theme.Danger;
            }
            else if (open || Focused)
            {
                border = Theme.Primary;
                textColour = Theme.Ink;
                chevron = Theme.Primary;
            }
            else
            {
                border = hovered ? Theme.BorderStrong : Theme.Border;
                textColour = Theme.Ink;
                chevron = Theme.InkFaint;
            }

            RectangleF bounds = new RectangleF(
                field.X + 0.5f,
                field.Y + 0.5f,
                field.Width - 1.5f,
                field.Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusField))
            {
                using (SolidBrush fill = new SolidBrush(Enabled ? Theme.Surface : Theme.Sunken))
                {
                    g.FillPath(fill, path);
                }

                using (Pen pen = new Pen(border, open || Focused ? 1.7f : 1.1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            string label = SelectedItem;
            bool showingPlaceholder = string.IsNullOrEmpty(label);

            if (showingPlaceholder)
            {
                label = placeholder;
            }

            TextRenderer.DrawText(
                g,
                label,
                Theme.InputFont,
                new Rectangle(field.X + 12, field.Y, Math.Max(10, field.Width - 44), field.Height),
                showingPlaceholder ? Theme.InkFaint : textColour,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            IconPainter.Draw(
                g,
                AppIcon.ChevronDown,
                new RectangleF(
                    field.Right - 28f,
                    field.Y + ((field.Height - ChevronSize) / 2f),
                    ChevronSize,
                    ChevronSize),
                chevron,
                1.5f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CloseDropDown();
            }

            base.Dispose(disposing);
        }
    }
}
