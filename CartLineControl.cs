using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// One product line inside the POS cart. Shows the name, unit price, line
    /// total and a small stepper plus an editable quantity box so the cashier
    /// can change quantity without leaving the sale.
    /// </summary>
    internal sealed class CartLineControl : Control
    {
        private const int PadX = 12;
        private const int ButtonSize = 26;
        private const int RemoveSize = 26;
        private const int QuantityWidth = 56;
        private const int ControlGap = 6;
        private const int ControlsTop = 38;
        private const int BaseHeight = 78;
        private const int HintHeight = 20;
        private const int MaxQuantity = 9999;

        private readonly RoundedButton minus;
        private readonly RoundedButton plus;
        private readonly RoundedButton remove;
        private readonly QuantityBox quantity;
        private readonly Label hint;

        private CartLine line;
        private Rectangle unitBounds;
        private bool applying;

        public CartLineControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Surface;
            Height = BaseHeight;
            Width = 320;

            minus = new RoundedButton();
            minus.Variant = ButtonVariant.Secondary;
            minus.CornerRadius = 9;
            minus.Font = Theme.GlyphFont;
            minus.Text = "\u2212";
            minus.Icon = AppIcon.None;
            minus.Click += (s, e) => ChangeQuantity(-1);

            plus = new RoundedButton();
            plus.Variant = ButtonVariant.Secondary;
            plus.CornerRadius = 9;
            plus.Font = Theme.GlyphFont;
            plus.Text = "+";
            plus.Icon = AppIcon.None;
            plus.Click += (s, e) => ChangeQuantity(1);

            quantity = new QuantityBox();
            quantity.Size = new Size(QuantityWidth, ButtonSize);
            quantity.CommitRequested += (s, e) => ApplyTypedQuantity();
            quantity.CancelRequested += (s, e) => HideHint();

            remove = new RoundedButton();
            remove.Variant = ButtonVariant.Danger;
            remove.CornerRadius = 9;
            remove.Icon = AppIcon.Trash;
            remove.IconSize = 14;
            remove.Text = string.Empty;
            remove.Click += (s, e) => RaiseRemove();

            hint = new Label();
            hint.AutoSize = false;
            hint.BackColor = Theme.Surface;
            hint.Font = Theme.CaptionFont;
            hint.ForeColor = Theme.Accent;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hint.UseMnemonic = false;
            hint.Visible = false;

            Controls.Add(minus);
            Controls.Add(quantity);
            Controls.Add(plus);
            Controls.Add(remove);
            Controls.Add(hint);

            LayoutChildren();
        }

        public event EventHandler QuantityChanged;

        public event EventHandler RemoveRequested;

        public CartLine Line
        {
            get { return line; }
            set
            {
                line = value;
                Sync();
            }
        }

        /// <summary>Puts the caret in the quantity box so typing replaces the value.</summary>
        public void FocusQuantity()
        {
            if (quantity == null || quantity.IsDisposed || !Visible)
            {
                return;
            }

            quantity.FocusInput();
        }

        private int StockLimit()
        {
            int stock = line == null || line.Product == null
                ? 0
                : line.Product.CurrentStock;

            if (stock < 0)
            {
                stock = 0;
            }

            return Math.Min(stock, MaxQuantity);
        }

        private void Sync()
        {
            if (line == null)
            {
                return;
            }

            quantity.SetValue(line.Quantity);

            int stock = StockLimit();
            minus.Enabled = line.Quantity > 1;
            plus.Enabled = stock > 0 && line.Quantity < MaxQuantity;

            Invalidate();
        }

        private void ChangeQuantity(int delta)
        {
            if (line == null)
            {
                return;
            }

            int max = StockLimit();
            int next = line.Quantity + delta;

            if (next < 1)
            {
                next = 1;
            }

            bool clamped = false;

            if (next > max)
            {
                next = max;
                clamped = true;
            }

            if (next == line.Quantity)
            {
                if (clamped)
                {
                    ShowHint(LimitMessage(max));
                }

                return;
            }

            line.Quantity = next;
            Sync();

            if (clamped)
            {
                ShowHint(LimitMessage(max));
            }
            else
            {
                HideHint();
            }

            RaiseQuantityChanged();
        }

        private void ApplyTypedQuantity()
        {
            if (line == null || applying)
            {
                return;
            }

            applying = true;

            try
            {
                string digits = quantity.Text.Trim();
                int requested;

                if (digits.Length == 0 ||
                    !int.TryParse(digits, out requested) ||
                    requested <= 0)
                {
                    AskRemove();
                    return;
                }

                int max = StockLimit();
                bool clamped = false;

                if (requested > max)
                {
                    requested = max;
                    clamped = true;
                }

                if (requested < 1)
                {
                    requested = 1;
                }

                if (requested == line.Quantity)
                {
                    Sync();

                    if (clamped)
                    {
                        ShowHint(LimitMessage(max));
                    }
                    else
                    {
                        HideHint();
                    }

                    return;
                }

                line.Quantity = requested;
                Sync();

                if (clamped)
                {
                    ShowHint(LimitMessage(max));
                }
                else
                {
                    HideHint();
                }

                RaiseQuantityChanged();
            }
            finally
            {
                applying = false;
            }
        }

        private void AskRemove()
        {
            string name = line == null || line.Product == null
                ? "this item"
                : line.Product.ProductName;

            bool remove = ThemedDialog.Confirm(
                FindForm(),
                "Remove item",
                "Remove " + name + " from the sale?",
                "Remove",
                "Keep",
                true,
                AppIcon.Trash);

            if (remove)
            {
                RaiseRemove();
                return;
            }

            quantity.ResetToCommitted();
            HideHint();
        }

        private string LimitMessage(int max)
        {
            int stock = line == null || line.Product == null
                ? 0
                : line.Product.CurrentStock;

            if (max >= MaxQuantity && stock > MaxQuantity)
            {
                return "Maximum " + MaxQuantity + " per line";
            }

            return "Only " + max + " left in stock";
        }

        private void ShowHint(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                HideHint();
                return;
            }

            hint.Text = text;
            hint.Visible = true;

            int wanted = BaseHeight + HintHeight;
            if (Height != wanted)
            {
                Height = wanted;
            }

            Invalidate();
        }

        private void HideHint()
        {
            hint.Text = string.Empty;
            hint.Visible = false;

            if (Height != BaseHeight)
            {
                Height = BaseHeight;
            }

            Invalidate();
        }

        private void RaiseQuantityChanged()
        {
            EventHandler handler = QuantityChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RaiseRemove()
        {
            EventHandler handler = RemoveRequested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (minus == null)
            {
                return;
            }

            int x = PadX;

            minus.SetBounds(x, ControlsTop, ButtonSize, ButtonSize);
            x += ButtonSize + ControlGap;

            quantity.SetBounds(x, ControlsTop, QuantityWidth, ButtonSize);
            x += QuantityWidth + ControlGap;

            plus.SetBounds(x, ControlsTop, ButtonSize, ButtonSize);

            int trashX = Width - PadX - RemoveSize;
            remove.SetBounds(trashX, ControlsTop, RemoveSize, RemoveSize);

            int unitX = x + ButtonSize + 10;
            int unitWidth = Math.Max(0, trashX - 8 - unitX);
            unitBounds = new Rectangle(unitX, ControlsTop, unitWidth, ButtonSize);

            hint.SetBounds(
                PadX,
                BaseHeight - 12,
                Math.Max(20, Width - (PadX * 2)),
                HintHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush fill = new SolidBrush(Theme.Surface))
            {
                g.FillRectangle(fill, ClientRectangle);
            }

            using (Pen rule = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(rule, PadX, Height - 0.5f, Width - PadX, Height - 0.5f);
            }

            if (line == null || line.Product == null)
            {
                return;
            }

            Rectangle nameBounds = new Rectangle(
                PadX,
                6,
                Math.Max(20, Width - (PadX * 2) - 112),
                26);

            TextRenderer.DrawText(
                g,
                line.Product.ProductName,
                Theme.InputFont,
                nameBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(
                g,
                Money.Format(line.LineTotal),
                Theme.CardTitleFont,
                new Rectangle(Width - PadX - 104, 6, 104, 26),
                Theme.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            if (unitBounds.Width > 20)
            {
                TextRenderer.DrawText(
                    g,
                    Money.Format(line.UnitPrice) + " each",
                    Theme.CaptionFont,
                    unitBounds,
                    Theme.InkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
