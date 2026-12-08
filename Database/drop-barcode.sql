/* ============================================================
   TindaTrack optional cleanup: remove the old Products.Barcode column
   ------------------------------------------------------------
   TindaTrack no longer reads or writes Barcode. The app deliberately
   does NOT drop the column automatically because old databases may
   still have an index or constraint on it.

   Run this only when you are ready to remove the leftover column.
   It first drops any index, unique/check/default constraint that uses
   Barcode, then drops the column itself. It is safe to run more than
   once: if the column is already gone the script does nothing.
   ============================================================ */

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

BEGIN TRY

IF COL_LENGTH(N'dbo.Products', N'Barcode') IS NOT NULL
BEGIN
    DECLARE @sql NVARCHAR(MAX);
    SET @sql = N'';

    /* Indexes that include Barcode (non-key indexes, including unique ones). */
    SELECT @sql = @sql +
           N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.Products;'
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic
        ON ic.object_id = i.object_id
       AND ic.index_id = i.index_id
    INNER JOIN sys.columns c
        ON c.object_id = ic.object_id
       AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'dbo.Products')
      AND c.name = N'Barcode'
      AND i.is_primary_key = 0
      AND i.is_unique_constraint = 0;

    /* PRIMARY KEY / UNIQUE constraints that include Barcode. */
    SELECT @sql = @sql +
           N'ALTER TABLE dbo.Products DROP CONSTRAINT ' + QUOTENAME(kc.name) + N';'
    FROM sys.key_constraints kc
    INNER JOIN sys.index_columns ic
        ON ic.object_id = kc.parent_object_id
       AND ic.index_id = kc.unique_index_id
    INNER JOIN sys.columns c
        ON c.object_id = ic.object_id
       AND c.column_id = ic.column_id
    WHERE kc.parent_object_id = OBJECT_ID(N'dbo.Products')
      AND c.name = N'Barcode';

    /* DEFAULT constraints on Barcode. */
    SELECT @sql = @sql +
           N'ALTER TABLE dbo.Products DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c
        ON c.object_id = dc.parent_object_id
       AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Products')
      AND c.name = N'Barcode';

    /* CHECK constraints whose definition mentions Barcode. */
    SELECT @sql = @sql +
           N'ALTER TABLE dbo.Products DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
    FROM sys.check_constraints cc
    WHERE cc.parent_object_id = OBJECT_ID(N'dbo.Products')
      AND cc.definition LIKE N'%Barcode%';

    IF LEN(@sql) > 0
        EXEC sp_executesql @sql;

    ALTER TABLE dbo.Products DROP COLUMN Barcode;
    PRINT N'Products.Barcode removed.';
END
ELSE
BEGIN
    PRINT N'Products.Barcode does not exist. Nothing to do.';
END;

COMMIT TRANSACTION;

END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    PRINT N'Could not remove Products.Barcode: ' + ERROR_MESSAGE();
    THROW;
END CATCH;
GO
