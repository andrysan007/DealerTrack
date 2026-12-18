-- 003_seed_demo.sql
-- DealerTrack - idempotent fictitious demo data.
-- Inserts only missing rows keyed by unique business codes. Never overwrites existing rows.

SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
        THROW 51001, 'Schema belum siap. Jalankan 001 dan 002 terlebih dahulu.', 1;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();

    -- Dealers
    IF NOT EXISTS (SELECT 1 FROM auth.Dealers WHERE Code = 'DLR-A')
        INSERT INTO auth.Dealers (Code, Name, Address, IsActive)
        VALUES ('DLR-A', N'Dealer Aurora Simulasi', N'Blok Simulasi A-01, Kota Latihan', 1);

    IF NOT EXISTS (SELECT 1 FROM auth.Dealers WHERE Code = 'DLR-B')
        INSERT INTO auth.Dealers (Code, Name, Address, IsActive)
        VALUES ('DLR-B', N'Dealer Bintang Simulasi', N'Blok Simulasi B-02, Kota Latihan', 1);

    DECLARE @dealerA bigint = (SELECT DealerId FROM auth.Dealers WHERE Code = 'DLR-A');
    DECLARE @dealerB bigint = (SELECT DealerId FROM auth.Dealers WHERE Code = 'DLR-B');

    -- Users (fictitious +1 202 555 01xx numbers)
    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550101')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550101', N'Dealer Demo A', 'DEALER', @dealerA, 1, @now);

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550102')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550102', N'Dealer Demo B', 'DEALER', @dealerB, 1, @now);

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550103')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550103', N'Sales Demo A', 'SALES_ADMIN', NULL, 1, @now);

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550104')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550104', N'Sales Demo B', 'SALES_ADMIN', NULL, 1, @now);

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550105')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550105', N'Gudang Demo A', 'WAREHOUSE', NULL, 1, @now);

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550106')
        INSERT INTO auth.Users (Phone, DisplayName, RoleCode, DealerId, IsActive, CreatedUtc)
        VALUES ('+12025550106', N'Gudang Demo B', 'WAREHOUSE', NULL, 1, @now);

    -- Products
    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P01')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P01', N'Produk Simulasi Alpha', N'BOX', N'Produk fiktif untuk latihan alur pemesanan dan pengiriman.', 1);

    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P02')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P02', N'Produk Simulasi Beta', N'PCS', N'Produk fiktif untuk latihan alur pemesanan dan pengiriman.', 1);

    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P03')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P03', N'Produk Simulasi Gamma', N'PACK', N'Produk fiktif untuk latihan alur pemesanan dan pengiriman.', 1);

    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P04')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P04', N'Produk Simulasi Delta', N'BOX', N'Produk fiktif untuk latihan alur pemesanan dan pengiriman.', 1);

    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P05')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P05', N'Produk Simulasi Epsilon', N'PCS', N'Produk fiktif untuk latihan alur pemesanan dan pengiriman.', 1);

    IF NOT EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P06')
        INSERT INTO catalog.Products (ProductCode, ProductName, Unit, Description, IsActive)
        VALUES ('SIM-P06', N'Produk Simulasi Nonaktif', N'PCS', N'Produk fiktif nonaktif; tidak boleh muncul di katalog atau dapat dipesan.', 0);

    IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 3)
    BEGIN
        INSERT INTO dbo.SchemaVersions (Version, ScriptName) VALUES (3, N'003_seed_demo.sql');
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
