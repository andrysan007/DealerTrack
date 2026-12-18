-- 004_verify.sql
-- DealerTrack - read-only verification. Raises error and prints mismatch details on failure.

SET NOCOUNT ON;

DECLARE @errors TABLE (Detail nvarchar(400) NOT NULL);

-- Required tables (11 application tables + SchemaVersions)
DECLARE @requiredTables TABLE (TableName sysname NOT NULL);
INSERT INTO @requiredTables VALUES
    (N'dbo.SchemaVersions'), (N'auth.Dealers'), (N'auth.Users'), (N'auth.OtpChallenges'),
    (N'auth.RateLimitEvents'), (N'auth.Sessions'), (N'catalog.Products'), (N'sales.Orders'),
    (N'sales.OrderItems'), (N'sales.OrderHistory'), (N'logistics.Shipments'), (N'audit.Events');

INSERT INTO @errors (Detail)
SELECT N'Missing table: ' + t.TableName
FROM @requiredTables t
WHERE OBJECT_ID(t.TableName, N'U') IS NULL;

IF EXISTS (SELECT 1 FROM @errors)
BEGIN
    SELECT Detail FROM @errors;
    THROW 51010, 'Verifikasi schema gagal: tabel wajib tidak lengkap.', 1;
END;

-- Applied script versions 1, 2, 3
INSERT INTO @errors (Detail)
SELECT N'Missing SchemaVersions entry: ' + CAST(v.Version AS nvarchar(10))
FROM (VALUES (1), (2), (3)) v(Version)
WHERE NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions s WHERE s.Version = v.Version);

-- RowVersion column present on sales.Orders
IF COL_LENGTH(N'sales.Orders', N'RowVersion') IS NULL
    INSERT INTO @errors (Detail) VALUES (N'sales.Orders.RowVersion column missing.');

-- Key constraints/indexes count checks
DECLARE @missingIndexes TABLE (IndexName sysname NOT NULL);
INSERT INTO @missingIndexes VALUES
    (N'UX_auth_Dealers_Code'), (N'UX_auth_Users_Phone'), (N'UX_auth_Users_DealerId'),
    (N'UX_catalog_Products_ProductCode'), (N'UX_sales_Orders_OrderNo'),
    (N'UX_sales_Orders_DealerId_ClientRequestId'), (N'UX_sales_OrderItems_OrderId_ProductId'),
    (N'UX_logistics_Shipments_OrderId'), (N'UX_logistics_Shipments_TrackingNo');

INSERT INTO @errors (Detail)
SELECT N'Missing index: ' + m.IndexName
FROM @missingIndexes m
WHERE NOT EXISTS (SELECT 1 FROM sys.indexes i WHERE i.name = m.IndexName AND i.is_unique = 1);

DECLARE @requiredConstraints TABLE (ConstraintName sysname NOT NULL);
INSERT INTO @requiredConstraints VALUES
    (N'CK_auth_Users_RoleDealer'), (N'CK_auth_OtpChallenges_Attempts'), (N'CK_auth_OtpChallenges_Expiry'),
    (N'CK_sales_Orders_TotalQty'), (N'CK_sales_Orders_Status'), (N'CK_sales_OrderItems_Qty'),
    (N'CK_sales_OrderHistory_Transition'), (N'CK_logistics_Shipments_DeliveryPair'),
    (N'CK_logistics_Shipments_DeliveredAfterShipped'), (N'FK_auth_Users_Dealers'),
    (N'FK_auth_OtpChallenges_Users'), (N'FK_auth_Sessions_Users'), (N'FK_sales_Orders_Dealers'),
    (N'FK_sales_Orders_CreatedByUser'), (N'FK_sales_OrderItems_Orders'), (N'FK_sales_OrderItems_Products'),
    (N'FK_sales_OrderHistory_Orders'), (N'FK_sales_OrderHistory_ChangedByUser'),
    (N'FK_logistics_Shipments_Orders'), (N'FK_logistics_Shipments_ShippedByUser'),
    (N'FK_logistics_Shipments_DeliveredByUser'), (N'FK_audit_Events_ActorUser');

INSERT INTO @errors (Detail)
SELECT N'Missing constraint: ' + c.ConstraintName
FROM @requiredConstraints c
WHERE NOT EXISTS (SELECT 1 FROM sys.check_constraints cc WHERE cc.name = c.ConstraintName)
  AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys fk WHERE fk.name = c.ConstraintName);

-- Untrusted constraints
INSERT INTO @errors (Detail)
SELECT N'Untrusted check constraint: ' + cc.name
FROM sys.check_constraints cc
WHERE cc.is_not_trusted = 1 AND cc.name LIKE N'CK_%';

INSERT INTO @errors (Detail)
SELECT N'Untrusted foreign key: ' + fk.name
FROM sys.foreign_keys fk
WHERE fk.is_not_trusted = 1 AND fk.name LIKE N'FK_%';

-- Seed verification (expected minimum / exact seed rows)
IF (SELECT COUNT(*) FROM auth.Dealers WHERE Code IN ('DLR-A', 'DLR-B')) <> 2
    INSERT INTO @errors (Detail) VALUES (N'Seed dealers DLR-A/DLR-B mismatch.');

IF (SELECT COUNT(*) FROM auth.Users WHERE Phone IN ('+12025550101','+12025550102','+12025550103','+12025550104','+12025550105','+12025550106')) <> 6
    INSERT INTO @errors (Detail) VALUES (N'Seed demo users mismatch; expected 6.');

IF (SELECT COUNT(*) FROM auth.Users u
    JOIN auth.Dealers d ON d.DealerId = u.DealerId
    WHERE u.RoleCode = 'DEALER' AND u.Phone IN ('+12025550101','+12025550102')
      AND d.Code IN ('DLR-A','DLR-B')) <> 2
    INSERT INTO @errors (Detail) VALUES (N'Seed dealer-account binding mismatch.');

IF (SELECT COUNT(*) FROM auth.Users WHERE RoleCode IN ('SALES_ADMIN','WAREHOUSE') AND DealerId IS NOT NULL
      AND Phone IN ('+12025550103','+12025550104','+12025550105','+12025550106')) <> 0
    INSERT INTO @errors (Detail) VALUES (N'Seed non-dealer users must have DealerId NULL.');

IF (SELECT COUNT(*) FROM catalog.Products WHERE ProductCode IN ('SIM-P01','SIM-P02','SIM-P03','SIM-P04','SIM-P05','SIM-P06')) <> 6
    INSERT INTO @errors (Detail) VALUES (N'Seed products mismatch; expected 6.');

IF (SELECT COUNT(*) FROM catalog.Products WHERE IsActive = 1 AND ProductCode IN ('SIM-P01','SIM-P02','SIM-P03','SIM-P04','SIM-P05')) <> 5
    INSERT INTO @errors (Detail) VALUES (N'Active seed products mismatch; expected 5.');

IF EXISTS (SELECT 1 FROM catalog.Products WHERE ProductCode = 'SIM-P06' AND IsActive = 1)
    INSERT INTO @errors (Detail) VALUES (N'SIM-P06 must be inactive.');

IF EXISTS (SELECT 1 FROM @errors)
BEGIN
    SELECT Detail FROM @errors ORDER BY Detail;
    THROW 51011, 'Verifikasi database gagal. Tinjau detail mismatch sebelum melanjutkan.', 1;
END;

SELECT
    DB_NAME() AS DatabaseName,
    (SELECT COUNT(*) FROM dbo.SchemaVersions) AS SchemaVersionCount,
    (SELECT COUNT(*) FROM auth.Dealers) AS DealerCount,
    (SELECT COUNT(*) FROM auth.Users) AS UserCount,
    (SELECT COUNT(*) FROM catalog.Products) AS ProductCount,
    (SELECT COUNT(*) FROM sys.indexes WHERE is_unique = 1 AND name LIKE N'UX_%') AS UniqueIndexCount,
    (SELECT COUNT(*) FROM sys.check_constraints WHERE name LIKE N'CK_%') AS CheckConstraintCount,
    (SELECT COUNT(*) FROM sys.foreign_keys WHERE name LIKE N'FK_%') AS ForeignKeyCount,
    N'OK' AS Result;
GO
