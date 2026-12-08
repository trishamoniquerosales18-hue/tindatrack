using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// A rounded date field that hosts a native DateTimePicker so the calendar
    /// still works while the surrounding chrome matches FieldBox.
    /// </summary>
    internal sealed class DateField : Control
    {
        public const int CaptionHeight = 16;
        public const int CaptionGap = 6;
        public const int InputHeight = 42;
        public const int TotalHeight = CaptionHeight + CaptionGap + InputHeight;

        private readonly DateTimePicker picker;
        private string caption = string.Empty;
        private bool hovered;

        public DateField()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Size = new Size(240, TotalHeight);

            picker = new DateTimePicker();
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "MMM d, yyyy";
            picker.Font = Theme.InputFont;
            picker.CalendarMonthBackground = Theme.Surface;
            picker.CalendarForeColor = Theme.Ink;
            picker.CalendarTitleBackColor = Theme.Primary;
            picker.CalendarTitleForeColor = Color.White;
            picker.CalendarTrailingForeColor = Theme.InkFaint;
            picker.ValueChanged += (s, e) => OnValueChanged(EventArgs.Empty);

            Controls.Add(picker);
        }

        public event EventHandler ValueChanged;

        private void OnValueChanged(EventArgs e)
        {
            EventHandler handler = ValueChanged;

            if (handler != null)
            {
                handler(this, e);
            }
        }

        public string Caption
        {
            get { return caption; }
            set
            {
                caption = value ?? string.Empty;
                Invalidate();
            }
        }

        public DateTime Value
        {
            get { return picker.Value; }
            set { picker.Value = value; }
        }

        public DateTime MinDate
        {
            get { return picker.MinDate; }
            set { picker.MinDate = value; }
        }

        public DateTime MaxDate
        {
            get { return picker.MaxDate; }
            set { picker.MaxDate = value; }
        }

        public DateTimePicker Picker
        {
            get { return picker; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPicker();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutPicker();
        }

        private void LayoutPicker()
        {
            if (picker == null)
            {
                return;
            }

            int top = CaptionHeight + CaptionGap + 7;
            int height = Math.Max(20, InputHeight - 14);
            picker.SetBounds(10, top, Math.Max(40, Width - 20), height);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush backdrop = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Canvas))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            if (caption.Length > 0)
            {
                TextRenderer.DrawText(
                    g,
                    caption,
                    Theme.FieldLabelFont,
                    new Rectangle(2, 0, Math.Max(10, Width - 4), CaptionHeight),
                    Theme.InkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            RectangleF bounds = new RectangleF(
                0.5f,
                CaptionHeight + CaptionGap + 0.5f,
                Width - 1.5f,
                InputHeight - 1.5f);

            bool focused = picker != null && picker.Focused;
            Color border = focused ? Theme.Primary : (hovered ? Theme.BorderStrong : Theme.Border);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusField))
            {
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                {
                    g.FillPath(fill, path);
                }

                using (Pen pen = new Pen(border, focused ? 1.7f : 1.1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
