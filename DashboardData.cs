using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;

namespace TindaTrack
{
    /// <summary>Currency helper so every screen formats pesos the same way.</summary>
    internal static class Money
    {
        public static string Format(decimal value)
        {
            return "\u20B1" + value.ToString("N2", CultureInfo.InvariantCulture);
        }
    }

    internal sealed class SalesDay
    {
        public DateTime Day;
        public decimal Amount;
    }

    internal sealed class TransactionRow
    {
        public DateTime When;
        public decimal Amount;
        public string PaymentType;
        public string Customer;
        public int ItemCount;
    }

    internal sealed class DashboardSnapshot
    {
        public decimal TodaySales;
        public int TodayCount;
        public decimal TotalUtang;
        public int OpenUtangCount;
        public int LowStockCount;
        public int TotalProducts;
        public decimal StockValue;

        public readonly List<SalesDay> Week = new List<SalesDay>();
        public readonly List<TransactionRow> Recent = new List<TransactionRow>();
        public readonly List<LowStockItem> LowStock = new List<LowStockItem>();

        /// <summary>Null when everything loaded; otherwise the queries that failed.</summary>
        public string Error;

        public decimal WeekTotal
        {
            get
            {
                decimal total = 0m;
                for (int i = 0; i < Week.Count; i++)
                {
                    total += Week[i].Amount;
                }

                return total;
            }
        }
    }

    internal sealed class StaffSaleRow
    {
        public DateTime When;
        public decimal Amount;
        public int ItemCount;
    }

    internal sealed class StaffLowStockItem
    {
        public int ProductID;
        public string ProductName;
        public int CurrentStock;
        public string Unit;
    }

    internal sealed class StaffCustomerBalance
    {
        public int CustomerID;
        public string Name;
        public decimal Balance;
    }

    internal sealed class StaffProductLookup
    {
        public int ProductID;
        public string ProductName;
        public decimal SellingPrice;
        public int CurrentStock;
        public string Unit;
    }

    /// <summary>
    /// Staff-safe dashboard data. Every query here is scoped to the signed-in
    /// user or deliberately omits cost, profit, stock value and supplier fields.
    /// </summary>
    internal sealed class StaffDashboardSnapshot
    {
        public decimal TodayTotal;
        public int TodayCount;
        public decimal TodayCash;
        public decimal TodayUtang;

        public readonly List<StaffSaleRow> Recent = new List<StaffSaleRow>();
        public readonly List<StaffLowStockItem> LowStock = new List<StaffLowStockItem>();
        public readonly List<StaffCustomerBalance> Customers = new List<StaffCustomerBalance>();
        public readonly List<StaffProductLookup> Products = new List<StaffProductLookup>();

        public string Error;
    }

    /// <summary>
    /// Reads the dashboard numbers straight from TindaTrackDB.
    ///
    /// The dashboard tables were added alongside Products/Users:
    ///
    ///   dbo.Sales      (SaleID, SaleDate, TotalAmount, PaymentType, CustomerName, UserID)
    ///   dbo.SaleItems  (SaleItemID, SaleID, ProductID, Quantity, UnitPrice)
    ///   dbo.CreditLedger (LedgerID, CustomerID, EntryDate, EntryType, Amount, ...)
    ///
    /// Every metric is loaded inside its own guard so one missing table or a
    /// dropped connection degrades a single card instead of blanking the page.
    /// </summary>
    internal sealed class DashboardRepository
    {
        public DashboardSnapshot Load()
        {
            DashboardSnapshot snapshot = new DashboardSnapshot();
            List<string> errors = new List<string>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                try
                {
                    con.Open();
                }
                catch (Exception ex)
                {
                    snapshot.Error = "Could not reach the store database. " + ex.Message;
                    BuildEmptyWeek(snapshot);
                    return snapshot;
                }

                snapshot.TodaySales = Scalar(
                    con,
                    @"SELECT ISNULL(SUM(TotalAmount), 0)
                      FROM dbo.Sales
                      WHERE SaleDate >= CAST(GETDATE() AS date)
                        AND SaleDate <  DATEADD(day, 1, CAST(GETDATE() AS date))",
                    "Today's sales",
                    errors);

                snapshot.TodayCount = (int)Scalar(
                    con,
                    @"SELECT ISNULL(COUNT(*), 0)
                      FROM dbo.Sales
                      WHERE SaleDate >= CAST(GETDATE() AS date)
                        AND SaleDate <  DATEADD(day, 1, CAST(GETDATE() AS date))",
                    "Today's transactions",
                    errors);

                snapshot.TotalUtang = Scalar(
                    con,
                    @"SELECT ISNULL(SUM(CASE WHEN b.Balance > 0 THEN b.Balance ELSE 0 END), 0)
                      FROM (SELECT CustomerID, SUM(Amount) AS Balance
                            FROM dbo.CreditLedger
                            GROUP BY CustomerID) b",
                    "Total utang",
                    errors);

                snapshot.OpenUtangCount = (int)Scalar(
                    con,
                    @"SELECT ISNULL(COUNT(*), 0)
                      FROM (SELECT CustomerID, SUM(Amount) AS Balance
                            FROM dbo.CreditLedger
                            GROUP BY CustomerID) b
                      WHERE b.Balance > 0",
                    "Open utang",
                    errors);

                snapshot.LowStockCount = (int)Scalar(
                    con,
                    @"SELECT ISNULL(COUNT(*), 0)
                      FROM dbo.Products
                      WHERE IsActive = 1
                        AND CurrentStock <= ReorderLevel",
                    "Low stock",
                    errors);

                snapshot.TotalProducts = (int)Scalar(
                    con,
                    "SELECT ISNULL(COUNT(*), 0) FROM dbo.Products WHERE IsActive = 1",
                    "Products",
                    errors);

                snapshot.StockValue = Scalar(
                    con,
                    @"SELECT ISNULL(SUM(CurrentStock * CostPrice), 0)
                      FROM dbo.Products
                      WHERE IsActive = 1",
                    "Stock value",
                    errors);

                LoadWeek(con, snapshot, errors);
                LoadRecent(con, snapshot, errors);
            }

            try
            {
                snapshot.LowStock.AddRange(new InventoryRepository().GetLowStock(6));
            }
            catch (Exception ex)
            {
                errors.Add("Low stock list: " + ex.Message);
            }

            if (errors.Count > 0)
            {
                snapshot.Error = string.Join(Environment.NewLine, errors.ToArray());
            }

            return snapshot;
        }

        /// <summary>
        /// Loads only the numbers a Staff account is allowed to see. Sales are
        /// joined to dbo.Users so the totals are always scoped to this cashier.
        /// </summary>
        public StaffDashboardSnapshot LoadStaff(string userName)
        {
            StaffDashboardSnapshot snapshot = new StaffDashboardSnapshot();

            if (string.IsNullOrWhiteSpace(userName))
            {
                snapshot.Error = "No signed-in staff account was found.";
                return snapshot;
            }

            List<string> errors = new List<string>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                try
                {
                    con.Open();
                }
                catch (Exception ex)
                {
                    snapshot.Error = "Could not reach the store database. " + ex.Message;
                    return snapshot;
                }

                LoadStaffSales(con, snapshot, userName, errors);
                LoadStaffRecent(con, snapshot, userName, errors);
                LoadStaffLowStock(con, snapshot, errors);
                LoadStaffCustomers(con, snapshot, errors);
                LoadStaffProducts(con, snapshot, errors);
            }

            if (errors.Count > 0)
            {
                snapshot.Error = string.Join(Environment.NewLine, errors.ToArray());
            }

            return snapshot;
        }

        private static void LoadStaffSales(
            SqlConnection con,
            StaffDashboardSnapshot snapshot,
            string userName,
            List<string> errors)
        {
            try
            {
                const string sql = @"
SELECT ISNULL(SUM(s.TotalAmount), 0) AS Total,
       COUNT(*) AS SaleCount,
       ISNULL(SUM(CASE WHEN s.PaymentType = N'Cash' THEN s.TotalAmount ELSE 0 END), 0) AS CashTotal,
       ISNULL(SUM(CASE WHEN s.PaymentType = N'Utang' THEN s.TotalAmount ELSE 0 END), 0) AS UtangTotal
FROM dbo.Sales s
INNER JOIN dbo.Users u ON u.UserID = s.UserID
WHERE u.Username = @Username
  AND s.SaleDate >= CAST(GETDATE() AS date)
  AND s.SaleDate < DATEADD(day, 1, CAST(GETDATE() AS date))";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Username", userName.Trim());

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            snapshot.TodayTotal = Convert.ToDecimal(reader["Total"]);
                            snapshot.TodayCount = Convert.ToInt32(reader["SaleCount"]);
                            snapshot.TodayCash = Convert.ToDecimal(reader["CashTotal"]);
                            snapshot.TodayUtang = Convert.ToDecimal(reader["UtangTotal"]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("My sales today: " + ex.Message);
            }
        }

        private static void LoadStaffRecent(
            SqlConnection con,
            StaffDashboardSnapshot snapshot,
            string userName,
            List<string> errors)
        {
            snapshot.Recent.Clear();

            try
            {
                const string sql = @"
SELECT TOP (5)
       s.SaleDate,
       s.TotalAmount,
       ISNULL((SELECT SUM(i.Quantity)
               FROM dbo.SaleItems i
               WHERE i.SaleID = s.SaleID), 0) AS ItemCount
FROM dbo.Sales s
INNER JOIN dbo.Users u ON u.UserID = s.UserID
WHERE u.Username = @Username
ORDER BY s.SaleDate DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Username", userName.Trim());

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            StaffSaleRow row = new StaffSaleRow();
                            row.When = Convert.ToDateTime(reader["SaleDate"]);
                            row.Amount = Convert.ToDecimal(reader["TotalAmount"]);
                            row.ItemCount = Convert.ToInt32(reader["ItemCount"]);

                            snapshot.Recent.Add(row);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("My recent sales: " + ex.Message);
            }
        }

        private static void LoadStaffLowStock(
            SqlConnection con,
            StaffDashboardSnapshot snapshot,
            List<string> errors)
        {
            snapshot.LowStock.Clear();

            try
            {
                const string sql = @"
SELECT TOP (6)
       p.ProductID, p.ProductName, p.CurrentStock, p.Unit
FROM dbo.Products p
WHERE p.IsActive = 1
  AND p.CurrentStock <= p.ReorderLevel
ORDER BY CASE WHEN p.CurrentStock <= 0 THEN 0 ELSE 1 END,
         (p.CurrentStock - p.ReorderLevel),
         p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StaffLowStockItem item = new StaffLowStockItem();
                        item.ProductID = Convert.ToInt32(reader["ProductID"]);
                        item.ProductName = Convert.ToString(reader["ProductName"]);
                        item.CurrentStock = Convert.ToInt32(reader["CurrentStock"]);
                        item.Unit = reader["Unit"] == DBNull.Value
                            ? string.Empty
                            : Convert.ToString(reader["Unit"]);

                        snapshot.LowStock.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("Low stock: " + ex.Message);
            }
        }

        private static void LoadStaffCustomers(
            SqlConnection con,
            StaffDashboardSnapshot snapshot,
            List<string> errors)
        {
            snapshot.Customers.Clear();

            try
            {
                const string sql = @"
SELECT c.CustomerID, c.Name,
       ISNULL(SUM(l.Amount), 0) AS Balance
FROM dbo.Customers c
INNER JOIN dbo.CreditLedger l ON l.CustomerID = c.CustomerID
WHERE c.IsActive = 1
GROUP BY c.CustomerID, c.Name
HAVING ISNULL(SUM(l.Amount), 0) > 0
ORDER BY Balance DESC, c.Name";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StaffCustomerBalance customer = new StaffCustomerBalance();
                        customer.CustomerID = Convert.ToInt32(reader["CustomerID"]);
                        customer.Name = Convert.ToString(reader["Name"]);
                        customer.Balance = Convert.ToDecimal(reader["Balance"]);

                        snapshot.Customers.Add(customer);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("Customers with utang: " + ex.Message);
            }
        }

        private static void LoadStaffProducts(
            SqlConnection con,
            StaffDashboardSnapshot snapshot,
            List<string> errors)
        {
            snapshot.Products.Clear();

            try
            {
                const string sql = @"
SELECT p.ProductID, p.ProductName, p.SellingPrice, p.CurrentStock, p.Unit
FROM dbo.Products p
WHERE p.IsActive = 1
ORDER BY p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StaffProductLookup product = new StaffProductLookup();
                        product.ProductID = Convert.ToInt32(reader["ProductID"]);
                        product.ProductName = Convert.ToString(reader["ProductName"]);
                        product.SellingPrice = Convert.ToDecimal(reader["SellingPrice"]);
                        product.CurrentStock = Convert.ToInt32(reader["CurrentStock"]);
                        product.Unit = reader["Unit"] == DBNull.Value
                            ? string.Empty
                            : Convert.ToString(reader["Unit"]);

                        snapshot.Products.Add(product);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("Quick price check: " + ex.Message);
            }
        }

        private static void LoadWeek(SqlConnection con, DashboardSnapshot snapshot, List<string> errors)
        {
            BuildEmptyWeek(snapshot);

            try
            {
                DateTime from = DateTime.Today.AddDays(-(snapshot.Week.Count - 1));

                string sql = @"SELECT CAST(SaleDate AS date) AS Day, SUM(TotalAmount) AS Total
                               FROM dbo.Sales
                               WHERE SaleDate >= @from
                               GROUP BY CAST(SaleDate AS date)";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@from", from);

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime day = Convert.ToDateTime(reader["Day"]);
                            decimal total = Convert.ToDecimal(reader["Total"]);

                            for (int i = 0; i < snapshot.Week.Count; i++)
                            {
                                if (snapshot.Week[i].Day == day)
                                {
                                    snapshot.Week[i].Amount = total;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("Weekly sales: " + ex.Message);
            }
        }

        private static void LoadRecent(SqlConnection con, DashboardSnapshot snapshot, List<string> errors)
        {
            snapshot.Recent.Clear();

            try
            {
                string sql = @"SELECT TOP (8)
                                      s.SaleDate,
                                      s.TotalAmount,
                                      s.PaymentType,
                                      s.CustomerName,
                                      (SELECT COUNT(*) FROM dbo.SaleItems i WHERE i.SaleID = s.SaleID) AS ItemCount
                               FROM dbo.Sales s
                               ORDER BY s.SaleDate DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        TransactionRow row = new TransactionRow();
                        row.When = Convert.ToDateTime(reader["SaleDate"]);
                        row.Amount = Convert.ToDecimal(reader["TotalAmount"]);
                        row.PaymentType = reader["PaymentType"] == DBNull.Value
                            ? "Cash"
                            : reader["PaymentType"].ToString();
                        row.Customer = reader["CustomerName"] == DBNull.Value
                            ? "Walk-in"
                            : reader["CustomerName"].ToString();
                        row.ItemCount = Convert.ToInt32(reader["ItemCount"]);

                        snapshot.Recent.Add(row);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("Recent transactions: " + ex.Message);
            }
        }

        private static void BuildEmptyWeek(DashboardSnapshot snapshot)
        {
            snapshot.Week.Clear();

            for (int offset = 6; offset >= 0; offset--)
            {
                SalesDay day = new SalesDay();
                day.Day = DateTime.Today.AddDays(-offset);
                day.Amount = 0m;
                snapshot.Week.Add(day);
            }
        }

        private static decimal Scalar(SqlConnection con, string sql, string label, List<string> errors)
        {
            try
            {
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    object value = cmd.ExecuteScalar();

                    if (value == null || value == DBNull.Value)
                    {
                        return 0m;
                    }

                    return Convert.ToDecimal(value);
                }
            }
            catch (Exception ex)
            {
                errors.Add(label + ": " + ex.Message);
                return 0m;
            }
        }
    }
}
