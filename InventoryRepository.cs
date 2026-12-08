using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Inventory reads, the Stock In / Adjust Stock transactions, and the
    /// report queries that read the movement ledger.
    /// </summary>
    internal sealed class InventoryRepository
    {
        public List<InventoryRow> GetInventory(string search)
        {
            DatabaseSchema.Ensure();

            List<InventoryRow> rows = new List<InventoryRow>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = @"
SELECT p.ProductID, p.ProductName, p.Category, p.CostPrice, p.SellingPrice,
       p.CurrentStock, p.ReorderLevel, p.Unit, p.IsActive
FROM dbo.Products p
WHERE p.IsActive = 1";

                if (!string.IsNullOrWhiteSpace(search))
                {
                    sql += @" AND (p.ProductName LIKE @Search
                              OR p.Category LIKE @Search
                              OR p.Unit LIKE @Search)";
                }

                sql += " ORDER BY p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        cmd.Parameters.AddWithValue("@Search", "%" + search.Trim() + "%");
                    }

                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            InventoryRow row = new InventoryRow();
                            row.Product = ProductRepository.Read(reader);
                            rows.Add(row);
                        }
                    }
                }
            }

            return rows;
        }

        public InventorySummary GetSummary()
        {
            DatabaseSchema.Ensure();

            InventorySummary summary = new InventorySummary();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT COUNT(*) AS TotalProducts,
       ISNULL(SUM(CurrentStock * CostPrice), 0) AS StockValue,
       SUM(CASE WHEN CurrentStock > 0 AND CurrentStock <= ReorderLevel THEN 1 ELSE 0 END) AS LowCount,
       SUM(CASE WHEN CurrentStock <= 0 THEN 1 ELSE 0 END) AS OutCount
FROM dbo.Products
WHERE IsActive = 1";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            summary.TotalProducts = Convert.ToInt32(reader["TotalProducts"]);
                            summary.StockValue = Convert.ToDecimal(reader["StockValue"]);
                            summary.LowStockCount = reader["LowCount"] == DBNull.Value
                                ? 0
                                : Convert.ToInt32(reader["LowCount"]);
                            summary.OutOfStockCount = reader["OutCount"] == DBNull.Value
                                ? 0
                                : Convert.ToInt32(reader["OutCount"]);
                        }
                    }
                }
            }

            return summary;
        }

        public List<StockMovement> GetMovements(string search, string movementType)
        {
            DatabaseSchema.Ensure();

            List<StockMovement> movements = new List<StockMovement>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = @"
SELECT m.MovementID, m.ProductID, p.ProductName, m.MovementType,
       m.QuantityDelta, m.QuantityBefore, m.QuantityAfter, m.UnitCost,
       m.Reason, m.ReferenceType, m.ReferenceID, m.Note, m.PerformedBy, m.OccurredOn
FROM dbo.StockMovements m
INNER JOIN dbo.Products p ON p.ProductID = m.ProductID
WHERE 1 = 1";

                if (!string.IsNullOrWhiteSpace(movementType))
                {
                    sql += " AND m.MovementType = @Type";
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    sql += " AND (p.ProductName LIKE @Search OR m.Note LIKE @Search)";
                }

                sql += " ORDER BY m.OccurredOn DESC, m.MovementID DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    if (!string.IsNullOrWhiteSpace(movementType))
                    {
                        cmd.Parameters.AddWithValue("@Type", movementType);
                    }

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        cmd.Parameters.AddWithValue("@Search", "%" + search.Trim() + "%");
                    }

                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            movements.Add(ReadMovement(reader));
                        }
                    }
                }
            }

            return movements;
        }

        public void StockIn(StockInRequest request)
        {
            if (request == null)
            {
                throw new InvalidOperationException("No Stock In details were provided.");
            }

            if (request.Quantity <= 0)
            {
                throw new InvalidOperationException("Enter a quantity greater than zero.");
            }

            if (request.CostPrice < 0m)
            {
                throw new InvalidOperationException("Enter a valid cost price.");
            }

            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        string productName;
                        int before;
                        decimal sellingPrice;

                        const string readSql = @"
SELECT ProductName, CurrentStock, SellingPrice
FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
WHERE ProductID = @Id AND IsActive = 1";

                        using (SqlCommand read = new SqlCommand(readSql, con, tx))
                        {
                            read.Parameters.AddWithValue("@Id", request.ProductID);

                            using (SqlDataReader reader = read.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new InvalidOperationException("This product no longer exists.");
                                }

                                productName = Convert.ToString(reader["ProductName"]);
                                before = Convert.ToInt32(reader["CurrentStock"]);
                                sellingPrice = Convert.ToDecimal(reader["SellingPrice"]);
                            }
                        }

                        if (request.CostPrice > sellingPrice)
                        {
                            throw new InvalidOperationException(
                                "Cost is above the selling price for " + productName +
                                ". Update the product's selling price first.");
                        }

                        int after = before + request.Quantity;

                        int stockInId;

                        const string insertSql = @"
INSERT INTO dbo.StockIns
    (SupplierID, ProductID, Quantity, CostPrice, ReceivedOn, Note, PerformedBy)
VALUES
    (@SupplierID, @ProductID, @Quantity, @CostPrice, @ReceivedOn, @Note, @PerformedBy);
SELECT CAST(SCOPE_IDENTITY() AS int);";

                        using (SqlCommand insert = new SqlCommand(insertSql, con, tx))
                        {
                            insert.Parameters.AddWithValue("@SupplierID",
                                request.SupplierID.HasValue
                                    ? (object)request.SupplierID.Value
                                    : DBNull.Value);
                            insert.Parameters.AddWithValue("@ProductID", request.ProductID);
                            insert.Parameters.AddWithValue("@Quantity", request.Quantity);
                            insert.Parameters.AddWithValue("@CostPrice", request.CostPrice);
                            insert.Parameters.AddWithValue("@ReceivedOn", request.ReceivedOn);
                            insert.Parameters.AddWithValue("@Note", ValueOrDbNull(request.Note));
                            insert.Parameters.AddWithValue("@PerformedBy", ValueOrDbNull(request.PerformedBy));

                            stockInId = Convert.ToInt32(insert.ExecuteScalar());
                        }

                        if (request.SupplierID.HasValue)
                        {
                            const string linkSql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.SupplierProducts
               WHERE SupplierID = @Supplier AND ProductID = @Product)
    INSERT INTO dbo.SupplierProducts (SupplierID, ProductID)
    VALUES (@Supplier, @Product);";

                            using (SqlCommand link = new SqlCommand(linkSql, con, tx))
                            {
                                link.Parameters.AddWithValue("@Supplier", request.SupplierID.Value);
                                link.Parameters.AddWithValue("@Product", request.ProductID);
                                link.ExecuteNonQuery();
                            }
                        }

                        const string updateSql = @"
UPDATE dbo.Products
SET CurrentStock = @After,
    CostPrice = @Cost
WHERE ProductID = @Id
  AND IsActive = 1";

                        using (SqlCommand update = new SqlCommand(updateSql, con, tx))
                        {
                            update.Parameters.AddWithValue("@After", after);
                            update.Parameters.AddWithValue("@Cost", request.CostPrice);
                            update.Parameters.AddWithValue("@Id", request.ProductID);

                            if (update.ExecuteNonQuery() == 0)
                            {
                                throw new InvalidOperationException("This product no longer exists.");
                            }
                        }

                        StockLedger.Insert(
                            con,
                            tx,
                            request.ProductID,
                            "StockIn",
                            request.Quantity,
                            before,
                            after,
                            request.CostPrice,
                            null,
                            "StockIn",
                            stockInId,
                            request.Note,
                            request.PerformedBy,
                            request.ReceivedOn);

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

        /// <summary>Applies an adjustment and returns the signed stock delta.</summary>
        public int AdjustStock(StockAdjustmentRequest request)
        {
            if (request == null)
            {
                throw new InvalidOperationException("No adjustment details were provided.");
            }

            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                throw new InvalidOperationException("Choose a reason for the adjustment.");
            }

            if (!request.IsRecount && request.Quantity <= 0)
            {
                throw new InvalidOperationException("Enter a quantity greater than zero.");
            }

            if (request.IsRecount && request.Quantity < 0)
            {
                throw new InvalidOperationException("Counted stock cannot be negative.");
            }

            DatabaseSchema.Ensure();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        int before;
                        decimal cost;

                        const string readSql = @"
SELECT CurrentStock, CostPrice
FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
WHERE ProductID = @Id AND IsActive = 1";

                        using (SqlCommand read = new SqlCommand(readSql, con, tx))
                        {
                            read.Parameters.AddWithValue("@Id", request.ProductID);

                            using (SqlDataReader reader = read.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new InvalidOperationException("This product no longer exists.");
                                }

                                before = Convert.ToInt32(reader["CurrentStock"]);
                                cost = Convert.ToDecimal(reader["CostPrice"]);
                            }
                        }

                        int after = request.IsRecount
                            ? request.Quantity
                            : before - request.Quantity;

                        if (after < 0)
                        {
                            throw new InvalidOperationException(
                                "That would take stock below zero. Only " + before + " available.");
                        }

                        int delta = after - before;

                        using (SqlCommand update = new SqlCommand(
                            "UPDATE dbo.Products SET CurrentStock = @After WHERE ProductID = @Id AND IsActive = 1",
                            con,
                            tx))
                        {
                            update.Parameters.AddWithValue("@After", after);
                            update.Parameters.AddWithValue("@Id", request.ProductID);

                            if (update.ExecuteNonQuery() == 0)
                            {
                                throw new InvalidOperationException("This product no longer exists.");
                            }
                        }

                        if (delta != 0)
                        {
                            StockLedger.Insert(
                                con,
                                tx,
                                request.ProductID,
                                "Adjustment",
                                delta,
                                before,
                                after,
                                cost,
                                request.Reason,
                                null,
                                null,
                                request.Note,
                                request.PerformedBy,
                                DateTime.Now);
                        }

                        tx.Commit();
                        return delta;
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

        public List<LowStockItem> GetLowStock(int limit)
        {
            DatabaseSchema.Ensure();

            List<LowStockItem> items = new List<LowStockItem>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                string sql = @"
SELECT TOP (" + Math.Max(1, limit) + @")
       p.ProductID, p.ProductName, p.CurrentStock, p.ReorderLevel, p.Unit,
       COALESCE(lastSupplier.SupplierName, firstSupplier.SupplierName, N'') AS SupplierName
FROM dbo.Products p
OUTER APPLY
(
    SELECT TOP (1) s.SupplierName
    FROM dbo.StockIns si
    INNER JOIN dbo.Suppliers s ON s.SupplierID = si.SupplierID
    WHERE si.ProductID = p.ProductID
    ORDER BY si.ReceivedOn DESC, si.StockInID DESC
) lastSupplier
OUTER APPLY
(
    SELECT TOP (1) s.SupplierName
    FROM dbo.SupplierProducts sp
    INNER JOIN dbo.Suppliers s ON s.SupplierID = sp.SupplierID
    WHERE sp.ProductID = p.ProductID
    ORDER BY s.SupplierName
) firstSupplier
WHERE p.IsActive = 1
  AND p.CurrentStock <= p.ReorderLevel
ORDER BY CASE WHEN p.CurrentStock <= 0 THEN 0 ELSE 1 END,
         (p.CurrentStock - p.ReorderLevel),
         p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            LowStockItem item = new LowStockItem();
                            item.ProductID = Convert.ToInt32(reader["ProductID"]);
                            item.ProductName = Convert.ToString(reader["ProductName"]);
                            item.CurrentStock = Convert.ToInt32(reader["CurrentStock"]);
                            item.ReorderLevel = Convert.ToInt32(reader["ReorderLevel"]);
                            item.Unit = reader["Unit"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Unit"]);
                            item.SupplierName = reader["SupplierName"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["SupplierName"]);

                            items.Add(item);
                        }
                    }
                }
            }

            return items;
        }

        public List<RestockGroup> GetRestockGroups()
        {
            DatabaseSchema.Ensure();

            List<RestockItem> items = new List<RestockItem>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT p.ProductID, p.ProductName, p.Category, p.Unit, p.CurrentStock,
       p.ReorderLevel, p.CostPrice,
       COALESCE(lastSupplier.SupplierName, firstSupplier.SupplierName, N'') AS SupplierName
FROM dbo.Products p
OUTER APPLY
(
    SELECT TOP (1) s.SupplierName
    FROM dbo.StockIns si
    INNER JOIN dbo.Suppliers s ON s.SupplierID = si.SupplierID
    WHERE si.ProductID = p.ProductID
    ORDER BY si.ReceivedOn DESC, si.StockInID DESC
) lastSupplier
OUTER APPLY
(
    SELECT TOP (1) s.SupplierName
    FROM dbo.SupplierProducts sp
    INNER JOIN dbo.Suppliers s ON s.SupplierID = sp.SupplierID
    WHERE sp.ProductID = p.ProductID
    ORDER BY s.SupplierName
) firstSupplier
WHERE p.IsActive = 1
  AND p.CurrentStock <= p.ReorderLevel
ORDER BY SupplierName, p.ProductName";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            RestockItem item = new RestockItem();
                            item.ProductID = Convert.ToInt32(reader["ProductID"]);
                            item.ProductName = Convert.ToString(reader["ProductName"]);
                            item.Category = reader["Category"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Category"]);
                            item.Unit = reader["Unit"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["Unit"]);
                            item.CurrentStock = Convert.ToInt32(reader["CurrentStock"]);
                            item.ReorderLevel = Convert.ToInt32(reader["ReorderLevel"]);
                            item.CostPrice = Convert.ToDecimal(reader["CostPrice"]);
                            item.SupplierName = reader["SupplierName"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToString(reader["SupplierName"]);

                            int target = item.ReorderLevel * 2;
                            int suggested = target - item.CurrentStock;
                            item.SuggestedQuantity = Math.Max(1, suggested);

                            items.Add(item);
                        }
                    }
                }
            }

            List<RestockGroup> groups = new List<RestockGroup>();

            for (int i = 0; i < items.Count; i++)
            {
                RestockItem item = items[i];
                string name = string.IsNullOrWhiteSpace(item.SupplierName)
                    ? "Unassigned"
                    : item.SupplierName;

                RestockGroup group = null;

                for (int g = 0; g < groups.Count; g++)
                {
                    if (string.Equals(groups[g].SupplierName, name, StringComparison.OrdinalIgnoreCase))
                    {
                        group = groups[g];
                        break;
                    }
                }

                if (group == null)
                {
                    group = new RestockGroup();
                    group.SupplierName = name;
                    groups.Add(group);
                }

                group.Items.Add(item);
            }

            groups.Sort(delegate(RestockGroup a, RestockGroup b)
            {
                return string.Compare(a.SupplierName, b.SupplierName, StringComparison.OrdinalIgnoreCase);
            });

            return groups;
        }

        public List<SupplierPurchase> GetPurchasesBySupplier(DateTime from, DateTime to)
        {
            DatabaseSchema.Ensure();

            List<SupplierPurchase> purchases = new List<SupplierPurchase>();

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                const string sql = @"
SELECT ISNULL(s.SupplierName, N'No supplier / walk-in') AS SupplierName,
       COUNT(*) AS Deliveries,
       ISNULL(SUM(si.Quantity), 0) AS Units,
       ISNULL(SUM(si.Quantity * si.CostPrice), 0) AS Total
FROM dbo.StockIns si
LEFT JOIN dbo.Suppliers s ON s.SupplierID = si.SupplierID
WHERE si.ReceivedOn >= @From
  AND si.ReceivedOn < DATEADD(day, 1, @To)
GROUP BY s.SupplierName
ORDER BY Total DESC";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@From", from.Date);
                    cmd.Parameters.AddWithValue("@To", to.Date);
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            SupplierPurchase purchase = new SupplierPurchase();
                            purchase.SupplierName = Convert.ToString(reader["SupplierName"]);
                            purchase.Deliveries = Convert.ToInt32(reader["Deliveries"]);
                            purchase.Units = Convert.ToInt32(reader["Units"]);
                            purchase.Total = Convert.ToDecimal(reader["Total"]);
                            purchases.Add(purchase);
                        }
                    }
                }
            }

            return purchases;
        }

        public List<StockValuePoint> GetStockValueSeries(DateTime from, DateTime to)
        {
            DatabaseSchema.Ensure();

            DateTime start = from.Date;
            DateTime end = to.Date;

            if (start > end)
            {
                DateTime swap = start;
                start = end;
                end = swap;
            }

            int dayCount = (end - start).Days + 1;
            if (dayCount <= 0)
            {
                dayCount = 1;
            }

            decimal[] values = new decimal[dayCount];

            using (SqlConnection con = new SqlConnection(Db.ConnectionString))
            {
                Dictionary<int, Product> products = new Dictionary<int, Product>();

                using (SqlCommand cmd = new SqlCommand(
                    @"SELECT ProductID, ProductName, Category, CostPrice, SellingPrice,
                             CurrentStock, ReorderLevel, Unit, IsActive
                      FROM dbo.Products WHERE IsActive = 1",
                    con))
                {
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            Product product = ProductRepository.Read(reader);
                            products[product.ProductID] = product;
                        }
                    }
                }

                Dictionary<int, Dictionary<DateTime, int>> deltas =
                    new Dictionary<int, Dictionary<DateTime, int>>();

                using (SqlCommand cmd = new SqlCommand(
                    @"SELECT ProductID, CAST(OccurredOn AS date) AS Day, SUM(QuantityDelta) AS Delta
                      FROM dbo.StockMovements
                      WHERE OccurredOn >= @From
                      GROUP BY ProductID, CAST(OccurredOn AS date)",
                    con))
                {
                    cmd.Parameters.AddWithValue("@From", start);
                    cmd.Parameters.AddWithValue("@To", end.AddDays(1));

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int productId = Convert.ToInt32(reader["ProductID"]);

                            if (!products.ContainsKey(productId))
                            {
                                continue;
                            }

                            DateTime day = Convert.ToDateTime(reader["Day"]).Date;
                            int delta = Convert.ToInt32(reader["Delta"]);

                            Dictionary<DateTime, int> byDay;

                            if (!deltas.TryGetValue(productId, out byDay))
                            {
                                byDay = new Dictionary<DateTime, int>();
                                deltas[productId] = byDay;
                            }

                            byDay[day] = delta;
                        }
                    }
                }

                foreach (KeyValuePair<int, Product> pair in products)
                {
                    Product product = pair.Value;
                    Dictionary<DateTime, int> byDay;

                    if (!deltas.TryGetValue(pair.Key, out byDay))
                    {
                        byDay = new Dictionary<DateTime, int>();
                    }

                    int suffix = 0;

                    // Movements after the selected range still affect today's stock,
                    // so they must be removed before walking backwards.
                    foreach (KeyValuePair<DateTime, int> entry in byDay)
                    {
                        if (entry.Key > end)
                        {
                            suffix += entry.Value;
                        }
                    }

                    for (int i = dayCount - 1; i >= 0; i--)
                    {
                        DateTime day = start.AddDays(i);
                        int stock = product.CurrentStock - suffix;

                        if (stock < 0)
                        {
                            stock = 0;
                        }

                        values[i] += stock * product.CostPrice;

                        int dayDelta;

                        if (byDay.TryGetValue(day, out dayDelta))
                        {
                            suffix += dayDelta;
                        }
                    }
                }
            }

            List<StockValuePoint> points = new List<StockValuePoint>();

            for (int i = 0; i < dayCount; i++)
            {
                StockValuePoint point = new StockValuePoint();
                point.Day = start.AddDays(i);
                point.Value = values[i];
                points.Add(point);
            }

            return points;
        }

        private static StockMovement ReadMovement(SqlDataReader reader)
        {
            StockMovement movement = new StockMovement();
            movement.MovementID = Convert.ToInt64(reader["MovementID"]);
            movement.ProductID = Convert.ToInt32(reader["ProductID"]);
            movement.ProductName = Convert.ToString(reader["ProductName"]);
            movement.MovementType = Convert.ToString(reader["MovementType"]);
            movement.QuantityDelta = Convert.ToInt32(reader["QuantityDelta"]);
            movement.QuantityBefore = Convert.ToInt32(reader["QuantityBefore"]);
            movement.QuantityAfter = Convert.ToInt32(reader["QuantityAfter"]);
            movement.UnitCost = reader["UnitCost"] == DBNull.Value
                ? (decimal?)null
                : Convert.ToDecimal(reader["UnitCost"]);
            movement.Reason = reader["Reason"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Reason"]);
            movement.ReferenceType = reader["ReferenceType"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["ReferenceType"]);
            movement.ReferenceID = reader["ReferenceID"] == DBNull.Value
                ? (int?)null
                : Convert.ToInt32(reader["ReferenceID"]);
            movement.Note = reader["Note"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["Note"]);
            movement.PerformedBy = reader["PerformedBy"] == DBNull.Value
                ? string.Empty
                : Convert.ToString(reader["PerformedBy"]);
            movement.OccurredOn = Convert.ToDateTime(reader["OccurredOn"]);

            return movement;
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
