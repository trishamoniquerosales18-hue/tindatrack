using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Add/edit supplier dialog. Contact details and the products the supplier
    /// carries are saved together so the supplier detail view is always accurate.
    /// </summary>
    internal sealed class SupplierDialogForm : Form
    {
        private const int DialogWidth = 640;
        private const int DialogHeight = 640;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);
        private const int HalfWidth = (InnerWidth - 16) / 2;

        private readonly Supplier editing;
        private readonly SupplierRepository repository = new SupplierRepository();
        private readonly ProductRepository productRepository = new ProductRepository();
        private readonly List<Product> allProducts = new List<Product>();
        private readonly List<int> selectedProductIds = new List<int>();

        private FieldBox nameField;
        private FieldBox contactField;
        private FieldBox phoneField;
        private FieldBox addressField;
        private TextAreaField notesField;
        private RoundedButton chooseProductsButton;
        private Label lblProducts;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;

        public SupplierDialogForm() : this(null)
        {
        }

        public SupplierDialogForm(Supplier supplier)
        {
            editing = supplier;

            BuildUi();
            LoadData();
        }

        /// <summary>Success text the suppliers page shows after this dialog closes.</summary>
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
            Text = editing == null ? "Add supplier" : "Edit supplier";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = editing == null ? "Add a supplier" : "Edit supplier";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Keep the contact details and products you buy from them in one place.";

            nameField = CreateField("Supplier name");
            nameField.Input.MaxLength = 100;

            contactField = CreateField("Contact person (optional)");
            contactField.Input.MaxLength = 100;

            phoneField = CreateField("Phone number (optional)");
            phoneField.Input.MaxLength = 14;
            phoneField.Input.KeyPress += PhoneKeyPress;

            addressField = CreateField("Address (optional)");
            addressField.Input.MaxLength = 200;

            notesField = new TextAreaField();
            notesField.Caption = "Notes (optional)";
            notesField.Input.MaxLength = 500;

            Label productsTitle = new Label();
            productsTitle.AutoSize = false;
            productsTitle.BackColor = Color.Transparent;
            productsTitle.Font = Theme.FieldLabelFont;
            productsTitle.ForeColor = Theme.InkMuted;
            productsTitle.TextAlign = ContentAlignment.MiddleLeft;
            productsTitle.Text = "Products supplied";

            chooseProductsButton = new RoundedButton();
            chooseProductsButton.Variant = ButtonVariant.Secondary;
            chooseProductsButton.Text = "Choose products";
            chooseProductsButton.Icon = AppIcon.Box;
            chooseProductsButton.IconSize = 15;
            chooseProductsButton.CornerRadius = Theme.RadiusField;
            chooseProductsButton.Click += (s, e) => ChooseProducts();

            lblProducts = new Label();
            lblProducts.AutoSize = false;
            lblProducts.BackColor = Color.Transparent;
            lblProducts.Font = Theme.CaptionFont;
            lblProducts.ForeColor = Theme.InkMuted;
            lblProducts.TextAlign = ContentAlignment.TopLeft;
            lblProducts.UseMnemonic = false;

            feedback = new MessageStrip();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = "Save supplier";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveSupplier();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            nameField.SetBounds(Pad, 86, InnerWidth, nameField.CurrentTotalHeight);
            contactField.SetBounds(Pad, 156, HalfWidth, contactField.CurrentTotalHeight);
            phoneField.SetBounds(Pad + HalfWidth + 16, 156, HalfWidth, phoneField.CurrentTotalHeight);
            addressField.SetBounds(Pad, 226, InnerWidth, addressField.CurrentTotalHeight);
            notesField.SetBounds(Pad, 296, InnerWidth, notesField.CurrentTotalHeight);

            productsTitle.SetBounds(Pad, 410, 220, 22);
            chooseProductsButton.SetBounds(
                DialogWidth - Pad - 176,
                400,
                176,
                40);
            lblProducts.SetBounds(Pad, 440, InnerWidth, 56);

            feedback.SetBounds(Pad, 506, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 120, 566, 120, 50);
            saveButton.SetBounds(DialogWidth - Pad - 120 - 12 - 168, 566, 168, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(nameField);
            Controls.Add(contactField);
            Controls.Add(phoneField);
            Controls.Add(addressField);
            Controls.Add(notesField);
            Controls.Add(productsTitle);
            Controls.Add(chooseProductsButton);
            Controls.Add(lblProducts);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => nameField.FocusInput();
        }

        private static FieldBox CreateField(string caption)
        {
            FieldBox field = new FieldBox(AppIcon.None, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private static void PhoneKeyPress(object sender, KeyPressEventArgs e)
        {
            TextBox box = sender as TextBox;

            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            if (e.KeyChar == '+' && box != null && box.SelectionStart == 0 &&
                box.Text.IndexOf('+') < 0)
            {
                return;
            }

            e.Handled = true;
        }

        private void LoadData()
        {
            try
            {
                allProducts.AddRange(productRepository.GetActive());
            }
            catch (Exception)
            {
                // The dialog still saves the supplier if the product list fails.
            }

            if (editing == null)
            {
                UpdateProductsLabel();
                return;
            }

            nameField.Text = editing.SupplierName;
            contactField.Text = editing.ContactPerson;
            phoneField.Text = editing.Phone;
            addressField.Text = editing.Address;
            notesField.Text = editing.Notes;

            try
            {
                selectedProductIds.AddRange(repository.GetProductIdsForSupplier(editing.SupplierID));
            }
            catch (Exception)
            {
                // Fall back to no linked products; the picker still works.
            }

            UpdateProductsLabel();
        }

        private void ChooseProducts()
        {
            using (ProductPickerDialog picker = new ProductPickerDialog(selectedProductIds))
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                selectedProductIds.Clear();
                selectedProductIds.AddRange(picker.SelectedProductIds);
                UpdateProductsLabel();
            }
        }

        private void UpdateProductsLabel()
        {
            if (lblProducts == null)
            {
                return;
            }

            if (selectedProductIds.Count == 0)
            {
                lblProducts.Text = "No products linked yet. Choose the products this supplier delivers.";
                return;
            }

            List<string> names = new List<string>();

            for (int i = 0; i < selectedProductIds.Count; i++)
            {
                Product product = FindProduct(selectedProductIds[i]);

                if (product != null)
                {
                    names.Add(product.ProductName);
                }
            }

            if (names.Count == 0)
            {
                lblProducts.Text = selectedProductIds.Count == 1
                    ? "1 product linked."
                    : selectedProductIds.Count + " products linked.";
                return;
            }

            names.Sort(StringComparer.CurrentCultureIgnoreCase);
            string list = string.Join(", ", names.ToArray());

            if (list.Length > 150)
            {
                list = list.Substring(0, 147) + "...";
            }

            lblProducts.Text = names.Count == 1
                ? "1 product: " + list
                : names.Count + " products: " + list;
        }

        private Product FindProduct(int productId)
        {
            for (int i = 0; i < allProducts.Count; i++)
            {
                if (allProducts[i].ProductID == productId)
                {
                    return allProducts[i];
                }
            }

            return null;
        }

        private void SaveSupplier()
        {
            string name = nameField.Text.Trim();

            if (name.Length == 0)
            {
                ShowError("Give the supplier a name.", nameField);
                return;
            }

            int excludeId = editing == null ? 0 : editing.SupplierID;

            try
            {
                if (repository.NameExists(name, excludeId))
                {
                    ShowError("A supplier with that name already exists.", nameField);
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowError("Could not check the supplier name. " + ex.Message, null);
                return;
            }

            string phone = string.Empty;

            if (!string.IsNullOrWhiteSpace(phoneField.Text))
            {
                if (!PhoneHelper.TryNormalize(phoneField.Text, out phone))
                {
                    ShowError("Enter a valid PH phone number, like 09171234567.", phoneField);
                    return;
                }
            }

            Supplier supplier = new Supplier();
            supplier.SupplierID = editing == null ? 0 : editing.SupplierID;
            supplier.SupplierName = name;
            supplier.ContactPerson = contactField.Text.Trim();
            supplier.Phone = phone;
            supplier.Address = addressField.Text.Trim();
            supplier.Notes = notesField.Text.Trim();
            supplier.IsActive = editing == null || editing.IsActive;

            try
            {
                int supplierId;

                if (editing == null)
                {
                    supplierId = repository.Insert(supplier);
                    SavedMessage = name + " added to your suppliers.";
                }
                else
                {
                    repository.Update(supplier);
                    supplierId = editing.SupplierID;
                    SavedMessage = name + " updated.";
                }

                repository.SetProducts(supplierId, selectedProductIds);
            }
            catch (Exception ex)
            {
                ShowError("Could not save the supplier. " + ex.Message, null);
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
    }
}
