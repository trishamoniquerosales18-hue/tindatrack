using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Add/edit product dialog. The same form handles both modes so the fields,
    /// validation and live profit preview always stay in sync.
    /// </summary>
    internal sealed class ProductDialogForm : Form
    {
        private const int DialogWidth = 620;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);
        private const int HalfWidth = (InnerWidth - 16) / 2;

        private readonly Product editing;
        private readonly string performedBy;
        private readonly ProductRepository repository = new ProductRepository();
        private readonly List<string> categories = new List<string>();
        private readonly List<string> units = new List<string>();

        private FieldBox nameField;
        private SelectField categoryField;
        private RoundedButton newCategoryButton;
        private SelectField unitField;
        private FieldBox costField;
        private FieldBox sellingField;
        private FieldBox stockField;
        private FieldBox reorderField;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public ProductDialogForm() : this(null, null)
        {
        }

        public ProductDialogForm(Product product) : this(product, null)
        {
        }

        public ProductDialogForm(string performedBy) : this(null, performedBy)
        {
        }

        public ProductDialogForm(Product product, string performedBy)
        {
            editing = product;
            this.performedBy = performedBy;

            BuildUi();
            LoadData();
        }

        /// <summary>Success text the products page shows after this dialog closes.</summary>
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
            Text = editing == null ? "Add product" : "Edit product";
            ClientSize = new Size(DialogWidth, 590);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = editing == null ? "Add a product" : "Edit product";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Set the price, stock and reorder level. You can change these anytime.";

            nameField = CreateField("Product name", AppIcon.Box);
            nameField.Input.MaxLength = 100;

            categoryField = new SelectField();
            categoryField.Caption = "Category";
            categoryField.Placeholder = "Choose a category";

            newCategoryButton = new RoundedButton();
            newCategoryButton.Variant = ButtonVariant.Ghost;
            newCategoryButton.Text = "New category";
            newCategoryButton.Icon = AppIcon.Plus;
            newCategoryButton.IconSize = 14;
            newCategoryButton.CornerRadius = Theme.RadiusField;
            newCategoryButton.Click += (s, e) => AddCategory();

            unitField = new SelectField();
            unitField.Caption = "Unit";
            unitField.Placeholder = "Choose a unit";

            costField = CreateField("Cost price", AppIcon.None);
            costField.Input.TextAlign = HorizontalAlignment.Right;
            costField.Input.KeyPress += AllowDecimal;

            sellingField = CreateField("Selling price", AppIcon.None);
            sellingField.Input.TextAlign = HorizontalAlignment.Right;
            sellingField.Input.KeyPress += AllowDecimal;

            stockField = CreateField(editing == null ? "Initial stock" : "Current stock", AppIcon.None);
            stockField.Input.TextAlign = HorizontalAlignment.Right;
            stockField.Input.KeyPress += AllowInteger;

            reorderField = CreateField("Reorder level", AppIcon.None);
            reorderField.Input.TextAlign = HorizontalAlignment.Right;
            reorderField.Input.KeyPress += AllowInteger;

            costField.TextChanged += (s, e) => UpdateProfit();
            sellingField.TextChanged += (s, e) => UpdateProfit();

            feedback = new MessageStrip();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Save product";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveProduct();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            nameField.SetBounds(Pad, 86, InnerWidth, nameField.CurrentTotalHeight);

            int categoryWidth = InnerWidth - 150;
            categoryField.SetBounds(Pad, 156, categoryWidth, SelectField.TotalHeight);
            newCategoryButton.SetBounds(
                Pad + categoryWidth + 10,
                156 + SelectField.CaptionHeight + SelectField.CaptionGap,
                140,
                SelectField.InputHeight);

            unitField.SetBounds(Pad, 226, InnerWidth, SelectField.TotalHeight);

            costField.SetBounds(Pad, 296, HalfWidth, costField.CurrentTotalHeight);
            sellingField.SetBounds(Pad + HalfWidth + 16, 296, HalfWidth, sellingField.CurrentTotalHeight);

            stockField.SetBounds(Pad, 366, HalfWidth, stockField.CurrentTotalHeight);
            reorderField.SetBounds(Pad + HalfWidth + 16, 366, HalfWidth, reorderField.CurrentTotalHeight);

            feedback.SetBounds(Pad, 436, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 120, 516, 120, 50);
            saveButton.SetBounds(DialogWidth - Pad - 120 - 12 - 168, 516, 168, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(nameField);
            Controls.Add(categoryField);
            Controls.Add(newCategoryButton);
            Controls.Add(unitField);
            Controls.Add(costField);
            Controls.Add(sellingField);
            Controls.Add(stockField);
            Controls.Add(reorderField);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => nameField.FocusInput();
        }

        private static FieldBox CreateField(string caption, AppIcon icon)
        {
            FieldBox field = new FieldBox(icon, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private void LoadData()
        {
            AddDefaults(categories, new[]
            {
                "Beverages", "Snacks", "Canned Goods", "Instant Noodles",
                "Toiletries", "Household", "Frozen", "School Supplies", "Others"
            });

            AddDefaults(units, new[]
            {
                "Piece", "Pack", "Bottle", "Sachet", "Can", "Box", "Dozen",
                "Bundle", "Kilogram", "Gram", "Liter", "Milliliter", "Tray"
            });

            try
            {
                foreach (string category in repository.GetCategories())
                {
                    AddUnique(categories, category);
                }
            }
            catch (Exception)
            {
                // The defaults still let the dialog work if the database is down.
            }

            categories.Sort(StringComparer.CurrentCultureIgnoreCase);
            units.Sort(StringComparer.CurrentCultureIgnoreCase);

            categoryField.SetItems(categories);
            unitField.SetItems(units);

            if (editing == null)
            {
                reorderField.Text = "5";
                stockField.Text = "0";
                UpdateProfit();
                return;
            }

            nameField.Text = editing.ProductName;
            costField.Text = editing.CostPrice.ToString("0.00", CultureInfo.InvariantCulture);
            sellingField.Text = editing.SellingPrice.ToString("0.00", CultureInfo.InvariantCulture);
            stockField.Text = editing.CurrentStock.ToString(CultureInfo.InvariantCulture);
            reorderField.Text = editing.ReorderLevel.ToString(CultureInfo.InvariantCulture);

            if (!string.IsNullOrWhiteSpace(editing.Category))
            {
                AddUnique(categories, editing.Category);
                categories.Sort(StringComparer.CurrentCultureIgnoreCase);
                categoryField.SetItems(categories);
                categoryField.SelectItem(editing.Category);
            }

            if (!string.IsNullOrWhiteSpace(editing.Unit))
            {
                AddUnique(units, editing.Unit);
                units.Sort(StringComparer.CurrentCultureIgnoreCase);
                unitField.SetItems(units);
                unitField.SelectItem(editing.Unit);
            }

            UpdateProfit();
        }

        private static void AddDefaults(List<string> target, string[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                AddUnique(target, values[i]);
            }
        }

        private static void AddUnique(List<string> target, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string trimmed = value.Trim();

            for (int i = 0; i < target.Count; i++)
            {
                if (string.Equals(target[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            target.Add(trimmed);
        }

        private void AddCategory()
        {
            string value = ConfirmDialogForm.Prompt(
                this,
                "New category",
                "What should this category be called?",
                null);

            if (value == null)
            {
                return;
            }

            AddUnique(categories, value);
            categories.Sort(StringComparer.CurrentCultureIgnoreCase);
            categoryField.SetItems(categories);
            categoryField.SelectItem(value.Trim());
        }

        private void UpdateProfit()
        {
            if (feedback == null || saveButton == null)
            {
                return;
            }

            decimal cost;
            decimal selling;

            bool hasCost = TryMoney(costField.Text, out cost);
            bool hasSelling = TryMoney(sellingField.Text, out selling);

            if (!hasCost || !hasSelling)
            {
                feedback.SetMessage(
                    MessageKind.Info,
                    "Set cost and selling price to preview your profit per unit.");
                saveButton.Enabled = true;
                return;
            }

            if (selling < cost)
            {
                feedback.SetMessage(
                    MessageKind.Error,
                    "Selling price is below cost by " + Money.Format(cost - selling) +
                    ". Raise it to save.");
                saveButton.Enabled = false;
                return;
            }

            decimal profit = selling - cost;
            decimal percent = cost > 0m ? (profit / cost) * 100m : 0m;

            feedback.SetMessage(
                MessageKind.Success,
                "Profit per unit: " + Money.Format(profit) +
                " (" + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%).");

            saveButton.Enabled = true;
        }

        private void SaveProduct()
        {
            string name = nameField.Text.Trim();

            if (name.Length == 0)
            {
                ShowError("Give the product a name.", nameField);
                return;
            }

            if (categoryField.SelectedItem == null)
            {
                ShowError("Choose a category for this product.", categoryField);
                return;
            }

            if (unitField.SelectedItem == null)
            {
                ShowError("Choose the unit you sell this product in.", unitField);
                return;
            }

            decimal cost;
            decimal selling;

            if (!TryMoney(costField.Text, out cost) || cost < 0m)
            {
                ShowError("Enter a valid cost price.", costField);
                return;
            }

            if (!TryMoney(sellingField.Text, out selling) || selling <= 0m)
            {
                ShowError("Enter a selling price greater than zero.", sellingField);
                return;
            }

            if (selling < cost)
            {
                ShowError("Selling price cannot be below the cost price.", sellingField);
                return;
            }

            int stock;
            int reorder;

            if (!TryInt(stockField.Text, out stock) || stock < 0)
            {
                ShowError("Enter a valid stock count.", stockField);
                return;
            }

            if (!TryInt(reorderField.Text, out reorder) || reorder < 0)
            {
                ShowError("Enter a valid reorder level.", reorderField);
                return;
            }

            int excludeId = editing == null ? 0 : editing.ProductID;

            try
            {
                if (repository.NameExists(name, excludeId))
                {
                    ShowError("A product with that name already exists.", nameField);
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowError("Could not check the product name. " + ex.Message, null);
                return;
            }

            Product product = new Product();
            product.ProductID = editing == null ? 0 : editing.ProductID;
            product.ProductName = name;
            product.Category = categoryField.SelectedItem;
            product.Unit = unitField.SelectedItem;
            product.CostPrice = cost;
            product.SellingPrice = selling;
            product.CurrentStock = stock;
            product.ReorderLevel = reorder;

            try
            {
                if (editing == null)
                {
                    repository.Insert(product, performedBy);
                    SavedMessage = name + " added to your products.";
                }
                else
                {
                    repository.Update(product, performedBy);
                    SavedMessage = name + " updated.";
                }
            }
            catch (Exception ex)
            {
                ShowError("Could not save product. " + ex.Message, null);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowError(string text, Control focus)
        {
            feedback.SetMessage(MessageKind.Error, text);

            if (focus == null)
            {
                return;
            }

            FieldBox field = focus as FieldBox;
            if (field != null)
            {
                field.FocusInput();
                return;
            }

            focus.Focus();
        }

        private static bool TryMoney(string text, out decimal value)
        {
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
                || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryInt(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value)
                || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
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

        private static void AllowInteger(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            e.Handled = true;
        }
    }
}
