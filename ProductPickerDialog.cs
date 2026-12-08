using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Searchable multi-select product picker used when linking the products a
    /// supplier carries. Selection is kept in a set of ids so filtering or
    /// sorting the list never loses a tick.
    /// </summary>
    internal sealed class ProductPickerDialog : Form
    {
        private const int DialogWidth = 580;
        private const int DialogHeight = 600;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly HashSet<int> selected = new HashSet<int>();
        private readonly List<Product> products = new List<Product>();
        private readonly ProductRepository repository = new ProductRepository();

        private SearchBox searchBox;
        private DataGridView grid;
        private DataGridViewTextBoxColumn colPick;
        private DataGridViewTextBoxColumn colProduct;
        private DataGridViewTextBoxColumn colCategory;
        private DataGridViewTextBoxColumn colStock;
        private Label lblSummary;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public ProductPickerDialog() : this(null)
        {
        }

        public ProductPickerDialog(IEnumerable<int> preselected)
        {
            if (preselected != null)
            {
                foreach (int id in preselected)
                {
                    selected.Add(id);
                }
            }

            BuildUi();
            LoadProducts();
        }

        /// <summary>The ids the user ticked when the dialog closed with OK.</summary>
        public List<int> SelectedProductIds
        {
            get
            {
                List<int> ids = new List<int>(selected);
                ids.Sort();
                return ids;
            }
        }

        private void BuildUi()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Choose products";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Products supplied";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Tick every product this supplier delivers.";

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search products...";
            searchBox.TextChanged += (s, e) => RebuildRows();

            grid = new DataGridView();
            ProductGridStyler.Style(grid);
            grid.RowTemplate.Height = 46;

            colPick = new DataGridViewTextBoxColumn();
            colPick.Name = "colPick";
            colPick.HeaderText = string.Empty;
            colPick.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colPick.Width = 46;
            colPick.SortMode = DataGridViewColumnSortMode.NotSortable;

            colProduct = new DataGridViewTextBoxColumn();
            colProduct.Name = "colProduct";
            colProduct.HeaderText = "Product";
            colProduct.FillWeight = 58;
            colProduct.MinimumWidth = 160;
            colProduct.SortMode = DataGridViewColumnSortMode.Automatic;

            colCategory = new DataGridViewTextBoxColumn();
            colCategory.Name = "colCategory";
            colCategory.HeaderText = "Category";
            colCategory.FillWeight = 28;
            colCategory.MinimumWidth = 100;
            colCategory.SortMode = DataGridViewColumnSortMode.Automatic;

            colStock = new DataGridViewTextBoxColumn();
            colStock.Name = "colStock";
            colStock.HeaderText = "Stock";
            colStock.FillWeight = 14;
            colStock.MinimumWidth = 70;
            colStock.SortMode = DataGridViewColumnSortMode.NotSortable;
            ProductGridStyler.AlignRight(colStock);

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colPick, colProduct, colCategory, colStock
            });

            grid.CellPainting += GridCellPainting;
            grid.CellClick += GridCellClick;
            grid.CellDoubleClick += GridCellDoubleClick;
            grid.KeyDown += GridKeyDown;

            lblSummary = new Label();
            lblSummary.AutoSize = false;
            lblSummary.BackColor = Color.Transparent;
            lblSummary.Font = Theme.CaptionFont;
            lblSummary.ForeColor = Theme.InkMuted;
            lblSummary.TextAlign = ContentAlignment.MiddleLeft;

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Save selection";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);
            searchBox.SetBounds(Pad, 88, InnerWidth, 42);
            grid.SetBounds(Pad, 142, InnerWidth, 342);

            lblSummary.SetBounds(Pad, 496, 220, 22);
            cancelButton.SetBounds(DialogWidth - Pad - 110, 526, 110, 46);
            saveButton.SetBounds(DialogWidth - Pad - 110 - 12 - 160, 526, 160, 46);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(searchBox);
            Controls.Add(grid);
            Controls.Add(lblSummary);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => searchBox.Focus();
        }

        private void LoadProducts()
        {
            try
            {
                products.Clear();
                products.AddRange(repository.GetActive());
            }
            catch (Exception)
            {
                // An empty list still lets the user cancel out cleanly.
            }

            RebuildRows();
        }

        private void RebuildRows()
        {
            if (grid == null)
            {
                return;
            }

            string term = searchBox == null ? string.Empty : searchBox.Text.Trim();

            grid.Rows.Clear();

            for (int i = 0; i < products.Count; i++)
            {
                Product product = products[i];

                if (!Matches(product, term))
                {
                    continue;
                }

                string stock = string.IsNullOrEmpty(product.Unit)
                    ? product.CurrentStock.ToString()
                    : product.CurrentStock + " " + product.Unit;

                int index = grid.Rows.Add(
                    string.Empty,
                    product.ProductName,
                    product.Category,
                    stock);

                grid.Rows[index].Tag = product;
            }

            UpdateSummary();
        }

        private static bool Matches(Product product, string term)
        {
            if (term.Length == 0)
            {
                return true;
            }

            return Contains(product.ProductName, term)
                || Contains(product.Category, term)
                || Contains(product.Unit, term);
        }

        private static bool Contains(string value, string term)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void UpdateSummary()
        {
            if (lblSummary == null)
            {
                return;
            }

            lblSummary.Text = selected.Count == 1
                ? "1 product selected"
                : selected.Count + " products selected";
        }

        private void Toggle(Product product)
        {
            if (product == null)
            {
                return;
            }

            if (selected.Contains(product.ProductID))
            {
                selected.Remove(product.ProductID);
            }
            else
            {
                selected.Add(product.ProductID);
            }

            UpdateSummary();
            grid.Invalidate();
        }

        private void GridCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colPick.Index)
            {
                return;
            }

            Toggle(grid.Rows[e.RowIndex].Tag as Product);
        }

        private void GridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            Toggle(grid.Rows[e.RowIndex].Tag as Product);
        }

        private void GridKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Space || grid.CurrentRow == null)
            {
                return;
            }

            Toggle(grid.CurrentRow.Tag as Product);
            e.Handled = true;
        }

        private void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colPick.Index)
            {
                return;
            }

            bool selectedRow = grid.Rows[e.RowIndex].Selected;
            Color back = selectedRow ? Theme.PrimaryTint : Theme.Surface;

            using (SolidBrush fill = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(fill, e.CellBounds);
            }

            Product product = grid.Rows[e.RowIndex].Tag as Product;
            bool ticked = product != null && selected.Contains(product.ProductID);

            const int size = 20;
            Rectangle box = new Rectangle(
                e.CellBounds.X + ((e.CellBounds.Width - size) / 2),
                e.CellBounds.Y + ((e.CellBounds.Height - size) / 2),
                size,
                size);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath path = Theme.RoundedPath(box, 6f))
            {
                using (SolidBrush fill = new SolidBrush(ticked ? Theme.Primary : Theme.Surface))
                {
                    e.Graphics.FillPath(fill, path);
                }

                using (Pen pen = new Pen(ticked ? Theme.Primary : Theme.BorderStrong, 1.3f))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }

            if (ticked)
            {
                IconPainter.Draw(
                    e.Graphics,
                    AppIcon.Check,
                    new RectangleF(box.X + 3f, box.Y + 3f, 14f, 14f),
                    Color.White,
                    2f);
            }

            using (Pen rule = new Pen(Theme.Border, 1f))
            {
                e.Graphics.DrawLine(
                    rule,
                    e.CellBounds.Left,
                    e.CellBounds.Bottom - 0.5f,
                    e.CellBounds.Right,
                    e.CellBounds.Bottom - 0.5f);
            }

            e.Handled = true;
        }
    }
}
