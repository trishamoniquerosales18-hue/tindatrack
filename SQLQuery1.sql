/* ============================================================
   TindaTrack database schema
   ------------------------------------------------------------
   Run this script once against the LocalDB / SQL Server instance
   referenced by the "TindaTrackDB" entry in App.config, then run
   SQLQuery2.sql to add the optional sample products.

   The script is safe to run more than once: it only creates the
   database and tables that do not exist yet.

   NOTE: if TindaTrackDB already exists with an older Products schema,
   this script will leave it untouched. TindaTrack upgrades it
   automatically at startup (adding CostPrice, SellingPrice,
   CurrentStock and ReorderLevel), or run Database\upgrade.sql manually.
   ============================================================ */

IF DB_ID(N'TindaTrackDB') IS NULL
BEGIN
    CREATE DATABASE TindaTrackDB;
END;
GO

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ---------- Users ------------------------------------------- */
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
        CONSTRAINT UQ_Users_Username UNIQUE (Username),
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Staff'))
    );
END;
GO

/* Existing databases may still have the old CK_Users_Role definition
   ([Role]='User' OR [Role]='Admin'). Drop it before normalising legacy
   values (the old constraint forbids 'Staff'), then add the new one. */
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

    ALTER TABLE dbo.Users CHECK CONSTRAINT CK_Users_Role;
END;
GO

/* ---------- Products ---------------------------------------- */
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

    CREATE INDEX IX_Products_IsActive ON dbo.Products (IsActive);
END;
GO

/* ---------- Sales ------------------------------------------- */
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

    CREATE INDEX IX_Sales_SaleDate ON dbo.Sales (SaleDate);
END;
GO

/* ---------- SaleItems --------------------------------------- */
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

    CREATE INDEX IX_SaleItems_SaleID ON dbo.SaleItems (SaleID);
END;
GO

/* ---------- Utang (customer credit) ------------------------- */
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

    CREATE INDEX IX_Utang_CustomerName ON dbo.Utang (CustomerName);
END;
GO

/* ---------- Customers (name registry for utang) ------------- */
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
END;
GO

/* Older databases only had CustomerID, Name and CreatedAt. */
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

    IF COL_LENGTH(N'dbo.Customers', N'UpdatedAt') IS NULL
        ALTER TABLE dbo.Customers ADD UpdatedAt DATETIME NULL;

    IF COL_LENGTH(N'dbo.Customers', N'CreditLimit') IS NULL
        ALTER TABLE dbo.Customers ADD CreditLimit DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Customers_CreditLimit DEFAULT (500);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE name = N'CK_Customers_CreditLimit'
                     AND parent_object_id = OBJECT_ID(N'dbo.Customers'))
       AND NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE CreditLimit < 0)
        ALTER TABLE dbo.Customers WITH CHECK
            ADD CONSTRAINT CK_Customers_CreditLimit CHECK (CreditLimit >= 0);
END;
GO

/* ---------- Customer credit ledger --------------------------- */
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
END;
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.CreditLedger', N'ApprovedBy') IS NULL
    ALTER TABLE dbo.CreditLedger ADD ApprovedBy NVARCHAR(100) NULL;
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_CreditLedger_Customer_EntryDate'
                     AND object_id = OBJECT_ID(N'dbo.CreditLedger'))
    CREATE INDEX IX_CreditLedger_Customer_EntryDate
        ON dbo.CreditLedger (CustomerID, EntryDate);
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'UX_CreditLedger_LegacyUtang'
                     AND object_id = OBJECT_ID(N'dbo.CreditLedger'))
    CREATE UNIQUE INDEX UX_CreditLedger_LegacyUtang
        ON dbo.CreditLedger (LegacyUtangID, EntryType)
        WHERE LegacyUtangID IS NOT NULL;
GO

/* ---------- Suppliers ---------------------------------------- */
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
END;
GO

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'UX_Suppliers_SupplierName_Active'
                     AND object_id = OBJECT_ID(N'dbo.Suppliers'))
    CREATE UNIQUE INDEX UX_Suppliers_SupplierName_Active
        ON dbo.Suppliers (SupplierName) WHERE IsActive = 1;
GO

/* ---------- Products each supplier carries ------------------- */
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
END;
GO

IF OBJECT_ID(N'dbo.SupplierProducts', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_SupplierProducts_ProductID'
                     AND object_id = OBJECT_ID(N'dbo.SupplierProducts'))
    CREATE INDEX IX_SupplierProducts_ProductID ON dbo.SupplierProducts (ProductID);
GO

/* ---------- Stock In deliveries ------------------------------ */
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
END;
GO

IF OBJECT_ID(N'dbo.StockIns', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockIns_SupplierID_ReceivedOn'
                     AND object_id = OBJECT_ID(N'dbo.StockIns'))
    CREATE INDEX IX_StockIns_SupplierID_ReceivedOn ON dbo.StockIns (SupplierID, ReceivedOn);
GO

IF OBJECT_ID(N'dbo.StockIns', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockIns_ProductID'
                     AND object_id = OBJECT_ID(N'dbo.StockIns'))
    CREATE INDEX IX_StockIns_ProductID ON dbo.StockIns (ProductID);
GO

/* ---------- Inventory movement ledger ------------------------ */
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
END;
GO

IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_OccurredOn'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_OccurredOn ON dbo.StockMovements (OccurredOn);
GO

IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_Product_Occurred'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_Product_Occurred
        ON dbo.StockMovements (ProductID, OccurredOn);
GO

IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_StockMovements_Type'
                     AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX IX_StockMovements_Type ON dbo.StockMovements (MovementType);
GO
