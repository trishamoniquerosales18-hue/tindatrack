using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Reports workspace: purchases by supplier, the reconstructed stock value
    /// over time, and a printable restock list grouped by supplier.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class ReportsForm : Form
    {
        private const int PagePad = 24;
        private const int CardGap = 16;

        private readonly InventoryRepository repository = new InventoryRepository();
        private readonly List<SupplierPurchase> purchases = new List<SupplierPurchase>();
        private readonly List<StockValuePoint> valueSeries = new List<StockValuePoint>();
        private readonly List<RestockGroup> restockGroups = new List<RestockGroup>();
        private readonly List<string> printLines = new List<string>();

        private Label lblTitle;
        private Label lblSubtitle;
        private RoundedButton btnSpendingTab;
        private RoundedButton btnRestockTab;
        private MessageStrip message;

        private Panel spendingView;
        private Panel restockView;

        private DateField fromField;
        private DateField toField;
        private RoundedButton btnApply;
        private CardSurface purchasesCard;
        private Label lblPurchasesTitle;
        private Label lblPurchasesCount;
        private DataGridView purchasesGrid;
        private DataGridViewTextBoxColumn colSupplier;
        private DataGridViewTextBoxColumn colDeliveries;
        private DataGridViewTextBoxColumn colUnits;
        private DataGridViewTextBoxColumn colTotal;
        private StockValueChartCard chart;

        private CardSurface restockCard;
        private Label lblRestockTitle;
        private Label lblRestockSub;
        private RoundedButton btnExport;
        private RoundedButton btnPrint;
        private Panel restockScroll;
        private RestockListControl restockList;

        private bool restockMode;
        private bool loading;
        private int printLineIndex;

        public ReportsForm()
        {
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadReports();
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
            lblTitle.Text = "Reports";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "See where the money goes and what needs restocking next.";

            btnSpendingTab = CreateTab("Purchases & value", true);
            btnSpendingTab.Click += (s, e) => SetMode(false);

            btnRestockTab = CreateTab("Restock list", false);
            btnRestockTab.Click += (s, e) => SetMode(true);

            message = new MessageStrip();
            message.Clear();

            BuildSpendingView();
            BuildRestockView();

            Controls.Add(spendingView);
            Controls.Add(restockView);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(btnSpendingTab);
            Controls.Add(btnRestockTab);
            Controls.Add(message);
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

        private void BuildSpendingView()
        {
            spendingView = new Panel();
            spendingView.BackColor = Theme.Canvas;
            spendingView.Name = "spendingView";

            fromField = new DateField();
            fromField.Caption = "From";
            fromField.Value = DateTime.Today.AddDays(-29);
            fromField.MaxDate = DateTime.Today;

            toField = new DateField();
            toField.Caption = "To";
            toField.Value = DateTime.Today;
            toField.MaxDate = DateTime.Today;

            btnApply = new RoundedButton();
            btnApply.Variant = ButtonVariant.Secondary;
            btnApply.Text = "Apply";
            btnApply.Icon = AppIcon.Refresh;
            btnApply.IconSize = 15;
            btnApply.CornerRadius = Theme.RadiusButton;
            btnApply.Click += (s, e) => ReloadReports();

            purchasesCard = new CardSurface();

            lblPurchasesTitle = new Label();
            lblPurchasesTitle.AutoSize = false;
            lblPurchasesTitle.BackColor = Color.Transparent;
            lblPurchasesTitle.Font = Theme.CardTitleFont;
            lblPurchasesTitle.ForeColor = Theme.Ink;
            lblPurchasesTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblPurchasesTitle.Text = "Purchases by supplier";

            lblPurchasesCount = new Label();
            lblPurchasesCount.AutoSize = false;
            lblPurchasesCount.BackColor = Color.Transparent;
            lblPurchasesCount.Font = Theme.CaptionFont;
            lblPurchasesCount.ForeColor = Theme.InkMuted;
            lblPurchasesCount.TextAlign = ContentAlignment.TopLeft;

            purchasesGrid = new DataGridView();
            purchasesGrid.Name = "gridPurchases";
            ProductGridStyler.Style(purchasesGrid);
            purchasesGrid.RowTemplate.Height = 44;

            colSupplier = new DataGridViewTextBoxColumn();
            colSupplier.Name = "colSupplier";
            colSupplier.HeaderText = "Supplier";
            colSupplier.FillWeight = 46;
            colSupplier.MinimumWidth = 150;

            colDeliveries = new DataGridViewTextBoxColumn();
            colDeliveries.Name = "colDeliveries";
            colDeliveries.HeaderText = "Deliveries";
            colDeliveries.FillWeight = 16;
            colDeliveries.MinimumWidth = 84;
            ProductGridStyler.AlignRight(colDeliveries);

            colUnits = new DataGridViewTextBoxColumn();
            colUnits.Name = "colUnits";
            colUnits.HeaderText = "Units";
            colUnits.FillWeight = 14;
            colUnits.MinimumWidth = 70;
            ProductGridStyler.AlignRight(colUnits);

            colTotal = new DataGridViewTextBoxColumn();
            colTotal.Name = "colTotal";
            colTotal.HeaderText = "Total spent";
            colTotal.FillWeight = 24;
            colTotal.MinimumWidth = 110;
            ProductGridStyler.AlignRight(colTotal);

            purchasesGrid.Columns.AddRange(new DataGridViewColumn[]
            {
                colSupplier, colDeliveries, colUnits, colTotal
            });

            purchasesCard.Controls.Add(lblPurchasesTitle);
            purchasesCard.Controls.Add(lblPurchasesCount);
            purchasesCard.Controls.Add(purchasesGrid);

            chart = new StockValueChartCard();

            spendingView.Controls.Add(fromField);
            spendingView.Controls.Add(toField);
            spendingView.Controls.Add(btnApply);
            spendingView.Controls.Add(purchasesCard);
            spendingView.Controls.Add(chart);
        }

        private void BuildRestockView()
        {
            restockView = new Panel();
            restockView.BackColor = Theme.Canvas;
            restockView.Name = "restockView";
            restockView.Visible = false;

            restockCard = new CardSurface();

            lblRestockTitle = new Label();
            lblRestockTitle.AutoSize = false;
            lblRestockTitle.BackColor = Color.Transparent;
            lblRestockTitle.Font = Theme.CardTitleFont;
            lblRestockTitle.ForeColor = Theme.Ink;
            lblRestockTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblRestockTitle.Text = "Shopping list";

            lblRestockSub = new Label();
            lblRestockSub.AutoSize = false;
            lblRestockSub.BackColor = Color.Transparent;
            lblRestockSub.Font = Theme.CaptionFont;
            lblRestockSub.ForeColor = Theme.InkMuted;
            lblRestockSub.TextAlign = ContentAlignment.TopLeft;
            lblRestockSub.Text = "Everything at or below its reorder level, grouped by the supplier you bought it from.";

            btnExport = new RoundedButton();
            btnExport.Variant = ButtonVariant.Secondary;
            btnExport.Text = "Export CSV";
            btnExport.CornerRadius = Theme.RadiusButton;
            btnExport.Click += (s, e) => ExportRestock();

            btnPrint = new RoundedButton();
            btnPrint.Variant = ButtonVariant.Secondary;
            btnPrint.Text = "Print";
            btnPrint.Icon = AppIcon.Layers;
            btnPrint.IconSize = 15;
            btnPrint.CornerRadius = Theme.RadiusButton;
            btnPrint.Click += (s, e) => PrintRestock();

            restockScroll = new Panel();
            restockScroll.BackColor = Theme.Surface;
            restockScroll.AutoScroll = true;

            restockList = new RestockListControl();
            restockScroll.Controls.Add(restockList);

            restockCard.Controls.Add(lblRestockTitle);
            restockCard.Controls.Add(lblRestockSub);
            restockCard.Controls.Add(btnExport);
            restockCard.Controls.Add(btnPrint);
            restockCard.Controls.Add(restockScroll);

            restockView.Controls.Add(restockCard);
        }

        // --- layout -----------------------------------------------------------

        private void LayoutPage()
        {
            if (spendingView == null)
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

            btnSpendingTab.SetBounds(PagePad, 92, 180, 38);
            btnRestockTab.SetBounds(PagePad + 188, 92, 136, 38);

            message.SetBounds(PagePad, 138, inner, 44);

            int viewsTop = 138 + (message.Visible ? message.Height + 10 : 0);
            int viewsHeight = Math.Max(180, height - viewsTop - PagePad);

            spendingView.SetBounds(PagePad, viewsTop, inner, viewsHeight);
            restockView.SetBounds(PagePad, viewsTop, inner, viewsHeight);

            LayoutSpending(inner, viewsHeight);
            LayoutRestock(inner, viewsHeight);
        }

        private void LayoutSpending(int inner, int viewsHeight)
        {
            fromField.SetBounds(0, 0, 168, DateField.TotalHeight);
            toField.SetBounds(184, 0, 168, DateField.TotalHeight);
            btnApply.SetBounds(368, 16, 112, 40);

            int top = 76;
            int cardHeight = Math.Max(160, viewsHeight - top);
            int leftWidth = (int)Math.Round((inner - CardGap) * 0.54);

            purchasesCard.SetBounds(0, top, leftWidth, cardHeight);
            chart.SetBounds(
                leftWidth + CardGap,
                top,
                Math.Max(180, inner - leftWidth - CardGap),
                cardHeight);

            lblPurchasesTitle.SetBounds(20, 16, Math.Max(120, leftWidth - 40), 26);
            lblPurchasesCount.SetBounds(20, 40, Math.Max(120, leftWidth - 40), 20);

            int gridTop = 66;
            purchasesGrid.SetBounds(
                12,
                gridTop,
                Math.Max(120, purchasesCard.Width - 24),
                Math.Max(60, purchasesCard.Height - gridTop - 12));
        }

        private void LayoutRestock(int inner, int viewsHeight)
        {
            restockCard.SetBounds(0, 0, inner, viewsHeight);

            lblRestockTitle.SetBounds(20, 16, Math.Max(120, inner - 320), 26);
            lblRestockSub.SetBounds(20, 40, Math.Max(120, inner - 320), 20);

            btnPrint.SetBounds(restockCard.Width - 20 - 96, 18, 96, 38);
            btnExport.SetBounds(restockCard.Width - 20 - 96 - 10 - 128, 18, 128, 38);

            restockScroll.SetBounds(
                12,
                78,
                Math.Max(120, restockCard.Width - 24),
                Math.Max(80, restockCard.Height - 90));

            RelayoutRestock();
        }

        private void RelayoutRestock()
        {
            if (restockScroll == null || restockList == null)
            {
                return;
            }

            int width = restockScroll.ClientSize.Width;

            if (restockList.ContentHeight > restockScroll.ClientSize.Height)
            {
                width -= SystemInformation.VerticalScrollBarWidth;
            }

            restockList.SetBounds(
                0,
                0,
                Math.Max(160, width),
                Math.Max(120, restockList.ContentHeight));

            restockScroll.AutoScrollMinSize = new Size(0, restockList.ContentHeight);
        }

        // --- data -------------------------------------------------------------

        private void SetMode(bool restock)
        {
            if (restockMode == restock)
            {
                return;
            }

            restockMode = restock;

            btnSpendingTab.Active = !restockMode;
            btnRestockTab.Active = restockMode;

            spendingView.Visible = !restockMode;
            restockView.Visible = restockMode;

            LayoutPage();
        }

        private void ReloadReports()
        {
            if (loading)
            {
                return;
            }

            DateTime from = fromField.Value.Date;
            DateTime to = toField.Value.Date;

            if (from > to)
            {
                message.SetMessage(MessageKind.Error, "The From date must be on or before the To date.");
                LayoutPage();
                return;
            }

            loading = true;

            try
            {
                List<SupplierPurchase> loadedPurchases = repository.GetPurchasesBySupplier(from, to);
                List<StockValuePoint> loadedSeries = repository.GetStockValueSeries(from, to);
                List<RestockGroup> loadedGroups = repository.GetRestockGroups();

                purchases.Clear();
                purchases.AddRange(loadedPurchases);

                valueSeries.Clear();
                valueSeries.AddRange(loadedSeries);

                restockGroups.Clear();
                restockGroups.AddRange(loadedGroups);

                ApplyPurchases();
                chart.SetData(valueSeries);
                restockList.SetGroups(restockGroups);

                message.Clear();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load reports. " + ex.Message);
            }
            finally
            {
                loading = false;
            }

            LayoutPage();
        }

        private void ApplyPurchases()
        {
            purchasesGrid.Rows.Clear();

            decimal total = 0m;

            for (int i = 0; i < purchases.Count; i++)
            {
                SupplierPurchase purchase = purchases[i];

                purchasesGrid.Rows.Add(
                    purchase.SupplierName,
                    purchase.Deliveries.ToString(),
                    purchase.Units.ToString(),
                    Money.Format(purchase.Total));

                total += purchase.Total;
            }

            if (purchases.Count == 0)
            {
                lblPurchasesCount.Text = "No purchases recorded in this date range.";
            }
            else
            {
                lblPurchasesCount.Text =
                    (purchases.Count == 1 ? "1 supplier" : purchases.Count + " suppliers") +
                    "  \u00B7  " + Money.Format(total) + " spent";
            }
        }

        // --- export and print -------------------------------------------------

        private void ExportRestock()
        {
            if (restockGroups.Count == 0)
            {
                message.SetMessage(MessageKind.Info, "There is nothing to restock right now.");
                LayoutPage();
                return;
            }

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Export restock list";
                dialog.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";
                dialog.FileName = "restock-list-" + DateTime.Now.ToString("yyyyMMdd") + ".csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    File.WriteAllText(dialog.FileName, BuildCsv(), new UTF8Encoding(true));

                    message.SetMessage(
                        MessageKind.Success,
                        "Restock list exported to " + Path.GetFileName(dialog.FileName) + ".");
                    LayoutPage();
                }
                catch (Exception ex)
                {
                    message.SetMessage(MessageKind.Error, "Could not export the list. " + ex.Message);
                    LayoutPage();
                }
            }
        }

        private string BuildCsv()
        {
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("Supplier,Product,Category,Current stock,Reorder level,Suggested quantity,Unit cost,Estimated cost");

            for (int g = 0; g < restockGroups.Count; g++)
            {
                RestockGroup group = restockGroups[g];

                for (int i = 0; i < group.Items.Count; i++)
                {
                    RestockItem item = group.Items[i];

                    csv.Append(EscapeCsv(group.SupplierName)).Append(',');
                    csv.Append(EscapeCsv(item.ProductName)).Append(',');
                    csv.Append(EscapeCsv(item.Category)).Append(',');
                    csv.Append(item.CurrentStock.ToString(CultureInfo.InvariantCulture)).Append(',');
                    csv.Append(item.ReorderLevel.ToString(CultureInfo.InvariantCulture)).Append(',');
                    csv.Append(item.SuggestedQuantity.ToString(CultureInfo.InvariantCulture)).Append(',');
                    csv.Append(item.CostPrice.ToString("0.00", CultureInfo.InvariantCulture)).Append(',');
                    csv.Append(item.EstimatedCost.ToString("0.00", CultureInfo.InvariantCulture));
                    csv.AppendLine();
                }
            }

            return csv.ToString();
        }

        private static string EscapeCsv(string value)
        {
            string text = value ?? string.Empty;

            if (text.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0)
            {
                return text;
            }

            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private void PrintRestock()
        {
            if (restockGroups.Count == 0)
            {
                message.SetMessage(MessageKind.Info, "There is nothing to print right now.");
                LayoutPage();
                return;
            }

            BuildPrintLines();
            printLineIndex = 0;

            using (PrintDocument document = new PrintDocument())
            {
                document.DocumentName = "TindaTrack restock list";
                document.PrintPage += PrintRestockPage;

                using (PrintPreviewDialog preview = new PrintPreviewDialog())
                {
                    preview.Document = document;
                    preview.UseAntiAlias = true;
                    preview.Width = 1000;
                    preview.Height = 720;
                    preview.StartPosition = FormStartPosition.CenterParent;
                    preview.ShowDialog(this);
                }
            }
        }

        private void BuildPrintLines()
        {
            printLines.Clear();
            printLines.Add("TindaTrack - Restock list");
            printLines.Add("Generated " + DateTime.Now.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture));
            printLines.Add(string.Empty);

            for (int g = 0; g < restockGroups.Count; g++)
            {
                RestockGroup group = restockGroups[g];

                printLines.Add(
                    group.SupplierName.ToUpperInvariant() +
                    "   (" + group.Items.Count + " items, " + Money.Format(group.EstimatedTotal) + ")");

                printLines.Add("  Product | Stock | Suggested | Unit cost | Est. cost");

                for (int i = 0; i < group.Items.Count; i++)
                {
                    RestockItem item = group.Items[i];
                    string unit = string.IsNullOrWhiteSpace(item.Unit) ? string.Empty : " " + item.Unit;

                    printLines.Add(
                        "  " + item.ProductName +
                        " | " + item.CurrentStock + unit +
                        " | +" + item.SuggestedQuantity + unit +
                        " | " + Money.Format(item.CostPrice) +
                        " | " + Money.Format(item.EstimatedCost));
                }

                printLines.Add(string.Empty);
            }
        }

        private void PrintRestockPage(object sender, PrintPageEventArgs e)
        {
            using (Font titleFont = new Font(Theme.SubtitleFont.FontFamily, 14f, FontStyle.Bold))
            using (Font bodyFont = new Font(Theme.SubtitleFont.FontFamily, 9f))
            using (SolidBrush ink = new SolidBrush(Color.Black))
            {
                int y = e.MarginBounds.Top;

                while (printLineIndex < printLines.Count)
                {
                    bool isTitle = printLineIndex == 0;
                    Font font = isTitle ? titleFont : bodyFont;
                    int height = isTitle ? 30 : 18;

                    if (y + height > e.MarginBounds.Bottom)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    e.Graphics.DrawString(
                        printLines[printLineIndex],
                        font,
                        ink,
                        e.MarginBounds.Left,
                        y);

                    y += height;
                    printLineIndex++;
                }

                e.HasMorePages = false;
            }
        }
    }

    /// <summary>
    /// Paints the grouped restock list inside a scrollable panel. Group headers
    /// make it obvious which supplier each product should be ordered from.
    /// </summary>
    internal sealed class RestockListControl : Control
    {
        private const int RowHeight = 38;
        private const int GroupHeight = 44;
        private const int ColumnHeight = 30;
        private const int GroupGap = 10;

        private readonly List<RestockGroup> groups = new List<RestockGroup>();

        public RestockListControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Surface;
        }

        public int ContentHeight { get; private set; }

        public void SetGroups(IEnumerable<RestockGroup> source)
        {
            groups.Clear();

            if (source != null)
            {
                foreach (RestockGroup group in source)
                {
                    if (group != null)
                    {
                        groups.Add(group);
                    }
                }
            }

            ContentHeight = Measure();

            Invalidate();
        }

        private int Measure()
        {
            int height = 0;

            for (int i = 0; i < groups.Count; i++)
            {
                height += GroupHeight + ColumnHeight + (groups[i].Items.Count * RowHeight) + GroupGap;
            }

            return Math.Max(140, height + 8);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush backdrop = new SolidBrush(BackColor))
            {
                g.FillRectangle(backdrop, ClientRectangle);
            }

            if (groups.Count == 0)
            {
                PaintEmpty(g);
                return;
            }

            int y = 0;

            for (int i = 0; i < groups.Count; i++)
            {
                RestockGroup group = groups[i];

                PaintGroupHeader(g, y, group);
                y += GroupHeight;

                PaintColumnHeader(g, y);
                y += ColumnHeight;

                for (int item = 0; item < group.Items.Count; item++)
                {
                    PaintItem(g, y, group.Items[item], item % 2 == 1);
                    y += RowHeight;
                }

                y += GroupGap;
            }
        }

        private void PaintEmpty(Graphics g)
        {
            Rectangle headline = new Rectangle(16, 36, Math.Max(40, Width - 32), 26);

            TextRenderer.DrawText(
                g,
                "Nothing needs restocking",
                Theme.FieldLabelFont,
                headline,
                Theme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);

            Rectangle hint = new Rectangle(16, headline.Bottom + 4, Math.Max(40, Width - 32), 40);

            TextRenderer.DrawText(
                g,
                "Products at or below their reorder level will appear here, grouped by supplier.",
                Theme.CaptionFont,
                hint,
                Theme.InkFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        private void PaintGroupHeader(Graphics g, int y, RestockGroup group)
        {
            Rectangle bounds = new Rectangle(0, y, Math.Max(10, Width), GroupHeight);

            using (SolidBrush fill = new SolidBrush(Theme.Sunken))
            {
                g.FillRectangle(fill, bounds);
            }

            Rectangle nameBounds = new Rectangle(16, y + 2, Math.Max(80, Width - 320), GroupHeight - 4);

            TextRenderer.DrawText(
                g,
                group.SupplierName,
                Theme.CardTitleFont,
                nameBounds,
                Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            string total = group.Items.Count +
                           (group.Items.Count == 1 ? " item  \u00B7  " : " items  \u00B7  ") +
                           Money.Format(group.EstimatedTotal);

            Rectangle totalBounds = new Rectangle(Math.Max(20, Width - 300), y + 2, 284, GroupHeight - 4);

            TextRenderer.DrawText(
                g,
                total,
                Theme.CaptionFont,
                totalBounds,
                Theme.InkMuted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        private void PaintColumnHeader(Graphics g, int y)
        {
            ColumnRects columns = Columns();

            PaintCaption(g, columns.Product, y, "Product", TextFormatFlags.Left);
            PaintCaption(g, columns.Category, y, "Category", TextFormatFlags.Left);
            PaintCaption(g, columns.Stock, y, "Stock", TextFormatFlags.Right);
            PaintCaption(g, columns.Suggested, y, "Suggested", TextFormatFlags.Right);
            PaintCaption(g, columns.Cost, y, "Unit cost", TextFormatFlags.Right);
            PaintCaption(g, columns.Estimated, y, "Est. cost", TextFormatFlags.Right);

            using (Pen rule = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(rule, 16f, y + ColumnHeight - 0.5f, Width - 16f, y + ColumnHeight - 0.5f);
            }
        }

        private static void PaintCaption(Graphics g, Rectangle bounds, int y, string text, TextFormatFlags align)
        {
            Rectangle row = new Rectangle(bounds.X, y, bounds.Width, ColumnHeight);

            TextRenderer.DrawText(
                g,
                text,
                Theme.CaptionFont,
                row,
                Theme.InkFaint,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void PaintItem(Graphics g, int y, RestockItem item, bool alternate)
        {
            Rectangle bounds = new Rectangle(0, y, Math.Max(10, Width), RowHeight);

            using (SolidBrush fill = new SolidBrush(alternate ? Theme.Sunken : Theme.Surface))
            {
                g.FillRectangle(fill, bounds);
            }

            ColumnRects columns = Columns();
            string unit = string.IsNullOrWhiteSpace(item.Unit) ? string.Empty : " " + item.Unit;

            PaintCell(g, columns.Product, y, item.ProductName, TextFormatFlags.Left, Theme.Ink);
            PaintCell(g, columns.Category, y, item.Category, TextFormatFlags.Left, Theme.InkMuted);
            PaintCell(
                g,
                columns.Stock,
                y,
                item.CurrentStock + unit,
                TextFormatFlags.Right,
                item.CurrentStock <= 0 ? Theme.Danger : Theme.Ink);
            PaintCell(
                g,
                columns.Suggested,
                y,
                "+" + item.SuggestedQuantity + unit,
                TextFormatFlags.Right,
                Theme.Primary);
            PaintCell(g, columns.Cost, y, Money.Format(item.CostPrice), TextFormatFlags.Right, Theme.InkMuted);
            PaintCell(g, columns.Estimated, y, Money.Format(item.EstimatedCost), TextFormatFlags.Right, Theme.Ink);

            using (Pen rule = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(rule, 16f, y + RowHeight - 0.5f, Width - 16f, y + RowHeight - 0.5f);
            }
        }

        private static void PaintCell(Graphics g, Rectangle bounds, int y, string text, TextFormatFlags align, Color ink)
        {
            Rectangle row = new Rectangle(bounds.X, y, bounds.Width, RowHeight);

            TextRenderer.DrawText(
                g,
                text,
                Theme.SubtitleFont,
                row,
                ink,
                align | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private ColumnRects Columns()
        {
            ColumnRects columns = new ColumnRects();

            int left = 16;
            int right = Math.Max(left + 80, Width - 16);
            int available = right - left;

            int product = (int)(available * 0.30);
            int category = (int)(available * 0.17);
            int stock = (int)(available * 0.11);
            int suggested = (int)(available * 0.12);
            int cost = (int)(available * 0.14);
            int estimated = Math.Max(60, available - product - category - stock - suggested - cost);

            columns.Product = new Rectangle(left, 0, product, RowHeight);
            columns.Category = new Rectangle(columns.Product.Right, 0, category, RowHeight);
            columns.Stock = new Rectangle(columns.Category.Right, 0, stock, RowHeight);
            columns.Suggested = new Rectangle(columns.Stock.Right, 0, suggested, RowHeight);
            columns.Cost = new Rectangle(columns.Suggested.Right, 0, cost, RowHeight);
            columns.Estimated = new Rectangle(columns.Cost.Right, 0, estimated, RowHeight);

            return columns;
        }

        private struct ColumnRects
        {
            public Rectangle Product;
            public Rectangle Category;
            public Rectangle Stock;
            public Rectangle Suggested;
            public Rectangle Cost;
            public Rectangle Estimated;
        }
    }
}
