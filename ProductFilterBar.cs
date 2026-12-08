using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Shared search and filter strip used by the Products page and the POS
    /// product grid. It owns the search box, the "Search in:" field selector,
    /// category chips, the stock and sort dropdowns, and the result count.
    /// </summary>
    internal sealed class ProductFilterBar : Control
    {
        private const int TopRow = 42;
        private const int Gap = 8;
        private const int BottomRow = 42;
        private const int ChipGap = 8;
        private const int ChipHeight = 34;

        private readonly SearchBox searchBox;
        private readonly Label lblSearchIn;
        private readonly SelectField fieldSelect;
        private readonly FlowLayoutPanel chipsPanel;
        private readonly SelectField stockSelect;
        private readonly SelectField sortSelect;
        private readonly Label lblCount;
        private readonly Timer debounce;
        private readonly List<RoundedButton> chipButtons = new List<RoundedButton>();

        private string selectedCategory = "All";
        private int chipsHeight = ChipHeight;
        private bool suppress;
        private bool layingOut;

        public ProductFilterBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Theme.Canvas;
            Height = PreferredHeight;

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search products...";
            searchBox.TextChanged += OnSearchTextChanged;

            lblSearchIn = new Label();
            lblSearchIn.AutoSize = false;
            lblSearchIn.BackColor = Color.Transparent;
            lblSearchIn.Font = Theme.FieldLabelFont;
            lblSearchIn.ForeColor = Theme.InkMuted;
            lblSearchIn.TextAlign = ContentAlignment.MiddleLeft;
            lblSearchIn.Text = "Search in:";

            fieldSelect = new SelectField();
            fieldSelect.Compact = true;
            fieldSelect.Placeholder = "All fields";
            fieldSelect.SetItems(new[]
            {
                "All fields", "Product name", "Category", "Unit"
            });
            fieldSelect.SelectedIndex = 0;
            fieldSelect.SelectedIndexChanged += OnFilterChanged;

            chipsPanel = new FlowLayoutPanel();
            chipsPanel.BackColor = Color.Transparent;
            chipsPanel.FlowDirection = FlowDirection.LeftToRight;
            chipsPanel.WrapContents = true;
            chipsPanel.AutoScroll = false;
            chipsPanel.AutoSize = true;
            chipsPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            chipsPanel.Padding = new Padding(0);
            chipsPanel.Margin = new Padding(0);

            stockSelect = new SelectField();
            stockSelect.Compact = true;
            stockSelect.SetItems(new[]
            {
                "All stock", "In stock", "Low stock", "Out of stock"
            });
            stockSelect.SelectedIndex = 0;
            stockSelect.SelectedIndexChanged += OnFilterChanged;

            sortSelect = new SelectField();
            sortSelect.Compact = true;
            sortSelect.SetItems(new[]
            {
                "Name (A-Z)",
                "Price (low to high)",
                "Price (high to low)",
                "Stock (low to high)",
                "Recently added"
            });
            sortSelect.SelectedIndex = 0;
            sortSelect.SelectedIndexChanged += OnFilterChanged;

            lblCount = new Label();
            lblCount.AutoSize = false;
            lblCount.BackColor = Color.Transparent;
            lblCount.Font = Theme.CaptionFont;
            lblCount.ForeColor = Theme.InkMuted;
            lblCount.TextAlign = ContentAlignment.MiddleRight;
            lblCount.Text = "0 products";

            debounce = new Timer();
            debounce.Interval = 250;
            debounce.Tick += OnDebounceTick;

            Controls.Add(searchBox);
            Controls.Add(lblSearchIn);
            Controls.Add(fieldSelect);
            Controls.Add(chipsPanel);
            Controls.Add(stockSelect);
            Controls.Add(sortSelect);
            Controls.Add(lblCount);

            SetCategories(new string[0]);
        }

        /// <summary>Raised when the search text, field, category, stock or sort changes.</summary>
        public event EventHandler FiltersChanged;

        public int PreferredHeight
        {
            get { return TopRow + Gap + chipsHeight + Gap + BottomRow; }
        }

        public string SearchTerm
        {
            get { return searchBox.Text.Trim(); }
        }

        public string Category
        {
            get { return selectedCategory; }
        }

        public ProductSearchField SearchField
        {
            get
            {
                switch (fieldSelect.SelectedIndex)
                {
                    case 1:
                        return ProductSearchField.Name;
                    case 2:
                        return ProductSearchField.Category;
                    case 3:
                        return ProductSearchField.Unit;
                    default:
                        return ProductSearchField.AllFields;
                }
            }
        }

        public ProductStockFilter StockFilter
        {
            get
            {
                switch (stockSelect.SelectedIndex)
                {
                    case 1:
                        return ProductStockFilter.InStock;
                    case 2:
                        return ProductStockFilter.LowStock;
                    case 3:
                        return ProductStockFilter.OutOfStock;
                    default:
                        return ProductStockFilter.AllStock;
                }
            }
        }

        public ProductSortOrder SortOrder
        {
            get
            {
                switch (sortSelect.SelectedIndex)
                {
                    case 1:
                        return ProductSortOrder.PriceLowToHigh;
                    case 2:
                        return ProductSortOrder.PriceHighToLow;
                    case 3:
                        return ProductSortOrder.StockLowToHigh;
                    case 4:
                        return ProductSortOrder.RecentlyAdded;
                    default:
                        return ProductSortOrder.NameAscending;
                }
            }
        }

        public void SetCategories(IEnumerable<string> values)
        {
            suppress = true;

            try
            {
                string previous = selectedCategory;
                List<string> categories = new List<string>();

                categories.Add("All");

                if (values != null)
                {
                    foreach (string value in values)
                    {
                        AddUnique(categories, value);
                    }
                }

                if (categories.Count > 2)
                {
                    categories.Sort(1, categories.Count - 1,
                        StringComparer.CurrentCultureIgnoreCase);
                }

                bool stillThere = false;

                for (int i = 0; i < categories.Count; i++)
                {
                    if (string.Equals(categories[i], previous,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        stillThere = true;
                        break;
                    }
                }

                selectedCategory = stillThere ? previous : "All";

                while (chipsPanel.Controls.Count > 0)
                {
                    chipsPanel.Controls[0].Dispose();
                }

                chipButtons.Clear();

                for (int i = 0; i < categories.Count; i++)
                {
                    AddChip(categories[i]);
                }

                UpdateChipStates();
                LayoutChildren();
            }
            finally
            {
                suppress = false;
            }
        }

        public void SetCount(int shown, int total)
        {
            if (total <= 0)
            {
                lblCount.Text = "0 products";
            }
            else if (shown == total)
            {
                lblCount.Text = shown == 1 ? "1 product" : shown + " products";
            }
            else
            {
                lblCount.Text = shown + " of " + total + " products";
            }
        }

        public void ClearFilters()
        {
            debounce.Stop();
            suppress = true;

            try
            {
                searchBox.Clear();
                fieldSelect.SelectedIndex = 0;
                stockSelect.SelectedIndex = 0;
                sortSelect.SelectedIndex = 0;
                selectedCategory = "All";
                UpdateChipStates();
            }
            finally
            {
                suppress = false;
            }

            RaiseChanged();
        }

        public void FocusSearch()
        {
            searchBox.FocusInput();
        }

        private void AddChip(string label)
        {
            RoundedButton chip = new RoundedButton();
            chip.Variant = ButtonVariant.ChipFilter;
            chip.Text = label;
            chip.CornerRadius = ChipHeight / 2;
            chip.Font = Theme.ButtonFont;
            chip.Margin = new Padding(0, 0, ChipGap, 0);
            chip.Active = string.Equals(
                label, selectedCategory, StringComparison.OrdinalIgnoreCase);

            Size measured = TextRenderer.MeasureText(
                label,
                Theme.ButtonFont,
                Size.Empty,
                TextFormatFlags.NoPadding);

            chip.Size = new Size(measured.Width + 30, ChipHeight);
            chip.Click += (s, e) =>
            {
                selectedCategory = label;
                UpdateChipStates();
                RaiseChanged();
            };

            chipButtons.Add(chip);
            chipsPanel.Controls.Add(chip);
        }

        private void UpdateChipStates()
        {
            for (int i = 0; i < chipButtons.Count; i++)
            {
                chipButtons[i].Active = string.Equals(
                    chipButtons[i].Text,
                    selectedCategory,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        private void OnSearchTextChanged(object sender, EventArgs e)
        {
            if (suppress)
            {
                return;
            }

            debounce.Stop();
            debounce.Start();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            debounce.Stop();
            RaiseChanged();
        }

        private void OnFilterChanged(object sender, EventArgs e)
        {
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            if (suppress)
            {
                return;
            }

            EventHandler handler = FiltersChanged;

            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private static void AddUnique(List<string> target, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string trimmed = value.Trim();

            for (int i = 0; i < target.Count; i++)
            {
                if (string.Equals(target[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            target.Add(trimmed);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (layingOut || chipsPanel == null)
            {
                return;
            }

            layingOut = true;

            try
            {
                int width = Math.Max(320, ClientSize.Width);
                const int fieldWidth = 150;
                const int labelWidth = 68;
                const int searchGap = 12;

                int searchWidth = Math.Max(
                    180,
                    width - labelWidth - fieldWidth - (searchGap * 2));

                searchBox.SetBounds(0, 0, searchWidth, TopRow);
                lblSearchIn.SetBounds(searchBox.Right + searchGap, 0, labelWidth, TopRow);
                fieldSelect.SetBounds(lblSearchIn.Right + 6, 0, fieldWidth, TopRow);

                chipsPanel.MaximumSize = new Size(width, 0);
                chipsPanel.MinimumSize = new Size(width, 0);
                chipsPanel.SetBounds(0, TopRow + Gap, width, 0);

                int desired = Math.Max(ChipHeight, chipsPanel.PreferredSize.Height);

                if (desired != chipsHeight)
                {
                    chipsHeight = desired;
                }

                chipsPanel.SetBounds(0, TopRow + Gap, width, chipsHeight);

                int bottom = TopRow + Gap + chipsHeight + Gap;
                stockSelect.SetBounds(0, bottom, 150, BottomRow);
                sortSelect.SetBounds(158, bottom, 190, BottomRow);
                lblCount.SetBounds(Math.Max(0, width - 230), bottom, 230, BottomRow);

                int preferred = bottom + BottomRow;

                if (Height != preferred)
                {
                    Height = preferred;
                }
            }
            finally
            {
                layingOut = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && debounce != null)
            {
                debounce.Stop();
                debounce.Tick -= OnDebounceTick;
                debounce.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
