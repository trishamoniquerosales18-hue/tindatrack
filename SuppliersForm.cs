using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Supplier directory: searchable list, active/inactive filters, add/edit,
    /// delete-or-deactivate, and a detail view with products and deliveries.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class SuppliersForm : Form
    {
        private const int PagePad = 24;

        private enum SupplierFilter
        {
            Active,
            Inactive,
            All
        }

        private readonly SupplierRepository repository = new SupplierRepository();
        private readonly List<Supplier> allSuppliers = new List<Supplier>();

        private Label lblTitle;
        private Label lblSubtitle;
        private SearchBox searchBox;
        private RoundedButton btnAddSupplier;
        private RoundedButton chipActive;
        private RoundedButton chipInactive;
        private RoundedButton chipAll;
        private MessageStrip message;
        private CardSurface listCard;
        private Label lblListTitle;
        private Label lblListCount;
        private EmptyStateControl emptyState;
        private DataGridView grid;
        private DataGridViewTextBoxColumn colSupplier;
        private DataGridViewTextBoxColumn colContact;
        private DataGridViewTextBoxColumn colPhone;
        private DataGridViewTextBoxColumn colAddress;
        private DataGridViewTextBoxColumn colProducts;
        private DataGridViewTextBoxColumn colLastDelivery;
        private DataGridViewTextBoxColumn colStatus;
        private DataGridViewTextBoxColumn colActions;

        private SupplierFilter filter = SupplierFilter.Active;
        private int hoverRow = -1;
        private int hoverAction = -1;
        private bool loading;

        public SuppliersForm()
        {
            InitializeComponent();

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadSuppliers();
            };

            Resize += (s, e) => LayoutPage();
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            Name = "SuppliersForm";
            ResumeLayout(false);
        }

        private void BuildUi()
        {
            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = Theme.GreetingFont;
            lblTitle.ForeColor = Theme.Ink;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblTitle.Text = "Your suppliers";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "Keep contact details, linked products and delivery history in one place.";

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search suppliers...";
            searchBox.TextChanged += (s, e) => ApplyFilter();

            btnAddSupplier = new RoundedButton();
            btnAddSupplier.Variant = ButtonVariant.Primary;
            btnAddSupplier.Icon = AppIcon.Plus;
            btnAddSupplier.IconSize = 16;
            btnAddSupplier.Text = "Add Supplier";
            btnAddSupplier.CornerRadius = Theme.RadiusButton;
            btnAddSupplier.Click += (s, e) => AddSupplier();

            chipActive = CreateChip("Active", SupplierFilter.Active);
            chipInactive = CreateChip("Inactive", SupplierFilter.Inactive);
            chipAll = CreateChip("All", SupplierFilter.All);
            chipActive.Active = true;

            message = new MessageStrip();
            message.Clear();

            listCard = new CardSurface();

            lblListTitle = new Label();
            lblListTitle.AutoSize = false;
            lblListTitle.BackColor = Color.Transparent;
            lblListTitle.Font = Theme.CardTitleFont;
            lblListTitle.ForeColor = Theme.Ink;
            lblListTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblListTitle.Text = "Supplier list";

            lblListCount = new Label();
            lblListCount.AutoSize = false;
            lblListCount.BackColor = Color.Transparent;
            lblListCount.Font = Theme.CaptionFont;
            lblListCount.ForeColor = Theme.InkMuted;
            lblListCount.TextAlign = ContentAlignment.TopLeft;

            grid = new DataGridView();
            grid.Name = "gridSuppliers";
            ProductGridStyler.Style(grid);

            colSupplier = new DataGridViewTextBoxColumn();
            colSupplier.Name = "colSupplier";
            colSupplier.HeaderText = "Supplier";
            colSupplier.FillWeight = 21;
            colSupplier.MinimumWidth = 140;
            colSupplier.SortMode = DataGridViewColumnSortMode.NotSortable;

            colContact = new DataGridViewTextBoxColumn();
            colContact.Name = "colContact";
            colContact.HeaderText = "Contact person";
            colContact.FillWeight = 15;
            colContact.MinimumWidth = 100;
            colContact.SortMode = DataGridViewColumnSortMode.NotSortable;

            colPhone = new DataGridViewTextBoxColumn();
            colPhone.Name = "colPhone";
            colPhone.HeaderText = "Phone";
            colPhone.FillWeight = 12;
            colPhone.MinimumWidth = 90;
            colPhone.SortMode = DataGridViewColumnSortMode.NotSortable;

            colAddress = new DataGridViewTextBoxColumn();
            colAddress.Name = "colAddress";
            colAddress.HeaderText = "Address";
            colAddress.FillWeight = 19;
            colAddress.MinimumWidth = 120;
            colAddress.SortMode = DataGridViewColumnSortMode.NotSortable;

            colProducts = new DataGridViewTextBoxColumn();
            colProducts.Name = "colProducts";
            colProducts.HeaderText = "Products";
            colProducts.FillWeight = 8;
            colProducts.MinimumWidth = 64;
            colProducts.SortMode = DataGridViewColumnSortMode.NotSortable;
            ProductGridStyler.AlignRight(colProducts);

            colLastDelivery = new DataGridViewTextBoxColumn();
            colLastDelivery.Name = "colLastDelivery";
            colLastDelivery.HeaderText = "Last delivery";
            colLastDelivery.FillWeight = 12;
            colLastDelivery.MinimumWidth = 96;
            colLastDelivery.SortMode = DataGridViewColumnSortMode.NotSortable;

            colStatus = new DataGridViewTextBoxColumn();
            colStatus.Name = "colStatus";
            colStatus.HeaderText = "Status";
            colStatus.FillWeight = 9;
            colStatus.MinimumWidth = 82;
            colStatus.SortMode = DataGridViewColumnSortMode.NotSortable;

            colActions = new DataGridViewTextBoxColumn();
            colActions.Name = "colActions";
            colActions.HeaderText = string.Empty;
            colActions.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colActions.Width = 104;
            colActions.SortMode = DataGridViewColumnSortMode.NotSortable;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colSupplier, colContact, colPhone, colAddress,
                colProducts, colLastDelivery, colStatus, colActions
            });

            grid.CellPainting += GridCellPainting;
            grid.CellMouseEnter += GridCellMouseEnter;
            grid.CellMouseLeave += GridCellMouseLeave;
            grid.CellMouseClick += GridCellMouseClick;
            grid.CellDoubleClick += GridCellDoubleClick;
            grid.KeyDown += GridKeyDown;

            emptyState = new EmptyStateControl();
            emptyState.Icon = AppIcon.Truck;
            emptyState.Accent = Theme.Primary;
            emptyState.Tint = Theme.PrimaryTint;
            emptyState.Message = "No suppliers yet. Add your first supplier.";
            emptyState.Hint = "Add contact details and link the products they deliver.";
            emptyState.Visible = false;

            listCard.Controls.Add(grid);
            listCard.Controls.Add(lblListTitle);
            listCard.Controls.Add(lblListCount);
            listCard.Controls.Add(emptyState);

            Controls.Add(listCard);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(searchBox);
            Controls.Add(btnAddSupplier);
            Controls.Add(chipActive);
            Controls.Add(chipInactive);
            Controls.Add(chipAll);
            Controls.Add(message);
        }

        private RoundedButton CreateChip(string text, SupplierFilter value)
        {
            RoundedButton chip = new RoundedButton();
            chip.Variant = ButtonVariant.Chip;
            chip.Text = text;
            chip.CornerRadius = 18;
            chip.Tag = value;
            chip.Click += (s, e) => SetFilter(value);

            return chip;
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

            lblTitle.SetBounds(PagePad, 18, Math.Max(120, inner - 220), 34);
            lblSubtitle.SetBounds(PagePad + 1, 54, Math.Max(120, inner - 220), 20);
            btnAddSupplier.SetBounds(width - PagePad - 168, 22, 168, 44);

            searchBox.SetBounds(PagePad, 90, Math.Min(360, Math.Max(160, inner - 20)), 42);

            int chipsRight = width - PagePad;
            int chipTop = 96;
            chipAll.SetBounds(chipsRight - 64, chipTop, 64, 34);
            chipInactive.SetBounds(chipsRight - 64 - 8 - 90, chipTop, 90, 34);
            chipActive.SetBounds(chipsRight - 64 - 8 - 90 - 8 - 80, chipTop, 80, 34);

            message.SetBounds(PagePad, 144, inner, 44);

            int listTop = 144 + (message.Visible ? message.Height + 12 : 0);
            int listHeight = Math.Max(150, height - listTop - PagePad);

            listCard.SetBounds(PagePad, listTop, inner, listHeight);

            lblListTitle.SetBounds(20, 16, 260, 26);
            lblListCount.SetBounds(20, 40, Math.Max(120, listCard.Width - 40), 20);

            int gridTop = 66;
            grid.SetBounds(
                12,
                gridTop,
                Math.Max(120, listCard.Width - 24),
                Math.Max(60, listCard.Height - gridTop - 12));

            emptyState.SetBounds(
                20,
                gridTop,
                Math.Max(120, listCard.Width - 40),
                Math.Max(40, listCard.Height - gridTop - 20));
        }

        // --- data -------------------------------------------------------------

        private void SetFilter(SupplierFilter value)
        {
            if (filter == value)
            {
                return;
            }

            filter = value;

            chipActive.Active = filter == SupplierFilter.Active;
            chipInactive.Active = filter == SupplierFilter.Inactive;
            chipAll.Active = filter == SupplierFilter.All;

            ReloadSuppliers();
        }

        private void ReloadSuppliers()
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                bool includeInactive = filter != SupplierFilter.Active;
                List<Supplier> loaded = repository.GetAll(null, includeInactive);

                allSuppliers.Clear();

                for (int i = 0; i < loaded.Count; i++)
                {
                    if (filter == SupplierFilter.Inactive && loaded[i].IsActive)
                    {
                        continue;
                    }

                    if (filter == SupplierFilter.Active && !loaded[i].IsActive)
                    {
                        continue;
                    }

                    allSuppliers.Add(loaded[i]);
                }

                ApplyFilter();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load suppliers. " + ex.Message);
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

            string term = searchBox.Text.Trim();
            int shown = 0;

            grid.Rows.Clear();

            for (int i = 0; i < allSuppliers.Count; i++)
            {
                Supplier supplier = allSuppliers[i];

                if (!Matches(supplier, term))
                {
                    continue;
                }

                string lastDelivery = supplier.LastDelivery.HasValue
                    ? supplier.LastDelivery.Value.ToString("MMM d, yyyy")
                    : "\u2014";

                int index = grid.Rows.Add(
                    supplier.SupplierName,
                    string.IsNullOrWhiteSpace(supplier.ContactPerson) ? "\u2014" : supplier.ContactPerson,
                    string.IsNullOrWhiteSpace(supplier.Phone) ? "\u2014" : PhoneHelper.Format(supplier.Phone),
                    string.IsNullOrWhiteSpace(supplier.Address) ? "\u2014" : supplier.Address,
                    supplier.ProductCount.ToString(),
                    lastDelivery,
                    supplier.StatusLabel,
                    string.Empty);

                grid.Rows[index].Tag = supplier;
                shown++;
            }

            if (allSuppliers.Count == 0)
            {
                if (filter == SupplierFilter.Active)
                {
                    emptyState.Message = "No suppliers yet. Add your first supplier.";
                    emptyState.Hint = "Add contact details and link the products they deliver.";
                }
                else if (filter == SupplierFilter.Inactive)
                {
                    emptyState.Message = "No inactive suppliers.";
                    emptyState.Hint = "Suppliers you deactivate will appear here.";
                }
                else
                {
                    emptyState.Message = "No suppliers yet. Add your first supplier.";
                    emptyState.Hint = "Add contact details and link the products they deliver.";
                }

                lblListCount.Text = "0 suppliers";
            }
            else if (shown == allSuppliers.Count)
            {
                lblListCount.Text = shown == 1 ? "1 supplier" : shown + " suppliers";
                emptyState.Message = string.Empty;
            }
            else
            {
                lblListCount.Text = shown + " of " + allSuppliers.Count + " suppliers";
                emptyState.Message = "No suppliers match \"" + term + "\".";
                emptyState.Hint = "Try another name, phone number or address.";
            }

            emptyState.Visible = shown == 0;
            grid.Visible = shown > 0;

            hoverRow = -1;
            hoverAction = -1;
        }

        private static bool Matches(Supplier supplier, string term)
        {
            if (term.Length == 0)
            {
                return true;
            }

            return Contains(supplier.SupplierName, term)
                || Contains(supplier.ContactPerson, term)
                || Contains(supplier.Phone, term)
                || Contains(supplier.Address, term);
        }

        private static bool Contains(string value, string term)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // --- actions ----------------------------------------------------------

        private void AddSupplier()
        {
            using (SupplierDialogForm dialog = new SupplierDialogForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadSuppliers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void EditSupplier(Supplier supplier)
        {
            using (SupplierDialogForm dialog = new SupplierDialogForm(supplier))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadSuppliers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void OpenSupplier(Supplier supplier)
        {
            try
            {
                SupplierDetail detail = repository.GetDetail(supplier.SupplierID);

                if (detail == null)
                {
                    message.SetMessage(MessageKind.Error, "That supplier could not be found.");
                    LayoutPage();
                    return;
                }

                using (SupplierDetailForm dialog = new SupplierDetailForm(detail))
                {
                    dialog.ShowDialog(this);
                }

                ReloadSuppliers();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not open the supplier. " + ex.Message);
                LayoutPage();
            }
        }

        private void DeleteSupplier(Supplier supplier)
        {
            int deliveries;

            try
            {
                deliveries = repository.CountDeliveries(supplier.SupplierID);
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not check deliveries. " + ex.Message);
                LayoutPage();
                return;
            }

            if (deliveries > 0)
            {
                string prompt = supplier.SupplierName + " has " +
                                (deliveries == 1 ? "1 delivery" : deliveries + " deliveries") +
                                " on record, so they can't be deleted. Mark this supplier inactive instead?";

                if (!ConfirmDialogForm.Confirm(
                    this, "Supplier has deliveries", prompt, "Mark inactive", false))
                {
                    return;
                }

                try
                {
                    repository.SetActive(supplier.SupplierID, false);
                    ReloadSuppliers();
                    message.SetMessage(
                        MessageKind.Success,
                        supplier.SupplierName + " is now inactive.");
                    LayoutPage();
                }
                catch (Exception ex)
                {
                    message.SetMessage(MessageKind.Error, "Could not update the supplier. " + ex.Message);
                    LayoutPage();
                }

                return;
            }

            string deletePrompt = "Delete \"" + supplier.SupplierName +
                                  "\" from your suppliers? Their product links will also be removed.";

            if (!ConfirmDialogForm.Confirm(this, "Delete supplier", deletePrompt, "Delete", true))
            {
                return;
            }

            try
            {
                repository.Delete(supplier.SupplierID);
                ReloadSuppliers();
                message.SetMessage(MessageKind.Success, supplier.SupplierName + " deleted.");
                LayoutPage();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not delete supplier. " + ex.Message);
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

            Supplier supplier = grid.Rows[e.RowIndex].Tag as Supplier;
            if (supplier == null)
            {
                return;
            }

            if (ActionAt(
                e.ColumnIndex,
                e.RowIndex,
                grid.PointToClient(Cursor.Position)) == 0)
            {
                EditSupplier(supplier);
            }
            else
            {
                DeleteSupplier(supplier);
            }
        }

        private void GridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            Supplier supplier = grid.Rows[e.RowIndex].Tag as Supplier;
            if (supplier != null)
            {
                OpenSupplier(supplier);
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

            Supplier supplier = grid.CurrentRow.Tag as Supplier;
            if (supplier == null)
            {
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                OpenSupplier(supplier);
            }
            else
            {
                DeleteSupplier(supplier);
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

        private void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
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

                if (text == "Inactive")
                {
                    tint = Theme.Sunken;
                    ink = Theme.InkMuted;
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

    /// <summary>
    /// Read-only supplier detail: contact information, the products they supply,
    /// every Stock In delivery and the total amount purchased.
    /// </summary>
    internal sealed class SupplierDetailForm : Form
    {
        private const int DialogWidth = 840;
        private const int DialogHeight = 720;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        public SupplierDetailForm(SupplierDetail detail)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = detail.Supplier.SupplierName + " - Supplier";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            BuildUi(detail);
        }

        private void BuildUi(SupplierDetail detail)
        {
            Supplier supplier = detail.Supplier;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = supplier.SupplierName;

            Label status = new Label();
            status.AutoSize = false;
            status.BackColor = Color.Transparent;
            status.Font = Theme.SubtitleFont;
            status.ForeColor = Theme.InkMuted;
            status.TextAlign = ContentAlignment.TopLeft;
            status.UseMnemonic = false;

            string contact = supplier.IsActive ? "Active" : "Inactive";

            if (!string.IsNullOrWhiteSpace(supplier.ContactPerson))
            {
                contact += "  \u00B7  " + supplier.ContactPerson;
            }

            if (!string.IsNullOrWhiteSpace(supplier.Phone))
            {
                contact += "  \u00B7  " + PhoneHelper.Format(supplier.Phone);
            }

            status.Text = contact;

            Label address = new Label();
            address.AutoSize = false;
            address.BackColor = Color.Transparent;
            address.Font = Theme.CaptionFont;
            address.ForeColor = Theme.InkMuted;
            address.TextAlign = ContentAlignment.TopLeft;
            address.UseMnemonic = false;
            address.Text = string.IsNullOrWhiteSpace(supplier.Address)
                ? "No address on file"
                : supplier.Address;

            Label notes = new Label();
            notes.AutoSize = false;
            notes.BackColor = Color.Transparent;
            notes.Font = Theme.CaptionFont;
            notes.ForeColor = Theme.InkMuted;
            notes.TextAlign = ContentAlignment.TopLeft;
            notes.UseMnemonic = false;
            notes.Text = string.IsNullOrWhiteSpace(supplier.Notes)
                ? "No notes on file"
                : "Notes: " + supplier.Notes;

            int cardWidth = (InnerWidth - 24) / 3;

            CardSurface productsCard = CreateSummaryCard(
                Pad,
                156,
                cardWidth,
                "Products supplied",
                detail.Products.Count.ToString());

            CardSurface deliveriesCard = CreateSummaryCard(
                Pad + cardWidth + 12,
                156,
                cardWidth,
                "Deliveries",
                detail.Deliveries.Count.ToString());

            CardSurface totalCard = CreateSummaryCard(
                Pad + ((cardWidth + 12) * 2),
                156,
                cardWidth,
                "Total purchased",
                Money.Format(detail.TotalPurchased));

            Label productsTitle = CreateSectionTitle(Pad, 264, "Products supplied");

            DataGridView productsGrid = new DataGridView();
            ProductGridStyler.Style(productsGrid);
            productsGrid.RowTemplate.Height = 40;

            DataGridViewTextBoxColumn colProduct = new DataGridViewTextBoxColumn();
            colProduct.HeaderText = "Product";
            colProduct.FillWeight = 45;
            colProduct.MinimumWidth = 160;

            DataGridViewTextBoxColumn colCategory = new DataGridViewTextBoxColumn();
            colCategory.HeaderText = "Category";
            colCategory.FillWeight = 25;
            colCategory.MinimumWidth = 110;

            DataGridViewTextBoxColumn colStock = new DataGridViewTextBoxColumn();
            colStock.HeaderText = "Current stock";
            colStock.FillWeight = 16;
            colStock.MinimumWidth = 100;
            ProductGridStyler.AlignRight(colStock);

            DataGridViewTextBoxColumn colReorder = new DataGridViewTextBoxColumn();
            colReorder.HeaderText = "Reorder level";
            colReorder.FillWeight = 14;
            colReorder.MinimumWidth = 100;
            ProductGridStyler.AlignRight(colReorder);

            productsGrid.Columns.AddRange(new DataGridViewColumn[]
            {
                colProduct, colCategory, colStock, colReorder
            });

            productsGrid.SetBounds(Pad, 292, InnerWidth, 150);

            for (int i = 0; i < detail.Products.Count; i++)
            {
                Product product = detail.Products[i];
                string stock = string.IsNullOrEmpty(product.Unit)
                    ? product.CurrentStock.ToString()
                    : product.CurrentStock + " " + product.Unit;

                productsGrid.Rows.Add(
                    product.ProductName,
                    product.Category,
                    stock,
                    product.ReorderLevel.ToString());
            }

            Label noProducts = CreateEmptyLabel(
                Pad,
                292,
                InnerWidth,
                150,
                "No products linked to this supplier yet.");

            Label deliveriesTitle = CreateSectionTitle(Pad, 454, "Stock In history");

            DataGridView deliveriesGrid = new DataGridView();
            ProductGridStyler.Style(deliveriesGrid);
            deliveriesGrid.RowTemplate.Height = 40;

            DataGridViewTextBoxColumn colDate = new DataGridViewTextBoxColumn();
            colDate.HeaderText = "Date";
            colDate.FillWeight = 13;
            colDate.MinimumWidth = 92;

            DataGridViewTextBoxColumn colDeliveryProduct = new DataGridViewTextBoxColumn();
            colDeliveryProduct.HeaderText = "Product";
            colDeliveryProduct.FillWeight = 24;
            colDeliveryProduct.MinimumWidth = 150;

            DataGridViewTextBoxColumn colQty = new DataGridViewTextBoxColumn();
            colQty.HeaderText = "Qty";
            colQty.FillWeight = 8;
            colQty.MinimumWidth = 60;
            ProductGridStyler.AlignRight(colQty);

            DataGridViewTextBoxColumn colCost = new DataGridViewTextBoxColumn();
            colCost.HeaderText = "Cost";
            colCost.FillWeight = 11;
            colCost.MinimumWidth = 84;
            ProductGridStyler.AlignRight(colCost);

            DataGridViewTextBoxColumn colTotal = new DataGridViewTextBoxColumn();
            colTotal.HeaderText = "Total";
            colTotal.FillWeight = 12;
            colTotal.MinimumWidth = 90;
            ProductGridStyler.AlignRight(colTotal);

            DataGridViewTextBoxColumn colBy = new DataGridViewTextBoxColumn();
            colBy.HeaderText = "Recorded by";
            colBy.FillWeight = 14;
            colBy.MinimumWidth = 100;

            DataGridViewTextBoxColumn colNote = new DataGridViewTextBoxColumn();
            colNote.HeaderText = "Note";
            colNote.FillWeight = 18;
            colNote.MinimumWidth = 110;

            deliveriesGrid.Columns.AddRange(new DataGridViewColumn[]
            {
                colDate, colDeliveryProduct, colQty, colCost, colTotal, colBy, colNote
            });

            deliveriesGrid.SetBounds(Pad, 482, InnerWidth, 170);

            for (int i = 0; i < detail.Deliveries.Count; i++)
            {
                SupplierDelivery delivery = detail.Deliveries[i];

                deliveriesGrid.Rows.Add(
                    delivery.ReceivedOn.ToString("MMM d, yyyy"),
                    delivery.ProductName,
                    delivery.Quantity.ToString(),
                    Money.Format(delivery.CostPrice),
                    Money.Format(delivery.Total),
                    string.IsNullOrWhiteSpace(delivery.PerformedBy) ? "Staff" : delivery.PerformedBy,
                    delivery.Note);
            }

            Label noDeliveries = CreateEmptyLabel(
                Pad,
                482,
                InnerWidth,
                170,
                "No Stock In deliveries recorded for this supplier.");

            RoundedButton close = new RoundedButton();
            close.Variant = ButtonVariant.Primary;
            close.Text = "Close";
            close.CornerRadius = Theme.RadiusButton;
            close.DialogResult = DialogResult.OK;
            close.SetBounds(DialogWidth - Pad - 120, 664, 120, 46);

            Controls.Add(title);
            Controls.Add(status);
            Controls.Add(address);
            Controls.Add(notes);
            Controls.Add(productsCard);
            Controls.Add(deliveriesCard);
            Controls.Add(totalCard);
            Controls.Add(productsTitle);
            Controls.Add(productsGrid);
            Controls.Add(noProducts);
            Controls.Add(deliveriesTitle);
            Controls.Add(deliveriesGrid);
            Controls.Add(noDeliveries);
            Controls.Add(close);

            title.SetBounds(Pad, 20, InnerWidth, 34);
            status.SetBounds(Pad + 1, 56, InnerWidth, 20);
            address.SetBounds(Pad + 1, 80, InnerWidth, 20);
            notes.SetBounds(Pad + 1, 102, InnerWidth, 38);

            noProducts.Visible = detail.Products.Count == 0;
            noDeliveries.Visible = detail.Deliveries.Count == 0;

            AcceptButton = close;
            CancelButton = close;
        }

        private static CardSurface CreateSummaryCard(
            int x,
            int y,
            int width,
            string caption,
            string value)
        {
            CardSurface card = new CardSurface();
            card.SetBounds(x, y, width, 88);

            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.FieldLabelFont;
            label.ForeColor = Theme.InkMuted;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = caption;
            label.SetBounds(18, 12, width - 36, 20);

            Label number = new Label();
            number.AutoSize = false;
            number.BackColor = Color.Transparent;
            number.Font = Theme.DisplayFont;
            number.ForeColor = Theme.Ink;
            number.TextAlign = ContentAlignment.MiddleLeft;
            number.Text = value;
            number.SetBounds(18, 34, width - 36, 36);

            card.Controls.Add(label);
            card.Controls.Add(number);

            return card;
        }

        private static Label CreateSectionTitle(int x, int y, string text)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.CardTitleFont;
            label.ForeColor = Theme.Ink;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = text;
            label.SetBounds(x, y, 300, 24);

            return label;
        }

        private static Label CreateEmptyLabel(
            int x,
            int y,
            int width,
            int height,
            string text)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Theme.Surface;
            label.Font = Theme.SubtitleFont;
            label.ForeColor = Theme.InkMuted;
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.UseMnemonic = false;
            label.Text = text;
            label.SetBounds(x + 1, y + 44, width - 2, height - 45);

            return label;
        }
    }
}
