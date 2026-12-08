using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Product inventory page: a searchable, themed table with per-row edit and
    /// delete actions. Products are soft-deleted so old sale lines keep their
    /// product references.
    /// </summary>
    [DesignerCategory("Code")]
    public partial class ProductsForm : Form
    {
        private const int PagePad = 24;

        private readonly ProductRepository repository = new ProductRepository();
        private readonly List<Product> allProducts = new List<Product>();
        private readonly string performedBy;
        private readonly string role;

        private Label lblTitle;
        private Label lblSubtitle;
        private ProductFilterBar filterBar;
        private RoundedButton btnAddProduct;
        private MessageStrip message;
        private CardSurface listCard;
        private Label lblListTitle;
        private Label lblEmpty;
        private RoundedButton btnClearFilters;
        private DataGridView grid;
        private DataGridViewTextBoxColumn colProduct;
        private DataGridViewTextBoxColumn colCategory;
        private DataGridViewTextBoxColumn colPrice;
        private DataGridViewTextBoxColumn colStock;
        private DataGridViewTextBoxColumn colStatus;
        private DataGridViewTextBoxColumn colActions;

        private int hoverRow = -1;
        private int hoverAction = -1;
        private bool loading;
        private string highlightTerm = string.Empty;

        public ProductsForm() : this(null)
        {
        }

        public ProductsForm(string performedBy) : this(performedBy, UserRoles.Admin)
        {
        }

        public ProductsForm(string performedBy, string role)
        {
            this.performedBy = performedBy;
            this.role = UserRoles.Normalize(role);

            InitializeComponent();

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadProducts();
            };

            Resize += (s, e) => LayoutPage();
        }

        private bool CanManage
        {
            get { return UserRoles.IsAdmin(role); }
        }

        private void BuildUi()
        {
            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = Theme.GreetingFont;
            lblTitle.ForeColor = Theme.Ink;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblTitle.Text = "Your products";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = CanManage
                ? "Keep prices, stock and reorder levels up to date."
                : "Read-only product list. Ask an Admin to make changes.";

            filterBar = new ProductFilterBar();
            filterBar.FiltersChanged += (s, e) => ApplyFilter();

            btnAddProduct = new RoundedButton();
            btnAddProduct.Variant = ButtonVariant.Primary;
            btnAddProduct.Icon = AppIcon.Plus;
            btnAddProduct.IconSize = 16;
            btnAddProduct.Text = "Add product";
            btnAddProduct.CornerRadius = Theme.RadiusButton;
            btnAddProduct.Visible = CanManage;
            btnAddProduct.Click += (s, e) => AddProduct();

            message = new MessageStrip();
            message.Clear();

            listCard = new CardSurface();

            lblListTitle = new Label();
            lblListTitle.AutoSize = false;
            lblListTitle.BackColor = Color.Transparent;
            lblListTitle.Font = Theme.CardTitleFont;
            lblListTitle.ForeColor = Theme.Ink;
            lblListTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblListTitle.Text = "Product list";

            grid = new DataGridView();
            grid.Name = "gridProducts";
            ProductGridStyler.Style(grid);

            colProduct = new DataGridViewTextBoxColumn();
            colProduct.Name = "colProduct";
            colProduct.HeaderText = "Product";
            colProduct.FillWeight = 32;
            colProduct.MinimumWidth = 160;
            colProduct.SortMode = DataGridViewColumnSortMode.NotSortable;

            colCategory = new DataGridViewTextBoxColumn();
            colCategory.Name = "colCategory";
            colCategory.HeaderText = "Category";
            colCategory.FillWeight = 17;
            colCategory.MinimumWidth = 100;
            colCategory.SortMode = DataGridViewColumnSortMode.NotSortable;

            colPrice = new DataGridViewTextBoxColumn();
            colPrice.Name = "colPrice";
            colPrice.HeaderText = "Price";
            colPrice.FillWeight = 14;
            colPrice.MinimumWidth = 90;
            colPrice.SortMode = DataGridViewColumnSortMode.NotSortable;
            ProductGridStyler.AlignRight(colPrice);

            colStock = new DataGridViewTextBoxColumn();
            colStock.Name = "colStock";
            colStock.HeaderText = "Stock";
            colStock.FillWeight = 12;
            colStock.MinimumWidth = 80;
            colStock.SortMode = DataGridViewColumnSortMode.NotSortable;
            ProductGridStyler.AlignRight(colStock);

            colStatus = new DataGridViewTextBoxColumn();
            colStatus.Name = "colStatus";
            colStatus.HeaderText = "Status";
            colStatus.FillWeight = 15;
            colStatus.MinimumWidth = 110;
            colStatus.SortMode = DataGridViewColumnSortMode.NotSortable;

            colActions = new DataGridViewTextBoxColumn();
            colActions.Name = "colActions";
            colActions.HeaderText = string.Empty;
            colActions.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colActions.Width = 104;
            colActions.SortMode = DataGridViewColumnSortMode.NotSortable;
            colActions.Visible = CanManage;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colProduct, colCategory, colPrice, colStock, colStatus, colActions
            });

            grid.CellPainting += GridCellPainting;
            grid.CellMouseEnter += GridCellMouseEnter;
            grid.CellMouseLeave += GridCellMouseLeave;
            grid.CellMouseClick += GridCellMouseClick;
            grid.CellDoubleClick += GridCellDoubleClick;
            grid.KeyDown += GridKeyDown;

            lblEmpty = new Label();
            lblEmpty.AutoSize = false;
            lblEmpty.BackColor = Color.Transparent;
            lblEmpty.Font = Theme.SubtitleFont;
            lblEmpty.ForeColor = Theme.InkMuted;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.UseMnemonic = false;
            lblEmpty.Text = "No products yet.";
            lblEmpty.Visible = false;

            btnClearFilters = new RoundedButton();
            btnClearFilters.Variant = ButtonVariant.Secondary;
            btnClearFilters.Text = "Clear filters";
            btnClearFilters.CornerRadius = Theme.RadiusButton;
            btnClearFilters.Size = new Size(132, 38);
            btnClearFilters.Visible = false;
            btnClearFilters.Click += (s, e) =>
            {
                filterBar.ClearFilters();
                ApplyFilter();
            };

            listCard.Controls.Add(grid);
            listCard.Controls.Add(lblListTitle);
            listCard.Controls.Add(lblEmpty);
            listCard.Controls.Add(btnClearFilters);

            Controls.Add(listCard);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(filterBar);
            Controls.Add(btnAddProduct);
            Controls.Add(message);
        }

        // --- layout -----------------------------------------------------------

        private void LayoutPage()
        {
            if (listCard == null)
            {
                return;
            }

            int width = ClientSize.Width;
            int height = ClientSize.Height;

            if (width < 240 || height < 200)
            {
                return;
            }

            int inner = width - (PagePad * 2);

            lblTitle.SetBounds(PagePad, 18, Math.Max(120, inner - 200), 34);
            lblSubtitle.SetBounds(PagePad + 1, 54, Math.Max(120, inner - 200), 20);
            btnAddProduct.SetBounds(width - PagePad - 168, 22, 168, 44);

            filterBar.SetBounds(PagePad, 88, inner, filterBar.PreferredHeight);

            int filterBottom = filterBar.Bottom;

            message.SetBounds(PagePad, filterBottom + 10, inner, 44);

            int listTop = filterBottom + 10 +
                          (message.Visible ? message.Height + 12 : 0);
            int listHeight = Math.Max(150, height - listTop - PagePad);

            listCard.SetBounds(PagePad, listTop, inner, listHeight);

            lblListTitle.SetBounds(20, 16, 260, 26);

            int gridTop = 66;
            grid.SetBounds(
                12,
                gridTop,
                Math.Max(120, listCard.Width - 24),
                Math.Max(60, listCard.Height - gridTop - 12));

            int emptyWidth = Math.Max(120, listCard.Width - 80);

            lblEmpty.SetBounds(
                40,
                gridTop + 30,
                emptyWidth,
                60);

            btnClearFilters.SetBounds(
                40 + Math.Max(0, (emptyWidth - btnClearFilters.Width) / 2),
                gridTop + 96,
                btnClearFilters.Width,
                btnClearFilters.Height);
        }

        // --- data -------------------------------------------------------------

        private void ReloadProducts()
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                List<Product> loaded = repository.GetActive();

                allProducts.Clear();
                allProducts.AddRange(loaded);

                List<string> categories = new List<string>();

                for (int i = 0; i < allProducts.Count; i++)
                {
                    string category = allProducts[i].Category;

                    if (string.IsNullOrWhiteSpace(category))
                    {
                        continue;
                    }

                    bool exists = false;

                    for (int c = 0; c < categories.Count; c++)
                    {
                        if (string.Equals(categories[c], category.Trim(),
                            StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (!exists)
                    {
                        categories.Add(category.Trim());
                    }
                }

                filterBar.SetCategories(categories);

                // Chips can wrap to a second row once the real categories load,
                // so re-run the page layout before drawing the list underneath.
                LayoutPage();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load products. " + ex.Message);
                LayoutPage();
            }
            finally
            {
                loading = false;
            }
        }

        private void ApplyFilter()
        {
            if (grid == null)
            {
                return;
            }

            string term = filterBar.SearchTerm;
            highlightTerm = term;

            List<Product> shownProducts = ProductSearch.Filter(
                allProducts,
                term,
                filterBar.SearchField,
                filterBar.StockFilter,
                filterBar.Category);

            ProductSearch.Sort(shownProducts, filterBar.SortOrder);

            int shown = 0;

            grid.Rows.Clear();

            for (int i = 0; i < shownProducts.Count; i++)
            {
                Product product = shownProducts[i];

                string stock = string.IsNullOrEmpty(product.Unit)
                    ? product.CurrentStock.ToString()
                    : product.CurrentStock + " " + product.Unit;

                string status = product.CurrentStock <= 0
                    ? "Out of stock"
                    : (product.IsLowStock ? "Low stock" : "In stock");

                int index = grid.Rows.Add(
                    product.ProductName,
                    product.Category,
                    Money.Format(product.SellingPrice),
                    stock,
                    status,
                    string.Empty);

                grid.Rows[index].Tag = product;
                shown++;
            }

            filterBar.SetCount(shown, allProducts.Count);

            bool noProducts = allProducts.Count == 0;
            bool noMatch = !noProducts && shown == 0;

            lblEmpty.Text = noProducts
                ? "No products yet. Add your first product to start selling."
                : ProductSearch.EmptyMessage(term);

            lblEmpty.Visible = shown == 0;
            btnClearFilters.Visible = noMatch;
            grid.Visible = shown > 0;

            hoverRow = -1;
            hoverAction = -1;
        }

        // --- actions ----------------------------------------------------------

        private void AddProduct()
        {
            if (!CanManage)
            {
                return;
            }

            using (ProductDialogForm dialog = new ProductDialogForm(performedBy))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadProducts();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void EditProduct(Product product)
        {
            if (!CanManage)
            {
                return;
            }

            using (ProductDialogForm dialog = new ProductDialogForm(product, performedBy))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadProducts();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void DeleteProduct(Product product)
        {
            if (!CanManage)
            {
                return;
            }

            if (!ConfirmDialogForm.Confirm(
                this,
                "Delete this product?",
                "This can't be undone.",
                "Delete",
                true))
            {
                return;
            }

            try
            {
                repository.SoftDelete(product.ProductID);
                ReloadProducts();
                message.SetMessage(MessageKind.Success, product.ProductName + " removed from your list.");
                LayoutPage();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not delete product. " + ex.Message);
                LayoutPage();
            }
        }

        // --- grid events ------------------------------------------------------

        private void GridCellMouseEnter(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            SetHoverRow(e.RowIndex);

            if (e.ColumnIndex == colActions.Index)
            {
                int action = ActionAt(
                    e.ColumnIndex,
                    e.RowIndex,
                    grid.PointToClient(Cursor.Position));

                if (hoverAction != action)
                {
                    hoverAction = action;
                    grid.Invalidate();
                }

                grid.Cursor = Cursors.Hand;
            }
            else
            {
                if (hoverAction != -1)
                {
                    hoverAction = -1;
                    grid.Invalidate();
                }

                grid.Cursor = Cursors.Default;
            }
        }

        private void GridCellMouseLeave(object sender, DataGridViewCellEventArgs e)
        {
            SetHoverRow(-1);
            hoverAction = -1;
            grid.Cursor = Cursors.Default;
            grid.Invalidate();
        }

        private void GridCellMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colActions.Index)
            {
                return;
            }

            Product product = grid.Rows[e.RowIndex].Tag as Product;
            if (product == null)
            {
                return;
            }

            if (ActionAt(
                e.ColumnIndex,
                e.RowIndex,
                grid.PointToClient(Cursor.Position)) == 0)
            {
                EditProduct(product);
            }
            else
            {
                DeleteProduct(product);
            }
        }

        private void GridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            Product product = grid.Rows[e.RowIndex].Tag as Product;
            if (product != null)
            {
                EditProduct(product);
            }
        }

        private void GridKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Delete)
            {
                return;
            }

            if (grid.CurrentRow == null)
            {
                return;
            }

            Product product = grid.CurrentRow.Tag as Product;
            if (product == null)
            {
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                EditProduct(product);
            }
            else
            {
                DeleteProduct(product);
            }

            e.Handled = true;
        }

        private int ActionAt(int columnIndex, int rowIndex, Point location)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(columnIndex, rowIndex, false);
            return location.X - cell.X < cell.Width / 2 ? 0 : 1;
        }

        private void SetHoverRow(int rowIndex)
        {
            if (hoverRow == rowIndex)
            {
                return;
            }

            if (hoverRow >= 0 && hoverRow < grid.Rows.Count)
            {
                grid.Rows[hoverRow].DefaultCellStyle.BackColor = Theme.Surface;
            }

            hoverRow = rowIndex;

            if (hoverRow >= 0 && hoverRow < grid.Rows.Count)
            {
                grid.Rows[hoverRow].DefaultCellStyle.BackColor = Theme.Sunken;
            }

            grid.Invalidate();
        }

        private string ColumnSearchTerm(int columnIndex)
        {
            if (string.IsNullOrEmpty(highlightTerm))
            {
                return string.Empty;
            }

            ProductSearchField field = filterBar.SearchField;

            if (columnIndex == colProduct.Index)
            {
                return field == ProductSearchField.AllFields ||
                       field == ProductSearchField.Name
                    ? highlightTerm
                    : string.Empty;
            }

            if (columnIndex == colCategory.Index)
            {
                return field == ProductSearchField.AllFields ||
                       field == ProductSearchField.Category
                    ? highlightTerm
                    : string.Empty;
            }

            if (columnIndex == colStock.Index)
            {
                return field == ProductSearchField.AllFields ||
                       field == ProductSearchField.Unit
                    ? highlightTerm
                    : string.Empty;
            }

            return string.Empty;
        }

        private void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            bool isStatus = e.ColumnIndex == colStatus.Index;
            bool isActions = e.ColumnIndex == colActions.Index;
            bool isProduct = e.ColumnIndex == colProduct.Index;
            bool isCategory = e.ColumnIndex == colCategory.Index;
            bool isStock = e.ColumnIndex == colStock.Index;
            bool isText = isProduct || isCategory || isStock;
            string columnTerm = isText ? ColumnSearchTerm(e.ColumnIndex) : string.Empty;

            if (!isStatus && !isActions && columnTerm.Length == 0)
            {
                return;
            }

            bool selected = grid.Rows[e.RowIndex].Selected;
            bool hovered = e.RowIndex == hoverRow;

            Color back = selected
                ? Theme.PrimaryTint
                : (hovered ? Theme.Sunken : Theme.Surface);

            using (SolidBrush fill = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(fill, e.CellBounds);
            }

            if (columnTerm.Length > 0)
            {
                int padLeft = isStock ? 0 : 12;
                int padRight = isStock ? 16 : 12;

                Rectangle textBounds = new Rectangle(
                    e.CellBounds.X + padLeft,
                    e.CellBounds.Y,
                    Math.Max(0, e.CellBounds.Width - padLeft - padRight),
                    e.CellBounds.Height);

                ProductSearch.DrawHighlightedText(
                    e.Graphics,
                    Convert.ToString(e.Value),
                    e.CellStyle.Font ?? Theme.SubtitleFont,
                    textBounds,
                    Theme.Ink,
                    Theme.Primary,
                    Theme.AccentTint,
                    columnTerm,
                    isStock ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft);
            }
            else if (isStatus)
            {
                string text = Convert.ToString(e.Value);

                Color tint;
                Color ink;

                if (text == "Out of stock")
                {
                    tint = Theme.DangerTint;
                    ink = Theme.Danger;
                }
                else if (text == "Low stock")
                {
                    tint = Theme.AccentTint;
                    ink = Theme.Primary;
                }
                else
                {
                    tint = Theme.SuccessTint;
                    ink = Theme.Success;
                }

                ProductGridStyler.PaintPill(e.Graphics, e.CellBounds, text, tint, ink);
            }
            else
            {
                const int button = 28;
                const int gap = 6;
                int total = (button * 2) + gap;

                int x = e.CellBounds.X + ((e.CellBounds.Width - total) / 2);
                int y = e.CellBounds.Y + ((e.CellBounds.Height - button) / 2);

                ProductGridStyler.PaintIconButton(
                    e.Graphics,
                    new Rectangle(x, y, button, button),
                    AppIcon.Pencil,
                    Theme.Primary,
                    Theme.PrimaryTint,
                    hoverAction == 0);

                ProductGridStyler.PaintIconButton(
                    e.Graphics,
                    new Rectangle(x + button + gap, y, button, button),
                    AppIcon.Trash,
                    Theme.Danger,
                    Theme.DangerTint,
                    hoverAction == 1);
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
