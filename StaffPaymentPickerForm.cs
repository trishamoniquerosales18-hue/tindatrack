using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Staff-friendly step before recording a payment: pick the customer who is
    /// paying. Only customers with an outstanding balance are listed, and only
    /// their name and balance are read from the database.
    /// </summary>
    internal sealed class StaffPaymentPickerForm : Form
    {
        private const int DialogWidth = 520;
        private const int DialogHeight = 560;
        private const int Pad = 24;

        private readonly CustomerRepository repository = new CustomerRepository();
        private readonly List<Customer> customers = new List<Customer>();

        private SearchBox searchBox;
        private Panel listHost;
        private TableLayoutPanel listBody;
        private MessageStrip feedback;
        private RoundedButton continueButton;
        private Label lblEmpty;

        private Customer selected;
        private bool loading;

        public StaffPaymentPickerForm()
        {
            BuildUi();
        }

        /// <summary>The customer chosen when the dialog closes with OK.</summary>
        public Customer SelectedCustomer
        {
            get { return selected; }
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
            Text = "Record payment";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Canvas;
            root.Padding = new Padding(Pad, 20, Pad, 20);
            root.ColumnCount = 1;
            root.RowCount = 7;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 10f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Dock = DockStyle.Fill;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.UseMnemonic = false;
            title.Text = "Record a payment";
            root.Controls.Add(title, 0, 0);

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Dock = DockStyle.Fill;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.UseMnemonic = false;
            subtitle.Text = "Choose the customer who is paying their utang.";
            root.Controls.Add(subtitle, 0, 1);

            searchBox = new SearchBox();
            searchBox.Placeholder = "Search customers...";
            searchBox.Dock = DockStyle.Fill;
            searchBox.Margin = new Padding(0, 4, 0, 0);
            searchBox.TextChanged += (s, e) => ApplyFilter();
            root.Controls.Add(searchBox, 0, 2);

            CardSurface listCard = new CardSurface();
            listCard.Dock = DockStyle.Fill;
            listCard.Margin = new Padding(0);

            listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.BackColor = Theme.Surface;
            listHost.Padding = new Padding(
                8, 8, 8 + SystemInformation.VerticalScrollBarWidth, 8);
            listHost.AutoScroll = true;
            listHost.Resize += (s, e) => LayoutListWidth();

            listBody = new TableLayoutPanel();
            listBody.BackColor = Theme.Surface;
            listBody.ColumnCount = 1;
            listBody.RowCount = 0;
            listBody.Margin = new Padding(0);
            listBody.AutoSize = true;
            listBody.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            listBody.Dock = DockStyle.Top;
            listHost.Controls.Add(listBody);

            lblEmpty = new Label();
            lblEmpty.AutoSize = false;
            lblEmpty.BackColor = Theme.Surface;
            lblEmpty.Dock = DockStyle.Fill;
            lblEmpty.Font = Theme.SubtitleFont;
            lblEmpty.ForeColor = Theme.InkMuted;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.UseMnemonic = false;
            lblEmpty.Text = "Loading customers...";
            lblEmpty.Visible = false;
            listHost.Controls.Add(lblEmpty);

            listCard.Controls.Add(listHost);
            root.Controls.Add(listCard, 0, 4);

            feedback = new MessageStrip();
            feedback.Dock = DockStyle.Fill;
            feedback.Margin = new Padding(0, 8, 0, 8);
            feedback.Clear();
            root.Controls.Add(feedback, 0, 5);

            TableLayoutPanel buttons = new TableLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.BackColor = Theme.Canvas;
            buttons.ColumnCount = 2;
            buttons.RowCount = 1;
            buttons.Margin = new Padding(0);
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            RoundedButton cancel = new RoundedButton();
            cancel.Variant = ButtonVariant.Secondary;
            cancel.Text = "Cancel";
            cancel.CornerRadius = Theme.RadiusButton;
            cancel.Font = Theme.ButtonFont;
            cancel.Dock = DockStyle.Fill;
            cancel.Margin = new Padding(0, 0, 6, 0);
            cancel.DialogResult = DialogResult.Cancel;

            continueButton = new RoundedButton();
            continueButton.Variant = ButtonVariant.Primary;
            continueButton.Text = "Continue";
            continueButton.Icon = AppIcon.Check;
            continueButton.IconSize = 16;
            continueButton.CornerRadius = Theme.RadiusButton;
            continueButton.Font = Theme.ButtonFont;
            continueButton.Dock = DockStyle.Fill;
            continueButton.Margin = new Padding(6, 0, 0, 0);
            continueButton.Click += (s, e) => Continue();

            buttons.Controls.Add(cancel, 0, 0);
            buttons.Controls.Add(continueButton, 1, 0);
            root.Controls.Add(buttons, 0, 6);

            Controls.Add(root);

            AcceptButton = continueButton;
            CancelButton = cancel;

            Shown += (s, e) =>
            {
                LoadCustomers();
                searchBox.FocusInput();
            };
        }

        // --- data -------------------------------------------------------------

        private void LoadCustomers()
        {
            if (loading)
            {
                return;
            }

            loading = true;
            ShowEmpty("Loading customers...");

            try
            {
                List<Customer> loaded = repository.GetCustomersWithBalance();

                customers.Clear();
                customers.AddRange(loaded);

                ApplyFilter();
            }
            catch (Exception ex)
            {
                customers.Clear();
                ClearRows();
                ShowEmpty("Could not load customers. " + ex.Message);
            }
            finally
            {
                loading = false;
            }
        }

        private void ApplyFilter()
        {
            if (loading)
            {
                return;
            }

            ClearRows();
            selected = null;
            feedback.Clear();

            string term = searchBox == null ? string.Empty : searchBox.Text.Trim();

            if (customers.Count == 0)
            {
                ShowEmpty("No customers have an outstanding balance right now.");
                return;
            }

            int shown = 0;

            for (int i = 0; i < customers.Count; i++)
            {
                if (!MatchesName(customers[i].Name, term))
                {
                    continue;
                }

                AddRow(customers[i]);
                shown++;
            }

            if (shown == 0)
            {
                ShowEmpty("No customers match \"" + term + "\".");
                return;
            }

            HideEmpty();
        }

        private void AddRow(Customer customer)
        {
            int index = listBody.RowCount;
            listBody.RowCount = index + 1;
            listBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));

            CustomerPickRow row = new CustomerPickRow(customer);
            row.Dock = DockStyle.Fill;
            row.Margin = new Padding(0);
            row.Click += (s, e) => Select(customer, row);
            row.DoubleClick += (s, e) =>
            {
                Select(customer, row);
                Continue();
            };

            listBody.Controls.Add(row, 0, index);
        }

        private void ClearRows()
        {
            listBody.SuspendLayout();

            for (int i = listBody.Controls.Count - 1; i >= 0; i--)
            {
                listBody.Controls[i].Dispose();
            }

            listBody.Controls.Clear();
            listBody.RowStyles.Clear();
            listBody.RowCount = 0;
            listBody.ResumeLayout();

            LayoutListWidth();
        }

        private void Select(Customer customer, CustomerPickRow row)
        {
            selected = customer;
            feedback.Clear();

            for (int i = 0; i < listBody.Controls.Count; i++)
            {
                CustomerPickRow pick = listBody.Controls[i] as CustomerPickRow;

                if (pick != null)
                {
                    pick.Selected = pick == row;
                }
            }
        }

        private void Continue()
        {
            if (selected == null)
            {
                feedback.SetMessage(MessageKind.Info, "Choose a customer first.");
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowEmpty(string text)
        {
            ClearRows();
            lblEmpty.Text = text;
            lblEmpty.Visible = true;
            lblEmpty.BringToFront();
        }

        private void HideEmpty()
        {
            lblEmpty.Visible = false;
            listBody.BringToFront();
        }

        private void LayoutListWidth()
        {
            if (listHost == null || listBody == null)
            {
                return;
            }

            int width = listHost.ClientSize.Width - listHost.Padding.Horizontal;

            listBody.Width = Math.Max(80, width);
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

        /// <summary>One tappable customer row: name on the left, balance on the right.</summary>
        private sealed class CustomerPickRow : Control
        {
            private readonly Customer customer;
            private bool hovered;
            private bool selected;

            public CustomerPickRow(Customer customer)
            {
                this.customer = customer;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);

                BackColor = Theme.Surface;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            public bool Selected
            {
                get { return selected; }
                set
                {
                    if (selected != value)
                    {
                        selected = value;
                        Invalidate();
                    }
                }
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                hovered = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                hovered = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;

                Color fill = selected
                    ? Theme.PrimaryTint
                    : (hovered ? Theme.Sunken : Theme.Surface);

                using (SolidBrush brush = new SolidBrush(fill))
                {
                    g.FillRectangle(brush, ClientRectangle);
                }

                using (Pen pen = new Pen(Theme.Border, 1f))
                {
                    g.DrawLine(pen, 8, Height - 1, Width - 8, Height - 1);
                }

                Rectangle nameBounds = new Rectangle(
                    14, 0, Math.Max(40, Width - 150), Height);

                Rectangle balanceBounds = new Rectangle(
                    Math.Max(0, Width - 140), 0, 128, Height);

                TextRenderer.DrawText(
                    g,
                    customer.Name ?? string.Empty,
                    Theme.SubtitleFont,
                    nameBounds,
                    Theme.Ink,
                    TextFormatFlags.Left |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding);

                TextRenderer.DrawText(
                    g,
                    Money.Format(customer.Outstanding),
                    Theme.SubtitleFont,
                    balanceBounds,
                    selected ? Theme.Primary : Theme.InkMuted,
                    TextFormatFlags.Right |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            }
        }
    }
}
