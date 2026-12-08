using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// The Staff home workspace. It is deliberately built from staff-safe data
    /// only: no cost prices, profit, stock value, supplier details or store-wide
    /// sales totals are loaded into this view.
    /// </summary>
    [DesignerCategory("Code")]
    internal sealed class StaffDashboardView : UserControl
    {
        private const int NarrowWidth = 900;
        private const int CardGap = 16;
        private const int CardPad = 20;
        private const int HeaderHeight = 32;
        private const int QuickHeight = 148;
        private const int HalfHeight = 224;
        private const int RecentHeight = 252;
        private const int PriceHeight = 252;

        private readonly string userName;
        private readonly DashboardRepository repository = new DashboardRepository();

        private TableLayoutPanel layout;
        private MessageStrip message;
        private CardSurface quickCard;
        private CardSurface salesCard;
        private CardSurface lowStockCard;
        private CardSurface recentCard;
        private CardSurface customersCard;
        private CardSurface priceCard;
        private Label lblSalesValue;
        private Label lblSalesNote;
        private Label lblCash;
        private Label lblUtang;
        private TableLayoutPanel lowStockBody;
        private TableLayoutPanel recentBody;
        private TableLayoutPanel customerListBody;
        private TableLayoutPanel priceListBody;
        private SearchBox customerSearch;
        private SearchBox priceSearch;
        private StaffDashboardSnapshot snapshot;
        private bool narrowLayout;
        private bool layoutReady;

        public event EventHandler NewSaleRequested;
        public event EventHandler RecordPaymentRequested;
        public event EventHandler ViewProductsRequested;
        public event EventHandler ViewCreditRequested;

        public StaffDashboardView(string userName)
        {
            this.userName = string.IsNullOrWhiteSpace(userName)
                ? string.Empty
                : userName.Trim();

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;

            snapshot = new StaffDashboardSnapshot();

            BuildUi();
            ApplySnapshot();
        }

        // --- construction -----------------------------------------------------

        private void BuildUi()
        {
            layout = new BufferedTableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.BackColor = Theme.Canvas;
            layout.AutoScroll = true;
            layout.AutoSize = false;
            layout.Padding = new Padding(0);
            layout.Margin = new Padding(0);
            layout.ColumnCount = 2;
            layout.RowCount = 5;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, QuickHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HalfHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, RecentHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, PriceHeight));

            message = new MessageStrip();
            message.Dock = DockStyle.Fill;
            message.Margin = new Padding(0, 0, 0, 12);
            message.Visible = false;
            layout.Controls.Add(message, 0, 0);
            layout.SetColumnSpan(message, 2);

            quickCard = BuildQuickActions();
            salesCard = BuildSalesCard();
            lowStockCard = BuildLowStockCard();
            recentCard = BuildRecentSalesCard();
            customersCard = BuildCustomersCard();
            priceCard = BuildPriceCheckCard();

            layout.Controls.Add(quickCard, 0, 1);
            layout.SetColumnSpan(quickCard, 2);
            layout.Controls.Add(salesCard, 0, 2);
            layout.Controls.Add(lowStockCard, 1, 2);
            layout.Controls.Add(recentCard, 0, 3);
            layout.Controls.Add(customersCard, 1, 3);
            layout.Controls.Add(priceCard, 0, 4);
            layout.SetColumnSpan(priceCard, 2);

            Controls.Add(layout);
            ApplyResponsiveLayout(Width < NarrowWidth);
        }

        private CardSurface BuildQuickActions()
        {
            TableLayoutPanel body;
            CardSurface card = CreateCardShell("Quick actions", null, out body);

            TableLayoutPanel buttons = new TableLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.BackColor = Theme.Surface;
            buttons.ColumnCount = 2;
            buttons.RowCount = 1;
            buttons.Margin = new Padding(0);
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            RoundedButton newSale = new RoundedButton();
            newSale.Variant = ButtonVariant.Primary;
            newSale.Text = "New sale";
            newSale.Icon = AppIcon.Cart;
            newSale.IconSize = 20;
            newSale.Font = Theme.ButtonFont;
            newSale.CornerRadius = Theme.RadiusButton;
            newSale.Dock = DockStyle.Fill;
            newSale.Margin = new Padding(0, 0, 8, 0);
            newSale.Click += (s, e) => Raise(NewSaleRequested);

            RoundedButton payment = new RoundedButton();
            payment.Variant = ButtonVariant.Secondary;
            payment.Text = "Record payment";
            payment.Icon = AppIcon.Wallet;
            payment.IconSize = 20;
            payment.Font = Theme.ButtonFont;
            payment.CornerRadius = Theme.RadiusButton;
            payment.Dock = DockStyle.Fill;
            payment.Margin = new Padding(8, 0, 0, 0);
            payment.Click += (s, e) => Raise(RecordPaymentRequested);

            buttons.Controls.Add(newSale, 0, 0);
            buttons.Controls.Add(payment, 1, 0);
            AddFillRow(body, buttons);

            return card;
        }

        private CardSurface BuildSalesCard()
        {
            TableLayoutPanel body;
            CardSurface card = CreateCardShell("My sales today", null, out body);

            lblSalesValue = MakeLabel(
                Money.Format(0m),
                Theme.GreetingFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft);
            AddRow(body, lblSalesValue, 46);

            lblSalesNote = MakeLabel(
                "No sales yet today. Tap New sale to get started.",
                Theme.SubtitleFont,
                Theme.InkMuted,
                ContentAlignment.TopLeft);
            AddRow(body, lblSalesNote, 44);

            TableLayoutPanel split = new TableLayoutPanel();
            split.Dock = DockStyle.Fill;
            split.BackColor = Theme.Surface;
            split.ColumnCount = 2;
            split.RowCount = 1;
            split.Margin = new Padding(0);
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            lblCash = MakeLabel(
                "Cash  " + Money.Format(0m),
                Theme.CaptionFont,
                Theme.InkMuted,
                ContentAlignment.MiddleLeft);
            lblCash.BackColor = Theme.Sunken;
            lblCash.Padding = new Padding(10, 0, 0, 0);
            lblCash.Margin = new Padding(0, 0, 6, 0);

            lblUtang = MakeLabel(
                "Utang  " + Money.Format(0m),
                Theme.CaptionFont,
                Theme.InkMuted,
                ContentAlignment.MiddleLeft);
            lblUtang.BackColor = Theme.Sunken;
            lblUtang.Padding = new Padding(10, 0, 0, 0);
            lblUtang.Margin = new Padding(6, 0, 0, 0);

            split.Controls.Add(lblCash, 0, 0);
            split.Controls.Add(lblUtang, 1, 0);
            AddRow(body, split, 34);

            return card;
        }

        private CardSurface BuildLowStockCard()
        {
            RoundedButton link = MakeLink("View all");
            link.Click += (s, e) => Raise(ViewProductsRequested);

            TableLayoutPanel body;
            CardSurface card = CreateCardShell("Low stock", link, out body);
            lowStockBody = body;

            return card;
        }

        private CardSurface BuildRecentSalesCard()
        {
            TableLayoutPanel body;
            CardSurface card = CreateCardShell("My recent sales", null, out body);
            recentBody = body;

            return card;
        }

        private CardSurface BuildCustomersCard()
        {
            RoundedButton link = MakeLink("Open credit");
            link.Click += (s, e) => Raise(ViewCreditRequested);

            TableLayoutPanel body;
            CardSurface card = CreateCardShell("Customers with utang", link, out body);

            customerSearch = new SearchBox();
            customerSearch.Placeholder = "Search customers...";
            customerSearch.TextChanged += (s, e) => ApplyCustomerFilter();
            AddRow(body, customerSearch, 40);

            customerListBody = new TableLayoutPanel();
            customerListBody.Dock = DockStyle.Fill;
            customerListBody.BackColor = Theme.Surface;
            customerListBody.ColumnCount = 1;
            customerListBody.RowCount = 0;
            customerListBody.Margin = new Padding(0);
            AddFillRow(body, customerListBody);

            return card;
        }

        private CardSurface BuildPriceCheckCard()
        {
            TableLayoutPanel body;
            CardSurface card = CreateCardShell("Quick price check", null, out body);

            priceSearch = new SearchBox();
            priceSearch.Placeholder = "Type a product name...";
            priceSearch.TextChanged += (s, e) => ApplyPriceFilter();
            AddRow(body, priceSearch, 40);

            priceListBody = new TableLayoutPanel();
            priceListBody.Dock = DockStyle.Fill;
            priceListBody.BackColor = Theme.Surface;
            priceListBody.ColumnCount = 1;
            priceListBody.RowCount = 0;
            priceListBody.Margin = new Padding(0);
            AddFillRow(body, priceListBody);

            return card;
        }

        private static CardSurface CreateCardShell(
            string title,
            RoundedButton link,
            out TableLayoutPanel body)
        {
            CardSurface card = new CardSurface();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0);
            card.SizeChanged += (s, e) => ClipCard(card);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Surface;
            root.Padding = new Padding(CardPad);
            root.ColumnCount = 1;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Theme.Surface;
            header.ColumnCount = 2;
            header.RowCount = 1;
            header.Margin = new Padding(0);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(
                SizeType.Absolute, link == null ? 0f : 118f));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label lblTitle = MakeLabel(
                title,
                Theme.CardTitleFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft);
            header.Controls.Add(lblTitle, 0, 0);

            if (link != null)
            {
                link.Dock = DockStyle.Fill;
                link.Margin = new Padding(0);
                header.Controls.Add(link, 1, 0);
            }

            root.Controls.Add(header, 0, 0);

            body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Surface;
            body.ColumnCount = 1;
            body.RowCount = 0;
            body.Margin = new Padding(0);
            root.Controls.Add(body, 0, 1);

            card.Controls.Add(root);

            return card;
        }

        private static void ClipCard(CardSurface card)
        {
            if (card == null || card.Width <= 2 || card.Height <= 2)
            {
                return;
            }

            RectangleF bounds = new RectangleF(
                0.5f,
                0.5f,
                card.Width - 1.5f,
                card.Height - 1.5f);

            using (GraphicsPath path = Theme.RoundedPath(bounds, Theme.RadiusCard))
            {
                Region previous = card.Region;
                card.Region = new Region(path);

                if (previous != null)
                {
                    previous.Dispose();
                }
            }
        }

        private static RoundedButton MakeLink(string text)
        {
            RoundedButton link = new RoundedButton();
            link.Variant = ButtonVariant.Ghost;
            link.Text = text;
            link.Font = Theme.LinkFont;
            link.CornerRadius = Theme.RadiusButton;
            link.Dock = DockStyle.Fill;
            link.Margin = new Padding(0);

            return link;
        }

        private static Label MakeLabel(
            string text,
            Font font,
            Color color,
            ContentAlignment align,
            bool ellipsis = false)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.AutoEllipsis = ellipsis;
            label.BackColor = Theme.Surface;
            label.Font = font;
            label.ForeColor = color;
            label.TextAlign = align;
            label.UseMnemonic = false;
            label.Text = text ?? string.Empty;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0);

            return label;
        }

        private static void AddRow(TableLayoutPanel body, Control control, int height)
        {
            int index = body.RowCount;
            body.RowCount = index + 1;
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0);
            body.Controls.Add(control, 0, index);
        }

        private static void AddFillRow(TableLayoutPanel body, Control control)
        {
            int index = body.RowCount;
            body.RowCount = index + 1;
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0);
            body.Controls.Add(control, 0, index);
        }

        private static void ClearBody(TableLayoutPanel body)
        {
            if (body == null)
            {
                return;
            }

            body.SuspendLayout();

            for (int i = body.Controls.Count - 1; i >= 0; i--)
            {
                body.Controls[i].Dispose();
            }

            body.Controls.Clear();
            body.RowStyles.Clear();
            body.RowCount = 0;
            body.ResumeLayout();
        }

        private static void AddEmptyRow(TableLayoutPanel body, string text, int height)
        {
            Label label = MakeLabel(
                text,
                Theme.SubtitleFont,
                Theme.InkMuted,
                ContentAlignment.TopLeft);
            label.AutoEllipsis = false;

            AddRow(body, label, height);
        }

        private static TableLayoutPanel CreateRowPanel(int columns)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.BackColor = Theme.Surface;
            row.ColumnCount = columns;
            row.RowCount = 1;
            row.Margin = new Padding(0);
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            return row;
        }

        private static void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }

        // --- responsive layout ------------------------------------------------

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (layout == null)
            {
                return;
            }

            bool narrow = Width < NarrowWidth;

            if (layoutReady && narrow == narrowLayout)
            {
                SetMessageRowHeight();
                return;
            }

            ApplyResponsiveLayout(narrow);
        }

        private void ApplyResponsiveLayout(bool narrow)
        {
            if (layout == null)
            {
                return;
            }

            narrowLayout = narrow;
            layout.SuspendLayout();

            if (narrow)
            {
                // Grow the rows first so every card has a valid cell while it
                // is moved into the single column.
                layout.RowCount = 7;
                layout.RowStyles.Clear();
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, QuickHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HalfHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HalfHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, RecentHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, RecentHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, PriceHeight));

                Place(quickCard, 0, 1, 1);
                Place(salesCard, 0, 2, 1);
                Place(lowStockCard, 0, 3, 1);
                Place(recentCard, 0, 4, 1);
                Place(customersCard, 0, 5, 1);
                Place(priceCard, 0, 6, 1);
                Place(message, 0, 0, 1);

                layout.ColumnCount = 1;
                layout.ColumnStyles.Clear();
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            }
            else
            {
                layout.ColumnCount = 2;
                layout.ColumnStyles.Clear();
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

                // Rows still number seven when coming from the narrow layout,
                // so every target cell exists while the cards are moved.
                Place(quickCard, 0, 1, 2);
                Place(salesCard, 0, 2, 1);
                Place(lowStockCard, 1, 2, 1);
                Place(recentCard, 0, 3, 1);
                Place(customersCard, 1, 3, 1);
                Place(priceCard, 0, 4, 2);
                Place(message, 0, 0, 2);

                layout.RowCount = 5;
                layout.RowStyles.Clear();
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, QuickHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HalfHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, RecentHeight));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, PriceHeight));
            }

            ApplyCardMargins(narrow);
            SetMessageRowHeight();

            layout.ResumeLayout(true);
            layoutReady = true;
        }

        private void Place(Control control, int column, int row, int span)
        {
            if (control == null)
            {
                return;
            }

            layout.SetCellPosition(
                control,
                new TableLayoutPanelCellPosition(column, row));
            layout.SetColumnSpan(control, span);
        }

        private void ApplyCardMargins(bool narrow)
        {
            int half = CardGap / 2;

            if (narrow)
            {
                SetMargin(quickCard, 0, 0, 0, CardGap);
                SetMargin(salesCard, 0, 0, 0, CardGap);
                SetMargin(lowStockCard, 0, 0, 0, CardGap);
                SetMargin(recentCard, 0, 0, 0, CardGap);
                SetMargin(customersCard, 0, 0, 0, CardGap);
                SetMargin(priceCard, 0, 0, 0, 0);
            }
            else
            {
                SetMargin(quickCard, 0, 0, 0, CardGap);
                SetMargin(salesCard, 0, 0, half, CardGap);
                SetMargin(lowStockCard, half, 0, 0, CardGap);
                SetMargin(recentCard, 0, 0, half, CardGap);
                SetMargin(customersCard, half, 0, 0, CardGap);
                SetMargin(priceCard, 0, 0, 0, 0);
            }
        }

        private static void SetMargin(
            Control control,
            int left,
            int top,
            int right,
            int bottom)
        {
            if (control != null)
            {
                control.Margin = new Padding(left, top, right, bottom);
            }
        }

        private void SetMessageRowHeight()
        {
            if (layout == null || layout.RowStyles.Count == 0)
            {
                return;
            }

            layout.RowStyles[0].Height = message != null && message.Visible
                ? Math.Max(56f, message.Height + message.Margin.Bottom)
                : 0f;
        }

        // --- data -------------------------------------------------------------

        /// <summary>Reloads the workspace from the database. Called every time Dashboard opens.</summary>
        public void RefreshData()
        {
            StaffDashboardSnapshot loaded;

            try
            {
                loaded = repository.LoadStaff(userName);
            }
            catch (Exception ex)
            {
                loaded = new StaffDashboardSnapshot();
                loaded.Error = ex.Message;
            }

            snapshot = loaded;
            ApplySnapshot();
        }

        private void ApplySnapshot()
        {
            if (snapshot == null)
            {
                snapshot = new StaffDashboardSnapshot();
            }

            lblSalesValue.Text = Money.Format(snapshot.TodayTotal);

            if (snapshot.TodayCount == 0)
            {
                lblSalesNote.Text =
                    "No sales yet today. Tap New sale to get started.";
            }
            else if (snapshot.TodayCount == 1)
            {
                lblSalesNote.Text = "1 transaction today";
            }
            else
            {
                lblSalesNote.Text = snapshot.TodayCount + " transactions today";
            }

            lblCash.Text = "Cash  " + Money.Format(snapshot.TodayCash);
            lblUtang.Text = "Utang  " + Money.Format(snapshot.TodayUtang);

            ApplyLowStock();
            ApplyRecentSales();
            ApplyCustomerFilter();
            ApplyPriceFilter();

            if (string.IsNullOrEmpty(snapshot.Error))
            {
                message.Clear();
                message.Visible = false;
            }
            else
            {
                message.SetMessage(
                    MessageKind.Error,
                    "Some dashboard numbers could not be loaded. " + snapshot.Error);
                message.Visible = true;
            }

            SetMessageRowHeight();
            layout.PerformLayout();
        }

        private void ApplyLowStock()
        {
            ClearBody(lowStockBody);

            if (snapshot.LowStock.Count == 0)
            {
                AddEmptyRow(lowStockBody, "Everything is well stocked.", 44);
                return;
            }

            for (int i = 0; i < snapshot.LowStock.Count; i++)
            {
                AddRow(lowStockBody, CreateLowStockRow(snapshot.LowStock[i]), 24);
            }
        }

        private static Control CreateLowStockRow(StaffLowStockItem item)
        {
            TableLayoutPanel row = CreateRowPanel(3);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96f));

            Label name = MakeLabel(
                item.ProductName,
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft,
                true);

            string unit = string.IsNullOrWhiteSpace(item.Unit)
                ? string.Empty
                : " " + item.Unit;

            Label stock = MakeLabel(
                item.CurrentStock + unit,
                Theme.CaptionFont,
                Theme.InkMuted,
                ContentAlignment.MiddleRight);

            bool outOfStock = item.CurrentStock <= 0;
            Label status = MakeLabel(
                outOfStock ? "Out of stock" : "Low",
                Theme.FieldLabelFont,
                outOfStock ? Theme.Danger : Theme.Primary,
                ContentAlignment.MiddleRight);

            row.Controls.Add(name, 0, 0);
            row.Controls.Add(stock, 1, 0);
            row.Controls.Add(status, 2, 0);

            return row;
        }

        private void ApplyRecentSales()
        {
            ClearBody(recentBody);

            if (snapshot.Recent.Count == 0)
            {
                AddEmptyRow(
                    recentBody,
                    "No sales yet today. Tap New sale to get started.",
                    44);
                return;
            }

            for (int i = 0; i < snapshot.Recent.Count; i++)
            {
                AddRow(recentBody, CreateRecentSaleRow(snapshot.Recent[i]), 28);
            }
        }

        private static Control CreateRecentSaleRow(StaffSaleRow sale)
        {
            TableLayoutPanel row = CreateRowPanel(3);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118f));

            Label when = MakeLabel(
                sale.When.ToString("h:mm tt"),
                Theme.CaptionFont,
                Theme.InkMuted,
                ContentAlignment.MiddleLeft);

            string items = sale.ItemCount == 1
                ? "1 item"
                : sale.ItemCount + " items";

            Label count = MakeLabel(
                items,
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft);

            Label total = MakeLabel(
                Money.Format(sale.Amount),
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleRight);

            row.Controls.Add(when, 0, 0);
            row.Controls.Add(count, 1, 0);
            row.Controls.Add(total, 2, 0);

            return row;
        }

        private void ApplyCustomerFilter()
        {
            ClearBody(customerListBody);

            if (snapshot.Customers.Count == 0)
            {
                AddEmptyRow(
                    customerListBody,
                    "No customers with utang right now.",
                    44);
                return;
            }

            string term = customerSearch == null
                ? string.Empty
                : customerSearch.Text.Trim();

            List<StaffCustomerBalance> matches = new List<StaffCustomerBalance>();

            for (int i = 0; i < snapshot.Customers.Count; i++)
            {
                if (MatchesName(snapshot.Customers[i].Name, term))
                {
                    matches.Add(snapshot.Customers[i]);
                }
            }

            if (matches.Count == 0)
            {
                AddEmptyRow(
                    customerListBody,
                    "No customers match \"" + term + "\".",
                    44);
                return;
            }

            int shown = Math.Min(5, matches.Count);

            for (int i = 0; i < shown; i++)
            {
                AddRow(
                    customerListBody,
                    CreateCustomerRow(matches[i]),
                    24);
            }
        }

        private static Control CreateCustomerRow(StaffCustomerBalance customer)
        {
            TableLayoutPanel row = CreateRowPanel(2);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));

            Label name = MakeLabel(
                customer.Name,
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft,
                true);

            Label balance = MakeLabel(
                Money.Format(customer.Balance),
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleRight);

            row.Controls.Add(name, 0, 0);
            row.Controls.Add(balance, 1, 0);

            return row;
        }

        private void ApplyPriceFilter()
        {
            ClearBody(priceListBody);

            string term = priceSearch == null
                ? string.Empty
                : priceSearch.Text.Trim();

            if (term.Length == 0)
            {
                AddEmptyRow(
                    priceListBody,
                    "Type a product name to check its price.",
                    44);
                return;
            }

            int shown = 0;

            for (int i = 0; i < snapshot.Products.Count && shown < 5; i++)
            {
                StaffProductLookup product = snapshot.Products[i];

                if (!MatchesName(product.ProductName, term))
                {
                    continue;
                }

                AddRow(priceListBody, CreatePriceRow(product), 24);
                shown++;
            }

            if (shown == 0)
            {
                AddEmptyRow(
                    priceListBody,
                    "No products match \"" + term + "\".",
                    44);
            }
        }

        private static Control CreatePriceRow(StaffProductLookup product)
        {
            TableLayoutPanel row = CreateRowPanel(3);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72f));

            Label name = MakeLabel(
                product.ProductName,
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleLeft,
                true);

            Label price = MakeLabel(
                Money.Format(product.SellingPrice),
                Theme.SubtitleFont,
                Theme.Ink,
                ContentAlignment.MiddleRight);

            string unit = string.IsNullOrWhiteSpace(product.Unit)
                ? string.Empty
                : " " + product.Unit;

            Label stock = MakeLabel(
                product.CurrentStock + unit,
                Theme.CaptionFont,
                Theme.InkMuted,
                ContentAlignment.MiddleRight);

            row.Controls.Add(name, 0, 0);
            row.Controls.Add(price, 1, 0);
            row.Controls.Add(stock, 2, 0);

            return row;
        }

        private static bool MatchesName(string name, string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return true;
            }

            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string[] tokens = term.Split(
                new[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < tokens.Length; i++)
            {
                if (name.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Table layout with double buffering so resizing does not flicker.</summary>
        private sealed class BufferedTableLayoutPanel : TableLayoutPanel
        {
            public BufferedTableLayoutPanel()
            {
                DoubleBuffered = true;
            }
        }
    }
}
