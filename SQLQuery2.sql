/* ============================================================
   TindaTrack sample products
   ------------------------------------------------------------
   Optional. Run SQLQuery1.sql first (and SQLQuery3.sql when upgrading an
   older database), then run this script to seed a few products so the
   dashboard and POS have something to show.

   Each row is guarded by a name check, so the script can be run
   more than once without creating duplicates.
   ============================================================ */

USE TindaTrackDB;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE ProductName = N'Coke Mismo')
    INSERT INTO dbo.Products (ProductName, Category, CostPrice, SellingPrice, CurrentStock, ReorderLevel, Unit)
    VALUES (N'Coke Mismo', N'Beverages', 15.00, 20.00, 50, 10, N'Bottle');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE ProductName = N'Skyflakes')
    INSERT INTO dbo.Products (ProductName, Category, CostPrice, SellingPrice, CurrentStock, ReorderLevel, Unit)
    VALUES (N'Skyflakes', N'Snacks', 6.00, 8.00, 100, 20, N'Pack');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE ProductName = N'Safeguard')
    INSERT INTO dbo.Products (ProductName, Category, CostPrice, SellingPrice, CurrentStock, ReorderLevel, Unit)
    VALUES (N'Safeguard', N'Toiletries', 25.00, 32.00, 5, 10, N'Piece');
GO
