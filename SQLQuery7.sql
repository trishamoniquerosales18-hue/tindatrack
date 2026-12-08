/* ============================================================
   TindaTrack migration 7: Customer credit limits
   ------------------------------------------------------------
   Safe to run more than once. It only adds the Customers.CreditLimit
   column (default 500), its non-negative CHECK constraint, and the
   CreditLedger.ApprovedBy column used to record an Admin override.
   No existing data is dropped or rewritten.

   Run after SQLQuery1.sql and SQLQuery6.sql.
   ============================================================ */

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ---------- Customers: credit limit -------------------------- */
IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Customers', N'CreditLimit') IS NULL
BEGIN
    ALTER TABLE dbo.Customers
        ADD CreditLimit DECIMAL(12,2) NOT NULL
            CONSTRAINT DF_Customers_CreditLimit DEFAULT (500);
END;
GO

IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1
                   FROM sys.check_constraints
                   WHERE name = N'CK_Customers_CreditLimit'
                     AND parent_object_id = OBJECT_ID(N'dbo.Customers'))
   AND NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE CreditLimit < 0)
BEGIN
    ALTER TABLE dbo.Customers WITH CHECK
        ADD CONSTRAINT CK_Customers_CreditLimit CHECK (CreditLimit >= 0);
END;
GO

/* ---------- Credit ledger: override approval ---------------- */
IF OBJECT_ID(N'dbo.CreditLedger', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.CreditLedger', N'ApprovedBy') IS NULL
BEGIN
    ALTER TABLE dbo.CreditLedger ADD ApprovedBy NVARCHAR(100) NULL;
END;
GO

PRINT N'TindaTrack migration 7 complete: credit limits and override approvals are ready.';
GO
