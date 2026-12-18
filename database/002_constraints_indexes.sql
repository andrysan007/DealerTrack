-- 002_constraints_indexes.sql
-- DealerTrack - unique indexes, foreign keys, check constraints, and secondary indexes.
-- Idempotent. Run after 001_schema.sql. Aborts on mismatch; never drops objects.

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

    IF OBJECT_ID(N'auth.Dealers', N'U') IS NULL
        THROW 51000, 'Table auth.Dealers belum ada. Jalankan 001_schema.sql terlebih dahulu.', 1;

    -- Unique indexes
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.Dealers') AND name = N'UX_auth_Dealers_Code')
        CREATE UNIQUE NONCLUSTERED INDEX UX_auth_Dealers_Code ON auth.Dealers (Code);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.Users') AND name = N'UX_auth_Users_Phone')
        CREATE UNIQUE NONCLUSTERED INDEX UX_auth_Users_Phone ON auth.Users (Phone);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.Users') AND name = N'UX_auth_Users_DealerId')
        CREATE UNIQUE NONCLUSTERED INDEX UX_auth_Users_DealerId ON auth.Users (DealerId) WHERE DealerId IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'catalog.Products') AND name = N'UX_catalog_Products_ProductCode')
        CREATE UNIQUE NONCLUSTERED INDEX UX_catalog_Products_ProductCode ON catalog.Products (ProductCode);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.Orders') AND name = N'UX_sales_Orders_OrderNo')
        CREATE UNIQUE NONCLUSTERED INDEX UX_sales_Orders_OrderNo ON sales.Orders (OrderNo);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.Orders') AND name = N'UX_sales_Orders_DealerId_ClientRequestId')
        CREATE UNIQUE NONCLUSTERED INDEX UX_sales_Orders_DealerId_ClientRequestId ON sales.Orders (DealerId, ClientRequestId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.OrderItems') AND name = N'UX_sales_OrderItems_OrderId_ProductId')
        CREATE UNIQUE NONCLUSTERED INDEX UX_sales_OrderItems_OrderId_ProductId ON sales.OrderItems (OrderId, ProductId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'logistics.Shipments') AND name = N'UX_logistics_Shipments_OrderId')
        CREATE UNIQUE NONCLUSTERED INDEX UX_logistics_Shipments_OrderId ON logistics.Shipments (OrderId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'logistics.Shipments') AND name = N'UX_logistics_Shipments_TrackingNo')
        CREATE UNIQUE NONCLUSTERED INDEX UX_logistics_Shipments_TrackingNo ON logistics.Shipments (TrackingNo);

    -- Secondary indexes
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.OtpChallenges') AND name = N'IX_auth_OtpChallenges_Phone_CreatedUtc')
        CREATE NONCLUSTERED INDEX IX_auth_OtpChallenges_Phone_CreatedUtc ON auth.OtpChallenges (Phone, CreatedUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.OtpChallenges') AND name = N'IX_auth_OtpChallenges_ExpiresUtc')
        CREATE NONCLUSTERED INDEX IX_auth_OtpChallenges_ExpiresUtc ON auth.OtpChallenges (ExpiresUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.RateLimitEvents') AND name = N'IX_auth_RateLimitEvents_EventKind_ScopeKind_ScopeKey_OccurredUtc')
        CREATE NONCLUSTERED INDEX IX_auth_RateLimitEvents_EventKind_ScopeKind_ScopeKey_OccurredUtc ON auth.RateLimitEvents (EventKind, ScopeKind, ScopeKey, OccurredUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.Sessions') AND name = N'IX_auth_Sessions_UserId')
        CREATE NONCLUSTERED INDEX IX_auth_Sessions_UserId ON auth.Sessions (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'auth.Sessions') AND name = N'IX_auth_Sessions_AbsoluteExpiresUtc')
        CREATE NONCLUSTERED INDEX IX_auth_Sessions_AbsoluteExpiresUtc ON auth.Sessions (AbsoluteExpiresUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'catalog.Products') AND name = N'IX_catalog_Products_IsActive_ProductName')
        CREATE NONCLUSTERED INDEX IX_catalog_Products_IsActive_ProductName ON catalog.Products (IsActive, ProductName);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.Orders') AND name = N'IX_sales_Orders_DealerId_CreatedUtc')
        CREATE NONCLUSTERED INDEX IX_sales_Orders_DealerId_CreatedUtc ON sales.Orders (DealerId, CreatedUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.Orders') AND name = N'IX_sales_Orders_Status_UpdatedUtc')
        CREATE NONCLUSTERED INDEX IX_sales_Orders_Status_UpdatedUtc ON sales.Orders (Status, UpdatedUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.OrderItems') AND name = N'IX_sales_OrderItems_ProductId')
        CREATE NONCLUSTERED INDEX IX_sales_OrderItems_ProductId ON sales.OrderItems (ProductId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sales.OrderHistory') AND name = N'IX_sales_OrderHistory_OrderId_HistoryId')
        CREATE NONCLUSTERED INDEX IX_sales_OrderHistory_OrderId_HistoryId ON sales.OrderHistory (OrderId, HistoryId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'audit.Events') AND name = N'IX_audit_Events_ResourceType_ResourceId_CreatedUtc')
        CREATE NONCLUSTERED INDEX IX_audit_Events_ResourceType_ResourceId_CreatedUtc ON audit.Events (ResourceType, ResourceId, CreatedUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'audit.Events') AND name = N'IX_audit_Events_CreatedUtc')
        CREATE NONCLUSTERED INDEX IX_audit_Events_CreatedUtc ON audit.Events (CreatedUtc);

    -- Check constraints
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_auth_Users_RoleDealer' AND parent_object_id = OBJECT_ID(N'auth.Users'))
        ALTER TABLE auth.Users WITH CHECK ADD CONSTRAINT CK_auth_Users_RoleDealer CHECK
        (
            (RoleCode IN ('DEALER', 'SALES_ADMIN', 'WAREHOUSE')
             AND ((RoleCode = 'DEALER' AND DealerId IS NOT NULL)
                  OR (RoleCode <> 'DEALER' AND DealerId IS NULL)))
        );

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_auth_OtpChallenges_Attempts' AND parent_object_id = OBJECT_ID(N'auth.OtpChallenges'))
        ALTER TABLE auth.OtpChallenges WITH CHECK ADD CONSTRAINT CK_auth_OtpChallenges_Attempts CHECK (Attempts BETWEEN 0 AND 5);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_auth_OtpChallenges_Expiry' AND parent_object_id = OBJECT_ID(N'auth.OtpChallenges'))
        ALTER TABLE auth.OtpChallenges WITH CHECK ADD CONSTRAINT CK_auth_OtpChallenges_Expiry CHECK (ExpiresUtc > CreatedUtc);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_sales_Orders_TotalQty' AND parent_object_id = OBJECT_ID(N'sales.Orders'))
        ALTER TABLE sales.Orders WITH CHECK ADD CONSTRAINT CK_sales_Orders_TotalQty CHECK (TotalQty BETWEEN 1 AND 19980);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_sales_Orders_Status' AND parent_object_id = OBJECT_ID(N'sales.Orders'))
        ALTER TABLE sales.Orders WITH CHECK ADD CONSTRAINT CK_sales_Orders_Status CHECK
        (Status IN ('SUBMITTED', 'PROCESSING', 'READY_FOR_FULFILLMENT', 'PACKING', 'SHIPPED', 'DELIVERED', 'REJECTED'));

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_sales_OrderItems_Qty' AND parent_object_id = OBJECT_ID(N'sales.OrderItems'))
        ALTER TABLE sales.OrderItems WITH CHECK ADD CONSTRAINT CK_sales_OrderItems_Qty CHECK (Qty BETWEEN 1 AND 999);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_sales_OrderHistory_Transition' AND parent_object_id = OBJECT_ID(N'sales.OrderHistory'))
        ALTER TABLE sales.OrderHistory WITH CHECK ADD CONSTRAINT CK_sales_OrderHistory_Transition CHECK
        (
            (FromStatus IS NULL AND ToStatus = 'SUBMITTED')
            OR (FromStatus = 'SUBMITTED' AND ToStatus IN ('PROCESSING', 'REJECTED'))
            OR (FromStatus = 'PROCESSING' AND ToStatus IN ('READY_FOR_FULFILLMENT', 'REJECTED'))
            OR (FromStatus = 'READY_FOR_FULFILLMENT' AND ToStatus = 'PACKING')
            OR (FromStatus = 'PACKING' AND ToStatus = 'SHIPPED')
            OR (FromStatus = 'SHIPPED' AND ToStatus = 'DELIVERED')
        );

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_logistics_Shipments_DeliveryPair' AND parent_object_id = OBJECT_ID(N'logistics.Shipments'))
        ALTER TABLE logistics.Shipments WITH CHECK ADD CONSTRAINT CK_logistics_Shipments_DeliveryPair CHECK
        (
            (DeliveredByUserId IS NULL AND DeliveredUtc IS NULL)
            OR (DeliveredByUserId IS NOT NULL AND DeliveredUtc IS NOT NULL)
        );

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_logistics_Shipments_DeliveredAfterShipped' AND parent_object_id = OBJECT_ID(N'logistics.Shipments'))
        ALTER TABLE logistics.Shipments WITH CHECK ADD CONSTRAINT CK_logistics_Shipments_DeliveredAfterShipped CHECK
        (DeliveredUtc IS NULL OR DeliveredUtc >= ShippedUtc);

    -- Foreign keys (NO ACTION / RESTRICT; no cascade delete)
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_auth_Users_Dealers')
        ALTER TABLE auth.Users WITH CHECK ADD CONSTRAINT FK_auth_Users_Dealers FOREIGN KEY (DealerId) REFERENCES auth.Dealers (DealerId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_auth_OtpChallenges_Users')
        ALTER TABLE auth.OtpChallenges WITH CHECK ADD CONSTRAINT FK_auth_OtpChallenges_Users FOREIGN KEY (UserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_auth_Sessions_Users')
        ALTER TABLE auth.Sessions WITH CHECK ADD CONSTRAINT FK_auth_Sessions_Users FOREIGN KEY (UserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_Orders_Dealers')
        ALTER TABLE sales.Orders WITH CHECK ADD CONSTRAINT FK_sales_Orders_Dealers FOREIGN KEY (DealerId) REFERENCES auth.Dealers (DealerId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_Orders_CreatedByUser')
        ALTER TABLE sales.Orders WITH CHECK ADD CONSTRAINT FK_sales_Orders_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_OrderItems_Orders')
        ALTER TABLE sales.OrderItems WITH CHECK ADD CONSTRAINT FK_sales_OrderItems_Orders FOREIGN KEY (OrderId) REFERENCES sales.Orders (OrderId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_OrderItems_Products')
        ALTER TABLE sales.OrderItems WITH CHECK ADD CONSTRAINT FK_sales_OrderItems_Products FOREIGN KEY (ProductId) REFERENCES catalog.Products (ProductId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_OrderHistory_Orders')
        ALTER TABLE sales.OrderHistory WITH CHECK ADD CONSTRAINT FK_sales_OrderHistory_Orders FOREIGN KEY (OrderId) REFERENCES sales.Orders (OrderId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sales_OrderHistory_ChangedByUser')
        ALTER TABLE sales.OrderHistory WITH CHECK ADD CONSTRAINT FK_sales_OrderHistory_ChangedByUser FOREIGN KEY (ChangedByUserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_logistics_Shipments_Orders')
        ALTER TABLE logistics.Shipments WITH CHECK ADD CONSTRAINT FK_logistics_Shipments_Orders FOREIGN KEY (OrderId) REFERENCES sales.Orders (OrderId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_logistics_Shipments_ShippedByUser')
        ALTER TABLE logistics.Shipments WITH CHECK ADD CONSTRAINT FK_logistics_Shipments_ShippedByUser FOREIGN KEY (ShippedByUserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_logistics_Shipments_DeliveredByUser')
        ALTER TABLE logistics.Shipments WITH CHECK ADD CONSTRAINT FK_logistics_Shipments_DeliveredByUser FOREIGN KEY (DeliveredByUserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_audit_Events_ActorUser')
        ALTER TABLE audit.Events WITH CHECK ADD CONSTRAINT FK_audit_Events_ActorUser FOREIGN KEY (ActorUserId) REFERENCES auth.Users (UserId);

    IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 2)
    BEGIN
        INSERT INTO dbo.SchemaVersions (Version, ScriptName) VALUES (2, N'002_constraints_indexes.sql');
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
