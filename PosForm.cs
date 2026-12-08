using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Point of sale: pick products on the left, build the cart on the right,
    /// then post a cash or utang sale. Stock only moves when the whole sale
    /// commits, so the cart can never leave the database half-updated.
    /// </summary>
    internal sealed class PosForm : Form
    {
        private const int PagePad = 24;
        private const int MaxQuantityPerLine = 9999;

        private readonly string cashier;
        private readonly bool isAdmin;
        private readonly ProductRepository productRepository = new ProductRepository();
        private readonly SalesRepository salesRepository = new SalesRepository();
        private readonly List<Product> products = new List<Product>();
        private readonly List<Customer> customers = new List<Customer>();
        private readonly List<CartLine> cart = new List<CartLine>();

        private PaymentMethod payment = PaymentMethod.Cash;
        private bool busy;
        private int pendingQuantityFocus = -1;

        private Label lblTitle;
        private Label lblSubtitle;
        private ProductFilterBar filterBar;
        private TableLayoutPanel leftColumn;
        private FlowLayoutPanel productPanel;
        private bool catalogSubscribed;
        private MessageStrip message;
        private CardSurface cartCard;
        private Label lblCartTitle;
        private FlowLayoutPanel cartLines;
        private Label lblSubtotalCaption;
        private Label lblSubtotalValue;
        private Label lblTotalCaption;
        private Label lblTotalValue;
        private Label lblNote;
        private FieldBox cashField;
        private SelectField customerField;
        private RoundedButton btnNewCustomer;
        private RoundedButton btnCash;
        private RoundedButton btnUtang;
        private RoundedButton btnClear;
        private RoundedButton btnComplete;

        public PosForm(string userName, string role)
        {
            cashier = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
            isAdmin = UserRoles.IsAdmin(role);

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                if (!catalogSubscribed)
                {
                    ProductRepository.CatalogChanged += CatalogChangedHandler;
                    catalogSubscribed = true;
                }

                LayoutPage();
                LoadProducts();
                LoadCustomers();
                RebuildCart();
                UpdateTotals();
            };

            FormClosed += (s, e) =>
            {
                if (catalogSubscribed)
                {
                    ProductRepository.CatalogChanged -= CatalogChangedHandler;
                    catalogSubscribed = false;
                }
            };

            Resize += (s, e) =>
            {
                LayoutPage();
                LayoutCart();
            };
        }

        // --- construction -----------------------------------------------------

        private void BuildUi()
        {
            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = Theme.GreetingFont;
            lblTitle.ForeColor = Theme.Ink;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblTitle.Text = "Point of sale";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "Tap a product to add it to the cart.";

            filterBar = new ProductFilterBar();
            filterBar.Dock = DockStyle.Fill;
            filterBar.Margin = new Padding(0, 0, 0, 10);
            filterBar.FiltersChanged += (s, e) => FilterProducts();

            productPanel = new FlowLayoutPanel();
            productPanel.BackColor = Color.Transparent;
            productPanel.FlowDirection = FlowDirection.LeftToRight;
            productPanel.WrapContents = true;
            productPanel.AutoScroll = true;
            productPanel.Dock = DockStyle.Fill;
            productPanel.Margin = new Padding(0);
            productPanel.Padding = new Padding(0);

            leftColumn = new TableLayoutPanel();
            leftColumn.BackColor = Theme.Canvas;
            leftColumn.ColumnCount = 1;
            leftColumn.RowCount = 2;
            leftColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            leftColumn.RowStyles.Add(new RowStyle(SizeType.Absolute, 150f));
            leftColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            leftColumn.Padding = new Padding(0);
            leftColumn.Margin = new Padding(0);

            leftColumn.Controls.Add(filterBar, 0, 0);
            leftColumn.Controls.Add(productPanel, 0, 1);

            cartCard = new CardSurface();

            lblCartTitle = new Label();
            lblCartTitle.AutoSize = false;
            lblCartTitle.BackColor = Color.Transparent;
            lblCartTitle.Font = Theme.CardTitleFont;
            lblCartTitle.ForeColor = Theme.Ink;
            lblCartTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblCartTitle.Text = "Current sale";

            message = new MessageStrip();
            message.Clear();

            cartLines = new FlowLayoutPanel();
            cartLines.BackColor = Theme.Surface;
            cartLines.FlowDirection = FlowDirection.TopDown;
            cartLines.WrapContents = false;
            cartLines.AutoScroll = true;
            cartLines.Padding = new Padding(0);
            cartLines.Resize += (s, e) => ResizeCartLines();

            lblSubtotalCaption = CreateCaption("Subtotal");
            lblSubtotalValue = CreateValue();
            lblTotalCaption = CreateCaption("TOTAL");
            lblTotalCaption.Font = Theme.FieldLabelFont;
            lblTotalValue = CreateValue();
            lblTotalValue.Font = Theme.GreetingFont;
            lblTotalValue.ForeColor = Theme.Primary;

            lblNote = new Label();
            lblNote.AutoSize = false;
            lblNote.BackColor = Color.Transparent;
            lblNote.Font = Theme.CaptionFont;
            lblNote.ForeColor = Theme.InkMuted;
            lblNote.TextAlign = ContentAlignment.MiddleLeft;
            lblNote.Text = string.Empty;

            cashField = new FieldBox();
            cashField.Compact = true;
            cashField.Caption = "Cash received";
            cashField.Input.TextAlign = HorizontalAlignment.Right;
            cashField.Input.KeyPress += AllowDecimal;
            cashField.TextChanged += (s, e) => UpdateTotals();

            customerField = new SelectField();
            customerField.Caption = "Customer";
            customerField.Placeholder = "Choose a customer";
            customerField.SelectedIndexChanged += (s, e) => UpdateTotals();

            btnNewCustomer = new RoundedButton();
            btnNewCustomer.Variant = ButtonVariant.Ghost;
            btnNewCustomer.Text = "New";
            btnNewCustomer.Icon = AppIcon.Plus;
            btnNewCustomer.IconSize = 14;
            btnNewCustomer.CornerRadius = Theme.RadiusField;
            btnNewCustomer.Click += (s, e) => AddCustomer();

            btnCash = CreatePaymentButton("Cash");
            btnUtang = CreatePaymentButton("Utang");

            btnCash.Click += (s, e) => SetPayment(PaymentMethod.Cash);
            btnUtang.Click += (s, e) => SetPayment(PaymentMethod.Utang);

            btnClear = new RoundedButton();
            btnClear.Variant = ButtonVariant.Secondary;
            btnClear.Text = "Clear cart";
            btnClear.CornerRadius = Theme.RadiusButton;
            btnClear.Click += (s, e) => ClearCart();

            btnComplete = new RoundedButton();
            btnComplete.Variant = ButtonVariant.Primary;
            btnComplete.Text = "Complete sale";
            btnComplete.Icon = AppIcon.Check;
            btnComplete.IconSize = 16;
            btnComplete.CornerRadius = Theme.RadiusButton;
            btnComplete.Click += (s, e) => CompleteSale();

            cartCard.Controls.Add(lblCartTitle);
            cartCard.Controls.Add(message);
            cartCard.Controls.Add(cartLines);
            cartCard.Controls.Add(lblSubtotalCaption);
            cartCard.Controls.Add(lblSubtotalValue);
            cartCard.Controls.Add(lblTotalCaption);
            cartCard.Controls.Add(lblTotalValue);
            cartCard.Controls.Add(lblNote);
            cartCard.Controls.Add(cashField);
            cartCard.Controls.Add(customerField);
            cartCard.Controls.Add(btnNewCustomer);
            cartCard.Controls.Add(btnCash);
            cartCard.Controls.Add(btnUtang);
            cartCard.Controls.Add(btnClear);
            cartCard.Controls.Add(btnComplete);

            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(leftColumn);
            Controls.Add(cartCard);

            SetPayment(PaymentMethod.Cash);
        }

        private static Label CreateCaption(string text)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.CaptionFont;
            label.ForeColor = Theme.InkMuted;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = text;

            return label;
        }

        private static Label CreateValue()
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Font = Theme.SubtitleFont;
            label.ForeColor = Theme.Ink;
            label.TextAlign = ContentAlignment.MiddleRight;
            label.Text = Money.Format(0m);

            return label;
        }

        private RoundedButton CreatePaymentButton(string text)
        {
            RoundedButton button = new RoundedButton();
            button.Variant = ButtonVariant.ChipFilter;
            button.Text = text;
            button.CornerRadius = 16;
            button.Font = Theme.ButtonFont;
            button.Margin = new Padding(0);

            return button;
        }

        // --- layout -----------------------------------------------------------

        private void LayoutPage()
        {
            int width = ClientSize.Width;
            int height = ClientSize.Height;

            if (width < 500 || height < 400)
            {
                return;
            }

            int inner = width - (PagePad * 2);
            int cartWidth = Math.Max(340, Math.Min(400, (int)(width * 0.34)));
            int leftWidth = Math.Max(240, inner - cartWidth - 20);

            lblTitle.SetBounds(PagePad, 18, Math.Max(120, inner - 200), 34);
            lblSubtitle.SetBounds(PagePad + 1, 54, Math.Max(120, inner - 200), 20);

            leftColumn.SetBounds(
                PagePad,
                90,
                leftWidth,
                Math.Max(200, height - 90 - PagePad));

            leftColumn.RowStyles[0].Height = filterBar.PreferredHeight + 10;

            cartCard.SetBounds(
                width - PagePad - cartWidth,
                90,
                cartWidth,
                Math.Max(320, height - 90 - PagePad));

            LayoutCart();
        }

        private void LayoutCart()
        {
            if (cartCard == null || cartCard.Width <= 0 || cartCard.Height <= 0)
            {
                return;
            }

            int width = cartCard.Width;
            int height = cartCard.Height;

            lblCartTitle.SetBounds(18, 16, Math.Max(80, width - 36), 28);
            message.SetBounds(12, 48, Math.Max(80, width - 24), 44);

            int buttonsY = height - 16 - 52;
            int noteY = buttonsY - 24;
            int fieldY = noteY - 66;
            int paymentY = fieldY - 40;
            int totalY = paymentY - 52;
            int subtotalY = totalY - 24;

            int listTop = message.Visible ? 48 + message.Height + 10 : 54;
            int listBottom = subtotalY - 8;

            cartLines.SetBounds(
                12,
                listTop,
                Math.Max(120, width - 24),
                Math.Max(70, listBottom - listTop));

            lblSubtotalCaption.SetBounds(18, subtotalY, 120, 22);
            lblSubtotalValue.SetBounds(width - 18 - 150, subtotalY, 150, 22);

            lblTotalCaption.SetBounds(18, totalY + 10, 100, 30);
            lblTotalValue.SetBounds(width - 18 - 200, totalY, 200, 40);

            int paymentLabelWidth = 80;
            int chipWidth = 86;
            int chipGap = 8;

            Label paymentLabel = null;

            for (int i = 0; i < cartCard.Controls.Count; i++)
            {
                Label label = cartCard.Controls[i] as Label;
                if (label != null && label.Text == "Payment")
                {
                    paymentLabel = label;
                    break;
                }
            }

            if (paymentLabel == null)
            {
                paymentLabel = CreateCaption("Payment");
                paymentLabel.Name = "lblPayment";
                cartCard.Controls.Add(paymentLabel);
            }

            paymentLabel.SetBounds(18, paymentY + 2, paymentLabelWidth, 28);

            btnUtang.SetBounds(width - 18 - chipWidth, paymentY, chipWidth, 32);
            btnCash.SetBounds(width - 18 - chipWidth - chipGap - chipWidth, paymentY, chipWidth, 32);

            cashField.SetBounds(18, fieldY, Math.Max(120, width - 36), cashField.CurrentTotalHeight);

            int customerWidth = Math.Max(120, width - 36 - 78);
            customerField.SetBounds(18, fieldY, customerWidth, SelectField.TotalHeight);
            btnNewCustomer.SetBounds(
                width - 18 - 70,
                fieldY + SelectField.CaptionHeight + SelectField.CaptionGap,
                70,
                SelectField.InputHeight);

            lblNote.SetBounds(18, noteY, Math.Max(80, width - 36), 20);

            btnClear.SetBounds(18, buttonsY, 110, 52);
            btnComplete.SetBounds(
                18 + 110 + 10,
                buttonsY,
                Math.Max(100, width - 36 - 120),
                52);
        }

        // --- products ---------------------------------------------------------

        private void LoadProducts()
        {
            try
            {
                List<Product> loaded = productRepository.GetActive();

                products.Clear();
                products.AddRange(loaded);

                ReconcileCart();
                filterBar.SetCategories(LoadCategories());
                FilterProducts();
                LayoutPage();
            }
            catch (Exception ex)
            {
                ShowMessage(MessageKind.Error, "Could not load products. " + ex.Message);
            }
        }

        private List<string> LoadCategories()
        {
            List<string> categories = new List<string>();

            try
            {
                foreach (string category in productRepository.GetCategories())
                {
                    AddUnique(categories, category);
                }
            }
            catch (Exception)
            {
                // Fall back to the categories on the products we already loaded.
            }

            if (categories.Count == 0)
            {
                for (int i = 0; i < products.Count; i++)
                {
                    AddUnique(categories, products[i].Category);
                }
            }

            categories.Sort(StringComparer.CurrentCultureIgnoreCase);

            return categories;
        }

        private void CatalogChangedHandler(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new MethodInvoker(LoadProducts));
            }
            catch (InvalidOperationException)
            {
                // The form closed between the event and this refresh.
            }
        }

        private void FilterProducts()
        {
            if (productPanel == null)
            {
                return;
            }

            ClearControls(productPanel);

            string term = filterBar.SearchTerm;

            List<Product> shownProducts = ProductSearch.Filter(
                products,
                term,
                filterBar.SearchField,
                filterBar.StockFilter,
                filterBar.Category);

            ProductSearch.Sort(shownProducts, filterBar.SortOrder);

            for (int i = 0; i < shownProducts.Count; i++)
            {
                Product product = shownProducts[i];

                ProductCard card = new ProductCard();
                card.Product = product;
                card.HighlightTerm = term;
                card.Margin = new Padding(0, 0, 12, 12);
                card.Click += (s, e) => AddToCart(product);

                productPanel.Controls.Add(card);
            }

            filterBar.SetCount(shownProducts.Count, products.Count);

            if (shownProducts.Count == 0)
            {
                ShowEmptyState(
                    products.Count == 0
                        ? "No products yet. Add products on the Products page."
                        : ProductSearch.EmptyMessage(term),
                    products.Count > 0);
            }
        }

        private void ShowEmptyState(string text, bool canClear)
        {
            Panel holder = new Panel();
            holder.BackColor = Color.Transparent;
            holder.Width = Math.Max(240, productPanel.ClientSize.Width - 12);
            holder.Height = canClear ? 160 : 100;
            holder.Margin = new Padding(0);

            Label empty = new Label();
            empty.AutoSize = false;
            empty.BackColor = Color.Transparent;
            empty.Font = Theme.SubtitleFont;
            empty.ForeColor = Theme.InkMuted;
            empty.TextAlign = ContentAlignment.MiddleCenter;
            empty.UseMnemonic = false;
            empty.Text = text;
            empty.SetBounds(0, 10, holder.Width, 70);

            holder.Controls.Add(empty);

            if (canClear)
            {
                RoundedButton clear = new RoundedButton();
                clear.Variant = ButtonVariant.Secondary;
                clear.Text = "Clear filters";
                clear.CornerRadius = Theme.RadiusButton;
                clear.Size = new Size(132, 38);
                clear.SetBounds(
                    Math.Max(0, (holder.Width - clear.Width) / 2),
                    88,
                    clear.Width,
                    clear.Height);
                clear.Click += (s, e) =>
                {
                    filterBar.ClearFilters();
                    FilterProducts();
                };

                holder.Controls.Add(clear);
            }

            productPanel.Controls.Add(holder);
        }

        // --- cart -------------------------------------------------------------

        private void AddToCart(Product product)
        {
            if (product == null)
            {
                return;
            }

            if (product.CurrentStock <= 0)
            {
                ShowMessage(MessageKind.Error, product.ProductName + " is out of stock.");
                return;
            }

            CartLine line = FindLine(product.ProductID);

            if (line == null)
            {
                line = new CartLine();
                line.Product = product;
                line.Quantity = 1;
                cart.Add(line);
            }
            else
            {
                if (line.Quantity >= product.CurrentStock ||
                    line.Quantity >= MaxQuantityPerLine)
                {
                    int limit = Math.Min(product.CurrentStock, MaxQuantityPerLine);

                    ShowMessage(
                        MessageKind.Error,
                        "Only " + limit + " of " + product.ProductName + " available.");
                    return;
                }

                line.Quantity++;
            }

            ClearMessage();
            pendingQuantityFocus = product.ProductID;
            RebuildCart();
        }

        private CartLine FindLine(int productId)
        {
            for (int i = 0; i < cart.Count; i++)
            {
                if (cart[i].Product != null && cart[i].Product.ProductID == productId)
                {
                    return cart[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Re-points cart lines at the freshly loaded products and trims any
        /// quantity that is no longer available, so a failed sale never leaves
        /// the cart showing stale stock.
        /// </summary>
        private void ReconcileCart()
        {
            for (int i = cart.Count - 1; i >= 0; i--)
            {
                CartLine line = cart[i];

                if (line.Product == null)
                {
                    cart.RemoveAt(i);
                    continue;
                }

                Product fresh = FindProduct(line.Product.ProductID);

                if (fresh == null || fresh.CurrentStock <= 0)
                {
                    cart.RemoveAt(i);
                    continue;
                }

                line.Product = fresh;

                if (line.Quantity > fresh.CurrentStock)
                {
                    line.Quantity = fresh.CurrentStock;
                }
            }
        }

        private Product FindProduct(int productId)
        {
            for (int i = 0; i < products.Count; i++)
            {
                if (products[i].ProductID == productId)
                {
                    return products[i];
                }
            }

            return null;
        }

        private void RebuildCart()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            ClearControls(cartLines);

            if (cart.Count == 0)
            {
                Label empty = new Label();
                empty.AutoSize = false;
                empty.BackColor = Theme.Surface;
                empty.Font = Theme.SubtitleFont;
                empty.ForeColor = Theme.InkMuted;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Text = "Cart is empty.\r\nTap a product to start a sale.";
                empty.Size = new Size(Math.Max(160, cartLines.ClientSize.Width - 8), 110);
                empty.Margin = new Padding(0);

                cartLines.Controls.Add(empty);
            }
            else
            {
                for (int i = 0; i < cart.Count; i++)
                {
                    CartLine line = cart[i];

                    CartLineControl control = new CartLineControl();
                    control.Line = line;
                    control.Width = CartLineWidth();
                    control.Margin = new Padding(0, 0, 0, 2);
                    control.QuantityChanged += (s, e) => UpdateTotals();
                    control.RemoveRequested += (s, e) => RemoveLine(line);

                    cartLines.Controls.Add(control);
                }
            }

            UpdateTotals();
            ScheduleQuantityFocus();
        }

        private void ScheduleQuantityFocus()
        {
            if (pendingQuantityFocus < 0)
            {
                return;
            }

            int productId = pendingQuantityFocus;
            pendingQuantityFocus = -1;

            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            BeginInvoke(new MethodInvoker(delegate
            {
                FocusCartLine(productId);
            }));
        }

        private void FocusCartLine(int productId)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            for (int i = 0; i < cartLines.Controls.Count; i++)
            {
                CartLineControl control = cartLines.Controls[i] as CartLineControl;

                if (control == null ||
                    control.Line == null ||
                    control.Line.Product == null ||
                    control.Line.Product.ProductID != productId)
                {
                    continue;
                }

                cartLines.ScrollControlIntoView(control);
                control.FocusQuantity();
                return;
            }
        }

        private int CartLineWidth()
        {
            return Math.Max(180, cartLines.ClientSize.Width - 8);
        }

        private void ResizeCartLines()
        {
            int width = CartLineWidth();

            for (int i = 0; i < cartLines.Controls.Count; i++)
            {
                CartLineControl control = cartLines.Controls[i] as CartLineControl;
                if (control != null)
                {
                    control.Width = width;
                }
            }
        }

        private void RemoveLine(CartLine line)
        {
            cart.Remove(line);

            if (IsHandleCreated)
            {
                BeginInvoke(new MethodInvoker(RebuildCart));
            }
            else
            {
                RebuildCart();
            }
        }

        private void ClearCart()
        {
            if (cart.Count == 0)
            {
                return;
            }

            if (!ConfirmDialogForm.Confirm(
                this,
                "Clear cart",
                "Remove every item from this sale?",
                "Clear cart",
                true))
            {
                return;
            }

            cart.Clear();
            RebuildCart();
            ClearMessage();
        }

        private void SetPayment(PaymentMethod method)
        {
            payment = method;

            btnCash.Active = method == PaymentMethod.Cash;
            btnUtang.Active = method == PaymentMethod.Utang;

            cashField.Visible = method == PaymentMethod.Cash;
            customerField.Visible = method == PaymentMethod.Utang;
            btnNewCustomer.Visible = method == PaymentMethod.Utang;

            UpdateTotals();
        }

        private void UpdateTotals()
        {
            decimal total = CartTotal();

            lblSubtotalValue.Text = Money.Format(total);
            lblTotalValue.Text = Money.Format(total);

            decimal received = ParseMoney(cashField.Text);

            if (payment == PaymentMethod.Cash)
            {
                decimal change = received - total;

                if (total <= 0m)
                {
                    lblNote.Text = "Add a product to start a sale.";
                    lblNote.ForeColor = Theme.InkMuted;
                }
                else if (received >= total)
                {
                    lblNote.Text = "Change: " + Money.Format(change);
                    lblNote.ForeColor = Theme.Success;
                }
                else
                {
                    lblNote.Text = "Short " + Money.Format(Math.Abs(change));
                    lblNote.ForeColor = Theme.Danger;
                }
            }
            else
            {
                string name = customerField.SelectedItem;

                if (string.IsNullOrWhiteSpace(name))
                {
                    lblNote.Text = "Choose who this utang belongs to.";
                    lblNote.ForeColor = Theme.InkMuted;
                }
                else
                {
                    Customer customer = FindCustomer(name);

                    if (customer == null)
                    {
                        lblNote.Text = "Choose who this utang belongs to.";
                        lblNote.ForeColor = Theme.InkMuted;
                    }
                    else
                    {
                        decimal projected = customer.Outstanding + total;
                        decimal available = customer.CreditLimit - customer.Outstanding;

                        lblNote.Text =
                            "Owes " + Money.Format(customer.Outstanding) +
                            "  \u00B7  Limit " + Money.Format(customer.CreditLimit) +
                            "  \u00B7  Available " + Money.Format(available);

                        if (projected > customer.CreditLimit)
                        {
                            lblNote.ForeColor = Theme.Danger;
                        }
                        else if (customer.CreditLimit > 0m &&
                                 projected >= customer.CreditLimit * 0.8m)
                        {
                            lblNote.ForeColor = Theme.Accent;
                        }
                        else
                        {
                            lblNote.ForeColor = available > 0m
                                ? Theme.InkMuted
                                : Theme.Danger;
                        }
                    }
                }
            }

            bool canComplete;

            if (payment == PaymentMethod.Cash)
            {
                canComplete = cart.Count > 0 && received >= total;
            }
            else
            {
                canComplete = cart.Count > 0 && !string.IsNullOrWhiteSpace(customerField.SelectedItem);
            }

            btnComplete.Enabled = canComplete && !busy;
            btnClear.Enabled = cart.Count > 0 && !busy;
        }

        private decimal CartTotal()
        {
            decimal total = 0m;

            for (int i = 0; i < cart.Count; i++)
            {
                total += cart[i].LineTotal;
            }

            return total;
        }

        // --- customers --------------------------------------------------------

        private void LoadCustomers()
        {
            try
            {
                List<Customer> loaded = salesRepository.GetCustomers();

                customers.Clear();
                customers.AddRange(loaded);
            }
            catch (Exception)
            {
                customers.Clear();
            }

            List<string> names = new List<string>();

            for (int i = 0; i < customers.Count; i++)
            {
                names.Add(customers[i].Name);
            }

            customerField.SetItems(names);
        }

        private Customer FindCustomer(string name)
        {
            for (int i = 0; i < customers.Count; i++)
            {
                if (string.Equals(customers[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return customers[i];
                }
            }

            return null;
        }

        private void AddCustomer()
        {
            string name = ConfirmDialogForm.Prompt(
                this,
                "New customer",
                "Who is this utang for?",
                null);

            if (name == null)
            {
                return;
            }

            name = name.Trim();

            if (name.Length == 0)
            {
                return;
            }

            Customer existing = FindCustomer(name);

            if (existing == null)
            {
                existing = new Customer();
                existing.Name = name;
                customers.Add(existing);
                customers.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            }

            List<string> names = new List<string>();

            for (int i = 0; i < customers.Count; i++)
            {
                names.Add(customers[i].Name);
            }

            customerField.SetItems(names);
            customerField.SelectItem(existing.Name);
            UpdateTotals();
        }

        // --- checkout ---------------------------------------------------------

        private void CompleteSale()
        {
            CompleteSale(null);
        }

        /// <summary>
        /// Posts the cart. <paramref name="overrideApprovedBy"/> is set only when
        /// an Admin has approved an over-limit utang sale.
        /// </summary>
        private void CompleteSale(string overrideApprovedBy)
        {
            if (busy || cart.Count == 0)
            {
                return;
            }

            decimal total = CartTotal();
            decimal received = payment == PaymentMethod.Cash ? ParseMoney(cashField.Text) : 0m;

            if (payment == PaymentMethod.Cash && received < total)
            {
                ShowMessage(MessageKind.Error, "Cash received is less than the total.");
                return;
            }

            string customerName = payment == PaymentMethod.Utang ? customerField.SelectedItem : null;

            if (payment == PaymentMethod.Utang && string.IsNullOrWhiteSpace(customerName))
            {
                ShowMessage(MessageKind.Error, "Choose a customer for this utang.");
                return;
            }

            if (payment == PaymentMethod.Utang)
            {
                // Re-read the ledger balance so the check uses what the sale
                // will actually post against, not a stale cart snapshot.
                LoadCustomers();

                Customer customer = FindCustomer(customerName);

                if (customer == null)
                {
                    ShowMessage(
                        MessageKind.Error,
                        "That customer could not be found. Choose another customer.");
                    return;
                }

                if (string.IsNullOrWhiteSpace(overrideApprovedBy))
                {
                    decimal projected = customer.Outstanding + total;

                    if (projected > customer.CreditLimit)
                    {
                        string approved;

                        if (!PromptCreditLimit(customer, total, out approved))
                        {
                            return;
                        }

                        overrideApprovedBy = approved;
                    }
                    else if (customer.CreditLimit > 0m &&
                             projected >= customer.CreditLimit * 0.8m)
                    {
                        decimal percent = Math.Round(
                            (projected / customer.CreditLimit) * 100m, 0);

                        if (!ConfirmDialogForm.Confirm(
                            this,
                            "Credit limit warning",
                            customer.Name + " will be using " + percent.ToString("0") +
                            "% of their " + Money.Format(customer.CreditLimit) +
                            " credit limit. Continue with this utang?",
                            "Continue sale",
                            false))
                        {
                            return;
                        }
                    }
                }
            }

            SaleRequest request = new SaleRequest();
            request.Payment = payment;
            request.CustomerName = customerName;
            request.Cashier = cashier;
            request.AmountReceived = received;
            request.OverrideApprovedBy = overrideApprovedBy;

            for (int i = 0; i < cart.Count; i++)
            {
                request.Lines.Add(cart[i]);
            }

            busy = true;
            btnComplete.IsLoading = true;
            btnComplete.Enabled = false;
            btnClear.Enabled = false;

            CreditLimitExceededException limitExceeded = null;

            try
            {
                SaleResult result = salesRepository.CompleteSale(request);

                btnComplete.IsLoading = false;

                using (ReceiptForm receipt = new ReceiptForm(result))
                {
                    receipt.ShowDialog(this);
                }

                cart.Clear();
                cashField.Clear();
                customerField.SelectItem(null);
                RebuildCart();
                LoadProducts();
                LoadCustomers();

                ShowMessage(
                    MessageKind.Success,
                    "Sale #" + result.SaleID + " recorded. " + Money.Format(result.Total) + " added.");
            }
            catch (CreditLimitExceededException ex)
            {
                // The ledger changed after the POS check (another sale or a
                // payment). Offer the same choices against the fresh numbers.
                limitExceeded = ex;
            }
            catch (Exception ex)
            {
                ShowMessage(MessageKind.Error, ex.Message);
                LoadProducts();
                RebuildCart();
            }
            finally
            {
                busy = false;
                btnComplete.IsLoading = false;
                UpdateTotals();
            }

            if (limitExceeded != null)
            {
                Customer snapshot = new Customer();
                snapshot.Name = limitExceeded.CustomerName;
                snapshot.Outstanding = limitExceeded.Owed;
                snapshot.CreditLimit = limitExceeded.Limit;

                string approved;

                if (PromptCreditLimit(snapshot, limitExceeded.SaleTotal, out approved))
                {
                    CompleteSale(approved);
                }
            }
        }

        /// <summary>
        /// Shows the over-limit dialog. Returns true only when an Admin approved
        /// the sale; choosing to record a payment restarts checkout after the
        /// balance is updated.
        /// </summary>
        private bool PromptCreditLimit(
            Customer customer,
            decimal saleTotal,
            out string overrideApprovedBy)
        {
            overrideApprovedBy = null;

            using (CreditLimitDialogForm dialog = new CreditLimitDialogForm(
                customer, saleTotal, cashier, isAdmin))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return false;
                }

                if (dialog.Choice == CreditLimitChoice.RecordPayment)
                {
                    if (!RecordPaymentFor(customer))
                    {
                        return false;
                    }

                    customerField.SelectItem(customer.Name);
                    CompleteSale();
                    return false;
                }

                if (dialog.Choice == CreditLimitChoice.Override &&
                    !string.IsNullOrWhiteSpace(dialog.ApprovedBy))
                {
                    overrideApprovedBy = dialog.ApprovedBy;
                    return true;
                }
            }

            return false;
        }

        private bool RecordPaymentFor(Customer customer)
        {
            using (PaymentDialogForm dialog = new PaymentDialogForm(customer, cashier))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return false;
                }

                if (dialog.Receipt != null)
                {
                    using (PaymentReceiptForm receipt = new PaymentReceiptForm(dialog.Receipt))
                    {
                        receipt.ShowDialog(this);
                    }
                }
            }

            LoadCustomers();
            return true;
        }

        // --- helpers ----------------------------------------------------------

        private void ShowMessage(MessageKind kind, string text)
        {
            message.SetMessage(kind, text);
            LayoutCart();
        }

        private void ClearMessage()
        {
            if (message.Kind != MessageKind.None)
            {
                message.Clear();
                LayoutCart();
            }
        }

        private static void ClearControls(Control parent)
        {
            while (parent.Controls.Count > 0)
            {
                parent.Controls[0].Dispose();
            }
        }

        private static void AddUnique(List<string> target, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            for (int i = 0; i < target.Count; i++)
            {
                if (string.Equals(target[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            target.Add(value.Trim());
        }

        private static decimal ParseMoney(string text)
        {
            decimal value;

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value))
            {
                return value;
            }

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }

            return 0m;
        }

        private static void AllowDecimal(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar) ||
                e.KeyChar == '.' || e.KeyChar == ',')
            {
                return;
            }

            e.Handled = true;
        }
    }
}
