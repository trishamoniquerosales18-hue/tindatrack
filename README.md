# TindaTrack

A Windows Forms sari-sari store management app (.NET Framework 4.7.2) with a
dashboard, product inventory, suppliers, stock movements, point of sale, utang
tracking, reports, and user accounts.

## Requirements

- Windows
- Visual Studio 2022/2026 (or MSBuild) with the .NET Framework 4.7.2 targeting pack
- SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), which ships with Visual Studio

## First-time database setup

1. Open **SQL Server Object Explorer** (or `sqlcmd`) against `(localdb)\MSSQLLocalDB`.
2. Run `SQLQuery1.sql` — creates `TindaTrackDB` and the `Users`, `Products`,
   `Customers`, `CreditLedger`, `Sales`, `SaleItems`, `Utang`, `Suppliers`,
   `SupplierProducts`, `StockIns`, and `StockMovements` tables.
3. Optionally run `SQLQuery2.sql` — seeds three sample products.
4. Start the app and choose **Create an account**. The **first** account is
   created as the Admin. After that the public link disappears and an Admin
   adds Staff accounts from **Settings > Users**.

The connection string lives in `App.config` under the `TindaTrackDB` name. Change
it there to point at a different SQL Server instance.

> Already have a `TindaTrackDB` from an earlier version? Just start the app. The
> startup migration in `DatabaseSchema.cs` adds every missing table, column,
> constraint and index automatically, including `Customers.CreditLimit` (default
> `500`) and `CreditLedger.ApprovedBy`. You can also run `Database\upgrade.sql`
> manually; it performs the same idempotent upgrade inside one transaction.
>
> `Products.Barcode` is no longer used. The app leaves any existing Barcode
> column in place (and makes it nullable) so old data and indexes are not
> disturbed. When you are ready to remove it, run `Database\drop-barcode.sql`.
>
> For the Admin/Staff roles, run `SQLQuery5.sql` if you prefer a manual step. It
> replaces the old `CK_Users_Role` constraint (`User`/`Admin`) with
> `Admin`/`Staff`, mapping any legacy `User` rows to `Staff` first. No accounts
> are deleted. The startup migration performs the same update automatically.
>
> For Customer Credit, `SQLQuery6.sql` adds the customer contact columns and
> active flag, creates the `CreditLedger` table with its foreign keys and
> indexes, and backfills legacy `Utang` rows exactly once. It never drops data
> and is safe to run more than once. `SQLQuery7.sql` adds the credit-limit
> columns. Both are optional manual copies of the automatic startup upgrade.
>
> The current `Products` schema uses `CostPrice` and `SellingPrice`; there is no
> `Price` column. If an older database still has `StockQuantity` /
> `LowStockThreshold`, the startup migration keeps those values and copies them
> into `CurrentStock` / `ReorderLevel`.

## Build and run

```
msbuild TindaTrack.csproj /p:Configuration=Debug
bin\Debug\TindaTrack.exe
```

Or open `TindaTrack.slnx` in Visual Studio and press F5.

## Using the app

- **Products** — search by **All fields**, **Product name**, **Category**, or
  **Unit**, filter by category chips and stock, and sort by name, price, stock,
  or recently added. Matching text is highlighted, the result count updates as
  you type, and an empty result offers **Clear filters**. Add products with the
  themed dialog, edit or delete from each row. Delete is a soft delete: the
  product disappears from the list but past sale lines keep their reference.
- **POS / Sales** — the same search, category chips, stock filter, sort, result
  count, and highlighting used on the Products page sits above the product grid.
  Tap product cards to build a cart, adjust quantities, then pay with **Cash**
  (change is calculated as you type) or **Utang** (choose or add a customer).
  Completing a sale writes `Sales` / `SaleItems`, deducts stock, records the
  utang, and shows a receipt. Over-stock quantities are blocked and products that
  fall to their reorder level are flagged. Utang sales show the customer's
  balance, credit limit, and available credit; a sale that would cross the limit
  is blocked. The cashier can record a payment first or ask an active Admin to
  approve an override with their username and password. The approving Admin and
  the time are stored on the ledger row. Sales that use at least 80% of the
  limit ask for confirmation first.
- **Customer Credit** — see total utang, how many customers still owe, and how
  much was collected this month. Each row shows the credit limit, current
  balance, available credit, and a usage bar (green, orange above 70%, red at
  the limit). Search or filter by **All**, **With balance**, **At limit**, or
  **Fully paid**, then open a customer to see contact details and the full
  utang ledger. **Record payment** adds a payment row and updates the balance;
  customers with ledger history are marked **Inactive** instead of deleted.
  Admins can change a customer's credit limit from the add/edit dialog; Staff
  see the same field read-only.
- **Suppliers** — search the supplier list, add or edit a supplier, link the
  products they deliver, and open a supplier to see contact details, supplied
  products, Stock In history, and the total amount purchased. A supplier with
  deliveries cannot be hard-deleted; mark it **Inactive** instead.
- **Inventory** — summary cards show total products, stock value, low-stock and
  out-of-stock counts. Filter by **All**, **Low stock**, or **Out of stock**,
  search, sort any column, then use **Stock In** to record a delivery (supplier,
  cost, date, note) or **Adjust Stock** for damaged, expired, lost, recount, or
  other corrections. The **Stock Movements** tab is the full ledger of Stock In,
  sales, and adjustments.
- **Reports** — see purchases by supplier and stock value over time for a date
  range, or open the restock list: low-stock products grouped by their supplier
  with a suggested quantity, estimated cost, CSV export, and a print preview.
- **Dashboard** — reads the same sales and utang tables, so totals update as
  soon as a sale is recorded. The low-stock card lists products at or below
  their reorder level; **Reorder** opens Stock In with that product selected.

## Roles and accounts

TindaTrack has exactly two roles, defined once in `UserRoles.cs` and enforced by
`CK_Users_Role` in the database:

| Capability | Admin | Staff |
| --- | --- | --- |
| Dashboard totals, charts, recent sales, restock | Yes | Hidden (a short note is shown instead) |
| Products | Add, edit, delete | View only |
| POS / Sales | Yes | Yes |
| Customer Credit | Yes | Yes |
| Customer credit limits | Change | View only |
| Inventory (Stock In / Adjust) | Yes | Hidden |
| Suppliers | Yes | Hidden |
| Reports | Yes | Hidden |
| Settings > Users | Yes | Hidden |

The sidebar hides pages the signed-in role cannot open, and the page handlers
check the role again so keyboard/direct navigation cannot bypass it.

- Passwords are hashed with **BCrypt** (work factor 12) via the
  `BCrypt.Net-Next` NuGet package (restored as a `PackageReference`, pinned to
  **4.2.0**). 4.2.1 ships delay-signed assemblies, which fail strong-name
  validation (`0x8013141A`) on machines that enforce it; 4.2.0 is fully signed.
  Accounts created by older builds used PBKDF2; those hashes still verify once
  and are silently rehashed to BCrypt on sign-in. If BCrypt cannot be loaded,
  sign-in shows a friendly message instead of crashing.
- Admins add users in **Settings > Users** with a username, password, role, and
  Active/Inactive state. Each row can be edited, have its password reset, or be
  deleted.
- TindaTrack refuses to delete, deactivate, or demote the last active Admin, so
  the store can never lock itself out.
- The **Create an account** link on the sign-in page only appears while no
  Admin exists; that first public account is always an Admin.

## Sign-in illustration

The right-hand panel on the sign-in / create-account window is an isometric
sari-sari store scene. `Assets/login-illustration.svg` is the full design
source. It is pre-rendered into four transparent PNG layers (base, coin, price
tag, dashboard card) that are embedded in the executable, so the app needs no
SVG renderer at runtime. `AuthIllustrationPanel` scales the layers
proportionally, centres them, uses high-quality anti-aliasing, draws them into
an optimised double buffer, and bobs the three small layers gently.

To re-render the layers after editing the SVG, run the headless-Chrome script
(requires Chrome; no NuGet packages):

```
powershell -ExecutionPolicy Bypass -File tools\render-login-illustration.ps1
```

## Project layout

| Path | Purpose |
| --- | --- |
| `Program.cs` | Entry point; migrates the schema, then starts the login screen |
| `Db.cs` | Single source of truth for the connection string |
| `DatabaseSchema.cs` | Idempotent startup migration for older databases |
| `LoginForm`, `RegisterForm`, `AuthCardForm`, `AuthIllustrationPanel` | Authentication, shared card shell, and the animated sign-in illustration |
| `SettingsForm` | Admin user management: add/edit users, roles, reset password, delete |
| `UserRepository`, `UserRoles`, `PasswordHelper` | User CRUD with last-Admin guards, shared Admin/Staff constants, BCrypt hashing |
| `MainForm` | Sidebar shell, dashboard, and page navigation |
| `ProductsForm`, `ProductDialogForm`, `ProductFilterBar`, `ProductSearch` | Inventory list, add/edit dialog, and the shared search/filter/highlighting component used by Products and POS |
| `PosForm`, `ReceiptForm` | Point of sale, cart, and post-sale receipt |
| `SuppliersForm`, `SupplierDialogForm` | Supplier list, detail/history view, and add/edit dialog |
| `InventoryForm`, `StockInDialogForm`, `AdjustStockDialogForm` | Stock overview, movement ledger, Stock In and adjustment dialogs |
| `ReportsForm`, `StockValueChartCard` | Purchases, stock value chart, and grouped restock list with CSV/print |
| `LowStockCard` | Dashboard low-stock list with one-click Reorder |
| `ProductRepository`, `SalesRepository` | Product CRUD/search and transactional sale posting |
| `CustomerRepository` | Customer CRUD, ledger running balances, summary totals, and payments |
| `SupplierRepository`, `InventoryRepository` | Supplier CRUD/links/history, stock transactions, and report queries |
| `StockLedger` | Shared writer for the `StockMovements` ledger |
| `Models.cs` | Product, supplier, inventory, report, customer, cart, and sale models |
| `DashboardData.cs` | Dashboard queries and snapshot model |
| `Theme.cs` | Colours, fonts, and shared painting helpers |
| `FieldBox`, `RoundedButton`, `SelectField`, `SearchBox`, `DateField`, `TextAreaField`, `ProductCard`, `CartLineControl`, `StatCard`, `SalesChartCard`, `RecentSalesCard`, `EmptyStateControl`, `MessageStrip`, `ConfirmDialogForm`, `LogoRenderer`, `IconPainter` | Custom-painted controls and dialogs |
| `ProductGridStyler.cs` | DataGridView theming and painted status/action cells |
| `Assets\login-illustration.svg` | Source artwork for the sign-in illustration (four PNG layers are embedded) |
| `SQLQuery1.sql`, `SQLQuery2.sql`, `SQLQuery3.sql`, `SQLQuery4.sql`, `SQLQuery5.sql`, `SQLQuery6.sql`, `SQLQuery7.sql` | Schema, optional sample data, product/customer migration, supplier/inventory migration, the Admin/Staff role migration, the Customer Credit ledger migration, and the credit-limit migration |
| `Database\upgrade.sql`, `Database\drop-barcode.sql` | Optional manual full upgrade, and the optional safe removal of the unused Products.Barcode column |

## Known gaps

- Database calls are synchronous, so screens block briefly while loading.
- Stock value history is reconstructed from movements at the current cost, so
  it has no values for activity recorded before the movement ledger existed.
