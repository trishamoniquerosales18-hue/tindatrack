using System;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Raised when the automatic schema upgrade cannot finish. The startup code
    /// turns this into a friendly message instead of letting the app crash.
    /// </summary>
    internal sealed class SchemaUpgradeException : Exception
    {
        public SchemaUpgradeException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// Brings an existing TindaTrackDB up to the columns and tables the current
    /// screens expect. Fresh databases get the same shape from SQLQuery1.sql;
    /// this runs once per process so an older database keeps working without a
    /// manual migration step.
    ///
    /// Each step runs as its own SqlCommand inside one transaction. That matters
    /// because SQL Server validates a whole batch before running it: a later
    /// statement that mentions a column added earlier in the same batch would
    /// fail with "Invalid column name". Splitting the upgrade into separate
    /// commands lets each step see the columns added by the previous step.
    /// </summary>
    internal static class DatabaseSchema
    {
        private static readonly object Gate = new object();
        private static bool ensured;

        private sealed class Step
        {
            public Step(string name, string sql)
            {
                Name = name;
                Sql = sql;
            }

            public string Name { get; private set; }
            public string Sql { get; private set; }
        }

        public static void Ensure()
        {
            if (ensured)
            {
                return;
            }

            lock (Gate)
            {
                if (ensured)
                {
                    return;
                }

                SqlConnection con = null;
                SqlTransaction tx = null;

                try
                {
                    con = new SqlConnection(Db.ConnectionString);
                    con.Open();

                    tx = con.BeginTransaction();

                    for (int i = 0; i < Steps.Length; i++)
                    {
                        Step step = Steps[i];

                        try
                        {
                            using (SqlCommand cmd = new SqlCommand(step.Sql, con, tx))
                            {
                                cmd.CommandTimeout = 60;
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (Exception ex)
                        {
                            throw new SchemaUpgradeException(
                                "TindaTrack could not prepare the database.\r\n\r\n" +
                                "Failed step " + (i + 1) + " of " + Steps.Length +
                                ": " + step.Name + "\r\n\r\n" +
                                "SQL error:\r\n" + ex.Message,
                                ex);
                        }
                    }

                    tx.Commit();
                    ensured = true;
                }
                catch (SchemaUpgradeException)
                {
                    Rollback(tx);
                    throw;
                }
                catch (Exception ex)
                {
                    Rollback(tx);

                    throw new SchemaUpgradeException(
                        "TindaTrack could not connect to the database.\r\n\r\n" +
                        "Make sure SQL Server LocalDB is running and that the " +
                        "TindaTrackDB connection in App.config is correct.\r\n\r\n" +
                        "SQL error:\r\n" + ex.Message,
                        ex);
                }
                finally
                {
                    if (tx != null)
                    {
                        tx.Dispose();
                    }

                    if (con != null)
                    {
                        con.Dispose();
                    }
                }
            }
        }

        private static void Rollback(SqlTransaction tx)
        {
            if (tx == null)
            {
                return;
            }

            try
            {
                tx.Rollback();
            }
            catch (Exception)
            {
                // The original failure is the one worth reporting.
            }
        }

        private static readonly Step[] Steps = new Step[]
        {
            new Step("Create the Users table", @"
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        UserID       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        Username     NVARCHAR(50)  NOT NULL,
        PasswordHash NVARCHAR(255) NOT NULL,
        Role         NVARCHAR(20)  NOT NULL CONSTRAINT DF_Users_Role DEFAULT (N'Staff'),
        IsActive     BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
        CreatedAt    DATETIME      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT UQ_Users_Username UNIQUE (Username)
    );
END;"),

            new Step("Normalise Users roles", @"
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1
               FROM sys.check_constraints
               WHERE name = N'CK_Users_Role'
                 AND parent_object_id = OBJECT_ID(N'dbo.Users'))
    BEGIN
        ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;
    END;

    UPDATE dbo.Users
    SET Role = N'Staff'
    WHERE Role IS NULL
       OR Role NOT IN (N'Admin', N'Staff');

    ALTER TABLE dbo.Users WITH CHECK
        ADD CONSTRAINT CK_Users_Role
        CHECK (Role IN (N'Admin', N'Staff'));
END;"),

            new Step("Create the Products table", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products
    (
        ProductID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
        ProductName  NVARCHAR(100) NOT NULL,
        Category     NVARCHAR(50)  NULL,
        CostPrice    DECIMAL(10,2) NOT NULL CONSTRAINT DF_Products_CostPrice DEFAULT (0),
        SellingPrice DECIMAL(10,2) NOT NULL CONSTRAINT DF_Products_SellingPrice DEFAULT (0),
        CurrentStock INT           NOT NULL CONSTRAINT DF_Products_CurrentStock DEFAULT (0),
        ReorderLevel INT           NOT NULL CONSTRAINT DF_Products_ReorderLevel DEFAULT (0),
        Unit         NVARCHAR(20)  NULL,
        IsActive     BIT           NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
        CreatedAt    DATETIME      NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT (GETDATE())
    );
END;"),

            new Step("Add missing Products columns", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Products', N'Category') IS NULL
        ALTER TABLE dbo.Products ADD Category NVARCHAR(50) NULL;

    IF COL_LENGTH(N'dbo.Products', N'CostPrice') IS NULL
        ALTER TABLE dbo.Products ADD CostPrice DECIMAL(10,2) NOT NULL
            CONSTRAINT DF_Products_CostPrice DEFAULT (0);

    IF COL_LENGTH(N'dbo.Products', N'SellingPrice') IS NULL
        ALTER TABLE dbo.Products ADD SellingPrice DECIMAL(10,2) NOT NULL
            CONSTRAINT DF_Products_SellingPrice DEFAULT (0);

    IF COL_LENGTH(N'dbo.Products', N'CurrentStock') IS NULL
        ALTER TABLE dbo.Products ADD CurrentStock INT NOT NULL
            CONSTRAINT DF_Products_CurrentStock DEFAULT (0);

    IF COL_LENGTH(N'dbo.Products', N'ReorderLevel') IS NULL
        ALTER TABLE dbo.Products ADD ReorderLevel INT NOT NULL
            CONSTRAINT DF_Products_ReorderLevel DEFAULT (0);

    IF COL_LENGTH(N'dbo.Products', N'Unit') IS NULL
        ALTER TABLE dbo.Products ADD Unit NVARCHAR(20) NULL;

    IF COL_LENGTH(N'dbo.Products', N'IsActive') IS NULL
        ALTER TABLE dbo.Products ADD IsActive BIT NOT NULL
            CONSTRAINT DF_Products_IsActive DEFAULT (1);

    IF COL_LENGTH(N'dbo.Products', N'CreatedAt') IS NULL
        ALTER TABLE dbo.Products ADD CreatedAt DATETIME NOT NULL
            CONSTRAINT DF_Products_CreatedAt DEFAULT (GETDATE());
END;"),

            new Step("Copy legacy StockQuantity into CurrentStock", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Products', N'StockQuantity') IS NOT NULL
    EXEC(N'UPDATE dbo.Products
           SET CurrentStock = StockQuantity
           WHERE CurrentStock = 0
             AND StockQuantity > 0;');"),

            new Step("Copy legacy LowStockThreshold into ReorderLevel", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Products', N'LowStockThreshold') IS NOT NULL
    EXEC(N'UPDATE dbo.Products
           SET ReorderLevel = LowStockThreshold
           WHERE ReorderLevel = 0
             AND LowStockThreshold > 0;');"),

            new Step("Make the old Barcode column nullable", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Products', N'Barcode') IS NOT NULL
   AND EXISTS (SELECT 1
               FROM sys.columns
               WHERE object_id = OBJECT_ID(N'dbo.Products')
                 AND name = N'Barcode'
                 AND is_nullable = 0)
    EXEC(N'ALTER TABLE dbo.Products ALTER COLUMN Barcode NVARCHAR(50) NULL;');"),

            new Step("Create the Products active index", @"
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_Products_IsActive'
                     AND object_id = OBJECT_ID(N'dbo.Products'))
    CREATE INDEX IX_Products_IsActive ON dbo.Products (IsActive);"),

            new Step("Create the Sales table", @"
IF OBJECT_ID(N'dbo.Sales', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Sales
    (
        SaleID       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Sales PRIMARY KEY,
        SaleDate     DATETIME      NOT NULL CONSTRAINT DF_Sales_SaleDate DEFAULT (GETDATE()),
        TotalAmount  DECIMAL(12,2) NOT NULL CONSTRAINT DF_Sales_TotalAmount DEFAULT (0),
        PaymentType  NVARCHAR(20)  NULL,
        CustomerName NVARCHAR(100) NULL,
        UserID       INT           NULL,
        CONSTRAINT FK_Sales_Users FOREIGN KEY (UserID) REFERENCES dbo.Users (UserID)
    );
END;"),

            new Step("Add missing Sales columns", @"
IF OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Sales', N'SaleDate') IS NULL
        ALTER TABLE dbo.Sales ADD SaleDate DATETIME NOT NULL
            CONSTRAINT DF_Sales_SaleDate DEFAULT (GETDATE());

    IF COL_LENGTH(N'dbo.Sales', N'TotalAmount') IS NULL
        ALTER TABLE dbo.Sales ADD TotalAmount DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Sales_TotalAmount DEFAULT (0);

    IF COL_LENGTH(N'dbo.Sales', N'PaymentType') IS NULL
        ALTER TABLE dbo.Sales ADD PaymentType NVARCHAR(20) NULL;

    IF COL_LENGTH(N'dbo.Sales', N'CustomerName') IS NULL
        ALTER TABLE dbo.Sales ADD CustomerName NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Sales', N'UserID') IS NULL
        ALTER TABLE dbo.Sales ADD UserID INT NULL;
END;"),

            new Step("Create the Sales date index", @"
IF OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_Sales_SaleDate'
                     AND object_id = OBJECT_ID(N'dbo.Sales'))
    CREATE INDEX IX_Sales_SaleDate ON dbo.Sales (SaleDate);"),

            new Step("Create the SaleItems table", @"
IF OBJECT_ID(N'dbo.SaleItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SaleItems
    (
        SaleItemID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SaleItems PRIMARY KEY,
        SaleID     INT           NOT NULL,
        ProductID  INT           NULL,
        Quantity   INT           NOT NULL CONSTRAINT DF_SaleItems_Quantity DEFAULT (1),
        UnitPrice  DECIMAL(10,2) NOT NULL CONSTRAINT DF_SaleItems_UnitPrice DEFAULT (0),
        CONSTRAINT FK_SaleItems_Sales FOREIGN KEY (SaleID)
            REFERENCES dbo.Sales (SaleID) ON DELETE CASCADE,
        CONSTRAINT FK_SaleItems_Products FOREIGN KEY (ProductID)
            REFERENCES dbo.Products (ProductID)
    );
END;"),

            new Step("Add missing SaleItems columns", @"
IF OBJECT_ID(N'dbo.SaleItems', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.SaleItems', N'SaleID') IS NULL
        ALTER TABLE dbo.SaleItems ADD SaleID INT NULL;

    IF COL_LENGTH(N'dbo.SaleItems', N'ProductID') IS NULL
        ALTER TABLE dbo.SaleItems ADD ProductID INT NULL;

    IF COL_LENGTH(N'dbo.SaleItems', N'Quantity') IS NULL
        ALTER TABLE dbo.SaleItems ADD Quantity INT NOT NULL
            CONSTRAINT DF_SaleItems_Quantity DEFAULT (1);

    IF COL_LENGTH(N'dbo.SaleItems', N'UnitPrice') IS NULL
        ALTER TABLE dbo.SaleItems ADD UnitPrice DECIMAL(10,2) NOT NULL
            CONSTRAINT DF_SaleItems_UnitPrice DEFAULT (0);
END;"),

            new Step("Create the SaleItems sale index", @"
IF OBJECT_ID(N'dbo.SaleItems', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_SaleItems_SaleID'
                     AND object_id = OBJECT_ID(N'dbo.SaleItems'))
    CREATE INDEX IX_SaleItems_SaleID ON dbo.SaleItems (SaleID);"),

            new Step("Create the Utang table", @"
IF OBJECT_ID(N'dbo.Utang', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Utang
    (
        UtangID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Utang PRIMARY KEY,
        CustomerName NVARCHAR(100) NOT NULL,
        Amount       DECIMAL(12,2) NOT NULL CONSTRAINT DF_Utang_Amount DEFAULT (0),
        AmountPaid   DECIMAL(12,2) NOT NULL CONSTRAINT DF_Utang_AmountPaid DEFAULT (0),
        BorrowedOn   DATETIME      NOT NULL CONSTRAINT DF_Utang_BorrowedOn DEFAULT (GETDATE()),
        DueOn        DATETIME      NULL,
        IsSettled    BIT           NOT NULL CONSTRAINT DF_Utang_IsSettled DEFAULT (0),
        SaleID       INT           NULL,
        CONSTRAINT FK_Utang_Sales FOREIGN KEY (SaleID)
            REFERENCES dbo.Sales (SaleID)
    );
END;"),

            new Step("Add missing Utang columns", @"
IF OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Utang', N'CustomerName') IS NULL
        ALTER TABLE dbo.Utang ADD CustomerName NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Utang', N'Amount') IS NULL
        ALTER TABLE dbo.Utang ADD Amount DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Utang_Amount DEFAULT (0);

    IF COL_LENGTH(N'dbo.Utang', N'AmountPaid') IS NULL
        ALTER TABLE dbo.Utang ADD AmountPaid DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Utang_AmountPaid DEFAULT (0);

    IF COL_LENGTH(N'dbo.Utang', N'BorrowedOn') IS NULL
        ALTER TABLE dbo.Utang ADD BorrowedOn DATETIME NOT NULL
            CONSTRAINT DF_Utang_BorrowedOn DEFAULT (GETDATE());

    IF COL_LENGTH(N'dbo.Utang', N'DueOn') IS NULL
        ALTER TABLE dbo.Utang ADD DueOn DATETIME NULL;

    IF COL_LENGTH(N'dbo.Utang', N'IsSettled') IS NULL
        ALTER TABLE dbo.Utang ADD IsSettled BIT NOT NULL
            CONSTRAINT DF_Utang_IsSettled DEFAULT (0);

    IF COL_LENGTH(N'dbo.Utang', N'SaleID') IS NULL
        ALTER TABLE dbo.Utang ADD SaleID INT NULL;
END;"),

            new Step("Create the Utang customer index", @"
IF OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_Utang_CustomerName'
                     AND object_id = OBJECT_ID(N'dbo.Utang'))
    CREATE INDEX IX_Utang_CustomerName ON dbo.Utang (CustomerName);"),

            new Step("Create the Customers table", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Customers
    (
        CustomerID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
        Name       NVARCHAR(100) NOT NULL,
        Phone      NVARCHAR(20)  NULL,
        Address    NVARCHAR(200) NULL,
        Notes       NVARCHAR(500) NULL,
        IsActive    BIT           NOT NULL CONSTRAINT DF_Customers_IsActive DEFAULT (1),
        CreditLimit DECIMAL(12,2) NOT NULL CONSTRAINT DF_Customers_CreditLimit DEFAULT (500),
        CreatedAt   DATETIME      NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt   DATETIME      NULL,
        CONSTRAINT UQ_Customers_Name UNIQUE (Name),
        CONSTRAINT CK_Customers_CreditLimit CHECK (CreditLimit >= 0)
    );
END;"),

            new Step("Add missing Customers columns", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Customers', N'Phone') IS NULL
        ALTER TABLE dbo.Customers ADD Phone NVARCHAR(20) NULL;

    IF COL_LENGTH(N'dbo.Customers', N'Address') IS NULL
        ALTER TABLE dbo.Customers ADD Address NVARCHAR(200) NULL;

    IF COL_LENGTH(N'dbo.Customers', N'Notes') IS NULL
        ALTER TABLE dbo.Customers ADD Notes NVARCHAR(500) NULL;

    IF COL_LENGTH(N'dbo.Customers', N'IsActive') IS NULL
        ALTER TABLE dbo.Customers ADD IsActive BIT NOT NULL
            CONSTRAINT DF_Customers_IsActive DEFAULT (1);

    IF COL_LENGTH(N'dbo.Customers', N'CreditLimit') IS NULL
        ALTER TABLE dbo.Customers ADD CreditLimit DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Customers_CreditLimit DEFAULT (500);

    IF COL_LENGTH(N'dbo.Customers', N'CreatedAt') IS NULL
        ALTER TABLE dbo.Customers ADD CreatedAt DATETIME NOT NULL
            CONSTRAINT DF_Customers_CreatedAt DEFAULT (GETDATE());

    IF COL_LENGTH(N'dbo.Customers', N'UpdatedAt') IS NULL
        ALTER TABLE dbo.Customers ADD UpdatedAt DATETIME NULL;
END;"),

            new Step("Add the Customers credit-limit check", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Customers', N'CreditLimit') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE name = N'CK_Customers_CreditLimit'
                     AND parent_object_id = OBJECT_ID(N'dbo.Customers'))
    EXEC(N'IF NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE CreditLimit < 0)
           ALTER TABLE dbo.Customers WITH CHECK
               ADD CONSTRAINT CK_Customers_CreditLimit CHECK (CreditLimit >= 0);');"),

            new Step("Add the Customers unique name", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.key_constraints
                   WHERE name = N'UQ_Customers_Name'
                     AND parent_object_id = OBJECT_ID(N'dbo.Customers'))
   AND NOT EXISTS (SELECT 1
                   FROM dbo.Customers
                   GROUP BY Name
                   HAVING COUNT(*) > 1)
    ALTER TABLE dbo.Customers
        ADD CONSTRAINT UQ_Customers_Name UNIQUE (Name);"),

            new Step("Create the CreditLedger table", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CreditLedger
    (
        LedgerID      BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CreditLedger PRIMARY KEY,
        CustomerID    INT           NOT NULL,
        EntryDate     DATETIME      NOT NULL CONSTRAINT DF_CreditLedger_EntryDate DEFAULT (GETDATE()),
        EntryType     NVARCHAR(20)  NOT NULL,
        Reference     NVARCHAR(100) NULL,
        SaleID        INT           NULL,
        Amount        DECIMAL(12,2) NOT NULL,
        Note          NVARCHAR(500) NULL,
        PerformedBy   NVARCHAR(100) NULL,
        ApprovedBy    NVARCHAR(100) NULL,
        LegacyUtangID INT           NULL,
        CreatedAt     DATETIME      NOT NULL CONSTRAINT DF_CreditLedger_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_CreditLedger_Customers FOREIGN KEY (CustomerID)
            REFERENCES dbo.Customers (CustomerID),
        CONSTRAINT FK_CreditLedger_Sales FOREIGN KEY (SaleID)
            REFERENCES dbo.Sales (SaleID),
        CONSTRAINT CK_CreditLedger_EntryType
            CHECK (EntryType IN (N'Utang', N'Payment')),
        CONSTRAINT CK_CreditLedger_Amount CHECK (Amount <> 0)
    );
END;"),

            new Step("Add missing CreditLedger columns", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.CreditLedger', N'EntryDate') IS NULL
        ALTER TABLE dbo.CreditLedger ADD EntryDate DATETIME NOT NULL
            CONSTRAINT DF_CreditLedger_EntryDate DEFAULT (GETDATE());

    IF COL_LENGTH(N'dbo.CreditLedger', N'EntryType') IS NULL
        ALTER TABLE dbo.CreditLedger ADD EntryType NVARCHAR(20) NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'Reference') IS NULL
        ALTER TABLE dbo.CreditLedger ADD Reference NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'SaleID') IS NULL
        ALTER TABLE dbo.CreditLedger ADD SaleID INT NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'Amount') IS NULL
        ALTER TABLE dbo.CreditLedger ADD Amount DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_CreditLedger_Amount DEFAULT (0);

    IF COL_LENGTH(N'dbo.CreditLedger', N'Note') IS NULL
        ALTER TABLE dbo.CreditLedger ADD Note NVARCHAR(500) NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'PerformedBy') IS NULL
        ALTER TABLE dbo.CreditLedger ADD PerformedBy NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'LegacyUtangID') IS NULL
        ALTER TABLE dbo.CreditLedger ADD LegacyUtangID INT NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'ApprovedBy') IS NULL
        ALTER TABLE dbo.CreditLedger ADD ApprovedBy NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.CreditLedger', N'CreatedAt') IS NULL
        ALTER TABLE dbo.CreditLedger ADD CreatedAt DATETIME NOT NULL
            CONSTRAINT DF_CreditLedger_CreatedAt DEFAULT (GETDATE());
END;"),

            new Step("Add the CreditLedger customer foreign key", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                   WHERE name = N'FK_CreditLedger_Customers'
                     AND parent_object_id = OBJECT_ID(N'dbo.CreditLedger'))
    ALTER TABLE dbo.CreditLedger WITH CHECK
        ADD CONSTRAINT FK_CreditLedger_Customers FOREIGN KEY (CustomerID)
            REFERENCES dbo.Customers (CustomerID);"),

            new Step("Add the CreditLedger sale foreign key", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                   WHERE name = N'FK_CreditLedger_Sales'
                     AND parent_object_id = OBJECT_ID(N'dbo.CreditLedger'))
    ALTER TABLE dbo.CreditLedger WITH CHECK
        ADD CONSTRAINT FK_CreditLedger_Sales FOREIGN KEY (SaleID)
            REFERENCES dbo.Sales (SaleID);"),

            new Step("Create the CreditLedger customer date index", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_CreditLedger_Customer_EntryDate'
                     AND object_id = OBJECT_ID(N'dbo.CreditLedger'))
    CREATE INDEX IX_CreditLedger_Customer_EntryDate
        ON dbo.CreditLedger (CustomerID, EntryDate);"),

            new Step("Create the CreditLedger legacy utang index", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'UX_CreditLedger_LegacyUtang'
                     AND object_id = OBJECT_ID(N'dbo.CreditLedger'))
   AND NOT EXISTS (SELECT 1
                   FROM dbo.CreditLedger
                   WHERE LegacyUtangID IS NOT NULL
                   GROUP BY LegacyUtangID, EntryType
                   HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_CreditLedger_LegacyUtang
        ON dbo.CreditLedger (LegacyUtangID, EntryType)
        WHERE LegacyUtangID IS NOT NULL;"),

            new Step("Backfill customer names from Utang", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT u.CustomerName
    FROM dbo.Utang u
    WHERE u.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(u.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = u.CustomerName);"),

            new Step("Backfill customer names from Sales", @"
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT s.CustomerName
    FROM dbo.Sales s
    WHERE s.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(s.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = s.CustomerName);"),

            new Step("Backfill CreditLedger utang entries", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
    INSERT INTO dbo.CreditLedger
        (CustomerID, EntryDate, EntryType, Reference, SaleID, Amount,
         Note, PerformedBy, LegacyUtangID)
    SELECT c.CustomerID,
           u.BorrowedOn,
           N'Utang',
           CASE WHEN u.SaleID IS NOT NULL
                THEN N'Sale #' + CONVERT(NVARCHAR(20), u.SaleID)
                ELSE N'Legacy utang' END,
           u.SaleID,
           u.Amount,
           N'Imported from Utang',
           N'System',
           u.UtangID
    FROM dbo.Utang u
    INNER JOIN dbo.Customers c ON c.Name = u.CustomerName
    WHERE u.Amount > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.CreditLedger l
                      WHERE l.LegacyUtangID = u.UtangID
                        AND l.EntryType = N'Utang');"),

            new Step("Backfill CreditLedger payment entries", @"
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
    INSERT INTO dbo.CreditLedger
        (CustomerID, EntryDate, EntryType, Reference, SaleID, Amount,
         Note, PerformedBy, LegacyUtangID)
    SELECT c.CustomerID,
           u.BorrowedOn,
           N'Payment',
           NULL,
           NULL,
           -u.AmountPaid,
           N'Imported payment',
           N'System',
           u.UtangID
    FROM dbo.Utang u
    INNER JOIN dbo.Customers c ON c.Name = u.CustomerName
    WHERE u.Amount > 0
      AND u.AmountPaid > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.CreditLedger l
                      WHERE l.LegacyUtangID = u.UtangID
                        AND l.EntryType = N'Payment');"),

            new Step("Create the Suppliers table", @"
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Suppliers
    (
        SupplierID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
        SupplierName  NVARCHAR(100) NOT NULL,
        ContactPerson NVARCHAR(100) NULL,
        Phone         NVARCHAR(20)  NULL,
        Address       NVARCHAR(200) NULL,
        Notes         NVARCHAR(500) NULL,
        IsActive      BIT           NOT NULL CONSTRAINT DF_Suppliers_IsActive DEFAULT (1),
        CreatedAt     DATETIME      NOT NULL CONSTRAINT DF_Suppliers_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt     DATETIME      NULL
    );
END;"),

            new Step("Add missing Suppliers columns", @"
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Suppliers', N'ContactPerson') IS NULL
        ALTER TABLE dbo.Suppliers ADD ContactPerson NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Suppliers', N'Phone') IS NULL
        ALTER TABLE dbo.Suppliers ADD Phone NVARCHAR(20) NULL;

    IF COL_LENGTH(N'dbo.Suppliers', N'Address') IS NULL
        ALTER TABLE dbo.Suppliers ADD Address NVARCHAR(200) NULL;

    IF COL_LENGTH(N'dbo.Suppliers', N'Notes') IS NULL
        ALTER TABLE dbo.Suppliers ADD Notes NVARCHAR(500) NULL;

    IF COL_LENGTH(N'dbo.Suppliers', N'IsActive') IS NULL
        ALTER TABLE dbo.Suppliers ADD IsActive BIT NOT NULL
            CONSTRAINT DF_Suppliers_IsActive DEFAULT (1);

    IF COL_LENGTH(N'dbo.Suppliers', N'CreatedAt') IS NULL
        ALTER TABLE dbo.Suppliers ADD CreatedAt DATETIME NOT NULL
            CONSTRAINT DF_Suppliers_CreatedAt DEFAULT (GETDATE());

    IF COL_LENGTH(N'dbo.Suppliers', N'UpdatedAt') IS NULL
        ALTER TABLE dbo.Suppliers ADD UpdatedAt DATETIME NULL;
END;"),

            new Step("Create the Suppliers active name index", @"
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'UX_Suppliers_SupplierName_Active'
                     AND object_id = OBJECT_ID(N'dbo.Suppliers'))
   AND NOT EXISTS (SELECT 1
                   FROM dbo.Suppliers
                   WHERE IsActive = 1
                   GROUP BY SupplierName
                   HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_Suppliers_SupplierName_Active
        ON dbo.Suppliers (SupplierName) WHERE IsActive = 1;"),

            new Step("Create the SupplierProducts table", @"
IF OBJECT_ID(N'dbo.SupplierProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SupplierProducts
    (
        SupplierProductID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SupplierProducts PRIMARY KEY,
        SupplierID        INT NOT NULL,
        ProductID         INT NOT NULL,
        CreatedAt         DATETIME NOT NULL CONSTRAINT DF_SupplierProducts_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_SupplierProducts_Suppliers FOREIGN KEY (SupplierID)
            REFERENCES dbo.Suppliers (SupplierID) ON DELETE CASCADE,
        CONSTRAINT FK_SupplierProducts_Products FOREIGN KEY (ProductID)
            REFERENCES dbo.Products (ProductID),
        CONSTRAINT UQ_SupplierProducts UNIQUE (SupplierID, ProductID)
    );
END;"),

            new Step("Create the SupplierProducts product index", @"
IF OBJECT_ID(N'dbo.SupplierProducts', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_SupplierProducts_ProductID'
                     AND object_id = OBJECT_ID(N'dbo.SupplierProducts'))
    CREATE INDEX IX_SupplierProducts_ProductID ON dbo.SupplierProducts (ProductID);"),

            new Step("Create the StockIns table", @"
IF OBJECT_ID(N'dbo.StockIns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockIns
    (
        StockInID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockIns PRIMARY KEY,
        SupplierID   INT NULL,
        ProductID    INT NOT NULL,
        Quantity     INT NOT NULL,
        CostPrice    DECIMAL(10,2) NOT NULL,
        ReceivedOn   DATETIME NOT NULL CONSTRAINT DF_StockIns_ReceivedOn DEFAULT (GETDATE()),
        Note         NVARCHAR(500) NULL,
        PerformedBy  NVARCHAR(100) NULL,
        CreatedAt    DATETIME NOT NULL CONSTRAINT DF_StockIns_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_StockIns_Suppliers FOREIGN KEY (SupplierID)
            REFERENCES dbo.Suppliers (SupplierID),
        CONSTRAINT FK_StockIns_Products FOREIGN KEY (ProductID)
            REFERENCES dbo.Products (ProductID),
        CONSTRAINT CK_StockIns_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_StockIns_CostPrice CHECK (CostPrice >= 0)
    );
END;"),

            new Step("Create the StockIns supplier date index", @"
IF OBJECT_ID(N'dbo.StockIns', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockIns_SupplierID_ReceivedOn'
                     AND object_id = OBJECT_ID(N'dbo.StockIns'))
    CREATE INDEX IX_StockIns_SupplierID_ReceivedOn ON dbo.StockIns (SupplierID, ReceivedOn);"),

            new Step("Create the StockIns product index", @"
IF OBJECT_ID(N'dbo.StockIns', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockIns_ProductID'
                     AND object_id = OBJECT_ID(N'dbo.StockIns'))
    CREATE INDEX IX_StockIns_ProductID ON dbo.StockIns (ProductID);"),

            new Step("Create the StockMovements table", @"
IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockMovements
    (
        MovementID     BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockMovements PRIMARY KEY,
        ProductID      INT NOT NULL,
        MovementType   NVARCHAR(20) NOT NULL,
        QuantityDelta  INT NOT NULL,
        QuantityBefore INT NOT NULL,
        QuantityAfter  INT NOT NULL,
        UnitCost       DECIMAL(10,2) NULL,
        Reason         NVARCHAR(50) NULL,
        ReferenceType  NVARCHAR(20) NULL,
        ReferenceID    INT NULL,
        Note           NVARCHAR(500) NULL,
        PerformedBy    NVARCHAR(100) NULL,
        OccurredOn     DATETIME NOT NULL CONSTRAINT DF_StockMovements_OccurredOn DEFAULT (GETDATE()),
        CreatedAt      DATETIME NOT NULL CONSTRAINT DF_StockMovements_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_StockMovements_Products FOREIGN KEY (ProductID)
            REFERENCES dbo.Products (ProductID),
        CONSTRAINT CK_StockMovements_Type
            CHECK (MovementType IN (N'StockIn', N'Sale', N'Adjustment')),
        CONSTRAINT CK_StockMovements_Before CHECK (QuantityBefore >= 0),
        CONSTRAINT CK_StockMovements_After CHECK (QuantityAfter >= 0)
    );
END;"),

            new Step("Create the StockMovements date index", @"
IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_OccurredOn'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_OccurredOn ON dbo.StockMovements (OccurredOn);"),

            new Step("Create the StockMovements product date index", @"
IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_Product_Occurred'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_Product_Occurred
        ON dbo.StockMovements (ProductID, OccurredOn);"),

            new Step("Create the StockMovements type index", @"
IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_Type'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_Type ON dbo.StockMovements (MovementType);")
        };
    }
}
