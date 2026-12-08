/* ============================================================
   TindaTrack migration 6: Customer Credit ledger
   ------------------------------------------------------------
   Safe to run more than once. It only adds missing columns,
   tables, keys and indexes, then backfills legacy dbo.Utang rows
   into dbo.CreditLedger. No existing data is dropped.

   Run after SQLQuery1.sql (and SQLQuery3.sql if this database
   predates the Customers table).
   ============================================================ */

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ---------- Customers: contact details and active flag -------- */
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Customers
    (
        CustomerID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
        Name       NVARCHAR(100) NOT NULL,
        Phone      NVARCHAR(20)  NULL,
        Address    NVARCHAR(200) NULL,
        Notes      NVARCHAR(500) NULL,
        IsActive   BIT           NOT NULL CONSTRAINT DF_Customers_IsActive DEFAULT (1),
        CreatedAt  DATETIME      NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt  DATETIME      NULL,
        CONSTRAINT UQ_Customers_Name UNIQUE (Name)
    );
END;
GO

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
END;
GO

/* ---------- Credit ledger ------------------------------------ */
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
        LegacyUtangID INT           NULL,
        CreatedAt     DATETIME      NOT NULL CONSTRAINT DF_CreditLedger_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT FK_CreditLedger_Customers FOREIGN KEY (CustomerID)
            REFERENCES dbo.Customers (CustomerID),
        CONSTRAINT CK_CreditLedger_EntryType
            CHECK (EntryType IN (N'Utang', N'Payment')),
        CONSTRAINT CK_CreditLedger_Amount CHECK (Amount <> 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.CreditLedger', N'LegacyUtangID') IS NULL
    ALTER TABLE dbo.CreditLedger ADD LegacyUtangID INT NULL;
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                   WHERE name = N'FK_CreditLedger_Customers'
                     AND parent_object_id = OBJECT_ID(N'dbo.CreditLedger'))
    ALTER TABLE dbo.CreditLedger WITH CHECK
        ADD CONSTRAINT FK_CreditLedger_Customers FOREIGN KEY (CustomerID)
            REFERENCES dbo.Customers (CustomerID);
GO

IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                   WHERE name = N'FK_CreditLedger_Sales'
                     AND parent_object_id = OBJECT_ID(N'dbo.CreditLedger'))
    ALTER TABLE dbo.CreditLedger WITH CHECK
        ADD CONSTRAINT FK_CreditLedger_Sales FOREIGN KEY (SaleID)
            REFERENCES dbo.Sales (SaleID);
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

/* ---------- Fill the customer registry from old data ---------- */
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT u.CustomerName
    FROM dbo.Utang u
    WHERE u.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(u.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = u.CustomerName);
GO

IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT s.CustomerName
    FROM dbo.Sales s
    WHERE s.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(s.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = s.CustomerName);
GO

/* ---------- Backfill legacy utang rows ------------------------
   LegacyUtangID + EntryType makes this idempotent, so re-running
   the script never doubles a customer's balance.
   -------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
BEGIN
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
                        AND l.EntryType = N'Utang');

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
                        AND l.EntryType = N'Payment');
END;
GO

PRINT N'TindaTrack migration 6 complete: Customers and CreditLedger are ready.';
GO
