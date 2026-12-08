using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Inventory workspace: summary cards, stock levels with low/out filters,
    /// Stock In and Adjust Stock actions, and the full movement ledger.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class InventoryForm : Form
    {
        private const int PagePad = 24;
        private const int CardGap = 14;

        private readonly InventoryRepository repository = new InventoryRepository();
        private readonly string performedBy;
        private readonly string role;
        private readonly List<InventoryRow> allRows = new List<InventoryRow>();
        private readonly List<StockMovement> allMovements = new List<StockMovement>();

        private Label lblTitle;
        private Label lblSubtitle;
        private RoundedButton btnStockIn;
        private StatCard cardTotal;
        private StatCard cardValue;
        private StatCard cardLow;
        private StatCard cardOut;
        private RoundedButton btnStockTab;
        private RoundedButton btnMovementsTab;
        private SearchBox searchBox;
        private RoundedButton chipAll;
        private RoundedButton chipLow;
        private RoundedButton chipOut;
        private MessageStrip message;
        private CardSurface listCard;
        private Label lblListTitle;
        private Label lblListCount;
        private DataGridView grid;
        private DataGridView movementGrid;
        private EmptyStateControl stockEmpty;
        private EmptyStateControl movementEmpty;

        private DataGridViewTextBoxColumn colProduct;
        private DataGridViewTextBoxColumn colCategory;
        private DataGridViewTextBoxColumn colStock;
        private DataGridViewTextBoxColumn colReorder;
        private DataGridViewTextBoxColumn colUnit;
        private DataGridViewTextBoxColumn colValue;
        private DataGridViewTextBoxColumn colStatus;
        private DataGridViewTextBoxColumn colActions;

        private DataGridViewTextBoxColumn colWhen;
        private DataGridViewTextBoxColumn colMProduct;
        private DataGridViewTextBoxColumn colType;
        private DataGridViewTextBoxColumn colQty;
        private DataGridViewTextBoxColumn colBy;
        private DataGridViewTextBoxColumn colNote;

        private InventoryFilter filter = InventoryFilter.All;
        private bool movementsView;
        private int hoverRow = -1;
        private int hoverAction = -1;
        private int stockSortColumn;
        private bool stockSortAscending = true;
        private int movementSortColumn;
        private bool movementSortAscending;
        private bool loading;

        public InventoryForm() : this(null)
        {
        }

        public InventoryForm(string performedBy) : this(performedBy, UserRoles.Admin)
        {
        }

        public InventoryForm(string performedBy, string role)
        {
            this.performedBy = performedBy;
            this.role = UserRoles.Normalize(role);

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadAll();
            };

            Resize += (s, e) => LayoutPage();
        }

        private void BuildUi()
        {
            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = Theme.GreetingFont;
            lblTitle.ForeColor = Theme.Ink;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblTitle.Text = "Inventory";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "Watch stock levels, record deliveries and keep the movement history complete.";

            btnStockIn = new RoundedButton();
            btnStockIn.Variant = ButtonVariant.Primary;
            btnStockIn.Icon = AppIcon.Plus;
            btnStockIn.IconSize = 16;
            btnStockIn.Text = "Stock In";
            btnStockIn.CornerRadius = Theme.RadiusButton;
            btnStockIn.Visible = CanManage;
            btnStockIn.Click += (s, e) => OpenStockIn(null);

            cardTotal = CreateStatCard("Total products", AppIcon.Box, Theme.Primary, Theme.PrimaryTint);
            cardValue = CreateStatCard("Stock value", AppIcon.Wallet, Theme.Info, Theme.InfoTint);
            cardLow = CreateStatCard("Low stock items", AppIcon.Warning, Color.FromArgb(180, 83, 9), Theme.AccentTint);
            cardOut = CreateStatCard("Out of stock", AppIcon.Warning, Theme.Danger, Theme.DangerTint);

            btnStockTab = CreateTab("Stock", true);
            btnStockTab.Click += (s, e) => SetView(false);

            btnMovementsTab = CreateTab("Stock Movements", false);
            btnMovementsTab.Click += (s, e) => SetView(true);

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search products...";
            searchBox.TextChanged += (s, e) => RefreshView();

            chipAll = CreateChip("All", InventoryFilter.All);
            chipLow = CreateChip("Low stock", InventoryFilter.LowStock);
            chipOut = CreateChip("Out of stock", InventoryFilter.OutOfStock);
            chipAll.Active = true;

            message = new MessageStrip();
            message.Clear();

            listCard = new CardSurface();

            lblListTitle = new Label();
            lblListTitle.AutoSize = false;
            lblListTitle.BackColor = Color.Transparent;
            lblListTitle.Font = Theme.CardTitleFont;
            lblListTitle.ForeColor = Theme.Ink;
            lblListTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblListTitle.Text = "Stock on hand";

            lblListCount = new Label();
            lblListCount.AutoSize = false;
            lblListCount.BackColor = Color.Transparent;
            lblListCount.Font = Theme.CaptionFont;
            lblListCount.ForeColor = Theme.InkMuted;
            lblListCount.TextAlign = ContentAlignment.TopLeft;

            BuildStockGrid();
            BuildMovementGrid();

            stockEmpty = new EmptyStateControl();
            stockEmpty.Icon = AppIcon.Box;
            stockEmpty.Accent = Theme.Primary;
            stockEmpty.Tint = Theme.PrimaryTint;
            stockEmpty.Message = "No products yet.";
            stockEmpty.Hint = "Add products first, then track their stock here.";
            stockEmpty.Visible = false;

            movementEmpty = new EmptyStateControl();
            movementEmpty.Icon = AppIcon.Layers;
            movementEmpty.Accent = Theme.Info;
            movementEmpty.Tint = Theme.InfoTint;
            movementEmpty.Message = "No stock movements yet.";
            movementEmpty.Hint = "Stock In, sales and adjustments will appear here.";
            movementEmpty.Visible = false;

            listCard.Controls.Add(grid);
            listCard.Controls.Add(movementGrid);
            listCard.Controls.Add(lblListTitle);
            listCard.Controls.Add(lblListCount);
            listCard.Controls.Add(stockEmpty);
            listCard.Controls.Add(movementEmpty);

            Controls.Add(listCard);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(btnStockIn);
            Controls.Add(cardTotal);
            Controls.Add(cardValue);
            Controls.Add(cardLow);
            Controls.Add(cardOut);
            Controls.Add(btnStockTab);
            Controls.Add(btnMovementsTab);
            Controls.Add(searchBox);
            Controls.Add(chipAll);
            Controls.Add(chipLow);
            Controls.Add(chipOut);
            Controls.Add(message);
        }

        private static StatCard CreateStatCard(string title, AppIcon icon, Color accent, Color tint)
        {
            StatCard card = new StatCard();
            card.Title = title;
            card.Icon = icon;
            card.Accent = accent;
            card.Tint = tint;
            card.Value = "0";
            card.Note = string.Empty;

            return card;
        }

        private static RoundedButton CreateTab(string text, bool active)
        {
            RoundedButton button = new RoundedButton();
            button.Variant = ButtonVariant.Chip;
            button.Text = text;
            button.CornerRadius = 18;
            button.Active = active;

            return button;
        }

        private RoundedButton CreateChip(string text, InventoryFilter value)
        {
            RoundedButton chip = new RoundedButton();
            chip.Variant = ButtonVariant.Chip;
            chip.Text = text;
            chip.CornerRadius = 18;
            chip.Tag = value;
            chip.Click += (s, e) => SetFilter(value);

            return chip;
        }

        private void BuildStockGrid()
        {
            grid = new DataGridView();
            grid.Name = "gridInventory";
            ProductGridStyler.Style(grid);

            colProduct = new DataGridViewTextBoxColumn();
            colProduct.Name = "colProduct";
            colProduct.HeaderText = "Product";
            colProduct.FillWeight = 24;
            colProduct.MinimumWidth = 130;
            colProduct.SortMode = DataGridViewColumnSortMode.Programmatic;

            colCategory = new DataGridViewTextBoxColumn();
            colCategory.Name = "colCategory";
            colCategory.HeaderText = "Category";
            colCategory.FillWeight = 14;
            colCategory.MinimumWidth = 80;
            colCategory.SortMode = DataGridViewColumnSortMode.Programmatic;

            colStock = new DataGridViewTextBoxColumn();
            colStock.Name = "colStock";
            colStock.HeaderText = "Current stock";
            colStock.FillWeight = 11;
            colStock.MinimumWidth = 70;
            colStock.SortMode = DataGridViewColumnSortMode.Programmatic;
            ProductGridStyler.AlignRight(colStock);

            colReorder = new DataGridViewTextBoxColumn();
            colReorder.Name = "colReorder";
            colReorder.HeaderText = "Reorder level";
            colReorder.FillWeight = 11;
            colReorder.MinimumWidth = 70;
            colReorder.SortMode = DataGridViewColumnSortMode.Programmatic;
            ProductGridStyler.AlignRight(colReorder);

            colUnit = new DataGridViewTextBoxColumn();
            colUnit.Name = "colUnit";
            colUnit.HeaderText = "Unit";
            colUnit.FillWeight = 8;
            colUnit.MinimumWidth = 50;
            colUnit.SortMode = DataGridViewColumnSortMode.Programmatic;

            colValue = new DataGridViewTextBoxColumn();
            colValue.Name = "colValue";
            colValue.HeaderText = "Stock value";
            colValue.FillWeight = 13;
            colValue.MinimumWidth = 90;
            colValue.SortMode = DataGridViewColumnSortMode.Programmatic;
            ProductGridStyler.AlignRight(colValue);

            colStatus = new DataGridViewTextBoxColumn();
            colStatus.Name = "colStatus";
            colStatus.HeaderText = "Status";
            colStatus.FillWeight = 12;
            colStatus.MinimumWidth = 100;
            colStatus.SortMode = DataGridViewColumnSortMode.Programmatic;

            colActions = new DataGridViewTextBoxColumn();
            colActions.Name = "colActions";
            colActions.HeaderText = string.Empty;
            colActions.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colActions.Width = 104;
            colActions.SortMode = DataGridViewColumnSortMode.NotSortable;
            colActions.Visible = CanManage;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colProduct, colCategory, colStock, colReorder,
                colUnit, colValue, colStatus, colActions
            });

            grid.CellPainting += StockCellPainting;
            grid.CellMouseEnter += StockCellMouseEnter;
            grid.CellMouseLeave += StockCellMouseLeave;
            grid.CellMouseClick += StockCellMouseClick;
            grid.CellDoubleClick += StockCellDoubleClick;
            grid.KeyDown += StockKeyDown;
            grid.ColumnHeaderMouseClick += StockColumnHeaderClick;

            stockSortColumn = colProduct.Index;
            colProduct.HeaderCell.SortGlyphDirection = SortOrder.Ascending;
        }

        private void BuildMovementGrid()
        {
            movementGrid = new DataGridView();
            movementGrid.Name = "gridMovements";
            ProductGridStyler.Style(movementGrid);
            movementGrid.Visible = false;

            colWhen = new DataGridViewTextBoxColumn();
            colWhen.Name = "colWhen";
            colWhen.HeaderText = "Date";
            colWhen.FillWeight = 14;
            colWhen.MinimumWidth = 110;
            colWhen.SortMode = DataGridViewColumnSortMode.Programmatic;

            colMProduct = new DataGridViewTextBoxColumn();
            colMProduct.Name = "colMProduct";
            colMProduct.HeaderText = "Product";
            colMProduct.FillWeight = 22;
            colMProduct.MinimumWidth = 150;
            colMProduct.SortMode = DataGridViewColumnSortMode.Programmatic;

            colType = new DataGridViewTextBoxColumn();
            colType.Name = "colType";
            colType.HeaderText = "Type";
            colType.FillWeight = 15;
            colType.MinimumWidth = 130;
            colType.SortMode = DataGridViewColumnSortMode.Programmatic;

            colQty = new DataGridViewTextBoxColumn();
            colQty.Name = "colQty";
            colQty.HeaderText = "Quantity";
            colQty.FillWeight = 9;
            colQty.MinimumWidth = 80;
            colQty.SortMode = DataGridViewColumnSortMode.Programmatic;
            ProductGridStyler.AlignRight(colQty);

            colBy = new DataGridViewTextBoxColumn();
            colBy.Name = "colBy";
            colBy.HeaderText = "Recorded by";
            colBy.FillWeight = 12;
            colBy.MinimumWidth = 100;
            colBy.SortMode = DataGridViewColumnSortMode.Programmatic;

            colNote = new DataGridViewTextBoxColumn();
            colNote.Name = "colNote";
            colNote.HeaderText = "Note";
            colNote.FillWeight = 24;
            colNote.MinimumWidth = 140;
            colNote.SortMode = DataGridViewColumnSortMode.Programmatic;

            movementGrid.Columns.AddRange(new DataGridViewColumn[]
            {
                colWhen, colMProduct, colType, colQty, colBy, colNote
            });

            movementGrid.CellPainting += MovementCellPainting;
            movementGrid.ColumnHeaderMouseClick += MovementColumnHeaderClick;

            movementSortColumn = colWhen.Index;
            movementSortAscending = false;
            colWhen.HeaderCell.SortGlyphDirection = SortOrder.Descending;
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
            btnStockIn.SetBounds(width - PagePad - 150, 22, 150, 44);

            int cardsTop = 92;
            int cardWidth = (inner - (CardGap * 3)) / 4;

            cardTotal.SetBounds(PagePad, cardsTop, cardWidth, StatCard.ControlHeight);
            cardValue.SetBounds(PagePad + cardWidth + CardGap, cardsTop, cardWidth, StatCard.ControlHeight);
            cardLow.SetBounds(PagePad + ((cardWidth + CardGap) * 2), cardsTop, cardWidth, StatCard.ControlHeight);
            cardOut.SetBounds(PagePad + ((cardWidth + CardGap) * 3), cardsTop, cardWidth, StatCard.ControlHeight);

            int toolbarTop = cardsTop + StatCard.ControlHeight + CardGap;

            btnStockTab.SetBounds(PagePad, toolbarTop, 96, 38);
            btnMovementsTab.SetBounds(PagePad + 104, toolbarTop, 158, 38);

            int chipsRight = width - PagePad;
            chipOut.SetBounds(chipsRight - 118, toolbarTop, 118, 38);
            chipLow.SetBounds(chipsRight - 118 - 8 - 104, toolbarTop, 104, 38);
            chipAll.SetBounds(chipsRight - 118 - 8 - 104 - 8 - 64, toolbarTop, 64, 38);

            int searchLeft = PagePad + 104 + 158 + 16;
            int searchRight = chipsRight - 118 - 8 - 104 - 8 - 64 - 16;
            searchBox.SetBounds(
                searchLeft,
                toolbarTop,
                Math.Max(140, searchRight - searchLeft),
                38);

            message.SetBounds(PagePad, toolbarTop + 50, inner, 44);

            int listTop = toolbarTop + 50 + (message.Visible ? message.Height + 12 : 0);
            int listHeight = Math.Max(150, height - listTop - PagePad);

            listCard.SetBounds(PagePad, listTop, inner, listHeight);

            lblListTitle.SetBounds(20, 16, 300, 26);
            lblListCount.SetBounds(20, 40, Math.Max(120, listCard.Width - 40), 20);

            int gridTop = 66;
            Rectangle gridBounds = new Rectangle(
                12,
                gridTop,
                Math.Max(120, listCard.Width - 24),
                Math.Max(60, listCard.Height - gridTop - 12));

            grid.SetBounds(
                gridBounds.X,
                gridBounds.Y,
                gridBounds.Width,
                gridBounds.Height);

            movementGrid.SetBounds(
                gridBounds.X,
                gridBounds.Y,
                gridBounds.Width,
                gridBounds.Height);

            Rectangle emptyBounds = new Rectangle(
                20,
                gridTop,
                Math.Max(120, listCard.Width - 40),
                Math.Max(40, listCard.Height - gridTop - 20));

            stockEmpty.SetBounds(
                emptyBounds.X,
                emptyBounds.Y,
                emptyBounds.Width,
                emptyBounds.Height);

            movementEmpty.SetBounds(
                emptyBounds.X,
                emptyBounds.Y,
                emptyBounds.Width,
                emptyBounds.Height);
        }

        // --- data -------------------------------------------------------------

        private void ReloadAll()
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                InventorySummary summary = repository.GetSummary();
                List<InventoryRow> rows = repository.GetInventory(null);
                List<StockMovement> movements = repository.GetMovements(null, null);

                allRows.Clear();
                allRows.AddRange(rows);

                allMovements.Clear();
                allMovements.AddRange(movements);

                ApplySummary(summary);
                SortStockRows();
                SortMovementRows();
                RefreshView();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load inventory. " + ex.Message);
                LayoutPage();
            }
            finally
            {
                loading = false;
            }
        }

        private void ApplySummary(InventorySummary summary)
        {
            cardTotal.Value = summary.TotalProducts.ToString();
            cardTotal.Note = summary.TotalProducts == 1
                ? "1 active product"
                : summary.TotalProducts + " active products";

            cardValue.Value = Money.Format(summary.StockValue);
            cardValue.Note = "Stock at cost price";

            cardLow.Value = summary.LowStockCount.ToString();
            cardLow.Note = summary.LowStockCount == 0
                ? "Nothing at reorder level"
                : "At or below reorder level";

            cardOut.Value = summary.OutOfStockCount.ToString();
            cardOut.Note = summary.OutOfStockCount == 0
                ? "Everything has stock"
                : "Needs restocking now";
        }

        private void SetView(bool movements)
        {
            if (movementsView == movements)
            {
                return;
            }

            movementsView = movements;

            btnStockTab.Active = !movementsView;
            btnMovementsTab.Active = movementsView;

            searchBox.Text = string.Empty;
            RefreshView();
        }

        private void SetFilter(InventoryFilter value)
        {
            if (filter == value)
            {
                return;
            }

            filter = value;

            chipAll.Active = filter == InventoryFilter.All;
            chipLow.Active = filter == InventoryFilter.LowStock;
            chipOut.Active = filter == InventoryFilter.OutOfStock;

            ApplyStockFilter();
        }

        private void RefreshView()
        {
            if (grid == null)
            {
                return;
            }

            if (movementsView)
            {
                lblListTitle.Text = "Stock movements";
                searchBox.Placeholder = "Search movements...";
                chipAll.Visible = false;
                chipLow.Visible = false;
                chipOut.Visible = false;
                grid.Visible = false;
                stockEmpty.Visible = false;
                ApplyMovementFilter();
            }
            else
            {
                lblListTitle.Text = "Stock on hand";
                searchBox.Placeholder = "Search products...";
                chipAll.Visible = true;
                chipLow.Visible = true;
                chipOut.Visible = true;
                movementGrid.Visible = false;
                movementEmpty.Visible = false;
                ApplyStockFilter();
            }
        }

        private void ApplyStockFilter()
        {
            if (grid == null)
            {
                return;
            }

            string term = searchBox.Text.Trim();
            int shown = 0;

            grid.Rows.Clear();

            for (int i = 0; i < allRows.Count; i++)
            {
                InventoryRow row = allRows[i];

                if (filter == InventoryFilter.LowStock && row.Status != InventoryStatus.LowStock)
                {
                    continue;
                }

                if (filter == InventoryFilter.OutOfStock && row.Status != InventoryStatus.OutOfStock)
                {
                    continue;
                }

                if (!Matches(row.Product, term))
                {
                    continue;
                }

                int index = grid.Rows.Add(
                    row.Product.ProductName,
                    row.Product.Category,
                    row.Product.CurrentStock.ToString(),
                    row.Product.ReorderLevel.ToString(),
                    row.Product.Unit,
                    Money.Format(row.StockValue),
                    row.StatusLabel,
                    string.Empty);

                grid.Rows[index].Tag = row;
                shown++;
            }

            if (allRows.Count == 0)
            {
                lblListCount.Text = "0 products";
                stockEmpty.Message = "No products yet.";
                stockEmpty.Hint = "Add products first, then track their stock here.";
            }
            else if (shown == 0)
            {
                lblListCount.Text = "No items in this view";
                stockEmpty.Message = term.Length > 0
                    ? "No products match \"" + term + "\"."
                    : "No items match this filter.";
                stockEmpty.Hint = "Try the All chip or another search term.";
            }
            else
            {
                lblListCount.Text = shown == allRows.Count
                    ? (shown == 1 ? "1 product" : shown + " products")
                    : shown + " of " + allRows.Count + " products";
                stockEmpty.Message = string.Empty;
            }

            bool showGrid = !movementsView && shown > 0;

            grid.Visible = showGrid;
            stockEmpty.Visible = !movementsView && shown == 0;

            hoverRow = -1;
            hoverAction = -1;
        }

        private void ApplyMovementFilter()
        {
            if (movementGrid == null)
            {
                return;
            }

            string term = searchBox.Text.Trim();
            int shown = 0;

            movementGrid.Rows.Clear();

            for (int i = 0; i < allMovements.Count; i++)
            {
                StockMovement movement = allMovements[i];

                if (!MatchesMovement(movement, term))
                {
                    continue;
                }

                int index = movementGrid.Rows.Add(
                    movement.OccurredOn.ToString("MMM d, yyyy h:mm tt"),
                    movement.ProductName,
                    movement.TypeLabel,
                    movement.QuantityLabel,
                    movement.ByLabel,
                    movement.Note);

                movementGrid.Rows[index].Tag = movement;
                shown++;
            }

            if (allMovements.Count == 0)
            {
                lblListCount.Text = "0 movements";
                movementEmpty.Message = "No stock movements yet.";
                movementEmpty.Hint = "Stock In, sales and adjustments will appear here.";
            }
            else if (shown == 0)
            {
                lblListCount.Text = "No movements in this view";
                movementEmpty.Message = "No movements match \"" + term + "\".";
                movementEmpty.Hint = "Try another product name or note.";
            }
            else
            {
                lblListCount.Text = shown == allMovements.Count
                    ? (shown == 1 ? "1 movement" : shown + " movements")
                    : shown + " of " + allMovements.Count + " movements";
                movementEmpty.Message = string.Empty;
            }

            bool showGrid = movementsView && shown > 0;

            movementGrid.Visible = showGrid;
            movementEmpty.Visible = movementsView && shown == 0;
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

        private static bool MatchesMovement(StockMovement movement, string term)
        {
            if (term.Length == 0)
            {
                return true;
            }

            return Contains(movement.ProductName, term)
                || Contains(movement.Note, term)
                || Contains(movement.Reason, term);
        }

        private static bool Contains(string value, string term)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // --- sorting ----------------------------------------------------------

        private void StockColumnHeaderClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            if (stockSortColumn == e.ColumnIndex)
            {
                stockSortAscending = !stockSortAscending;
            }
            else
            {
                stockSortColumn = e.ColumnIndex;
                stockSortAscending = true;
            }

            SortStockRows();
            UpdateStockGlyphs();
            ApplyStockFilter();
        }

        private void MovementColumnHeaderClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0)
            {
                return;
            }

            if (movementSortColumn == e.ColumnIndex)
            {
                movementSortAscending = !movementSortAscending;
            }
            else
            {
                movementSortColumn = e.ColumnIndex;
                movementSortAscending = true;
            }

            SortMovementRows();
            UpdateMovementGlyphs();
            ApplyMovementFilter();
        }

        private void UpdateStockGlyphs()
        {
            for (int i = 0; i < grid.Columns.Count; i++)
            {
                grid.Columns[i].HeaderCell.SortGlyphDirection = SortOrder.None;
            }

            if (stockSortColumn >= 0 && stockSortColumn < grid.Columns.Count)
            {
                grid.Columns[stockSortColumn].HeaderCell.SortGlyphDirection =
                    stockSortAscending ? SortOrder.Ascending : SortOrder.Descending;
            }
        }

        private void UpdateMovementGlyphs()
        {
            for (int i = 0; i < movementGrid.Columns.Count; i++)
            {
                movementGrid.Columns[i].HeaderCell.SortGlyphDirection = SortOrder.None;
            }

            if (movementSortColumn >= 0 && movementSortColumn < movementGrid.Columns.Count)
            {
                movementGrid.Columns[movementSortColumn].HeaderCell.SortGlyphDirection =
                    movementSortAscending ? SortOrder.Ascending : SortOrder.Descending;
            }
        }

        private void SortStockRows()
        {
            if (allRows.Count < 2)
            {
                return;
            }

            int column = stockSortColumn;
            bool ascending = stockSortAscending;

            allRows.Sort(delegate(InventoryRow a, InventoryRow b)
            {
                int result;

                if (column == colCategory.Index)
                {
                    result = string.Compare(a.Product.Category, b.Product.Category,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else if (column == colStock.Index)
                {
                    result = a.Product.CurrentStock.CompareTo(b.Product.CurrentStock);
                }
                else if (column == colReorder.Index)
                {
                    result = a.Product.ReorderLevel.CompareTo(b.Product.ReorderLevel);
                }
                else if (column == colUnit.Index)
                {
                    result = string.Compare(a.Product.Unit, b.Product.Unit,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else if (column == colValue.Index)
                {
                    result = a.StockValue.CompareTo(b.StockValue);
                }
                else if (column == colStatus.Index)
                {
                    result = ((int)a.Status).CompareTo((int)b.Status);
                }
                else
                {
                    result = string.Compare(a.Product.ProductName, b.Product.ProductName,
                        StringComparison.CurrentCultureIgnoreCase);
                }

                return ascending ? result : -result;
            });
        }

        private void SortMovementRows()
        {
            if (allMovements.Count < 2)
            {
                return;
            }

            int column = movementSortColumn;
            bool ascending = movementSortAscending;

            allMovements.Sort(delegate(StockMovement a, StockMovement b)
            {
                int result;

                if (column == colMProduct.Index)
                {
                    result = string.Compare(a.ProductName, b.ProductName,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else if (column == colType.Index)
                {
                    result = string.Compare(a.TypeLabel, b.TypeLabel,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else if (column == colQty.Index)
                {
                    result = a.QuantityDelta.CompareTo(b.QuantityDelta);
                }
                else if (column == colBy.Index)
                {
                    result = string.Compare(a.ByLabel, b.ByLabel,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else if (column == colNote.Index)
                {
                    result = string.Compare(a.Note, b.Note,
                        StringComparison.CurrentCultureIgnoreCase);
                }
                else
                {
                    result = a.OccurredOn.CompareTo(b.OccurredOn);
                }

                return ascending ? result : -result;
            });
        }

        // --- actions ----------------------------------------------------------

        private bool CanManage
        {
            get { return UserRoles.IsAdmin(role); }
        }

        private void OpenStockIn(Product product)
        {
            if (!CanManage)
            {
                return;
            }

            using (StockInDialogForm dialog = new StockInDialogForm(product, performedBy))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadAll();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void OpenAdjust(Product product)
        {
            if (!CanManage || product == null)
            {
                return;
            }

            using (AdjustStockDialogForm dialog = new AdjustStockDialogForm(product, performedBy))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadAll();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        // --- stock grid events ------------------------------------------------

        private void StockCellMouseEnter(object sender, DataGridViewCellEventArgs e)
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

        private void StockCellMouseLeave(object sender, DataGridViewCellEventArgs e)
        {
            SetHoverRow(-1);
            hoverAction = -1;
            grid.Cursor = Cursors.Default;
            grid.Invalidate();
        }

        private void StockCellMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colActions.Index)
            {
                return;
            }

            InventoryRow row = grid.Rows[e.RowIndex].Tag as InventoryRow;
            if (row == null)
            {
                return;
            }

            if (ActionAt(
                e.ColumnIndex,
                e.RowIndex,
                grid.PointToClient(Cursor.Position)) == 0)
            {
                OpenStockIn(row.Product);
            }
            else
            {
                OpenAdjust(row.Product);
            }
        }

        private void StockCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            InventoryRow row = grid.Rows[e.RowIndex].Tag as InventoryRow;
            if (row != null)
            {
                OpenStockIn(row.Product);
            }
        }

        private void StockKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow == null)
            {
                return;
            }

            InventoryRow row = grid.CurrentRow.Tag as InventoryRow;
            if (row != null)
            {
                OpenStockIn(row.Product);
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

        private void StockCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            bool isStatus = e.ColumnIndex == colStatus.Index;
            bool isActions = e.ColumnIndex == colActions.Index;

            if (!isStatus && !isActions)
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

            if (isStatus)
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
                    AppIcon.Plus,
                    Theme.Success,
                    Theme.SuccessTint,
                    hoverAction == 0);

                ProductGridStyler.PaintIconButton(
                    e.Graphics,
                    new Rectangle(x + button + gap, y, button, button),
                    AppIcon.Minus,
                    Theme.Primary,
                    Theme.PrimaryTint,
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

        // --- movement grid painting ------------------------------------------

        private void MovementCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            bool isType = e.ColumnIndex == colType.Index;
            bool isQty = e.ColumnIndex == colQty.Index;

            if (!isType && !isQty)
            {
                return;
            }

            bool selected = movementGrid.Rows[e.RowIndex].Selected;
            Color back = selected ? Theme.PrimaryTint : Theme.Surface;

            using (SolidBrush fill = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(fill, e.CellBounds);
            }

            string text = Convert.ToString(e.Value);

            if (isType)
            {
                Color tint;
                Color ink;

                if (text == "Stock In")
                {
                    tint = Theme.SuccessTint;
                    ink = Theme.Success;
                }
                else if (text.StartsWith("Sale", StringComparison.Ordinal))
                {
                    tint = Theme.DangerTint;
                    ink = Theme.Danger;
                }
                else
                {
                    tint = Theme.AccentTint;
                    ink = Theme.Primary;
                }

                ProductGridStyler.PaintPill(e.Graphics, e.CellBounds, text, tint, ink);
            }
            else
            {
                Color ink = text.StartsWith("-", StringComparison.Ordinal)
                    ? Theme.Danger
                    : Theme.Success;

                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    Theme.SubtitleFont,
                    new Rectangle(
                        e.CellBounds.X,
                        e.CellBounds.Y,
                        Math.Max(10, e.CellBounds.Width - 16),
                        e.CellBounds.Height),
                    ink,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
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
