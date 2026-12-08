using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// All product reads and writes. Soft-deleted rows (IsActive = 0) stay in
    /// the table so old sale lines keep pointing at a real product.
    /// </summary>
    internal sealed class ProductRepository
    {
        /// <summary>
        /// Raised after a product insert, update or soft delete commits. Screens
        /// that show the catalogue (POS categories, for example) listen to this
        /// so they can refresh without the user restarting the app.
        /// </summary>
        public static event EventHandler CatalogChanged;

        private const string SelectColumns = @"
            ProductID, ProductName, Category, CostPrice, SellingPrice,
            CurrentStock, ReorderLevel, Unit, IsActive";

        public List<Product> GetActive()
        {
            DatabaseSchema.Ensure();

            List<Product> products = new List<Product>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = "SELECT " + SelectColumns +
                             " FROM dbo.Products WHERE IsActive = 1 ORDER BY ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            products.Add(Read(reader));
                        }
                    }
                }
            }

            return products;
        }

        public Product Get(int productId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = "SELECT " + SelectColumns +
                             " FROM dbo.Products WHERE ProductID = @Id AND IsActive = 1";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Id", productId);

                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        return reader.Read() ? Read(reader) : null;
                    }
                }
            }
        }

        public int Insert(Product product)
        {
            return Insert(product, null);
        }

        public int Insert(Product product, string performedBy)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        const string sql = @"
INSERT INTO dbo.Products
    (ProductName, Category, CostPrice, SellingPrice, CurrentStock, ReorderLevel, Unit, IsActive)
VALUES
    (@Name, @Category, @Cost, @Selling, @Stock, @Reorder, @Unit, 1);
SELECT CAST(SCOPE_IDENTITY() AS int);";

                        int productId;

                        using (SqlCommand cmd = new SqlCommand(sql, con, tx))
                        {
                            AddProductParameters(cmd, product);
                            productId = Convert.ToInt32(cmd.ExecuteScalar());
                        }

                        if (product.CurrentStock > 0)
                        {
                            StockLedger.Insert(
                                con,
                                tx,
                                productId,
                                "Adjustment",
                                product.CurrentStock,
                                0,
                                product.CurrentStock,
                                product.CostPrice,
                                "Opening stock",
                                null,
                                null,
                                "Initial stock on product creation",
                                performedBy,
                                DateTime.Now);
                        }

                        tx.Commit();
                        RaiseCatalogChanged();
                        return productId;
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

        public void Update(Product product)
        {
            Update(product, null);
        }

        public void Update(Product product, string performedBy)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        int before;

                        using (SqlCommand read = new SqlCommand(
                            "SELECT CurrentStock FROM dbo.Products WHERE ProductID = @Id AND IsActive = 1",
                            con,
                            tx))
                        {
                            read.Parameters.AddWithValue("@Id", product.ProductID);
                            object value = read.ExecuteScalar();

                            if (value == null || value == DBNull.Value)
                            {
                                throw new InvalidOperationException("This product no longer exists.");
                            }

                            before = Convert.ToInt32(value);
                        }

                        const string sql = @"
UPDATE dbo.Products
SET ProductName  = @Name,
    Category     = @Category,
    CostPrice    = @Cost,
    SellingPrice = @Selling,
    CurrentStock = @Stock,
    ReorderLevel = @Reorder,
    Unit         = @Unit
WHERE ProductID = @Id
  AND IsActive = 1";

                        using (SqlCommand cmd = new SqlCommand(sql, con, tx))
                        {
                            AddProductParameters(cmd, product);
                            cmd.Parameters.AddWithValue("@Id", product.ProductID);
                            cmd.ExecuteNonQuery();
                        }

                        if (before != product.CurrentStock)
                        {
                            StockLedger.Insert(
                                con,
                                tx,
                                product.ProductID,
                                "Adjustment",
                                product.CurrentStock - before,
                                before,
                                product.CurrentStock,
                                product.CostPrice,
                                "Recount",
                                null,
                                null,
                                "Stock changed on Products page",
                                performedBy,
                                DateTime.Now);
                        }

                        tx.Commit();
                        RaiseCatalogChanged();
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

        public void SoftDelete(int productId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand(
                    "UPDATE dbo.Products SET IsActive = 0 WHERE ProductID = @Id", con))
                {
                    cmd.Parameters.AddWithValue("@Id", productId);

                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }

            RaiseCatalogChanged();
        }

        /// <summary>Case-insensitive duplicate check, ignoring the row being edited.</summary>
        public bool NameExists(string productName, int excludeProductId)
        {
            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT COUNT(*)
FROM dbo.Products
WHERE IsActive = 1
  AND LOWER(ProductName) = LOWER(@Name)
  AND ProductID <> @Exclude";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@Name", productName.Trim());
                    cmd.Parameters.AddWithValue("@Exclude", excludeProductId);

                    con.Open();

                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public List<string> GetCategories()
        {
            DatabaseSchema.Ensure();

            List<string> categories = new List<string>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT DISTINCT Category
FROM dbo.Products
WHERE IsActive = 1
  AND Category IS NOT NULL
  AND LEN(LTRIM(RTRIM(Category))) > 0
ORDER BY Category";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            categories.Add(reader.GetString(0));
                        }
                    }
                }
            }

            return categories;
        }

        internal static Product Read(SqlDataReader reader)
        {
            Product product = new Product();

            product.ProductID = Convert.ToInt32(reader["ProductID"]);
            product.ProductName = Convert.ToString(reader["ProductName"]);
            product.Category = reader["Category"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Category"]);
            product.CostPrice = Convert.ToDecimal(reader["CostPrice"]);
            product.SellingPrice = Convert.ToDecimal(reader["SellingPrice"]);
            product.CurrentStock = Convert.ToInt32(reader["CurrentStock"]);
            product.ReorderLevel = Convert.ToInt32(reader["ReorderLevel"]);
            product.Unit = reader["Unit"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Unit"]);
            product.IsActive = reader["IsActive"] == DBNull.Value
                || Convert.ToBoolean(reader["IsActive"]);

            return product;
        }

        private static void AddProductParameters(SqlCommand cmd, Product product)
        {
            cmd.Parameters.AddWithValue("@Name", product.ProductName.Trim());
            cmd.Parameters.AddWithValue("@Category", ValueOrDbNull(product.Category));
            cmd.Parameters.AddWithValue("@Cost", product.CostPrice);
            cmd.Parameters.AddWithValue("@Selling", product.SellingPrice);
            cmd.Parameters.AddWithValue("@Stock", product.CurrentStock);
            cmd.Parameters.AddWithValue("@Reorder", product.ReorderLevel);
            cmd.Parameters.AddWithValue("@Unit", ValueOrDbNull(product.Unit));
        }

        private static void RaiseCatalogChanged()
        {
            EventHandler handler = CatalogChanged;

            if (handler == null)
            {
                return;
            }

            try
            {
                handler(null, EventArgs.Empty);
            }
            catch (Exception)
            {
                // A listener must never make a successful save look like a failure.
            }
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
