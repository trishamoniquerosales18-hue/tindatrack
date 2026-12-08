using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Customer credit lookups and the transactional sale posting used by POS.
    /// A sale only commits when every stock deduction succeeds, so the cart can
    /// never leave Sales and Products disagreeing.
    /// </summary>
    internal sealed class SalesRepository
    {
        public List<Customer> GetCustomers()
        {
            DatabaseSchema.Ensure();

            List<Customer> customers = new List<Customer>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT c.CustomerID,
       c.Name,
       c.CreditLimit,
       ISNULL((SELECT SUM(l.Amount)
               FROM dbo.CreditLedger l
               WHERE l.CustomerID = c.CustomerID), 0) AS Outstanding
FROM dbo.Customers c
WHERE c.IsActive = 1
ORDER BY c.Name";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            Customer customer = new Customer();
                            customer.CustomerID = Convert.ToInt32(reader["CustomerID"]);
                            customer.Name = Convert.ToString(reader["Name"]);
                            customer.CreditLimit = reader["CreditLimit"] == DBNull.Value
                                ? Customer.DefaultCreditLimit
                                : Convert.ToDecimal(reader["CreditLimit"]);
                            customer.Outstanding = Convert.ToDecimal(reader["Outstanding"]);

                            customers.Add(customer);
                        }
                    }
                }
            }

            return customers;
        }

        public decimal GetOutstanding(string customerName)
        {
            if (string.IsNullOrWhiteSpace(customerName))
            {
                return 0m;
            }

            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT ISNULL((SELECT SUM(l.Amount)
               FROM dbo.CreditLedger l
               INNER JOIN dbo.Customers c ON c.CustomerID = l.CustomerID
               WHERE c.Name = @Name), 0)";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Name", customerName.Trim());

                    con.Open();

                    return Convert.ToDecimal(cmd.ExecuteScalar());
                }
            }
        }

        public SaleResult CompleteSale(SaleRequest request)
        {
            if (request == null || request.Lines == null || request.Lines.Count == 0)
            {
                throw new InvalidOperationException("The cart is empty.");
            }

            if (request.Payment == PaymentMethod.Utang &&
                string.IsNullOrWhiteSpace(request.CustomerName))
            {
                throw new InvalidOperationException("Choose a customer for this utang.");
            }

            DatabaseSchema.Ensure();

            decimal total = 0m;

            for (int i = 0; i < request.Lines.Count; i++)
            {
                total += request.Lines[i].LineTotal;
            }

            SaleResult result = new SaleResult();
            result.Total = total;
            result.AmountReceived = request.AmountReceived;
            result.Change = request.Payment == PaymentMethod.Cash
                ? Math.Max(0m, request.AmountReceived - total)
                : 0m;
            result.Cashier = request.Cashier;
            result.Payment = request.Payment;
            result.CustomerName = request.Payment == PaymentMethod.Utang
                ? (request.CustomerName ?? string.Empty).Trim()
                : null;

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        int saleId = InsertSale(con, tx, request, total);
                        result.SaleID = saleId;
                        result.When = DateTime.Now;

                        for (int i = 0; i < request.Lines.Count; i++)
                        {
                            CartLine line = request.Lines[i];
                            int after = DeductStock(con, tx, line);

                            StockLedger.Insert(
                                con,
                                tx,
                                line.Product.ProductID,
                                "Sale",
                                -line.Quantity,
                                after + line.Quantity,
                                after,
                                line.Product.CostPrice,
                                null,
                                "Sale",
                                saleId,
                                "Sale #" + saleId + " \u00B7 " +
                                    (request.Payment == PaymentMethod.Utang ? "Utang" : "Cash"),
                                request.Cashier,
                                DateTime.Now);

                            InsertSaleItem(con, tx, saleId, line);

                            SaleLineResult lineResult = new SaleLineResult();
                            lineResult.Name = line.Product.ProductName;
                            lineResult.Quantity = line.Quantity;
                            lineResult.UnitPrice = line.Product.SellingPrice;

                            result.Lines.Add(lineResult);
                        }

                        if (request.Payment == PaymentMethod.Utang)
                        {
                            int customerId = EnsureCustomer(con, tx, result.CustomerName);
                            decimal outstanding = ReadOutstanding(con, tx, customerId);
                            decimal creditLimit = ReadCreditLimit(con, tx, customerId);
                            decimal projected = outstanding + total;
                            string approvedBy = null;

                            // Authoritative guard: the POS checks first for a
                            // friendly dialog, but the sale only commits when the
                            // ledger balance still fits the limit here.
                            if (projected > creditLimit)
                            {
                                if (string.IsNullOrWhiteSpace(request.OverrideApprovedBy))
                                {
                                    throw new CreditLimitExceededException(
                                        result.CustomerName,
                                        outstanding,
                                        creditLimit,
                                        projected,
                                        total);
                                }

                                approvedBy = VerifyAdminApprover(
                                    con, tx, request.OverrideApprovedBy);
                            }

                            InsertCreditEntry(
                                con, tx, customerId, saleId, total, request.Cashier, approvedBy);
                            result.CustomerOutstanding = ReadOutstanding(con, tx, customerId);
                        }

                        LoadLowStock(con, tx, request.Lines, result);

                        tx.Commit();
                    }
                    catch
                    {
                        try
                        {
                            tx.Rollback();
                        }
                        catch (Exception)
                        {
                            // The original failure is the one worth surfacing.
                        }

                        throw;
                    }
                }
            }

            return result;
        }

        private static int InsertSale(
            SqlConnection con,
            SqlTransaction tx,
            SaleRequest request,
            decimal total)
        {
            object userId = DBNull.Value;

            using (SqlCommand userCmd = new SqlCommand(
                "SELECT UserID FROM dbo.Users WHERE Username = @Username AND IsActive = 1",
                con,
                tx))
            {
                userCmd.Parameters.AddWithValue("@Username", request.Cashier ?? string.Empty);

                object found = userCmd.ExecuteScalar();
                if (found != null && found != DBNull.Value)
                {
                    userId = found;
                }
            }

            const string sql = @"
INSERT INTO dbo.Sales (SaleDate, TotalAmount, PaymentType, CustomerName, UserID)
VALUES (GETDATE(), @Total, @Payment, @Customer, @UserID);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@Total", total);
                cmd.Parameters.AddWithValue("@Payment",
                    request.Payment == PaymentMethod.Utang ? "Utang" : "Cash");
                cmd.Parameters.AddWithValue("@Customer",
                    request.Payment == PaymentMethod.Utang
                        ? ValueOrDbNull(request.CustomerName)
                        : (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@UserID", userId);

                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static int DeductStock(SqlConnection con, SqlTransaction tx, CartLine line)
        {
            const string sql = @"
UPDATE dbo.Products
SET CurrentStock = CurrentStock - @Qty
OUTPUT INSERTED.CurrentStock
WHERE ProductID = @Id
  AND IsActive = 1
  AND CurrentStock >= @Qty";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@Id", line.Product.ProductID);
                cmd.Parameters.AddWithValue("@Qty", line.Quantity);

                object result = cmd.ExecuteScalar();

                if (result != null && result != DBNull.Value)
                {
                    return Convert.ToInt32(result);
                }
            }

            int available = 0;
            string name = line.Product.ProductName;

            using (SqlCommand cmd = new SqlCommand(
                "SELECT ProductName, CurrentStock FROM dbo.Products WHERE ProductID = @Id AND IsActive = 1",
                con,
                tx))
            {
                cmd.Parameters.AddWithValue("@Id", line.Product.ProductID);

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        name = Convert.ToString(reader["ProductName"]);
                        available = Convert.ToInt32(reader["CurrentStock"]);
                    }
                }
            }

            if (available <= 0)
            {
                throw new InvalidOperationException(name + " is out of stock.");
            }

            throw new InvalidOperationException(
                "Only " + available + " left of " + name + ".");
        }

        private static void InsertSaleItem(
            SqlConnection con,
            SqlTransaction tx,
            int saleId,
            CartLine line)
        {
            const string sql = @"
INSERT INTO dbo.SaleItems (SaleID, ProductID, Quantity, UnitPrice)
VALUES (@SaleID, @ProductID, @Quantity, @UnitPrice)";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@SaleID", saleId);
                cmd.Parameters.AddWithValue("@ProductID", line.Product.ProductID);
                cmd.Parameters.AddWithValue("@Quantity", line.Quantity);
                cmd.Parameters.AddWithValue("@UnitPrice", line.Product.SellingPrice);

                cmd.ExecuteNonQuery();
            }
        }

        private static int EnsureCustomer(
            SqlConnection con,
            SqlTransaction tx,
            string customerName)
        {
            if (string.IsNullOrWhiteSpace(customerName))
            {
                throw new InvalidOperationException("Choose a customer for this utang.");
            }

            const string find = "SELECT CustomerID FROM dbo.Customers WHERE Name = @Name";

            using (SqlCommand cmd = new SqlCommand(find, con, tx))
            {
                cmd.Parameters.AddWithValue("@Name", customerName.Trim());
                object found = cmd.ExecuteScalar();

                if (found != null && found != DBNull.Value)
                {
                    return Convert.ToInt32(found);
                }
            }

            const string insert = @"
INSERT INTO dbo.Customers (Name)
VALUES (@Name);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            using (SqlCommand cmd = new SqlCommand(insert, con, tx))
            {
                cmd.Parameters.AddWithValue("@Name", customerName.Trim());
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static void InsertCreditEntry(
            SqlConnection con,
            SqlTransaction tx,
            int customerId,
            int saleId,
            decimal total,
            string cashier,
            string approvedBy)
        {
            const string sql = @"
INSERT INTO dbo.CreditLedger
    (CustomerID, EntryDate, EntryType, Reference, SaleID, Amount, Note,
     PerformedBy, ApprovedBy)
VALUES
    (@CustomerID, GETDATE(), N'Utang', @Reference, @SaleID, @Amount, NULL,
     @PerformedBy, @ApprovedBy)";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@CustomerID", customerId);
                cmd.Parameters.AddWithValue("@Reference", "Sale #" + saleId);
                cmd.Parameters.AddWithValue("@SaleID", saleId);
                cmd.Parameters.AddWithValue("@Amount", total);
                cmd.Parameters.AddWithValue("@PerformedBy", ValueOrDbNull(cashier));
                cmd.Parameters.AddWithValue("@ApprovedBy", ValueOrDbNull(approvedBy));

                cmd.ExecuteNonQuery();
            }
        }

        private static decimal ReadOutstanding(
            SqlConnection con,
            SqlTransaction tx,
            int customerId)
        {
            const string sql = @"
SELECT ISNULL(SUM(Amount), 0)
FROM dbo.CreditLedger WITH (UPDLOCK, HOLDLOCK)
WHERE CustomerID = @CustomerID";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@CustomerID", customerId);

                return Convert.ToDecimal(cmd.ExecuteScalar());
            }
        }

        private static decimal ReadCreditLimit(
            SqlConnection con,
            SqlTransaction tx,
            int customerId)
        {
            const string sql = @"
SELECT CreditLimit
FROM dbo.Customers
WHERE CustomerID = @CustomerID";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@CustomerID", customerId);
                object value = cmd.ExecuteScalar();

                return value == null || value == DBNull.Value
                    ? Customer.DefaultCreditLimit
                    : Convert.ToDecimal(value);
            }
        }

        /// <summary>
        /// Re-checks that an override names an active Admin. The POS has already
        /// verified the password; this keeps a stale or forged request from
        /// slipping past the repository.
        /// </summary>
        private static string VerifyAdminApprover(
            SqlConnection con,
            SqlTransaction tx,
            string username)
        {
            const string sql = @"
SELECT Username, Role, IsActive
FROM dbo.Users
WHERE Username = @Username";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@Username", (username ?? string.Empty).Trim());

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            "Admin override needs an active Admin account.");
                    }

                    string name = Convert.ToString(reader["Username"]);
                    string role = UserRoles.Normalize(Convert.ToString(reader["Role"]));
                    bool active = Convert.ToBoolean(reader["IsActive"]);

                    if (!active || !UserRoles.IsAdmin(role))
                    {
                        throw new InvalidOperationException(
                            "Admin override needs an active Admin account.");
                    }

                    return name;
                }
            }
        }

        private static void LoadLowStock(
            SqlConnection con,
            SqlTransaction tx,
            List<CartLine> lines,
            SaleResult result)
        {
            if (lines.Count == 0)
            {
                return;
            }

            List<string> parameters = new List<string>();
            List<int> ids = new List<int>();

            for (int i = 0; i < lines.Count; i++)
            {
                int id = lines[i].Product.ProductID;
                if (!ids.Contains(id))
                {
                    ids.Add(id);
                    parameters.Add("@p" + ids.Count);
                }
            }

            string sql = @"
SELECT ProductID, ProductName, Category, CostPrice, SellingPrice,
       CurrentStock, ReorderLevel, Unit, IsActive
FROM dbo.Products
WHERE IsActive = 1
  AND CurrentStock <= ReorderLevel
  AND ProductID IN (" + string.Join(", ", parameters.ToArray()) + @")
ORDER BY ProductName";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    cmd.Parameters.AddWithValue(parameters[i], ids[i]);
                }

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.LowStock.Add(ProductRepository.Read(reader));
                    }
                }
            }
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
