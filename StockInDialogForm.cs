using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Records a delivery: increases stock, optionally links the product to the
    /// supplier and updates the product's cost price when it changed.
    /// </summary>
    internal sealed class StockInDialogForm : Form
    {
        private const int DialogWidth = 640;
        private const int DialogHeight = 590;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);
        private const int HalfWidth = (InnerWidth - 16) / 2;

        private readonly Product initialProduct;
        private readonly string performedBy;
        private readonly InventoryRepository repository = new InventoryRepository();
        private readonly ProductRepository productRepository = new ProductRepository();
        private readonly SupplierRepository supplierRepository = new SupplierRepository();
        private readonly List<Product> products = new List<Product>();
        private readonly List<Supplier> suppliers = new List<Supplier>();

        private SelectField productField;
        private FieldBox quantityField;
        private FieldBox costField;
        private SelectField supplierField;
        private DateField dateField;
        private TextAreaField noteField;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;
        private bool loading;

        public StockInDialogForm() : this(null, null)
        {
        }

        public StockInDialogForm(string performedBy) : this(null, performedBy)
        {
        }

        public StockInDialogForm(Product product, string performedBy)
        {
            initialProduct = product;
            this.performedBy = performedBy;

            BuildUi();
            LoadData();
        }

        /// <summary>Success text the inventory page shows after this dialog closes.</summary>
        public string SavedMessage { get; private set; }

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
            Text = "Stock In";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Record Stock In";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Add a delivery to your stock and keep the cost price current.";

            productField = new SelectField();
            productField.Caption = "Product";
            productField.Placeholder = "Choose a product";
            productField.SelectedIndexChanged += (s, e) => ProductChanged();

            quantityField = CreateField("Quantity received");
            quantityField.Input.TextAlign = HorizontalAlignment.Right;
            quantityField.Input.KeyPress += InputParsing.AllowInteger;

            costField = CreateField("Cost per unit");
            costField.Input.TextAlign = HorizontalAlignment.Right;
            costField.Input.KeyPress += InputParsing.AllowDecimal;

            supplierField = new SelectField();
            supplierField.Caption = "Supplier (optional)";
            supplierField.Placeholder = "No supplier";

            dateField = new DateField();
            dateField.Caption = "Delivery date";
            dateField.Value = DateTime.Today;
            dateField.MaxDate = DateTime.Today;

            noteField = new TextAreaField();
            noteField.Caption = "Note (optional)";
            noteField.Input.MaxLength = 500;

            feedback = new MessageStrip();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Add to stock";
            saveButton.Icon = AppIcon.Plus;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveStockIn();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            productField.SetBounds(Pad, 86, InnerWidth, SelectField.TotalHeight);
            quantityField.SetBounds(Pad, 160, HalfWidth, quantityField.CurrentTotalHeight);
            costField.SetBounds(Pad + HalfWidth + 16, 160, HalfWidth, costField.CurrentTotalHeight);
            supplierField.SetBounds(Pad, 234, HalfWidth, SelectField.TotalHeight);
            dateField.SetBounds(Pad + HalfWidth + 16, 234, HalfWidth, DateField.TotalHeight);
            noteField.SetBounds(Pad, 308, InnerWidth, noteField.CurrentTotalHeight);

            feedback.SetBounds(Pad, 424, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 110, 488, 110, 50);
            saveButton.SetBounds(DialogWidth - Pad - 110 - 12 - 160, 488, 160, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(productField);
            Controls.Add(quantityField);
            Controls.Add(costField);
            Controls.Add(supplierField);
            Controls.Add(dateField);
            Controls.Add(noteField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) =>
            {
                if (productField.SelectedItem == null)
                {
                    productField.Focus();
                }
                else
                {
                    quantityField.FocusInput();
                }
            };
        }

        private static FieldBox CreateField(string caption)
        {
            FieldBox field = new FieldBox(AppIcon.None, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private void LoadData()
        {
            loading = true;

            try
            {
                products.AddRange(productRepository.GetActive());

                List<string> names = new List<string>();
                for (int i = 0; i < products.Count; i++)
                {
                    names.Add(products[i].ProductName);
                }

                productField.SetItems(names);

                List<string> supplierNames = new List<string>();
                supplierNames.Add("No supplier");

                try
                {
                    suppliers.AddRange(supplierRepository.GetOptions());
                }
                catch (Exception)
                {
                    // Stock In still works without a supplier list.
                }

                for (int i = 0; i < suppliers.Count; i++)
                {
                    supplierNames.Add(suppliers[i].SupplierName);
                }

                supplierField.SetItems(supplierNames);
                supplierField.SelectedIndex = 0;

                if (initialProduct != null)
                {
                    productField.SelectItem(initialProduct.ProductName);
                }

                if (products.Count == 0)
                {
                    feedback.SetMessage(
                        MessageKind.Error,
                        "Add a product first, then record its Stock In here.");
                    saveButton.Enabled = false;
                }
            }
            catch (Exception ex)
            {
                feedback.SetMessage(MessageKind.Error, "Could not load products. " + ex.Message);
                saveButton.Enabled = false;
            }
            finally
            {
                loading = false;
            }

            if (productField.SelectedItem != null)
            {
                ProductChanged();
            }
        }

        private Product SelectedProduct
        {
            get
            {
                string name = productField.SelectedItem;

                if (string.IsNullOrEmpty(name))
                {
                    return null;
                }

                for (int i = 0; i < products.Count; i++)
                {
                    if (string.Equals(products[i].ProductName, name, StringComparison.CurrentCultureIgnoreCase))
                    {
                        return products[i];
                    }
                }

                return null;
            }
        }

        private Supplier SelectedSupplier
        {
            get
            {
                int index = supplierField.SelectedIndex - 1;

                return index >= 0 && index < suppliers.Count ? suppliers[index] : null;
            }
        }

        private void ProductChanged()
        {
            if (loading || feedback == null)
            {
                return;
            }

            Product product = SelectedProduct;

            if (product == null)
            {
                return;
            }

            costField.Text = product.CostPrice.ToString("0.00", CultureInfo.InvariantCulture);

            string unit = string.IsNullOrWhiteSpace(product.Unit) ? "units" : product.Unit;
            feedback.SetMessage(
                MessageKind.Info,
                "Current stock: " + product.CurrentStock + " " + unit +
                "  \u00B7  Selling price: " + Money.Format(product.SellingPrice));

            try
            {
                int? supplierId = supplierRepository.GetLastSupplierForProduct(product.ProductID);

                if (supplierId.HasValue)
                {
                    for (int i = 0; i < suppliers.Count; i++)
                    {
                        if (suppliers[i].SupplierID == supplierId.Value)
                        {
                            supplierField.SelectedIndex = i + 1;
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // The last supplier is a convenience; saving does not need it.
            }
        }

        private void SaveStockIn()
        {
            Product product = SelectedProduct;

            if (product == null)
            {
                feedback.SetMessage(MessageKind.Error, "Choose the product that arrived.");
                productField.Focus();
                return;
            }

            int quantity;

            if (!InputParsing.TryInt(quantityField.Text, out quantity) || quantity <= 0)
            {
                feedback.SetMessage(MessageKind.Error, "Enter a quantity greater than zero.");
                quantityField.FocusInput();
                return;
            }

            decimal cost;

            if (!InputParsing.TryMoney(costField.Text, out cost) || cost < 0m)
            {
                feedback.SetMessage(MessageKind.Error, "Enter a valid cost per unit.");
                costField.FocusInput();
                return;
            }

            if (cost > product.SellingPrice)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Cost is above the selling price of " + Money.Format(product.SellingPrice) +
                    ". Update the product's selling price first.");
                costField.FocusInput();
                return;
            }

            Supplier supplier = SelectedSupplier;

            StockInRequest request = new StockInRequest();
            request.ProductID = product.ProductID;
            request.Quantity = quantity;
            request.SupplierID = supplier == null ? (int?)null : supplier.SupplierID;
            request.CostPrice = cost;
            request.ReceivedOn = dateField.Value.Date;
            request.Note = noteField.Text.Trim();
            request.PerformedBy = performedBy;

            try
            {
                repository.StockIn(request);
            }
            catch (Exception ex)
            {
                feedback.SetMessage(MessageKind.Error, ex.Message);
                return;
            }

            string unit = string.IsNullOrWhiteSpace(product.Unit) ? "units" : product.Unit;

            SavedMessage = "Added " + quantity + " " + unit + " of " +
                           product.ProductName + " to stock.";

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
