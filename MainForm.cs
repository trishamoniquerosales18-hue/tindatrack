using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    // The shell is built in code (see MainForm.BuildShell) so it can lay itself
    // out for any window size. DesignerCategory("Code") keeps the WinForms
    // designer from re-serialising an empty InitializeComponent over it.
    [DesignerCategory("Code")]
    public partial class MainForm : Form
    {
        private const int SidebarWidth = 224;
        private const int HeaderHeight = 76;
        private const int PagePad = 24;
        private const int CardGap = 20;
        private const int NavTop = 140;
        private const int NavStep = 50;
        private const int NavHeight = 44;

        private readonly string signedInAs;
        private readonly string role;

        // --- shell ------------------------------------------------------------
        private Panel panelSidebar;
        private Panel panelSidebarRule;
        private Panel panelSidebarFooter;
        private LogoControl picBrand;
        private Label lblBrand;
        private Label lblBrandSub;
        private RoundedButton btnDashboard;
        private RoundedButton btnProducts;
        private RoundedButton btnPos;
        private RoundedButton btnInventory;
        private RoundedButton btnSuppliers;
        private RoundedButton btnCredit;
        private RoundedButton btnReports;
        private RoundedButton btnSettings;
        private RoundedButton btnLogout;

        private Panel panelWorkspace;
        private Panel panelHeader;
        private Panel panelHeaderRule;
        private Label lblPageTitle;
        private Label lblHeaderNote;
        private Label lblHeaderUser;

        // --- dashboard --------------------------------------------------------
        private Panel panelContent;
        private Panel dashboardView;
        private Label lblGreeting;
        private Label lblGreetingSub;
        private RoundedButton btnRefresh;
        private MessageStrip dashboardMessage;
        private StatCard cardSales;
        private StatCard cardLowStock;
        private StatCard cardUtang;
        private SalesChartCard cardChart;
        private RecentSalesCard cardRecent;
        private LowStockCard cardRestock;
        private StaffDashboardView staffDashboardView;

        // --- placeholder pages ------------------------------------------------
        private Panel comingSoonView;
        private Label lblComingSoonTitle;
        private Label lblComingSoonSub;

        private Form activeForm;

        /// <summary>Raised when the user chooses Logout so the login form can return.</summary>
        public event EventHandler SignOut;

        /// <summary>True once Logout has run, so the login form stays open.</summary>
        public bool SignedOut { get; private set; }

        public MainForm() : this(null)
        {
        }

        public MainForm(string userName) : this(userName, UserRoles.Admin)
        {
        }

        public MainForm(string userName, string userRole)
        {
            signedInAs = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
            role = UserRoles.Normalize(userRole);

            InitializeComponent();

            BuildShell();
            BuildContent();
            ApplyRoleVisibility();

            ShowDashboard();
        }

        private bool IsAdmin
        {
            get { return UserRoles.IsAdmin(role); }
        }

        // --- construction -----------------------------------------------------

        private void BuildShell()
        {
            SuspendLayout();

            panelSidebar = new Panel();
            panelSidebar.Dock = DockStyle.Left;
            panelSidebar.Width = SidebarWidth;
            panelSidebar.BackColor = Theme.Surface;
            panelSidebar.Name = "panelSidebar";

            picBrand = new LogoControl();
            picBrand.SetBounds(20, 24, 40, 40);
            picBrand.Name = "picBrand";

            lblBrand = new Label();
            lblBrand.SetBounds(20, 70, SidebarWidth - 40, 32);
            lblBrand.Font = Theme.BrandFont;
            lblBrand.ForeColor = Theme.Ink;
            lblBrand.BackColor = Color.Transparent;
            lblBrand.TextAlign = ContentAlignment.MiddleLeft;
            lblBrand.Text = "TindaTrack";

            lblBrandSub = new Label();
            lblBrandSub.SetBounds(22, 102, SidebarWidth - 44, 18);
            lblBrandSub.Font = Theme.CaptionFont;
            lblBrandSub.ForeColor = Theme.InkFaint;
            lblBrandSub.BackColor = Color.Transparent;
            lblBrandSub.TextAlign = ContentAlignment.MiddleLeft;
            lblBrandSub.Text = "STORE MANAGEMENT";

            btnDashboard = CreateNavButton("Dashboard", AppIcon.Grid, 0);
            btnProducts = CreateNavButton("Products", AppIcon.Box, 1);
            btnPos = CreateNavButton("POS / Sales", AppIcon.Cart, 2);
            btnInventory = CreateNavButton("Inventory", AppIcon.Layers, 3);
            btnSuppliers = CreateNavButton("Suppliers", AppIcon.Truck, 4);
            btnCredit = CreateNavButton("Customer Credit", AppIcon.Wallet, 5);
            btnReports = CreateNavButton("Reports", AppIcon.Chart, 6);
            btnSettings = CreateNavButton("Settings", AppIcon.Gear, 7);

            btnDashboard.Click += btnDashboard_Click;
            btnProducts.Click += btnProducts_Click;
            btnPos.Click += btnPos_Click;
            btnInventory.Click += btnInventory_Click;
            btnSuppliers.Click += btnSuppliers_Click;
            btnCredit.Click += btnCredit_Click;
            btnReports.Click += btnReports_Click;
            btnSettings.Click += btnSettings_Click;

            panelSidebarFooter = new Panel();
            panelSidebarFooter.Dock = DockStyle.Bottom;
            panelSidebarFooter.Height = 72;
            panelSidebarFooter.BackColor = Theme.Surface;
            panelSidebarFooter.Paint += SidebarFooterPaint;

            btnLogout = new RoundedButton();
            btnLogout.Variant = ButtonVariant.Ghost;
            btnLogout.Icon = AppIcon.Logout;
            btnLogout.IconSize = 18;
            btnLogout.Text = "Logout";
            btnLogout.TextAlign = ContentAlignment.MiddleLeft;
            btnLogout.Padding = new Padding(14, 0, 0, 0);
            btnLogout.SetBounds(12, 14, SidebarWidth - 26, NavHeight);
            btnLogout.Click += btnLogout_Click;

            panelSidebarFooter.Controls.Add(btnLogout);

            panelSidebar.Controls.Add(picBrand);
            panelSidebar.Controls.Add(lblBrand);
            panelSidebar.Controls.Add(lblBrandSub);
            panelSidebar.Controls.Add(btnDashboard);
            panelSidebar.Controls.Add(btnProducts);
            panelSidebar.Controls.Add(btnPos);
            panelSidebar.Controls.Add(btnInventory);
            panelSidebar.Controls.Add(btnSuppliers);
            panelSidebar.Controls.Add(btnCredit);
            panelSidebar.Controls.Add(btnReports);
            panelSidebar.Controls.Add(btnSettings);
            panelSidebar.Controls.Add(panelSidebarFooter);

            // Added last so it docks before the footer and runs the full height.
            panelSidebarRule = new Panel();
            panelSidebarRule.Dock = DockStyle.Right;
            panelSidebarRule.Width = 1;
            panelSidebarRule.BackColor = Theme.Border;
            panelSidebar.Controls.Add(panelSidebarRule);

            panelWorkspace = new Panel();
            panelWorkspace.Dock = DockStyle.Fill;
            panelWorkspace.BackColor = Theme.Canvas;
            panelWorkspace.Name = "panelWorkspace";

            panelContent = new Panel();
            panelContent.Dock = DockStyle.Fill;
            panelContent.BackColor = Theme.Canvas;
            panelContent.Name = "panelContent";

            panelHeader = new Panel();
            panelHeader.Dock = DockStyle.Top;
            panelHeader.Height = HeaderHeight;
            panelHeader.BackColor = Theme.Surface;
            panelHeader.Name = "panelHeader";

            lblPageTitle = new Label();
            lblPageTitle.SetBounds(24, 14, 520, 28);
            lblPageTitle.Font = Theme.DisplayFont;
            lblPageTitle.ForeColor = Theme.Ink;
            lblPageTitle.BackColor = Color.Transparent;
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblPageTitle.Text = "Dashboard";

            lblHeaderNote = new Label();
            lblHeaderNote.SetBounds(26, 44, 560, 20);
            lblHeaderNote.Font = Theme.SubtitleFont;
            lblHeaderNote.ForeColor = Theme.InkMuted;
            lblHeaderNote.BackColor = Color.Transparent;
            lblHeaderNote.TextAlign = ContentAlignment.TopLeft;

            lblHeaderUser = new Label();
            lblHeaderUser.Dock = DockStyle.Right;
            lblHeaderUser.Width = 300;
            lblHeaderUser.TextAlign = ContentAlignment.MiddleRight;
            lblHeaderUser.Padding = new Padding(0, 0, 24, 0);
            lblHeaderUser.Font = Theme.CaptionFont;
            lblHeaderUser.ForeColor = Theme.InkFaint;
            lblHeaderUser.BackColor = Color.Transparent;
            lblHeaderUser.Text = signedInAs == null
                ? "Sari-sari store management"
                : "Signed in as " + signedInAs + "  \u00B7  " + role;

            panelHeaderRule = new Panel();
            panelHeaderRule.Dock = DockStyle.Bottom;
            panelHeaderRule.Height = 1;
            panelHeaderRule.BackColor = Theme.Border;

            panelHeader.Controls.Add(lblPageTitle);
            panelHeader.Controls.Add(lblHeaderNote);
            panelHeader.Controls.Add(lblHeaderUser);
            panelHeader.Controls.Add(panelHeaderRule);

            // Header is added after the content so it docks to the top first.
            panelWorkspace.Controls.Add(panelContent);
            panelWorkspace.Controls.Add(panelHeader);

            Controls.Add(panelWorkspace);
            Controls.Add(panelSidebar);

            ResumeLayout(false);
        }

        private RoundedButton CreateNavButton(string text, AppIcon icon, int index)
        {
            RoundedButton button = new RoundedButton();
            button.Variant = ButtonVariant.Nav;
            button.Icon = icon;
            button.IconSize = 18;
            button.Text = text;
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(14, 0, 0, 0);
            button.SetBounds(12, NavTop + (index * NavStep), SidebarWidth - 26, NavHeight);

            return button;
        }

        /// <summary>
        /// Staff only need Dashboard, Products (read-only), POS / Sales and
        /// Customer Credit. Everything else is hidden in the sidebar and guarded
        /// again in the click handlers.
        /// </summary>
        private void ApplyRoleVisibility()
        {
            bool admin = IsAdmin;

            btnInventory.Visible = admin;
            btnSuppliers.Visible = admin;
            btnReports.Visible = admin;
            btnSettings.Visible = admin;

            RoundedButton[] nav =
            {
                btnDashboard, btnProducts, btnPos, btnInventory,
                btnSuppliers, btnCredit, btnReports, btnSettings
            };

            int slot = 0;
            for (int i = 0; i < nav.Length; i++)
            {
                if (!nav[i].Visible)
                {
                    continue;
                }

                nav[i].SetBounds(12, NavTop + (slot * NavStep), SidebarWidth - 26, NavHeight);
                slot++;
            }

            cardSales.Visible = admin;
            cardLowStock.Visible = admin;
            cardUtang.Visible = admin;
            cardChart.Visible = admin;
            cardRecent.Visible = admin;
            cardRestock.Visible = admin;
            btnRefresh.Visible = admin;
            staffDashboardView.Visible = !admin;

            if (!admin)
            {
                dashboardMessage.Visible = false;
            }
        }

        private void BuildContent()
        {
            dashboardView = new Panel();
            dashboardView.Dock = DockStyle.Fill;
            dashboardView.BackColor = Theme.Canvas;
            dashboardView.Name = "dashboardView";
            dashboardView.Resize += DashboardResize;

            lblGreeting = new Label();
            lblGreeting.Font = Theme.GreetingFont;
            lblGreeting.ForeColor = Theme.Ink;
            lblGreeting.BackColor = Color.Transparent;
            lblGreeting.TextAlign = ContentAlignment.MiddleLeft;

            lblGreetingSub = new Label();
            lblGreetingSub.Font = Theme.SubtitleFont;
            lblGreetingSub.ForeColor = Theme.InkMuted;
            lblGreetingSub.BackColor = Color.Transparent;
            lblGreetingSub.TextAlign = ContentAlignment.TopLeft;

            btnRefresh = new RoundedButton();
            btnRefresh.Variant = ButtonVariant.Secondary;
            btnRefresh.Text = "Refresh";
            btnRefresh.Icon = AppIcon.Refresh;
            btnRefresh.IconSize = 16;
            btnRefresh.Click += btnRefresh_Click;

            dashboardMessage = new MessageStrip();

            cardSales = new StatCard();
            cardSales.Title = "Today's sales";
            cardSales.Icon = AppIcon.Cart;
            cardSales.Accent = Theme.Primary;
            cardSales.Tint = Theme.PrimaryTint;
            cardSales.Value = Money.Format(0m);
            cardSales.Note = "No sales recorded yet";

            cardLowStock = new StatCard();
            cardLowStock.Title = "Low stock";
            cardLowStock.Icon = AppIcon.Box;
            cardLowStock.Accent = Theme.Success;
            cardLowStock.Tint = Theme.SuccessTint;
            cardLowStock.Value = "0";
            cardLowStock.Note = "Everything is well stocked";

            cardUtang = new StatCard();
            cardUtang.Title = "Total utang";
            cardUtang.Icon = AppIcon.Wallet;
            cardUtang.Accent = Color.FromArgb(180, 83, 9);
            cardUtang.Tint = Theme.AccentTint;
            cardUtang.Value = Money.Format(0m);
            cardUtang.Note = "No open credit";

            cardChart = new SalesChartCard();
            cardRecent = new RecentSalesCard();

            cardRestock = new LowStockCard();
            cardRestock.ReorderRequested += CardRestock_ReorderRequested;

            staffDashboardView = new StaffDashboardView(signedInAs);
            staffDashboardView.Visible = false;
            staffDashboardView.NewSaleRequested += StaffDashboard_NewSaleRequested;
            staffDashboardView.RecordPaymentRequested += StaffDashboard_RecordPaymentRequested;
            staffDashboardView.ViewProductsRequested += StaffDashboard_ViewProductsRequested;
            staffDashboardView.ViewCreditRequested += StaffDashboard_ViewCreditRequested;

            dashboardView.Controls.Add(lblGreeting);
            dashboardView.Controls.Add(lblGreetingSub);
            dashboardView.Controls.Add(btnRefresh);
            dashboardView.Controls.Add(dashboardMessage);
            dashboardView.Controls.Add(cardSales);
            dashboardView.Controls.Add(cardLowStock);
            dashboardView.Controls.Add(cardUtang);
            dashboardView.Controls.Add(cardChart);
            dashboardView.Controls.Add(cardRecent);
            dashboardView.Controls.Add(cardRestock);
            dashboardView.Controls.Add(staffDashboardView);

            panelContent.Controls.Add(dashboardView);

            comingSoonView = new Panel();
            comingSoonView.Dock = DockStyle.Fill;
            comingSoonView.BackColor = Theme.Canvas;
            comingSoonView.Name = "comingSoonView";
            comingSoonView.Visible = false;
            comingSoonView.Resize += (s, args) => LayoutComingSoon();

            lblComingSoonTitle = new Label();
            lblComingSoonTitle.AutoSize = false;
            lblComingSoonTitle.BackColor = Color.Transparent;
            lblComingSoonTitle.Font = Theme.GreetingFont;
            lblComingSoonTitle.ForeColor = Theme.Ink;
            lblComingSoonTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblComingSoonTitle.UseMnemonic = false;

            lblComingSoonSub = new Label();
            lblComingSoonSub.AutoSize = false;
            lblComingSoonSub.BackColor = Color.Transparent;
            lblComingSoonSub.Font = Theme.SubtitleFont;
            lblComingSoonSub.ForeColor = Theme.InkMuted;
            lblComingSoonSub.TextAlign = ContentAlignment.MiddleCenter;
            lblComingSoonSub.UseMnemonic = false;
            lblComingSoonSub.Text = "This part of TindaTrack is still on the way.";

            comingSoonView.Controls.Add(lblComingSoonTitle);
            comingSoonView.Controls.Add(lblComingSoonSub);

            panelContent.Controls.Add(comingSoonView);
        }

        // --- layout -----------------------------------------------------------

        private void DashboardResize(object sender, EventArgs e)
        {
            LayoutDashboard();
        }

        private void LayoutDashboard()
        {
            if (dashboardView == null)
            {
                return;
            }

            int width = dashboardView.ClientSize.Width;
            int height = dashboardView.ClientSize.Height;

            if (width < 240 || height < 240)
            {
                return;
            }

            int inner = width - (PagePad * 2);

            lblGreeting.SetBounds(PagePad, 18, inner - 140, 34);
            lblGreetingSub.SetBounds(PagePad + 2, 56, inner - 140, 20);

            btnRefresh.SetBounds(width - PagePad - 112, 22, 112, 38);

            if (!IsAdmin)
            {
                int staffTop = 96;
                int staffHeight = Math.Max(180, height - staffTop - PagePad);

                staffDashboardView.SetBounds(PagePad, staffTop, inner, staffHeight);

                return;
            }

            dashboardMessage.SetBounds(PagePad, 88, inner, 44);

            int cardsTop = 104;

            if (dashboardMessage.Visible)
            {
                cardsTop += dashboardMessage.Height + 12;
            }

            int cardWidth = (inner - (CardGap * 2)) / 3;

            cardSales.SetBounds(PagePad, cardsTop, cardWidth, StatCard.ControlHeight);
            cardLowStock.SetBounds(PagePad + cardWidth + CardGap, cardsTop, cardWidth, StatCard.ControlHeight);
            cardUtang.SetBounds(PagePad + ((cardWidth + CardGap) * 2), cardsTop, cardWidth, StatCard.ControlHeight);

            int rowTop = cardsTop + StatCard.ControlHeight + CardGap;
            int rowHeight = Math.Max(220, height - rowTop - PagePad);

            int columnsWidth = inner - (CardGap * 2);
            int chartWidth = (int)Math.Round(columnsWidth * 0.46);
            int recentWidth = (int)Math.Round(columnsWidth * 0.27);
            int restockWidth = Math.Max(180, columnsWidth - chartWidth - recentWidth);

            cardChart.SetBounds(PagePad, rowTop, chartWidth, rowHeight);
            cardRecent.SetBounds(PagePad + chartWidth + CardGap, rowTop, recentWidth, rowHeight);
            cardRestock.SetBounds(
                PagePad + chartWidth + recentWidth + (CardGap * 2),
                rowTop,
                restockWidth,
                rowHeight);
        }

        private void SidebarFooterPaint(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Theme.Border, 1f))
            {
                e.Graphics.DrawLine(pen, 12f, 0.5f, panelSidebarFooter.Width - 12f, 0.5f);
            }
        }

        // --- navigation -------------------------------------------------------

        private void ShowDashboard()
        {
            if (activeForm != null)
            {
                Form closing = activeForm;
                activeForm = null;
                closing.Close();
            }

            dashboardView.Visible = true;
            dashboardView.BringToFront();

            if (comingSoonView != null)
            {
                comingSoonView.Visible = false;
            }

            lblPageTitle.Text = "Dashboard";
            lblHeaderNote.Text = IsAdmin
                ? DateTime.Now.ToString("dddd, d MMMM yyyy")
                : "Staff workspace  \u00B7  " + DateTime.Now.ToString("dddd, d MMMM yyyy");

            SetActiveNav(btnDashboard);
            LayoutDashboard();

            if (!IsAdmin && IsHandleCreated)
            {
                staffDashboardView.RefreshData();
            }
        }

        private void OpenChildForm(Form childForm)
        {
            if (activeForm != null)
            {
                activeForm.Close();
            }

            panelContent.SuspendLayout();

            dashboardView.Visible = false;

            if (comingSoonView != null)
            {
                comingSoonView.Visible = false;
            }

            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            childForm.Dock = DockStyle.Fill;

            panelContent.Controls.Add(childForm);

            activeForm = childForm;
            childForm.Show();
            childForm.BringToFront();

            panelContent.ResumeLayout();
        }

        private void WirePlaceholder(RoundedButton button, string title)
        {
            button.Click += (s, e) =>
            {
                SetActiveNav(button);
                ShowComingSoon(title);
            };
        }

        private void ShowComingSoon(string title)
        {
            if (activeForm != null)
            {
                Form closing = activeForm;
                activeForm = null;
                closing.Close();
            }

            dashboardView.Visible = false;
            comingSoonView.Visible = true;
            comingSoonView.BringToFront();

            lblPageTitle.Text = title;
            lblHeaderNote.Text = "Coming soon";
            lblComingSoonTitle.Text = title;

            LayoutComingSoon();
        }

        private void LayoutComingSoon()
        {
            if (comingSoonView == null || lblComingSoonTitle == null)
            {
                return;
            }

            int width = comingSoonView.ClientSize.Width;
            int height = comingSoonView.ClientSize.Height;

            if (width <= 0 || height <= 0)
            {
                return;
            }

            lblComingSoonTitle.SetBounds(0, (height / 2) - 46, width, 38);
            lblComingSoonSub.SetBounds(0, (height / 2) - 4, width, 24);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            bool confirmed = ThemedDialog.Confirm(
                this,
                "Sign out?",
                "You'll need to sign in again to use TindaTrack.",
                "Sign out",
                "Cancel",
                false,
                AppIcon.Logout);

            if (!confirmed)
            {
                return;
            }

            SignedOut = true;

            EventHandler handler = SignOut;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }

            Close();
        }

        private void btnDashboard_Click(object sender, EventArgs e)
        {
            ShowDashboard();

            if (IsHandleCreated)
            {
                LoadDashboard();
            }
        }

        private void btnProducts_Click(object sender, EventArgs e)
        {
            SetActiveNav(btnProducts);
            lblPageTitle.Text = "Products";
            lblHeaderNote.Text = IsAdmin
                ? "Add, edit and manage your stock"
                : "View the products your store carries";
            OpenChildForm(new ProductsForm(signedInAs, role));
        }

        private void btnPos_Click(object sender, EventArgs e)
        {
            SetActiveNav(btnPos);
            lblPageTitle.Text = "POS / Sales";
            lblHeaderNote.Text = "Record a sale and keep utang up to date";
            OpenChildForm(new PosForm(signedInAs, role));
        }

        private void btnInventory_Click(object sender, EventArgs e)
        {
            if (!IsAdmin)
            {
                return;
            }

            SetActiveNav(btnInventory);
            lblPageTitle.Text = "Inventory";
            lblHeaderNote.Text = "Stock levels, deliveries and movement history";
            OpenChildForm(new InventoryForm(signedInAs, role));
        }

        private void btnSuppliers_Click(object sender, EventArgs e)
        {
            if (!IsAdmin)
            {
                return;
            }

            SetActiveNav(btnSuppliers);
            lblPageTitle.Text = "Suppliers";
            lblHeaderNote.Text = "Contacts, deliveries and supplier details";
            OpenChildForm(new SuppliersForm());
        }

        private void btnCredit_Click(object sender, EventArgs e)
        {
            SetActiveNav(btnCredit);
            lblPageTitle.Text = "Customer Credit";
            lblHeaderNote.Text = "Track utang and record customer payments";
            OpenChildForm(new CustomerCreditForm(signedInAs, role));
        }

        private void btnReports_Click(object sender, EventArgs e)
        {
            if (!IsAdmin)
            {
                return;
            }

            SetActiveNav(btnReports);
            lblPageTitle.Text = "Reports";
            lblHeaderNote.Text = "Purchases, stock value and restock planning";
            OpenChildForm(new ReportsForm());
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            if (!IsAdmin)
            {
                return;
            }

            SetActiveNav(btnSettings);
            lblPageTitle.Text = "Settings";
            lblHeaderNote.Text = "Store preferences and user accounts";
            OpenChildForm(new SettingsForm(signedInAs));
        }

        private void SetActiveNav(RoundedButton activeButton)
        {
            RoundedButton[] items =
            {
                btnDashboard, btnProducts, btnPos, btnInventory,
                btnSuppliers, btnCredit, btnReports, btnSettings
            };

            for (int i = 0; i < items.Length; i++)
            {
                items[i].Active = items[i] == activeButton;
            }
        }

        // --- data -------------------------------------------------------------

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            UpdateGreeting();
            LayoutDashboard();

            if (IsAdmin)
            {
                LoadDashboard();
            }
            else
            {
                staffDashboardView.RefreshData();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!SignedOut && e.CloseReason == CloseReason.UserClosing)
            {
                bool confirmed = ThemedDialog.Confirm(
                    this,
                    "Close TindaTrack?",
                    "Your store data is saved. You can sign back in any time.",
                    "Close",
                    "Cancel",
                    false,
                    AppIcon.Question);

                if (!confirmed)
                {
                    e.Cancel = true;
                    return;
                }
            }

            base.OnFormClosing(e);
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            if (!IsAdmin)
            {
                return;
            }

            LoadDashboard();
        }

        private void UpdateGreeting()
        {
            int hour = DateTime.Now.Hour;
            string greeting;

            if (hour < 12)
            {
                greeting = "Good morning";
            }
            else if (hour < 18)
            {
                greeting = "Good afternoon";
            }
            else
            {
                greeting = "Good evening";
            }

            lblGreeting.Text = signedInAs == null ? greeting : greeting + ", " + signedInAs;
            lblGreetingSub.Text = IsAdmin
                ? "Here's how your tindahan is doing today  \u00B7  " + DateTime.Now.ToString("dddd, d MMMM")
                : "Your Staff workspace  \u00B7  " + DateTime.Now.ToString("dddd, d MMMM");
        }

        private void LoadDashboard()
        {
            if (!IsAdmin || btnRefresh.IsLoading)
            {
                return;
            }

            btnRefresh.IsLoading = true;
            Refresh();

            DashboardSnapshot snapshot;

            try
            {
                snapshot = new DashboardRepository().Load();
            }
            catch (Exception ex)
            {
                snapshot = new DashboardSnapshot();
                snapshot.Error = ex.Message;
            }

            ApplySnapshot(snapshot);

            btnRefresh.IsLoading = false;
        }

        private void ApplySnapshot(DashboardSnapshot snapshot)
        {
            cardSales.Value = Money.Format(snapshot.TodaySales);
            cardSales.Note = snapshot.TodayCount == 1
                ? "1 transaction today"
                : snapshot.TodayCount + " transactions today";

            cardLowStock.Value = snapshot.LowStockCount.ToString();

            if (snapshot.LowStockCount > 0)
            {
                cardLowStock.Accent = Theme.Danger;
                cardLowStock.Tint = Theme.DangerTint;
                cardLowStock.Note = "At or below reorder level";
            }
            else
            {
                cardLowStock.Accent = Theme.Success;
                cardLowStock.Tint = Theme.SuccessTint;
                cardLowStock.Note = snapshot.TotalProducts == 0
                    ? "No products in inventory yet"
                    : "Everything is well stocked";
            }

            cardUtang.Value = Money.Format(snapshot.TotalUtang);
            cardUtang.Note = snapshot.OpenUtangCount == 0
                ? "No open credit"
                : (snapshot.OpenUtangCount == 1
                    ? "1 open credit"
                    : snapshot.OpenUtangCount + " open credits");

            cardChart.SetData(snapshot);
            cardRecent.SetData(snapshot);
            cardRestock.SetItems(snapshot.LowStock);

            if (string.IsNullOrEmpty(snapshot.Error))
            {
                dashboardMessage.Clear();
            }
            else
            {
                dashboardMessage.SetMessage(
                    MessageKind.Error,
                    "Some dashboard numbers could not be loaded. " + snapshot.Error);
            }

            LayoutDashboard();
        }

        private void CardRestock_ReorderRequested(object sender, LowStockReorderEventArgs e)
        {
            if (!IsAdmin || e == null || e.Item == null)
            {
                return;
            }

            Product product;

            try
            {
                product = new ProductRepository().Get(e.Item.ProductID);
            }
            catch (Exception ex)
            {
                dashboardMessage.SetMessage(
                    MessageKind.Error,
                    "Could not open the product. " + ex.Message);
                LayoutDashboard();
                return;
            }

            if (product == null)
            {
                dashboardMessage.SetMessage(
                    MessageKind.Error,
                    "That product is no longer active. Refresh the dashboard.");
                LayoutDashboard();
                return;
            }

            using (StockInDialogForm dialog = new StockInDialogForm(product, signedInAs))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                LoadDashboard();
                dashboardMessage.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutDashboard();
            }
        }

        // --- staff workspace --------------------------------------------------

        private void StaffDashboard_NewSaleRequested(object sender, EventArgs e)
        {
            btnPos_Click(sender, EventArgs.Empty);
        }

        private void StaffDashboard_ViewProductsRequested(object sender, EventArgs e)
        {
            btnProducts_Click(sender, EventArgs.Empty);
        }

        private void StaffDashboard_ViewCreditRequested(object sender, EventArgs e)
        {
            btnCredit_Click(sender, EventArgs.Empty);
        }

        private void StaffDashboard_RecordPaymentRequested(object sender, EventArgs e)
        {
            if (IsAdmin)
            {
                return;
            }

            using (StaffPaymentPickerForm picker = new StaffPaymentPickerForm())
            {
                if (picker.ShowDialog(this) != DialogResult.OK ||
                    picker.SelectedCustomer == null)
                {
                    return;
                }

                using (PaymentDialogForm dialog = new PaymentDialogForm(
                    picker.SelectedCustomer,
                    signedInAs))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }

                    staffDashboardView.RefreshData();

                    PaymentReceipt receipt = dialog.Receipt;
                    string detail = receipt == null
                        ? "The payment has been saved."
                        : Money.Format(receipt.Amount) + " recorded for " +
                          receipt.CustomerName + ". New balance " +
                          Money.Format(receipt.NewBalance) + ".";

                    ThemedDialog.Success(this, "Payment recorded", detail);
                }
            }
        }
    }
}
