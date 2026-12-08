/* ============================================================
   TindaTrack migration: suppliers, Stock In deliveries and the
   inventory movement ledger.
   ------------------------------------------------------------
   Run this once against an existing TindaTrackDB that was created
   before the Suppliers / Inventory screens existed. Every step
   checks for the table or index first, so it is safe to run more
   than once.

   A fresh database created with the current SQLQuery1.sql already
   has all of this, so running the script is harmless.
   ============================================================ */

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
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
