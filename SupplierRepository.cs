using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Supplier records, their product links, and the delivery history that
    /// powers the supplier detail view.
    /// </summary>
    internal sealed class SupplierRepository
    {
        public List<Supplier> GetAll(string search, bool includeInactive)
        {
            DatabaseSchema.Ensure();

            List<Supplier> suppliers = new List<Supplier>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = @"
SELECT s.SupplierID, s.SupplierName, s.ContactPerson, s.Phone, s.Address,
       s.Notes, s.IsActive,
       (SELECT COUNT(*) FROM dbo.SupplierProducts sp
        WHERE sp.SupplierID = s.SupplierID) AS ProductCount,
       (SELECT MAX(si.ReceivedOn) FROM dbo.StockIns si
        WHERE si.SupplierID = s.SupplierID) AS LastDelivery
FROM dbo.Suppliers s
WHERE (@IncludeInactive = 1 OR s.IsActive = 1)";

                if (!string.IsNullOrWhiteSpace(search))
                {
                    sql += @" AND (s.SupplierName LIKE @Search
                              OR s.ContactPerson LIKE @Search
                              OR s.Phone LIKE @Search
                              OR s.Address LIKE @Search)";
                }

                sql += " ORDER BY s.IsActive DESC, s.SupplierName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@IncludeInactive", includeInactive ? 1 : 0);

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        cmd.Parameters.AddWithValue("@Search", "%" + search.Trim() + "%");
                    }

                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            suppliers.Add(ReadSupplier(reader));
                        }
                    }
                }
            }

            return suppliers;
        }

        public Supplier Get(int supplierId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT s.SupplierID, s.SupplierName, s.ContactPerson, s.Phone, s.Address,
       s.Notes, s.IsActive,
       (SELECT COUNT(*) FROM dbo.SupplierProducts sp
        WHERE sp.SupplierID = s.SupplierID) AS ProductCount,
       (SELECT MAX(si.ReceivedOn) FROM dbo.StockIns si
        WHERE si.SupplierID = s.SupplierID) AS LastDelivery
FROM dbo.Suppliers s
WHERE s.SupplierID = @Id";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        return reader.Read() ? ReadSupplier(reader) : null;
                    }
                }
            }
        }

        public int Insert(Supplier supplier)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
INSERT INTO dbo.Suppliers
    (SupplierName, ContactPerson, Phone, Address, Notes, IsActive)
VALUES
    (@Name, @Contact, @Phone, @Address, @Notes, @Active);
SELECT CAST(SCOPE_IDENTITY() AS int);";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    AddSupplierParameters(cmd, supplier);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        public void Update(Supplier supplier)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
UPDATE dbo.Suppliers
SET SupplierName  = @Name,
    ContactPerson = @Contact,
    Phone         = @Phone,
    Address       = @Address,
    Notes         = @Notes,
    IsActive      = @Active,
    UpdatedAt     = GETDATE()
WHERE SupplierID = @Id";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    AddSupplierParameters(cmd, supplier);
                    cmd.Parameters.AddWithValue("@Id", supplier.SupplierID);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void SetActive(int supplierId, bool active)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "UPDATE dbo.Suppliers SET IsActive = @Active, UpdatedAt = GETDATE() WHERE SupplierID = @Id",
                    con))
                {
                    cmd.Parameters.AddWithValue("@Active", active ? 1 : 0);
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public bool NameExists(string supplierName, int excludeSupplierId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT COUNT(*)
FROM dbo.Suppliers
WHERE IsActive = 1
  AND LOWER(SupplierName) = LOWER(@Name)
  AND SupplierID <> @Exclude";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Name", supplierName.Trim());
                    cmd.Parameters.AddWithValue("@Exclude", excludeSupplierId);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public int CountDeliveries(int supplierId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM dbo.StockIns WHERE SupplierID = @Id", con))
                {
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        public void Delete(int supplierId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        using (SqlCommand links = new SqlCommand(
                            "DELETE FROM dbo.SupplierProducts WHERE SupplierID = @Id", con, tx))
                        {
                            links.Parameters.AddWithValue("@Id", supplierId);
                            links.ExecuteNonQuery();
                        }

                        using (SqlCommand cmd = new SqlCommand(
                            "DELETE FROM dbo.Suppliers WHERE SupplierID = @Id", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@Id", supplierId);
                            cmd.ExecuteNonQuery();
                        }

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
        }

        public List<int> GetProductIdsForSupplier(int supplierId)
        {
            DatabaseSchema.Ensure();

            List<int> ids = new List<int>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "SELECT ProductID FROM dbo.SupplierProducts WHERE SupplierID = @Id", con))
                {
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            ids.Add(Convert.ToInt32(reader["ProductID"]));
                        }
                    }
                }
            }

            return ids;
        }

        public void SetProducts(int supplierId, List<int> productIds)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        using (SqlCommand clear = new SqlCommand(
                            "DELETE FROM dbo.SupplierProducts WHERE SupplierID = @Id", con, tx))
                        {
                            clear.Parameters.AddWithValue("@Id", supplierId);
                            clear.ExecuteNonQuery();
                        }

                        if (productIds != null)
                        {
                            for (int i = 0; i < productIds.Count; i++)
                            {
                                using (SqlCommand add = new SqlCommand(
                                    @"IF NOT EXISTS (SELECT 1 FROM dbo.SupplierProducts
                                                     WHERE SupplierID = @Supplier AND ProductID = @Product)
                                      INSERT INTO dbo.SupplierProducts (SupplierID, ProductID)
                                      VALUES (@Supplier, @Product);",
                                    con,
                                    tx))
                                {
                                    add.Parameters.AddWithValue("@Supplier", supplierId);
                                    add.Parameters.AddWithValue("@Product", productIds[i]);
                                    add.ExecuteNonQuery();
                                }
                            }
                        }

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
        }

        public List<Product> GetProductsForSupplier(int supplierId)
        {
            DatabaseSchema.Ensure();

            List<Product> products = new List<Product>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT p.ProductID, p.ProductName, p.Category, p.CostPrice, p.SellingPrice,
       p.CurrentStock, p.ReorderLevel, p.Unit, p.IsActive
FROM dbo.SupplierProducts sp
INNER JOIN dbo.Products p ON p.ProductID = sp.ProductID
WHERE sp.SupplierID = @Id
ORDER BY p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            products.Add(ProductRepository.Read(reader));
                        }
                    }
                }
            }

            return products;
        }

        public SupplierDetail GetDetail(int supplierId)
        {
            SupplierDetail detail = new SupplierDetail();
            detail.Supplier = Get(supplierId);

            if (detail.Supplier == null)
            {
                return null;
            }

            detail.Products.AddRange(GetProductsForSupplier(supplierId));

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT si.StockInID, si.ReceivedOn, p.ProductName, si.Quantity,
       si.CostPrice, si.Note, si.PerformedBy
FROM dbo.StockIns si
INNER JOIN dbo.Products p ON p.ProductID = si.ProductID
WHERE si.SupplierID = @Id
ORDER BY si.ReceivedOn DESC, si.StockInID DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", supplierId);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            SupplierDelivery delivery = new SupplierDelivery();
                            delivery.StockInID = Convert.ToInt32(reader["StockInID"]);
                            delivery.ReceivedOn = Convert.ToDateTime(reader["ReceivedOn"]);
                            delivery.ProductName = Convert.ToString(reader["ProductName"]);
                            delivery.Quantity = Convert.ToInt32(reader["Quantity"]);
                            delivery.CostPrice = Convert.ToDecimal(reader["CostPrice"]);
                            delivery.Note = reader["Note"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Note"]);
                            delivery.PerformedBy = reader["PerformedBy"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["PerformedBy"]);

                            detail.Deliveries.Add(delivery);
                        }
                    }
                }
            }

            return detail;
        }

        public List<Supplier> GetOptions()
        {
            return GetAll(null, false);
        }

        public int? GetLastSupplierForProduct(int productId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT TOP (1) SupplierID
FROM dbo.StockIns
WHERE ProductID = @Id
  AND SupplierID IS NOT NULL
ORDER BY ReceivedOn DESC, StockInID DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", productId);
                    con.Open();
                    object value = cmd.ExecuteScalar();

                    if (value == null || value == DBNull.Value)
                    {
                        return null;
                    }

                    return Convert.ToInt32(value);
                }
            }
        }

        internal static Supplier ReadSupplier(SqlDataReader reader)
        {
            Supplier supplier = new Supplier();
            supplier.SupplierID = Convert.ToInt32(reader["SupplierID"]);
            supplier.SupplierName = Convert.ToString(reader["SupplierName"]);
            supplier.ContactPerson = reader["ContactPerson"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["ContactPerson"]);
            supplier.Phone = reader["Phone"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Phone"]);
            supplier.Address = reader["Address"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Address"]);
            supplier.Notes = reader["Notes"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Notes"]);
            supplier.IsActive = Convert.ToBoolean(reader["IsActive"]);
            supplier.ProductCount = Convert.ToInt32(reader["ProductCount"]);
            supplier.LastDelivery = reader["LastDelivery"] == DBNull.Value
                ? (DateTime?)null
                : Convert.ToDateTime(reader["LastDelivery"]);

            return supplier;
        }

        private static void AddSupplierParameters(SqlCommand cmd, Supplier supplier)
        {
            cmd.Parameters.AddWithValue("@Name", supplier.SupplierName.Trim());
            cmd.Parameters.AddWithValue("@Contact", ValueOrDbNull(supplier.ContactPerson));
            cmd.Parameters.AddWithValue("@Phone", ValueOrDbNull(supplier.Phone));
            cmd.Parameters.AddWithValue("@Address", ValueOrDbNull(supplier.Address));
            cmd.Parameters.AddWithValue("@Notes", ValueOrDbNull(supplier.Notes));
            cmd.Parameters.AddWithValue("@Active", supplier.IsActive ? 1 : 0);
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
