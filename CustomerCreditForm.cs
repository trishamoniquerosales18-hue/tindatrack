using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Customer credit tracker: who still owes, how much has been collected this
    /// month, and every suki's utang ledger. Balances come from dbo.CreditLedger,
    /// so the numbers here always match the POS credit sales and payments.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class CustomerCreditForm : Form
    {
        private const int PagePad = 24;
        private const int CardGap = 16;

        private enum CustomerFilter
        {
            All,
            WithBalance,
            AtLimit,
            FullyPaid
        }

        private readonly CustomerRepository repository = new CustomerRepository();
        private readonly string performedBy;
        private readonly bool isAdmin;
        private readonly List<Customer> allCustomers = new List<Customer>();

        private Label lblTitle;
        private Label lblSubtitle;
        private SearchBox searchBox;
        private RoundedButton btnAddCustomer;
        private RoundedButton chipAll;
        private RoundedButton chipWithBalance;
        private RoundedButton chipAtLimit;
        private RoundedButton chipFullyPaid;
        private MessageStrip message;
        private StatCard cardUtang;
        private StatCard cardWithBalance;
        private StatCard cardCollected;
        private CardSurface listCard;
        private Label lblListTitle;
        private Label lblListCount;
        private EmptyStateControl emptyState;
        private DataGridView grid;
        private DataGridViewTextBoxColumn colName;
        private DataGridViewTextBoxColumn colPhone;
        private DataGridViewTextBoxColumn colAddress;
        private DataGridViewTextBoxColumn colLimit;
        private DataGridViewTextBoxColumn colBalance;
        private DataGridViewTextBoxColumn colAvailable;
        private DataGridViewTextBoxColumn colLastPurchase;
        private DataGridViewTextBoxColumn colLastPayment;
        private DataGridViewTextBoxColumn colStatus;
        private DataGridViewTextBoxColumn colActions;

        private CustomerFilter filter = CustomerFilter.All;
        private int hoverRow = -1;
        private int hoverAction = -1;
        private bool loading;

        public CustomerCreditForm(string performedBy, string role)
        {
            this.performedBy = performedBy;
            this.isAdmin = UserRoles.IsAdmin(role);

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadCustomers();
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
            lblTitle.Text = "Customer credit";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "Track who owes what, record payments and keep every suki's balance straight.";

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search customers...";
            searchBox.TextChanged += (s, e) => ApplyFilter();

            btnAddCustomer = new RoundedButton();
            btnAddCustomer.Variant = ButtonVariant.Primary;
            btnAddCustomer.Icon = AppIcon.Plus;
            btnAddCustomer.IconSize = 16;
            btnAddCustomer.Text = "Add customer";
            btnAddCustomer.CornerRadius = Theme.RadiusButton;
            btnAddCustomer.Click += (s, e) => AddCustomer();

            chipAll = CreateChip("All", CustomerFilter.All);
            chipWithBalance = CreateChip("With balance", CustomerFilter.WithBalance);
            chipAtLimit = CreateChip("At limit", CustomerFilter.AtLimit);
            chipFullyPaid = CreateChip("Fully paid", CustomerFilter.FullyPaid);
            chipAll.Active = true;

            message = new MessageStrip();
            message.Clear();

            cardUtang = CreateCard("Total utang", AppIcon.Wallet, Theme.Primary, Theme.PrimaryTint);
            cardWithBalance = CreateCard(
                "Customers with balance", AppIcon.Person, Theme.Danger, Theme.DangerTint);
            cardCollected = CreateCard(
                "Collected this month", AppIcon.Check, Theme.Success, Theme.SuccessTint);

            listCard = new CardSurface();

            lblListTitle = new Label();
            lblListTitle.AutoSize = false;
            lblListTitle.BackColor = Color.Transparent;
            lblListTitle.Font = Theme.CardTitleFont;
            lblListTitle.ForeColor = Theme.Ink;
            lblListTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblListTitle.Text = "Customers";

            lblListCount = new Label();
            lblListCount.AutoSize = false;
            lblListCount.BackColor = Color.Transparent;
            lblListCount.Font = Theme.CaptionFont;
            lblListCount.ForeColor = Theme.InkMuted;
            lblListCount.TextAlign = ContentAlignment.TopLeft;

            grid = new DataGridView();
            grid.Name = "gridCustomers";
            ProductGridStyler.Style(grid);

            colName = CreateColumn("colCustomerName", "Name", 18, 108);
            colPhone = CreateColumn("colCustomerPhone", "Phone", 10, 76);
            colAddress = CreateColumn("colCustomerAddress", "Address", 15, 82);

            colLimit = CreateColumn("colCustomerLimit", "Credit limit", 10, 88);
            ProductGridStyler.AlignRight(colLimit);

            colBalance = CreateColumn("colCustomerBalance", "Balance", 11, 88);
            ProductGridStyler.AlignRight(colBalance);

            colAvailable = CreateColumn("colCustomerAvailable", "Available", 11, 88);
            ProductGridStyler.AlignRight(colAvailable);

            colLastPurchase = CreateColumn("colCustomerLastPurchase", "Last purchase", 10, 84);
            colLastPayment = CreateColumn("colCustomerLastPayment", "Last payment", 10, 84);

            colStatus = CreateColumn("colCustomerStatus", "Status", 9, 80);

            colActions = new DataGridViewTextBoxColumn();
            colActions.Name = "colCustomerActions";
            colActions.HeaderText = string.Empty;
            colActions.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colActions.Width = isAdmin ? 100 : 72;
            colActions.SortMode = DataGridViewColumnSortMode.NotSortable;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colName, colPhone, colAddress, colLimit, colBalance, colAvailable,
                colLastPurchase, colLastPayment, colStatus, colActions
            });

            grid.CellPainting += GridCellPainting;
            grid.CellMouseEnter += GridCellMouseEnter;
            grid.CellMouseLeave += GridCellMouseLeave;
            grid.CellMouseClick += GridCellMouseClick;
            grid.CellDoubleClick += GridCellDoubleClick;
            grid.KeyDown += GridKeyDown;

            emptyState = new EmptyStateControl();
            emptyState.Icon = AppIcon.Wallet;
            emptyState.Accent = Theme.Primary;
            emptyState.Tint = Theme.PrimaryTint;
            emptyState.Message = "No customers yet. Add your first suki.";
            emptyState.Hint = "Add a customer before recording their first utang.";
            emptyState.Visible = false;

            listCard.Controls.Add(grid);
            listCard.Controls.Add(lblListTitle);
            listCard.Controls.Add(lblListCount);
            listCard.Controls.Add(emptyState);

            Controls.Add(cardUtang);
            Controls.Add(cardWithBalance);
            Controls.Add(cardCollected);
            Controls.Add(listCard);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(searchBox);
            Controls.Add(btnAddCustomer);
            Controls.Add(chipAll);
            Controls.Add(chipWithBalance);
            Controls.Add(chipAtLimit);
            Controls.Add(chipFullyPaid);
            Controls.Add(message);
        }

        private static StatCard CreateCard(string title, AppIcon icon, Color accent, Color tint)
        {
            StatCard card = new StatCard();
            card.Title = title;
            card.Value = "\u2014";
            card.Icon = icon;
            card.Accent = accent;
            card.Tint = tint;

            return card;
        }

        private static DataGridViewTextBoxColumn CreateColumn(
            string name,
            string header,
            int fillWeight,
            int minimumWidth)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = name;
            column.HeaderText = header;
            column.FillWeight = fillWeight;
            column.MinimumWidth = minimumWidth;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;

            return column;
        }

        private RoundedButton CreateChip(string text, CustomerFilter value)
        {
            RoundedButton chip = new RoundedButton();
            chip.Variant = ButtonVariant.ChipFilter;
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

            lblTitle.SetBounds(PagePad, 18, Math.Max(120, inner - 200), 34);
            lblSubtitle.SetBounds(PagePad + 1, 54, Math.Max(120, inner - 200), 20);
            btnAddCustomer.SetBounds(width - PagePad - 168, 22, 168, 44);

            int cardWidth = Math.Max(150, (inner - (CardGap * 2)) / 3);

            cardUtang.SetBounds(PagePad, 86, cardWidth, StatCard.ControlHeight);
            cardWithBalance.SetBounds(
                PagePad + cardWidth + CardGap, 86, cardWidth, StatCard.ControlHeight);
            cardCollected.SetBounds(
                PagePad + ((cardWidth + CardGap) * 2), 86, cardWidth, StatCard.ControlHeight);

            int searchTop = 86 + StatCard.ControlHeight + 10;
            int chipTop = searchTop + 4;

            searchBox.SetBounds(
                PagePad,
                searchTop,
                Math.Min(360, Math.Max(160, inner - 340)),
                42);

            int chipsRight = width - PagePad;
            int fullyPaidWidth = 96;
            int atLimitWidth = 84;
            int withBalanceWidth = 118;
            int allWidth = 54;

            int fullyPaidX = chipsRight - fullyPaidWidth;
            int atLimitX = fullyPaidX - 8 - atLimitWidth;
            int withBalanceX = atLimitX - 8 - withBalanceWidth;
            int allX = withBalanceX - 8 - allWidth;

            chipFullyPaid.SetBounds(fullyPaidX, chipTop, fullyPaidWidth, 34);
            chipAtLimit.SetBounds(atLimitX, chipTop, atLimitWidth, 34);
            chipWithBalance.SetBounds(withBalanceX, chipTop, withBalanceWidth, 34);
            chipAll.SetBounds(allX, chipTop, allWidth, 34);

            int messageTop = searchTop + 52;
            message.SetBounds(PagePad, messageTop, inner, 44);

            int listTop = messageTop + (message.Visible ? message.Height + 12 : 0);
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

        private void SetFilter(CustomerFilter value)
        {
            if (filter == value)
            {
                return;
            }

            filter = value;

            chipAll.Active = filter == CustomerFilter.All;
            chipWithBalance.Active = filter == CustomerFilter.WithBalance;
            chipAtLimit.Active = filter == CustomerFilter.AtLimit;
            chipFullyPaid.Active = filter == CustomerFilter.FullyPaid;

            ApplyFilter();
        }

        private void ReloadCustomers()
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                CustomerSummary summary = repository.GetSummary();
                List<Customer> loaded = repository.GetCustomers();

                allCustomers.Clear();
                allCustomers.AddRange(loaded);

                allCustomers.Sort(delegate(Customer a, Customer b)
                {
                    int byBalance = b.Outstanding.CompareTo(a.Outstanding);

                    return byBalance != 0
                        ? byBalance
                        : string.Compare(
                            a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                });

                cardUtang.Value = Money.Format(summary.TotalUtang);
                cardUtang.Note = "Across all customers";
                cardWithBalance.Value = summary.CustomersWithBalance.ToString();
                cardWithBalance.Note = summary.CustomersWithBalance == 1
                    ? "1 suki still owes"
                    : "Sukis who still owe";
                cardCollected.Value = Money.Format(summary.CollectedThisMonth);
                cardCollected.Note = "Payments in " + DateTime.Today.ToString("MMMM");

                ApplyFilter();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load customers. " + ex.Message);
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

            for (int i = 0; i < allCustomers.Count; i++)
            {
                Customer customer = allCustomers[i];

                if (!MatchesFilter(customer) || !Matches(customer, term))
                {
                    continue;
                }

                string name = customer.Name;

                if (!customer.IsActive)
                {
                    name += "  \u00B7  inactive";
                }

                int index = grid.Rows.Add(
                    name,
                    string.IsNullOrWhiteSpace(customer.Phone)
                        ? "\u2014"
                        : PhoneHelper.Format(customer.Phone),
                    string.IsNullOrWhiteSpace(customer.Address) ? "\u2014" : customer.Address,
                    Money.Format(customer.CreditLimit),
                    Money.Format(customer.Outstanding),
                    Money.Format(customer.AvailableCredit),
                    customer.LastPurchase.HasValue
                        ? customer.LastPurchase.Value.ToString("MMM d, yyyy")
                        : "\u2014",
                    customer.LastPayment.HasValue
                        ? customer.LastPayment.Value.ToString("MMM d, yyyy")
                        : "\u2014",
                    customer.StatusLabel,
                    string.Empty);

                grid.Rows[index].Tag = customer;

                grid.Rows[index].Cells[colAvailable.Index].Style.ForeColor =
                    CreditMeter.ColourFor(customer.CreditUsage);

                if (!customer.IsActive)
                {
                    grid.Rows[index].DefaultCellStyle.ForeColor = Theme.InkFaint;
                }

                shown++;
            }

            if (allCustomers.Count == 0)
            {
                emptyState.Message = "No customers yet. Add your first suki.";
                emptyState.Hint = "Add a customer before recording their first utang.";
                lblListCount.Text = "0 customers";
            }
            else if (shown == 0)
            {
                if (term.Length > 0)
                {
                    emptyState.Message = "No customers match \"" + term + "\".";
                    emptyState.Hint = "Try another name, phone number or address.";
                }
                else if (filter == CustomerFilter.WithBalance)
                {
                    emptyState.Message = "No customers with an outstanding balance.";
                    emptyState.Hint = "Everyone is paid up right now.";
                }
                else if (filter == CustomerFilter.AtLimit)
                {
                    emptyState.Message = "No customers are at their credit limit.";
                    emptyState.Hint = "Everyone still has credit available.";
                }
                else
                {
                    emptyState.Message = "No fully paid customers yet.";
                    emptyState.Hint = "Customers appear here once their balance reaches zero.";
                }

                lblListCount.Text = "0 of " + allCustomers.Count + " customers";
            }
            else if (shown == allCustomers.Count)
            {
                lblListCount.Text = filter == CustomerFilter.AtLimit
                    ? (shown == 1
                        ? "1 customer at or over their limit"
                        : shown + " customers at or over their limit")
                    : (shown == 1 ? "1 customer" : shown + " customers");
            }
            else
            {
                lblListCount.Text = filter == CustomerFilter.AtLimit
                    ? shown + " of " + allCustomers.Count + " customers at or over their limit"
                    : shown + " of " + allCustomers.Count + " customers";
            }

            emptyState.Visible = shown == 0;
            grid.Visible = shown > 0;

            hoverRow = -1;
            hoverAction = -1;
        }

        private bool MatchesFilter(Customer customer)
        {
            switch (filter)
            {
                case CustomerFilter.WithBalance:
                    return customer.Outstanding > 0m;

                case CustomerFilter.AtLimit:
                    return customer.IsAtOrOverLimit;

                case CustomerFilter.FullyPaid:
                    return customer.Outstanding <= 0m;

                default:
                    return true;
            }
        }

        private static bool Matches(Customer customer, string term)
        {
            if (term.Length == 0)
            {
                return true;
            }

            return Contains(customer.Name, term)
                || Contains(customer.Phone, term)
                || Contains(customer.Address, term);
        }

        private static bool Contains(string value, string term)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // --- actions ----------------------------------------------------------

        private void AddCustomer()
        {
            using (CustomerDialogForm dialog = new CustomerDialogForm(isAdmin))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadCustomers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void EditCustomer(Customer customer)
        {
            using (CustomerDialogForm dialog = new CustomerDialogForm(customer, isAdmin))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadCustomers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void OpenCustomer(Customer customer)
        {
            using (CustomerDetailForm dialog =
                new CustomerDetailForm(customer, performedBy, isAdmin))
            {
                dialog.ShowDialog(this);
            }

            ReloadCustomers();
            LayoutPage();
        }

        private void DeleteCustomer(Customer customer)
        {
            if (!isAdmin)
            {
                return;
            }

            int entries;

            try
            {
                entries = repository.CountLedgerEntries(customer.CustomerID);
            }
            catch (Exception ex)
            {
                message.SetMessage(
                    MessageKind.Error,
                    "Could not check the customer's history. " + ex.Message);
                LayoutPage();
                return;
            }

            if (entries > 0)
            {
                string prompt = customer.Name + " has " +
                                (entries == 1 ? "1 ledger entry" : entries + " ledger entries") +
                                " on record, so they can't be deleted. Mark this customer inactive instead?";

                if (!ConfirmDialogForm.Confirm(
                    this, "Customer has history", prompt, "Mark inactive", false))
                {
                    return;
                }

                try
                {
                    repository.SetActive(customer.CustomerID, false);
                    ReloadCustomers();
                    message.SetMessage(MessageKind.Success, customer.Name + " is now inactive.");
                    LayoutPage();
                }
                catch (Exception ex)
                {
                    message.SetMessage(
                        MessageKind.Error,
                        "Could not update the customer. " + ex.Message);
                    LayoutPage();
                }

                return;
            }

            string deletePrompt = "Delete \"" + customer.Name +
                                  "\" from your customer list? This cannot be undone.";

            if (!ConfirmDialogForm.Confirm(this, "Delete customer", deletePrompt, "Delete", true))
            {
                return;
            }

            try
            {
                if (repository.Delete(customer.CustomerID))
                {
                    ReloadCustomers();
                    message.SetMessage(MessageKind.Success, customer.Name + " deleted.");
                    LayoutPage();
                }
                else
                {
                    message.SetMessage(
                        MessageKind.Error,
                        "That customer could not be deleted because they now have ledger history.");
                    LayoutPage();
                }
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not delete customer. " + ex.Message);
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

            Customer customer = grid.Rows[e.RowIndex].Tag as Customer;
            if (customer == null)
            {
                return;
            }

            if (ActionAt(
                e.ColumnIndex,
                e.RowIndex,
                grid.PointToClient(Cursor.Position)) == 0)
            {
                EditCustomer(customer);
            }
            else
            {
                DeleteCustomer(customer);
            }
        }

        private void GridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            Customer customer = grid.Rows[e.RowIndex].Tag as Customer;
            if (customer != null)
            {
                OpenCustomer(customer);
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

            Customer customer = grid.CurrentRow.Tag as Customer;
            if (customer == null)
            {
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                OpenCustomer(customer);
            }
            else
            {
                DeleteCustomer(customer);
            }

            e.Handled = true;
        }

        private int ActionAt(int columnIndex, int rowIndex, Point location)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(columnIndex, rowIndex, false);

            if (!isAdmin)
            {
                return 0;
            }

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
            bool isBalance = e.ColumnIndex == colBalance.Index;

            if (!isStatus && !isActions && !isBalance)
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

                if (text == "Has balance")
                {
                    tint = Theme.PrimaryTint;
                    ink = Theme.Primary;
                }
                else
                {
                    tint = Theme.SuccessTint;
                    ink = Theme.Success;
                }

                ProductGridStyler.PaintPill(e.Graphics, e.CellBounds, text, tint, ink);
            }
            else if (isBalance)
            {
                Customer customer = grid.Rows[e.RowIndex].Tag as Customer;

                Rectangle textBounds = new Rectangle(
                    e.CellBounds.X + 6,
                    e.CellBounds.Y,
                    Math.Max(10, e.CellBounds.Width - 12),
                    Math.Max(10, e.CellBounds.Height - 8));

                TextRenderer.DrawText(
                    e.Graphics,
                    Convert.ToString(e.Value),
                    e.CellStyle.Font ?? grid.Font,
                    textBounds,
                    selected ? Theme.Primary : Theme.Ink,
                    TextFormatFlags.Right |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);

                if (customer != null)
                {
                    Rectangle bar = new Rectangle(
                        e.CellBounds.X + 10,
                        e.CellBounds.Bottom - 10,
                        Math.Max(10, e.CellBounds.Width - 20),
                        4);

                    CreditMeter.Paint(e.Graphics, bar, customer.CreditUsage);
                }
            }
            else
            {
                const int button = 28;
                const int gap = 6;
                int count = isAdmin ? 2 : 1;
                int total = (button * count) + (gap * (count - 1));

                int x = e.CellBounds.X + ((e.CellBounds.Width - total) / 2);
                int y = e.CellBounds.Y + ((e.CellBounds.Height - button) / 2);

                ProductGridStyler.PaintIconButton(
                    e.Graphics,
                    new Rectangle(x, y, button, button),
                    AppIcon.Pencil,
                    Theme.Primary,
                    Theme.PrimaryTint,
                    hoverAction == 0);

                if (isAdmin)
                {
                    ProductGridStyler.PaintIconButton(
                        e.Graphics,
                        new Rectangle(x + button + gap, y, button, button),
                        AppIcon.Trash,
                        Theme.Danger,
                        Theme.DangerTint,
                        hoverAction == 1);
                }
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
