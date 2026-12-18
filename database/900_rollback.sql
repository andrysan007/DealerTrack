-- 900_rollback.sql
-- DealerTrack - OWNER/MANUAL destructive cleanup for the training database only.
-- Drops ONLY DealerTrack application objects (never the database itself) after explicit confirmation.
-- Do NOT run against any database containing real or shared data.
-- Usage: set @confirm = 1 only after reviewing the target database name.

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @confirm bit = 0;
DECLARE @db sysname = DB_NAME();

IF @confirm <> 1
    THROW 51090, 'Rollback dibatalkan: set @confirm = 1 setelah memastikan database latihan yang benar.', 1;

IF @db NOT LIKE N'%Training%'
    THROW 51091, 'Rollback dibatalkan: nama database tidak mengandung "Training". Tinjau manual.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'audit.Events', N'U') IS NOT NULL DROP TABLE audit.Events;
    IF OBJECT_ID(N'logistics.Shipments', N'U') IS NOT NULL DROP TABLE logistics.Shipments;
    IF OBJECT_ID(N'sales.OrderHistory', N'U') IS NOT NULL DROP TABLE sales.OrderHistory;
    IF OBJECT_ID(N'sales.OrderItems', N'U') IS NOT NULL DROP TABLE sales.OrderItems;
    IF OBJECT_ID(N'sales.Orders', N'U') IS NOT NULL DROP TABLE sales.Orders;
    IF OBJECT_ID(N'catalog.Products', N'U') IS NOT NULL DROP TABLE catalog.Products;
    IF OBJECT_ID(N'auth.Sessions', N'U') IS NOT NULL DROP TABLE auth.Sessions;
    IF OBJECT_ID(N'auth.RateLimitEvents', N'U') IS NOT NULL DROP TABLE auth.RateLimitEvents;
    IF OBJECT_ID(N'auth.OtpChallenges', N'U') IS NOT NULL DROP TABLE auth.OtpChallenges;
    IF OBJECT_ID(N'auth.Users', N'U') IS NOT NULL DROP TABLE auth.Users;
    IF OBJECT_ID(N'auth.Dealers', N'U') IS NOT NULL DROP TABLE auth.Dealers;
    IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NOT NULL DROP TABLE dbo.SchemaVersions;

    IF SCHEMA_ID(N'audit') IS NOT NULL EXEC(N'DROP SCHEMA audit;');
    IF SCHEMA_ID(N'logistics') IS NOT NULL EXEC(N'DROP SCHEMA logistics;');
    IF SCHEMA_ID(N'sales') IS NOT NULL EXEC(N'DROP SCHEMA sales;');
    IF SCHEMA_ID(N'catalog') IS NOT NULL EXEC(N'DROP SCHEMA catalog;');
    IF SCHEMA_ID(N'auth') IS NOT NULL EXEC(N'DROP SCHEMA auth;');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
