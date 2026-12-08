/* ============================================================
   TindaTrack - CK_Users_Role migration
   ------------------------------------------------------------
   Replaces the old constraint
       CK_Users_Role ([Role]='User' OR [Role]='Admin')
   with the two roles the application actually uses:
       Admin, Staff

   The script does NOT delete users. Any legacy value that is not
   Admin/Staff (for example the old "User") is normalised to Staff
   before the new constraint is added.

   Safe to run more than once.
   ============================================================ */

USE TindaTrackDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
BEGIN
    /* Drop the old definition first: it still forbids 'Staff', so normalising
       before the drop would violate it. */
    IF EXISTS (SELECT 1
               FROM sys.check_constraints
               WHERE name = N'CK_Users_Role'
                 AND parent_object_id = OBJECT_ID(N'dbo.Users'))
    BEGIN
        ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;
    END;

    /* Keep every existing row, but map unknown values to Staff. */
    UPDATE dbo.Users
    SET Role = N'Staff'
    WHERE Role IS NULL
       OR Role NOT IN (N'Admin', N'Staff');

    /* Add the new definition. WITH CHECK validates existing rows too. */
    ALTER TABLE dbo.Users WITH CHECK
        ADD CONSTRAINT CK_Users_Role
        CHECK (Role IN (N'Admin', N'Staff'));

    ALTER TABLE dbo.Users CHECK CONSTRAINT CK_Users_Role;
END;
GO

/* Verify */
SELECT name, definition
FROM sys.check_constraints
WHERE parent_object_id = OBJECT_ID(N'dbo.Users');
GO
