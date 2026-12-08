using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Admin-only Settings page. The Users card is the single place to add
    /// staff accounts, change roles, reset passwords and deactivate people.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class SettingsForm : Form
    {
        private const int PagePad = 24;

        private readonly UserRepository repository = new UserRepository();
        private readonly List<User> allUsers = new List<User>();
        private readonly string currentUsername;

        private Label lblTitle;
        private Label lblSubtitle;
        private RoundedButton btnAddUser;
        private MessageStrip message;
        private CardSurface listCard;
        private Label lblListTitle;
        private Label lblListCount;
        private Label lblEmpty;
        private DataGridView grid;
        private DataGridViewTextBoxColumn colUsername;
        private DataGridViewTextBoxColumn colRole;
        private DataGridViewTextBoxColumn colStatus;
        private DataGridViewTextBoxColumn colCreated;
        private DataGridViewTextBoxColumn colActions;

        private int hoverRow = -1;
        private int hoverAction = -1;
        private bool loading;

        public SettingsForm() : this(null)
        {
        }

        public SettingsForm(string currentUsername)
        {
            this.currentUsername = currentUsername;

            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                LayoutPage();
                ReloadUsers();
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
            lblTitle.Text = "Settings";

            lblSubtitle = new Label();
            lblSubtitle.AutoSize = false;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = Theme.SubtitleFont;
            lblSubtitle.ForeColor = Theme.InkMuted;
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;
            lblSubtitle.Text = "Manage who can sign in and what they are allowed to do.";

            btnAddUser = new RoundedButton();
            btnAddUser.Variant = ButtonVariant.Primary;
            btnAddUser.Icon = AppIcon.Plus;
            btnAddUser.IconSize = 16;
            btnAddUser.Text = "Add user";
            btnAddUser.CornerRadius = Theme.RadiusButton;
            btnAddUser.Click += (s, e) => AddUser();

            message = new MessageStrip();
            message.Clear();

            listCard = new CardSurface();

            lblListTitle = new Label();
            lblListTitle.AutoSize = false;
            lblListTitle.BackColor = Color.Transparent;
            lblListTitle.Font = Theme.CardTitleFont;
            lblListTitle.ForeColor = Theme.Ink;
            lblListTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblListTitle.Text = "Users";

            lblListCount = new Label();
            lblListCount.AutoSize = false;
            lblListCount.BackColor = Color.Transparent;
            lblListCount.Font = Theme.CaptionFont;
            lblListCount.ForeColor = Theme.InkMuted;
            lblListCount.TextAlign = ContentAlignment.TopLeft;

            grid = new DataGridView();
            grid.Name = "gridUsers";
            ProductGridStyler.Style(grid);

            colUsername = new DataGridViewTextBoxColumn();
            colUsername.Name = "colUsername";
            colUsername.HeaderText = "Username";
            colUsername.FillWeight = 28;
            colUsername.MinimumWidth = 150;
            colUsername.SortMode = DataGridViewColumnSortMode.NotSortable;

            colRole = new DataGridViewTextBoxColumn();
            colRole.Name = "colRole";
            colRole.HeaderText = "Role";
            colRole.FillWeight = 14;
            colRole.MinimumWidth = 90;
            colRole.SortMode = DataGridViewColumnSortMode.NotSortable;

            colStatus = new DataGridViewTextBoxColumn();
            colStatus.Name = "colStatus";
            colStatus.HeaderText = "Status";
            colStatus.FillWeight = 14;
            colStatus.MinimumWidth = 90;
            colStatus.SortMode = DataGridViewColumnSortMode.NotSortable;

            colCreated = new DataGridViewTextBoxColumn();
            colCreated.Name = "colCreated";
            colCreated.HeaderText = "Created";
            colCreated.FillWeight = 20;
            colCreated.MinimumWidth = 110;
            colCreated.SortMode = DataGridViewColumnSortMode.NotSortable;

            colActions = new DataGridViewTextBoxColumn();
            colActions.Name = "colActions";
            colActions.HeaderText = string.Empty;
            colActions.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colActions.Width = 144;
            colActions.SortMode = DataGridViewColumnSortMode.NotSortable;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colUsername, colRole, colStatus, colCreated, colActions
            });

            grid.CellPainting += GridCellPainting;
            grid.CellMouseEnter += GridCellMouseEnter;
            grid.CellMouseLeave += GridCellMouseLeave;
            grid.CellMouseClick += GridCellMouseClick;
            grid.CellDoubleClick += GridCellDoubleClick;

            lblEmpty = new Label();
            lblEmpty.AutoSize = false;
            lblEmpty.BackColor = Theme.Surface;
            lblEmpty.Font = Theme.SubtitleFont;
            lblEmpty.ForeColor = Theme.InkMuted;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.UseMnemonic = false;
            lblEmpty.Text = "No users yet.";
            lblEmpty.Visible = false;

            listCard.Controls.Add(grid);
            listCard.Controls.Add(lblListTitle);
            listCard.Controls.Add(lblListCount);
            listCard.Controls.Add(lblEmpty);

            Controls.Add(listCard);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(btnAddUser);
            Controls.Add(message);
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
            btnAddUser.SetBounds(width - PagePad - 150, 22, 150, 44);

            message.SetBounds(PagePad, 90, inner, 44);

            int listTop = 90 + (message.Visible ? message.Height + 12 : 0);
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

            lblEmpty.SetBounds(
                20,
                gridTop,
                Math.Max(120, listCard.Width - 40),
                Math.Max(40, listCard.Height - gridTop - 20));
        }

        // --- data -------------------------------------------------------------

        private void ReloadUsers()
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                allUsers.Clear();
                allUsers.AddRange(repository.GetAll());
                ApplyFilter();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not load users. " + ex.Message);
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

            grid.Rows.Clear();

            for (int i = 0; i < allUsers.Count; i++)
            {
                User user = allUsers[i];

                int index = grid.Rows.Add(
                    user.Username,
                    user.RoleLabel,
                    user.StatusLabel,
                    user.CreatedAt.ToString("MMM d, yyyy"),
                    string.Empty);

                grid.Rows[index].Tag = user;
            }

            lblListCount.Text = allUsers.Count == 1
                ? "1 account"
                : allUsers.Count + " accounts";

            lblEmpty.Visible = allUsers.Count == 0;
            grid.Visible = allUsers.Count > 0;

            hoverRow = -1;
            hoverAction = -1;
        }

        // --- actions ----------------------------------------------------------

        private void AddUser()
        {
            using (UserDialogForm dialog = new UserDialogForm(null, currentUsername))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadUsers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void EditUser(User user)
        {
            using (UserDialogForm dialog = new UserDialogForm(user, currentUsername))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadUsers();
                message.SetMessage(MessageKind.Success, dialog.SavedMessage);
                LayoutPage();
            }
        }

        private void ResetPassword(User user)
        {
            using (ResetPasswordDialog dialog = new ResetPasswordDialog(user))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                ReloadUsers();
                message.SetMessage(
                    MessageKind.Success,
                    "Password reset for " + user.Username + ".");
                LayoutPage();
            }
        }

        private void DeleteUser(User user)
        {
            string prompt = "Delete the account \"" + user.Username + "\"? " +
                            "They will no longer be able to sign in.";

            if (!ConfirmDialogForm.Confirm(this, "Delete user", prompt, "Delete", true))
            {
                return;
            }

            try
            {
                repository.Delete(user.UserID);
                ReloadUsers();
                message.SetMessage(MessageKind.Success, user.Username + " deleted.");
                LayoutPage();
            }
            catch (InvalidOperationException ex)
            {
                message.SetMessage(MessageKind.Error, ex.Message);
                LayoutPage();
            }
            catch (Exception ex)
            {
                message.SetMessage(MessageKind.Error, "Could not delete the user. " + ex.Message);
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

            User user = grid.Rows[e.RowIndex].Tag as User;
            if (user == null)
            {
                return;
            }

            int action = ActionAt(
                e.ColumnIndex,
                e.RowIndex,
                grid.PointToClient(Cursor.Position));

            if (action == 0)
            {
                EditUser(user);
            }
            else if (action == 1)
            {
                ResetPassword(user);
            }
            else
            {
                DeleteUser(user);
            }
        }

        private void GridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == colActions.Index)
            {
                return;
            }

            User user = grid.Rows[e.RowIndex].Tag as User;
            if (user != null)
            {
                EditUser(user);
            }
        }

        private int ActionAt(int columnIndex, int rowIndex, Point location)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(columnIndex, rowIndex, false);

            if (cell.Width <= 0)
            {
                return 0;
            }

            int relative = location.X - cell.X;

            if (relative < cell.Width / 3)
            {
                return 0;
            }

            return relative < (cell.Width * 2) / 3 ? 1 : 2;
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

            bool isRole = e.ColumnIndex == colRole.Index;
            bool isStatus = e.ColumnIndex == colStatus.Index;
            bool isActions = e.ColumnIndex == colActions.Index;

            if (!isRole && !isStatus && !isActions)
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

            if (isRole)
            {
                string role = Convert.ToString(e.Value);
                bool admin = UserRoles.IsAdmin(role);

                ProductGridStyler.PaintPill(
                    e.Graphics,
                    e.CellBounds,
                    role,
                    admin ? Theme.PrimaryTint : Theme.Sunken,
                    admin ? Theme.Primary : Theme.InkMuted);
            }
            else if (isStatus)
            {
                string status = Convert.ToString(e.Value);
                bool active = status == "Active";

                ProductGridStyler.PaintPill(
                    e.Graphics,
                    e.CellBounds,
                    status,
                    active ? Theme.SuccessTint : Theme.Sunken,
                    active ? Theme.Success : Theme.InkMuted);
            }
            else
            {
                const int button = 28;
                const int gap = 6;
                int total = (button * 3) + (gap * 2);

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
                    AppIcon.Lock,
                    Theme.InkMuted,
                    Theme.Sunken,
                    hoverAction == 1);

                ProductGridStyler.PaintIconButton(
                    e.Graphics,
                    new Rectangle(x + ((button + gap) * 2), y, button, button),
                    AppIcon.Trash,
                    Theme.Danger,
                    Theme.DangerTint,
                    hoverAction == 2);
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

    /// <summary>Add/edit user dialog used by Settings &gt; Users.</summary>
    internal sealed class UserDialogForm : Form
    {
        private const int DialogWidth = 520;
        private const int DialogHeight = 590;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly User editing;
        private readonly string currentUsername;
        private readonly UserRepository repository = new UserRepository();

        private FieldBox usernameField;
        private SelectField roleField;
        private FieldBox passwordField;
        private FieldBox confirmField;
        private RoundedButton activeToggle;
        private MessageStrip feedback;
        private RoundedButton saveButton;
        private RoundedButton cancelButton;
        private bool isActive = true;

        public UserDialogForm(User user, string currentUsername)
        {
            editing = user;
            this.currentUsername = currentUsername;
            isActive = user == null || user.IsActive;

            BuildUi();
            LoadData();
        }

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
            Text = editing == null ? "Add user" : "Edit user";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = editing == null ? "Add a user" : "Edit user";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = editing == null
                ? "Choose a username, a temporary password and a role."
                : "Change the role, reset the password or deactivate this account.";

            usernameField = CreateField("Username");
            usernameField.Input.MaxLength = 50;

            roleField = new SelectField();
            roleField.Caption = "Role";
            roleField.SetItems(UserRoles.All);
            roleField.SelectItem(UserRoles.Staff);

            passwordField = CreateField(
                editing == null ? "Password (at least 8 characters)" : "New password (leave blank to keep)");
            passwordField.Input.MaxLength = 128;

            confirmField = CreateField("Confirm password");
            confirmField.Input.MaxLength = 128;

            activeToggle = new RoundedButton();
            activeToggle.Variant = ButtonVariant.Chip;
            activeToggle.CornerRadius = 18;
            activeToggle.Click += (s, e) => ToggleActive();

            feedback = new MessageStrip();

            cancelButton = new RoundedButton();
            cancelButton.Variant = ButtonVariant.Secondary;
            cancelButton.Text = "Cancel";
            cancelButton.CornerRadius = Theme.RadiusButton;
            cancelButton.DialogResult = DialogResult.Cancel;

            saveButton = new RoundedButton();
            saveButton.Variant = ButtonVariant.Primary;
            saveButton.Text = editing == null ? "Add user" : "Save changes";
            saveButton.Icon = AppIcon.Check;
            saveButton.IconSize = 16;
            saveButton.CornerRadius = Theme.RadiusButton;
            saveButton.Click += (s, e) => SaveUser();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            usernameField.SetBounds(Pad, 88, InnerWidth, usernameField.CurrentTotalHeight);
            roleField.SetBounds(Pad, 158, InnerWidth, roleField.Height);
            passwordField.SetBounds(Pad, 228, InnerWidth, passwordField.CurrentTotalHeight);
            confirmField.SetBounds(Pad, 298, InnerWidth, confirmField.CurrentTotalHeight);

            activeToggle.SetBounds(Pad, 374, 132, 36);

            feedback.SetBounds(Pad, 424, InnerWidth, 44);

            cancelButton.SetBounds(DialogWidth - Pad - 120, 516, 120, 50);
            saveButton.SetBounds(DialogWidth - Pad - 120 - 12 - 168, 516, 168, 50);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(usernameField);
            Controls.Add(roleField);
            Controls.Add(passwordField);
            Controls.Add(confirmField);
            Controls.Add(activeToggle);
            Controls.Add(feedback);
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Shown += (s, e) => usernameField.FocusInput();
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
            UpdateActiveToggle();

            if (editing == null)
            {
                return;
            }

            usernameField.Text = editing.Username;
            roleField.SelectItem(editing.RoleLabel);
        }

        private void ToggleActive()
        {
            isActive = !isActive;
            UpdateActiveToggle();
        }

        private void UpdateActiveToggle()
        {
            activeToggle.Text = isActive ? "Active" : "Inactive";
            activeToggle.Icon = isActive ? AppIcon.Check : AppIcon.Lock;
            activeToggle.IconSize = 14;
            activeToggle.Active = isActive;
        }

        private void SaveUser()
        {
            string username = usernameField.Text.Trim();
            string role = roleField.SelectedItem;
            string password = passwordField.Text;
            string confirm = confirmField.Text;

            if (username.Length < 3)
            {
                ShowError("Usernames need at least 3 characters.", usernameField);
                return;
            }

            if (!UserRoles.IsValid(role))
            {
                roleField.IsInvalid = true;
                ShowError("Choose Admin or Staff.", null);
                return;
            }

            bool passwordRequired = editing == null;

            // An Admin must not switch off the account they are signed in with;
            // it looks like a crash even though the last-Admin guard is intact.
            if (editing != null && !isActive &&
                string.Equals(editing.Username, currentUsername, StringComparison.OrdinalIgnoreCase))
            {
                ShowError("You can't deactivate the account you're signed in with.", null);
                return;
            }

            if ((passwordRequired || password.Length > 0) && password.Length < 8)
            {
                ShowError("Passwords need at least 8 characters.", passwordField);
                return;
            }

            if ((passwordRequired || password.Length > 0) && password != confirm)
            {
                ShowError("Those passwords don't match yet.", confirmField);
                return;
            }

            User user = new User();
            user.UserID = editing == null ? 0 : editing.UserID;
            user.Username = username;
            user.Role = UserRoles.Normalize(role);
            user.IsActive = isActive;

            try
            {
                if (editing == null)
                {
                    repository.Insert(user, password);
                    SavedMessage = "User " + username + " added.";
                }
                else
                {
                    repository.Update(user);

                    if (password.Length > 0)
                    {
                        repository.ResetPassword(editing.UserID, password);
                    }

                    SavedMessage = "User " + username + " updated.";
                }
            }
            catch (InvalidOperationException ex)
            {
                ShowError(ex.Message, null);
                return;
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2627 || ex.Number == 2601)
                {
                    ShowError("That username is already taken. Try another one.", usernameField);
                }
                else
                {
                    ShowError("Could not save the user. " + ex.Message, null);
                }

                return;
            }
            catch (Exception ex)
            {
                ShowError("Could not save the user. " + ex.Message, null);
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

    /// <summary>Admin-only password reset dialog.</summary>
    internal sealed class ResetPasswordDialog : Form
    {
        private const int DialogWidth = 480;
        private const int DialogHeight = 420;
        private const int Pad = 24;
        private const int InnerWidth = DialogWidth - (Pad * 2);

        private readonly User user;
        private readonly UserRepository repository = new UserRepository();

        private FieldBox passwordField;
        private FieldBox confirmField;
        private MessageStrip feedback;

        public ResetPasswordDialog(User user)
        {
            this.user = user;
            BuildUi();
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
            Text = "Reset password";
            ClientSize = new Size(DialogWidth, DialogHeight);
            DoubleBuffered = true;

            Label title = new Label();
            title.AutoSize = false;
            title.BackColor = Color.Transparent;
            title.Font = Theme.GreetingFont;
            title.ForeColor = Theme.Ink;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Text = "Reset password";

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.BackColor = Color.Transparent;
            subtitle.Font = Theme.SubtitleFont;
            subtitle.ForeColor = Theme.InkMuted;
            subtitle.TextAlign = ContentAlignment.TopLeft;
            subtitle.Text = "Set a new password for " + user.Username + ".";

            passwordField = CreateField("New password (at least 8 characters)");
            confirmField = CreateField("Confirm new password");

            feedback = new MessageStrip();

            RoundedButton cancel = new RoundedButton();
            cancel.Variant = ButtonVariant.Secondary;
            cancel.Text = "Cancel";
            cancel.CornerRadius = Theme.RadiusButton;
            cancel.DialogResult = DialogResult.Cancel;

            RoundedButton save = new RoundedButton();
            save.Variant = ButtonVariant.Primary;
            save.Text = "Reset password";
            save.Icon = AppIcon.Check;
            save.IconSize = 16;
            save.CornerRadius = Theme.RadiusButton;
            save.Click += (s, e) => Save();

            title.SetBounds(Pad, 20, InnerWidth, 32);
            subtitle.SetBounds(Pad + 1, 56, InnerWidth, 20);

            passwordField.SetBounds(Pad, 94, InnerWidth, passwordField.CurrentTotalHeight);
            confirmField.SetBounds(Pad, 164, InnerWidth, confirmField.CurrentTotalHeight);
            feedback.SetBounds(Pad, 240, InnerWidth, 44);

            cancel.SetBounds(DialogWidth - Pad - 100, 330, 100, 46);
            save.SetBounds(DialogWidth - Pad - 100 - 12 - 160, 330, 160, 46);

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(passwordField);
            Controls.Add(confirmField);
            Controls.Add(feedback);
            Controls.Add(cancel);
            Controls.Add(save);

            AcceptButton = save;
            CancelButton = cancel;

            Shown += (s, e) => passwordField.FocusInput();
        }

        private static FieldBox CreateField(string caption)
        {
            FieldBox field = new FieldBox(AppIcon.None, false);
            field.Compact = true;
            field.Caption = caption;

            return field;
        }

        private void Save()
        {
            string password = passwordField.Text;
            string confirm = confirmField.Text;

            if (password.Length < 8)
            {
                feedback.SetMessage(MessageKind.Error, "Passwords need at least 8 characters.");
                passwordField.FocusInput();
                return;
            }

            if (password != confirm)
            {
                feedback.SetMessage(MessageKind.Error, "Those passwords don't match yet.");
                confirmField.FocusInput();
                return;
            }

            try
            {
                repository.ResetPassword(user.UserID, password);
            }
            catch (Exception ex)
            {
                feedback.SetMessage(MessageKind.Error, "Could not reset the password. " + ex.Message);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
