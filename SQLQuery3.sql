/* ============================================================
   TindaTrack migration: Products soft delete and the Customers
   registry.
   ------------------------------------------------------------
   Run this once against an existing TindaTrackDB that was created
   with an older copy of SQLQuery1.sql. It is safe to run more than
   once: every step checks for the column, table or index first.

   A fresh database created with the current SQLQuery1.sql already
   has all of this, so running the script is harmless.
   ============================================================ */

USE TindaTrackDB;
GO

/* ---------- Products: soft delete --------------------------- */
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Products', N'IsActive') IS NULL
        ALTER TABLE dbo.Products ADD IsActive BIT NOT NULL
            CONSTRAINT DF_Products_IsActive DEFAULT (1);
END;
GO

/* ---------- Customers: name registry for utang -------------- */
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Customers
    (
        CustomerID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
        Name       NVARCHAR(100) NOT NULL,
        CreatedAt  DATETIME      NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT UQ_Customers_Name UNIQUE (Name)
    );
END;
GO

/* ---------- Supporting indexes ------------------------------ */
IF OBJECT_ID(N'dbo.Products', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_Products_IsActive'
                     AND object_id = OBJECT_ID(N'dbo.Products'))
    CREATE INDEX IX_Products_IsActive ON dbo.Products (IsActive);
GO

IF OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_Utang_CustomerName'
                     AND object_id = OBJECT_ID(N'dbo.Utang'))
    CREATE INDEX IX_Utang_CustomerName ON dbo.Utang (CustomerName);
GO

/* ---------- Seed Customers from existing utang/sales -------- */
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Utang', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT u.CustomerName
    FROM dbo.Utang u
    WHERE u.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(u.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = u.CustomerName);
END;
GO

IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.Sales', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.Customers (Name)
    SELECT DISTINCT s.CustomerName
    FROM dbo.Sales s
    WHERE s.CustomerName IS NOT NULL
      AND LEN(LTRIM(RTRIM(s.CustomerName))) > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Name = s.CustomerName);
END;
GO
