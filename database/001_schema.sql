-- 001_schema.sql
-- DealerTrack - schemas, version table, and base tables.
-- Idempotent. Run manually as database owner on DealerTrack_Training.
-- Uses a transaction with XACT_ABORT; does not drop or recreate existing objects.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF SCHEMA_ID(N'auth') IS NULL EXEC(N'CREATE SCHEMA auth AUTHORIZATION dbo;');
    IF SCHEMA_ID(N'catalog') IS NULL EXEC(N'CREATE SCHEMA catalog AUTHORIZATION dbo;');
    IF SCHEMA_ID(N'sales') IS NULL EXEC(N'CREATE SCHEMA sales AUTHORIZATION dbo;');
    IF SCHEMA_ID(N'logistics') IS NULL EXEC(N'CREATE SCHEMA logistics AUTHORIZATION dbo;');
    IF SCHEMA_ID(N'audit') IS NULL EXEC(N'CREATE SCHEMA audit AUTHORIZATION dbo;');

    IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SchemaVersions
        (
            Version     int            NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
            ScriptName  nvarchar(200)  NOT NULL,
            AppliedUtc  datetime2(3)   NOT NULL CONSTRAINT DF_SchemaVersions_AppliedUtc DEFAULT (SYSUTCDATETIME())
        );
    END;

    IF OBJECT_ID(N'auth.Dealers', N'U') IS NULL
    BEGIN
        CREATE TABLE auth.Dealers
        (
            DealerId  bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_auth_Dealers PRIMARY KEY,
            Code      varchar(20)    NOT NULL,
            Name      nvarchar(100)  NOT NULL,
            Address   nvarchar(300)  NOT NULL,
            IsActive  bit            NOT NULL CONSTRAINT DF_auth_Dealers_IsActive DEFAULT (1)
        );
    END;

    IF OBJECT_ID(N'auth.Users', N'U') IS NULL
    BEGIN
        CREATE TABLE auth.Users
        (
            UserId       bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_auth_Users PRIMARY KEY,
            Phone        varchar(16)    NOT NULL,
            DisplayName  nvarchar(100)  NOT NULL,
            RoleCode     varchar(20)    NOT NULL,
            DealerId     bigint         NULL,
            IsActive     bit            NOT NULL CONSTRAINT DF_auth_Users_IsActive DEFAULT (1),
            CreatedUtc   datetime2(3)   NOT NULL CONSTRAINT DF_auth_Users_CreatedUtc DEFAULT (SYSUTCDATETIME())
        );
    END;

    IF OBJECT_ID(N'auth.OtpChallenges', N'U') IS NULL
    BEGIN
        CREATE TABLE auth.OtpChallenges
        (
            ChallengeId  uniqueidentifier NOT NULL CONSTRAINT PK_auth_OtpChallenges PRIMARY KEY,
            Phone        varchar(16)      NOT NULL,
            UserId       bigint           NULL,
            BindingHash  binary(32)       NOT NULL,
            CodeMac      binary(32)       NOT NULL,
            CreatedUtc   datetime2(3)     NOT NULL,
            ExpiresUtc   datetime2(3)     NOT NULL,
            ConsumedUtc  datetime2(3)     NULL,
            RevokedUtc   datetime2(3)     NULL,
            Attempts     smallint         NOT NULL CONSTRAINT DF_auth_OtpChallenges_Attempts DEFAULT (0)
        );
    END;

    IF OBJECT_ID(N'auth.RateLimitEvents', N'U') IS NULL
    BEGIN
        CREATE TABLE auth.RateLimitEvents
        (
            EventId      bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_auth_RateLimitEvents PRIMARY KEY,
            EventKind    varchar(20)    NOT NULL,
            ScopeKind    varchar(12)    NOT NULL,
            ScopeKey     binary(32)     NOT NULL,
            OccurredUtc  datetime2(3)   NOT NULL
        );
    END;

    IF OBJECT_ID(N'auth.Sessions', N'U') IS NULL
    BEGIN
        CREATE TABLE auth.Sessions
        (
            SessionKeyHash     binary(32)    NOT NULL CONSTRAINT PK_auth_Sessions PRIMARY KEY,
            UserId             bigint        NOT NULL,
            CreatedUtc         datetime2(3)  NOT NULL,
            LastSeenUtc        datetime2(3)  NOT NULL,
            AbsoluteExpiresUtc datetime2(3)  NOT NULL,
            RevokedUtc         datetime2(3)  NULL
        );
    END;

    IF OBJECT_ID(N'catalog.Products', N'U') IS NULL
    BEGIN
        CREATE TABLE catalog.Products
        (
            ProductId    bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_catalog_Products PRIMARY KEY,
            ProductCode  varchar(30)    NOT NULL,
            ProductName  nvarchar(120)  NOT NULL,
            Unit         nvarchar(20)   NOT NULL,
            Description  nvarchar(500)  NOT NULL,
            IsActive     bit            NOT NULL CONSTRAINT DF_catalog_Products_IsActive DEFAULT (1)
        );
    END;

    IF OBJECT_ID(N'sales.Orders', N'U') IS NULL
    BEGIN
        CREATE TABLE sales.Orders
        (
            OrderId           bigint           IDENTITY(1,1) NOT NULL CONSTRAINT PK_sales_Orders PRIMARY KEY,
            OrderNo           varchar(40)      NOT NULL,
            DealerId          bigint           NOT NULL,
            CreatedByUserId   bigint           NOT NULL,
            ClientRequestId   uniqueidentifier NOT NULL,
            Status            varchar(32)      NOT NULL,
            ShippingAddress   nvarchar(300)    NOT NULL,
            TotalQty          int              NOT NULL,
            CreatedUtc        datetime2(3)     NOT NULL,
            UpdatedUtc        datetime2(3)     NOT NULL,
            RowVersion        rowversion       NOT NULL
        );
    END;

    IF OBJECT_ID(N'sales.OrderItems', N'U') IS NULL
    BEGIN
        CREATE TABLE sales.OrderItems
        (
            OrderItemId          bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_sales_OrderItems PRIMARY KEY,
            OrderId              bigint         NOT NULL,
            ProductId            bigint         NOT NULL,
            ProductCodeSnapshot  varchar(30)    NOT NULL,
            ProductNameSnapshot  nvarchar(120)  NOT NULL,
            UnitSnapshot         nvarchar(20)   NOT NULL,
            Qty                  int            NOT NULL
        );
    END;

    IF OBJECT_ID(N'sales.OrderHistory', N'U') IS NULL
    BEGIN
        CREATE TABLE sales.OrderHistory
        (
            HistoryId        bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_sales_OrderHistory PRIMARY KEY,
            OrderId          bigint         NOT NULL,
            FromStatus       varchar(32)    NULL,
            ToStatus         varchar(32)    NOT NULL,
            ChangedByUserId  bigint         NOT NULL,
            Note             nvarchar(300)  NULL,
            ChangedUtc       datetime2(3)   NOT NULL
        );
    END;

    IF OBJECT_ID(N'logistics.Shipments', N'U') IS NULL
    BEGIN
        CREATE TABLE logistics.Shipments
        (
            ShipmentId         bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_logistics_Shipments PRIMARY KEY,
            OrderId            bigint         NOT NULL,
            TrackingNo         varchar(24)    NOT NULL,
            ShippedByUserId    bigint         NOT NULL,
            ShippedUtc         datetime2(3)   NOT NULL,
            DeliveredByUserId  bigint         NULL,
            DeliveredUtc       datetime2(3)   NULL
        );
    END;

    IF OBJECT_ID(N'audit.Events', N'U') IS NULL
    BEGIN
        CREATE TABLE audit.Events
        (
            AuditId        bigint         IDENTITY(1,1) NOT NULL CONSTRAINT PK_audit_Events PRIMARY KEY,
            ActorUserId    bigint         NULL,
            EventCode      varchar(40)    NOT NULL,
            ResourceType   varchar(40)    NOT NULL,
            ResourceId     varchar(64)    NULL,
            Outcome        varchar(16)    NOT NULL,
            CorrelationId  varchar(64)    NOT NULL,
            CreatedUtc     datetime2(3)   NOT NULL,
            Detail         nvarchar(500)  NULL
        );
    END;

    IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 1)
    BEGIN
        INSERT INTO dbo.SchemaVersions (Version, ScriptName) VALUES (1, N'001_schema.sql');
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
