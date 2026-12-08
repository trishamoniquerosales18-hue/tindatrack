using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Customer records and the utang ledger that backs every balance. Balances
    /// are always summed from dbo.CreditLedger, so a payment can never be edited
    /// independently of the history that produced it.
    /// </summary>
    internal sealed class CustomerRepository
    {
        public List<Customer> GetCustomers()
        {
            DatabaseSchema.Ensure();

            List<Customer> customers = new List<Customer>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT c.CustomerID, c.Name, c.Phone, c.Address, c.Notes, c.IsActive,
       c.CreditLimit,
       ISNULL((SELECT SUM(l.Amount)
               FROM dbo.CreditLedger l
               WHERE l.CustomerID = c.CustomerID), 0) AS Balance,
       (SELECT MAX(l.EntryDate)
        FROM dbo.CreditLedger l
        WHERE l.CustomerID = c.CustomerID
          AND l.EntryType = N'Utang') AS LastPurchase,
       (SELECT MAX(l.EntryDate)
        FROM dbo.CreditLedger l
        WHERE l.CustomerID = c.CustomerID
          AND l.EntryType = N'Payment') AS LastPayment
FROM dbo.Customers c
ORDER BY c.Name";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            customers.Add(ReadCustomer(reader));
                        }
                    }
                }
            }

            return customers;
        }

        /// <summary>
        /// Staff-safe lookup: only the customer name and current balance are
        /// selected, so the payment picker cannot leak other customer details.
        /// </summary>
        public List<Customer> GetCustomersWithBalance()
        {
            DatabaseSchema.Ensure();

            List<Customer> customers = new List<Customer>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT c.CustomerID, c.Name,
       ISNULL(SUM(l.Amount), 0) AS Balance
FROM dbo.Customers c
INNER JOIN dbo.CreditLedger l ON l.CustomerID = c.CustomerID
WHERE c.IsActive = 1
GROUP BY c.CustomerID, c.Name
HAVING ISNULL(SUM(l.Amount), 0) > 0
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
                            customer.Outstanding = Convert.ToDecimal(reader["Balance"]);
                            customer.IsActive = true;

                            customers.Add(customer);
                        }
                    }
                }
            }

            return customers;
        }

        public Customer Get(int customerId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT c.CustomerID, c.Name, c.Phone, c.Address, c.Notes, c.IsActive,
       c.CreditLimit,
       ISNULL((SELECT SUM(l.Amount)
               FROM dbo.CreditLedger l
               WHERE l.CustomerID = c.CustomerID), 0) AS Balance,
       (SELECT MAX(l.EntryDate)
        FROM dbo.CreditLedger l
        WHERE l.CustomerID = c.CustomerID
          AND l.EntryType = N'Utang') AS LastPurchase,
       (SELECT MAX(l.EntryDate)
        FROM dbo.CreditLedger l
        WHERE l.CustomerID = c.CustomerID
          AND l.EntryType = N'Payment') AS LastPayment
FROM dbo.Customers c
WHERE c.CustomerID = @Id";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", customerId);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        return reader.Read() ? ReadCustomer(reader) : null;
                    }
                }
            }
        }

        public List<CreditLedgerEntry> GetLedger(int customerId)
        {
            DatabaseSchema.Ensure();

            List<CreditLedgerEntry> entries = new List<CreditLedgerEntry>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT LedgerID, CustomerID, EntryDate, EntryType, Reference, SaleID,
       Amount, Note, PerformedBy, ApprovedBy
FROM dbo.CreditLedger
WHERE CustomerID = @Id
ORDER BY EntryDate, LedgerID";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", customerId);
                    con.Open();

                    decimal running = 0m;

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            CreditLedgerEntry entry = new CreditLedgerEntry();
                            entry.LedgerID = Convert.ToInt64(reader["LedgerID"]);
                            entry.CustomerID = Convert.ToInt32(reader["CustomerID"]);
                            entry.EntryDate = Convert.ToDateTime(reader["EntryDate"]);
                            entry.EntryType = Convert.ToString(reader["EntryType"]);
                            entry.Reference = reader["Reference"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Reference"]);
                            entry.SaleID = reader["SaleID"] == DBNull.Value
                                ? (int?)null
                                : Convert.ToInt32(reader["SaleID"]);
                            entry.Amount = Convert.ToDecimal(reader["Amount"]);
                            entry.Note = reader["Note"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Note"]);
                            entry.PerformedBy = reader["PerformedBy"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["PerformedBy"]);
                            entry.ApprovedBy = reader["ApprovedBy"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["ApprovedBy"]);

                            running += entry.Amount;
                            entry.RunningBalance = running;

                            entries.Add(entry);
                        }
                    }
                }
            }

            return entries;
        }

        public CustomerSummary GetSummary()
        {
            DatabaseSchema.Ensure();

            CustomerSummary summary = new CustomerSummary();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                const string balances = @"
SELECT ISNULL(SUM(CASE WHEN b.Balance > 0 THEN b.Balance ELSE 0 END), 0) AS TotalUtang,
       ISNULL(SUM(CASE WHEN b.Balance > 0 THEN 1 ELSE 0 END), 0) AS WithBalance
FROM (SELECT CustomerID, SUM(Amount) AS Balance
      FROM dbo.CreditLedger
      GROUP BY CustomerID) b";

                using (SqlCommand cmd = new SqlCommand(balances, con))
                {
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            summary.TotalUtang = Convert.ToDecimal(reader["TotalUtang"]);
                            summary.CustomersWithBalance = Convert.ToInt32(reader["WithBalance"]);
                        }
                    }
                }

                DateTime start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                DateTime next = start.AddMonths(1);

                const string collected = @"
SELECT ISNULL(SUM(CASE WHEN Amount < 0 THEN -Amount ELSE 0 END), 0)
FROM dbo.CreditLedger
WHERE EntryType = N'Payment'
  AND EntryDate >= @Start
  AND EntryDate < @Next";

                using (SqlCommand cmd = new SqlCommand(collected, con))
                {
                    cmd.Parameters.AddWithValue("@Start", start);
                    cmd.Parameters.AddWithValue("@Next", next);

                    summary.CollectedThisMonth = Convert.ToDecimal(cmd.ExecuteScalar());
                }
            }

            return summary;
        }

        public int Insert(Customer customer)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
INSERT INTO dbo.Customers (Name, Phone, Address, Notes, IsActive, CreditLimit)
VALUES (@Name, @Phone, @Address, @Notes, @Active, @CreditLimit);
SELECT CAST(SCOPE_IDENTITY() AS int);";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    AddCustomerParameters(cmd, customer);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        public void Update(Customer customer)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
UPDATE dbo.Customers
SET Name        = @Name,
    Phone       = @Phone,
    Address     = @Address,
    Notes       = @Notes,
    IsActive    = @Active,
    CreditLimit = @CreditLimit,
    UpdatedAt   = GETDATE()
WHERE CustomerID = @Id";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    AddCustomerParameters(cmd, customer);
                    cmd.Parameters.AddWithValue("@Id", customer.CustomerID);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void SetActive(int customerId, bool active)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "UPDATE dbo.Customers SET IsActive = @Active, UpdatedAt = GETDATE() WHERE CustomerID = @Id",
                    con))
                {
                    cmd.Parameters.AddWithValue("@Active", active ? 1 : 0);
                    cmd.Parameters.AddWithValue("@Id", customerId);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Names are unique across active and inactive customers, matching the
        /// UQ_Customers_Name constraint.
        /// </summary>
        public bool NameExists(string customerName, int excludeCustomerId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT COUNT(*)
FROM dbo.Customers
WHERE LOWER(Name) = LOWER(@Name)
  AND CustomerID <> @Exclude";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Name", customerName.Trim());
                    cmd.Parameters.AddWithValue("@Exclude", excludeCustomerId);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public int CountLedgerEntries(int customerId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM dbo.CreditLedger WHERE CustomerID = @Id",
                    con))
                {
                    cmd.Parameters.AddWithValue("@Id", customerId);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        /// <summary>
        /// Deletes a customer only when they have no ledger history. Customers
        /// with utang or payments must be marked inactive instead so the history
        /// stays intact.
        /// </summary>
        public bool Delete(int customerId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
DELETE FROM dbo.Customers
WHERE CustomerID = @Id
  AND NOT EXISTS (SELECT 1 FROM dbo.CreditLedger WHERE CustomerID = @Id)";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", customerId);
                    con.Open();

                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        /// <summary>
        /// Records a payment as a negative ledger row after checking the live
        /// balance inside the same transaction. Returns the receipt summary.
        /// </summary>
        public PaymentReceipt RecordPayment(
            int customerId,
            decimal amount,
            DateTime paidOn,
            string note,
            string performedBy)
        {
            if (amount <= 0m)
            {
                throw new InvalidOperationException("Enter an amount greater than zero.");
            }

            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        string name;

                        using (SqlCommand nameCmd = new SqlCommand(
                            "SELECT Name FROM dbo.Customers WHERE CustomerID = @Id",
                            con,
                            tx))
                        {
                            nameCmd.Parameters.AddWithValue("@Id", customerId);
                            object value = nameCmd.ExecuteScalar();

                            if (value == null || value == DBNull.Value)
                            {
                                throw new InvalidOperationException("That customer could not be found.");
                            }

                            name = Convert.ToString(value);
                        }

                        decimal balance;

                        using (SqlCommand balanceCmd = new SqlCommand(
                            @"SELECT ISNULL(SUM(Amount), 0)
                              FROM dbo.CreditLedger WITH (UPDLOCK, HOLDLOCK)
                              WHERE CustomerID = @Id",
                            con,
                            tx))
                        {
                            balanceCmd.Parameters.AddWithValue("@Id", customerId);
                            balance = Convert.ToDecimal(balanceCmd.ExecuteScalar());
                        }

                        if (balance <= 0m)
                        {
                            throw new InvalidOperationException("This customer has no outstanding balance.");
                        }

                        if (amount > balance)
                        {
                            throw new InvalidOperationException(
                                "Payment cannot be more than the current balance of " +
                                Money.Format(balance) + ".");
                        }

                        long ledgerId;

                        using (SqlCommand cmd = new SqlCommand(
                            @"INSERT INTO dbo.CreditLedger
                                  (CustomerID, EntryDate, EntryType, Reference, SaleID,
                                   Amount, Note, PerformedBy)
                              VALUES
                                  (@CustomerID, @EntryDate, N'Payment', NULL, NULL,
                                   @Amount, @Note, @PerformedBy);
                              SELECT CAST(SCOPE_IDENTITY() AS bigint);",
                            con,
                            tx))
                        {
                            cmd.Parameters.AddWithValue("@CustomerID", customerId);
                            cmd.Parameters.AddWithValue("@EntryDate", paidOn);
                            cmd.Parameters.AddWithValue("@Amount", -amount);
                            cmd.Parameters.AddWithValue("@Note", ValueOrDbNull(note));
                            cmd.Parameters.AddWithValue("@PerformedBy", ValueOrDbNull(performedBy));

                            ledgerId = Convert.ToInt64(cmd.ExecuteScalar());
                        }

                        tx.Commit();

                        PaymentReceipt receipt = new PaymentReceipt();
                        receipt.LedgerID = ledgerId;
                        receipt.CustomerName = name;
                        receipt.Amount = amount;
                        receipt.PaidOn = paidOn;
                        receipt.Note = note ?? string.Empty;
                        receipt.PerformedBy = performedBy ?? string.Empty;
                        receipt.NewBalance = balance - amount;

                        return receipt;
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
        }

        private static Customer ReadCustomer(SqlDataReader reader)
        {
            Customer customer = new Customer();

            customer.CustomerID = Convert.ToInt32(reader["CustomerID"]);
            customer.Name = Convert.ToString(reader["Name"]);
            customer.Phone = reader["Phone"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Phone"]);
            customer.Address = reader["Address"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Address"]);
            customer.Notes = reader["Notes"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Notes"]);
            customer.IsActive = reader["IsActive"] == DBNull.Value
                || Convert.ToBoolean(reader["IsActive"]);
            customer.CreditLimit = reader["CreditLimit"] == DBNull.Value
                ? Customer.DefaultCreditLimit
                : Convert.ToDecimal(reader["CreditLimit"]);
            customer.Outstanding = reader["Balance"] == DBNull.Value
                ? 0m
                : Convert.ToDecimal(reader["Balance"]);
            customer.LastPurchase = reader["LastPurchase"] == DBNull.Value
                ? (DateTime?)null
                : Convert.ToDateTime(reader["LastPurchase"]);
            customer.LastPayment = reader["LastPayment"] == DBNull.Value
                ? (DateTime?)null
                : Convert.ToDateTime(reader["LastPayment"]);

            return customer;
        }

        private static void AddCustomerParameters(SqlCommand cmd, Customer customer)
        {
            cmd.Parameters.AddWithValue("@Name", customer.Name.Trim());
            cmd.Parameters.AddWithValue("@Phone", ValueOrDbNull(customer.Phone));
            cmd.Parameters.AddWithValue("@Address", ValueOrDbNull(customer.Address));
            cmd.Parameters.AddWithValue("@Notes", ValueOrDbNull(customer.Notes));
            cmd.Parameters.AddWithValue("@Active", customer.IsActive ? 1 : 0);
            cmd.Parameters.AddWithValue(
                "@CreditLimit",
                customer.CreditLimit < 0m ? 0m : customer.CreditLimit);
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
