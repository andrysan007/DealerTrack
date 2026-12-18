using System.Security.Cryptography;
using DealerTrack.Application.Abstractions;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerTrack.Infrastructure.Persistence;

public sealed class DealerTrackDbContext : DbContext, IDealerTrackDbContext
{
    public DealerTrackDbContext(DbContextOptions<DealerTrackDbContext> options) : base(options)
    {
    }

    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<User> Users => Set<User>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<RateLimitEvent> RateLimitEvents => Set<RateLimitEvent>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderHistory> OrderHistory => Set<OrderHistory>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public async Task<IAppTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (IsInMemoryProvider())
        {
            return new NoOpAppTransaction();
        }

        var transaction = await Database.BeginTransactionAsync(cancellationToken);
        return new EfAppTransaction(transaction);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (IsInMemoryProvider())
        {
            foreach (var entry in ChangeTracker.Entries<Order>())
            {
                if (entry.State == EntityState.Added
                    && (entry.Entity.RowVersion is null || entry.Entity.RowVersion.Length != 8))
                {
                    entry.Entity.RowVersion = RandomNumberGenerator.GetBytes(8);
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.RowVersion = RandomNumberGenerator.GetBytes(8);
                }
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var inMemory = IsInMemoryProvider();

        modelBuilder.Entity<Dealer>(entity =>
        {
            entity.ToTable("Dealers", "auth");
            entity.HasKey(e => e.DealerId);
            entity.Property(e => e.Code).HasMaxLength(20).IsUnicode(false).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Address).HasMaxLength(300).IsRequired();
            entity.HasIndex(e => e.Code).IsUnique().HasDatabaseName("UX_auth_Dealers_Code");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users", "auth", table =>
            {
                table.HasCheckConstraint(
                    "CK_auth_Users_RoleDealer",
                    "([RoleCode] IN ('DEALER','SALES_ADMIN','WAREHOUSE') AND (([RoleCode] = 'DEALER' AND [DealerId] IS NOT NULL) OR ([RoleCode] <> 'DEALER' AND [DealerId] IS NULL)))");
            });
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.Phone).HasMaxLength(16).IsUnicode(false).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Role).HasColumnName("RoleCode").HasMaxLength(20).IsUnicode(false)
                .HasConversion(v => ToDbRole(v), v => FromDbRole(v)).IsRequired();
            entity.Property(e => e.IsActive).IsRequired();
            entity.Property(e => e.CreatedUtc).HasColumnType("datetime2(3)");
            entity.HasIndex(e => e.Phone).IsUnique().HasDatabaseName("UX_auth_Users_Phone");
            entity.HasIndex(e => e.DealerId).IsUnique().HasFilter("[DealerId] IS NOT NULL").HasDatabaseName("UX_auth_Users_DealerId");
            entity.HasOne(e => e.Dealer).WithMany(d => d.Users).HasForeignKey(e => e.DealerId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_auth_Users_Dealers");
        });

        modelBuilder.Entity<OtpChallenge>(entity =>
        {
            entity.ToTable("OtpChallenges", "auth", table =>
            {
                table.HasCheckConstraint("CK_auth_OtpChallenges_Attempts", "[Attempts] BETWEEN 0 AND 5");
                table.HasCheckConstraint("CK_auth_OtpChallenges_Expiry", "[ExpiresUtc] > [CreatedUtc]");
            });
            entity.HasKey(e => e.ChallengeId);
            entity.Property(e => e.ChallengeId).ValueGeneratedNever();
            entity.Property(e => e.Phone).HasMaxLength(16).IsUnicode(false).IsRequired();
            entity.Property(e => e.BindingHash).HasColumnType("binary(32)").IsRequired();
            entity.Property(e => e.CodeMac).HasColumnType("binary(32)").IsRequired();
            entity.Property(e => e.CreatedUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.ExpiresUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.ConsumedUtc).HasColumnType("datetime2(3)").IsConcurrencyToken();
            entity.Property(e => e.RevokedUtc).HasColumnType("datetime2(3)").IsConcurrencyToken();
            entity.Property(e => e.Attempts).IsConcurrencyToken();
            entity.HasIndex(e => new { e.Phone, e.CreatedUtc }).HasDatabaseName("IX_auth_OtpChallenges_Phone_CreatedUtc");
            entity.HasIndex(e => e.ExpiresUtc).HasDatabaseName("IX_auth_OtpChallenges_ExpiresUtc");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_auth_OtpChallenges_Users");
        });

        modelBuilder.Entity<RateLimitEvent>(entity =>
        {
            entity.ToTable("RateLimitEvents", "auth");
            entity.HasKey(e => e.EventId);
            entity.Property(e => e.EventKind).HasMaxLength(20).IsUnicode(false).IsRequired();
            entity.Property(e => e.ScopeKind).HasMaxLength(12).IsUnicode(false).IsRequired();
            entity.Property(e => e.ScopeKey).HasColumnType("binary(32)").IsRequired();
            entity.Property(e => e.OccurredUtc).HasColumnType("datetime2(3)");
            entity.HasIndex(e => new { e.EventKind, e.ScopeKind, e.ScopeKey, e.OccurredUtc })
                .HasDatabaseName("IX_auth_RateLimitEvents_EventKind_ScopeKind_ScopeKey_OccurredUtc");
        });

        modelBuilder.Entity<Session>(entity =>
        {
            entity.ToTable("Sessions", "auth");
            entity.HasKey(e => e.SessionKeyHash);
            entity.Property(e => e.SessionKeyHash).HasColumnType("binary(32)").ValueGeneratedNever();
            entity.Property(e => e.CreatedUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.LastSeenUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.AbsoluteExpiresUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.RevokedUtc).HasColumnType("datetime2(3)");
            entity.HasIndex(e => e.UserId).HasDatabaseName("IX_auth_Sessions_UserId");
            entity.HasIndex(e => e.AbsoluteExpiresUtc).HasDatabaseName("IX_auth_Sessions_AbsoluteExpiresUtc");
            entity.HasOne(e => e.User).WithMany(u => u.Sessions).HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_auth_Sessions_Users");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products", "catalog");
            entity.HasKey(e => e.ProductId);
            entity.Property(e => e.ProductCode).HasMaxLength(30).IsUnicode(false).IsRequired();
            entity.Property(e => e.ProductName).HasMaxLength(120).IsRequired();
            entity.Property(e => e.Unit).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(500).IsRequired();
            entity.HasIndex(e => e.ProductCode).IsUnique().HasDatabaseName("UX_catalog_Products_ProductCode");
            entity.HasIndex(e => new { e.IsActive, e.ProductName }).HasDatabaseName("IX_catalog_Products_IsActive_ProductName");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders", "sales", table =>
            {
                table.HasCheckConstraint("CK_sales_Orders_TotalQty", "[TotalQty] BETWEEN 1 AND 19980");
                table.HasCheckConstraint(
                    "CK_sales_Orders_Status",
                    "[Status] IN ('SUBMITTED','PROCESSING','READY_FOR_FULFILLMENT','PACKING','SHIPPED','DELIVERED','REJECTED')");
            });
            entity.HasKey(e => e.OrderId);
            entity.Property(e => e.OrderNo).HasMaxLength(40).IsUnicode(false).IsRequired();
            entity.Property(e => e.ClientRequestId).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(32).IsUnicode(false)
                .HasConversion(v => ToDbStatus(v), v => FromDbStatus(v)).IsRequired();
            entity.Property(e => e.ShippingAddress).HasMaxLength(300).IsRequired();
            entity.Property(e => e.CreatedUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.UpdatedUtc).HasColumnType("datetime2(3)");
            var rowVersion = entity.Property(e => e.RowVersion).IsConcurrencyToken().IsRequired();
            if (inMemory)
            {
                rowVersion.ValueGeneratedNever();
            }
            else
            {
                rowVersion.IsRowVersion().HasColumnType("rowversion");
            }

            entity.HasIndex(e => e.OrderNo).IsUnique().HasDatabaseName("UX_sales_Orders_OrderNo");
            entity.HasIndex(e => new { e.DealerId, e.ClientRequestId }).IsUnique().HasDatabaseName("UX_sales_Orders_DealerId_ClientRequestId");
            entity.HasIndex(e => new { e.DealerId, e.CreatedUtc }).HasDatabaseName("IX_sales_Orders_DealerId_CreatedUtc");
            entity.HasIndex(e => new { e.Status, e.UpdatedUtc }).HasDatabaseName("IX_sales_Orders_Status_UpdatedUtc");
            entity.HasOne(e => e.Dealer).WithMany(d => d.Orders).HasForeignKey(e => e.DealerId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_Orders_Dealers");
            entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_Orders_CreatedByUser");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("OrderItems", "sales", table =>
            {
                table.HasCheckConstraint("CK_sales_OrderItems_Qty", "[Qty] BETWEEN 1 AND 999");
            });
            entity.HasKey(e => e.OrderItemId);
            entity.Property(e => e.ProductCodeSnapshot).HasMaxLength(30).IsUnicode(false).IsRequired();
            entity.Property(e => e.ProductNameSnapshot).HasMaxLength(120).IsRequired();
            entity.Property(e => e.UnitSnapshot).HasMaxLength(20).IsRequired();
            entity.HasIndex(e => new { e.OrderId, e.ProductId }).IsUnique().HasDatabaseName("UX_sales_OrderItems_OrderId_ProductId");
            entity.HasIndex(e => e.ProductId).HasDatabaseName("IX_sales_OrderItems_ProductId");
            entity.HasOne(e => e.Order).WithMany(o => o.Items).HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_OrderItems_Orders");
            entity.HasOne(e => e.Product).WithMany(p => p.OrderItems).HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_OrderItems_Products");
        });

        modelBuilder.Entity<OrderHistory>(entity =>
        {
            entity.ToTable("OrderHistory", "sales", table =>
            {
                table.HasCheckConstraint(
                    "CK_sales_OrderHistory_Transition",
                    "([FromStatus] IS NULL AND [ToStatus] = 'SUBMITTED') OR ([FromStatus] = 'SUBMITTED' AND [ToStatus] IN ('PROCESSING','REJECTED')) OR ([FromStatus] = 'PROCESSING' AND [ToStatus] IN ('READY_FOR_FULFILLMENT','REJECTED')) OR ([FromStatus] = 'READY_FOR_FULFILLMENT' AND [ToStatus] = 'PACKING') OR ([FromStatus] = 'PACKING' AND [ToStatus] = 'SHIPPED') OR ([FromStatus] = 'SHIPPED' AND [ToStatus] = 'DELIVERED')");
            });
            entity.HasKey(e => e.HistoryId);
            entity.Property(e => e.FromStatus).HasMaxLength(32).IsUnicode(false)
                .HasConversion(v => v.HasValue ? ToDbStatus(v.Value) : null, v => v == null ? (OrderStatus?)null : FromDbStatus(v));
            entity.Property(e => e.ToStatus).HasMaxLength(32).IsUnicode(false)
                .HasConversion(v => ToDbStatus(v), v => FromDbStatus(v)).IsRequired();
            entity.Property(e => e.Note).HasMaxLength(300);
            entity.Property(e => e.ChangedUtc).HasColumnType("datetime2(3)");
            entity.HasIndex(e => new { e.OrderId, e.HistoryId }).HasDatabaseName("IX_sales_OrderHistory_OrderId_HistoryId");
            entity.HasOne(e => e.Order).WithMany(o => o.History).HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_OrderHistory_Orders");
            entity.HasOne(e => e.ChangedByUser).WithMany().HasForeignKey(e => e.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_sales_OrderHistory_ChangedByUser");
        });

        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.ToTable("Shipments", "logistics", table =>
            {
                table.HasCheckConstraint(
                    "CK_logistics_Shipments_DeliveryPair",
                    "([DeliveredByUserId] IS NULL AND [DeliveredUtc] IS NULL) OR ([DeliveredByUserId] IS NOT NULL AND [DeliveredUtc] IS NOT NULL)");
                table.HasCheckConstraint(
                    "CK_logistics_Shipments_DeliveredAfterShipped",
                    "[DeliveredUtc] IS NULL OR [DeliveredUtc] >= [ShippedUtc]");
            });
            entity.HasKey(e => e.ShipmentId);
            entity.Property(e => e.TrackingNo).HasMaxLength(24).IsUnicode(false).IsRequired();
            entity.Property(e => e.ShippedUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.DeliveredUtc).HasColumnType("datetime2(3)");
            entity.HasIndex(e => e.OrderId).IsUnique().HasDatabaseName("UX_logistics_Shipments_OrderId");
            entity.HasIndex(e => e.TrackingNo).IsUnique().HasDatabaseName("UX_logistics_Shipments_TrackingNo");
            entity.HasOne(e => e.Order).WithOne(o => o.Shipment).HasForeignKey<Shipment>(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_logistics_Shipments_Orders");
            entity.HasOne(e => e.ShippedByUser).WithMany().HasForeignKey(e => e.ShippedByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_logistics_Shipments_ShippedByUser");
            entity.HasOne(e => e.DeliveredByUser).WithMany().HasForeignKey(e => e.DeliveredByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_logistics_Shipments_DeliveredByUser");
        });

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable("Events", "audit");
            entity.HasKey(e => e.AuditId);
            entity.Property(e => e.EventCode).HasMaxLength(40).IsUnicode(false).IsRequired();
            entity.Property(e => e.ResourceType).HasMaxLength(40).IsUnicode(false).IsRequired();
            entity.Property(e => e.ResourceId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.Outcome).HasMaxLength(16).IsUnicode(false).IsRequired();
            entity.Property(e => e.CorrelationId).HasMaxLength(64).IsUnicode(false).IsRequired();
            entity.Property(e => e.CreatedUtc).HasColumnType("datetime2(3)");
            entity.Property(e => e.Detail).HasMaxLength(500);
            entity.HasIndex(e => new { e.ResourceType, e.ResourceId, e.CreatedUtc })
                .HasDatabaseName("IX_audit_Events_ResourceType_ResourceId_CreatedUtc");
            entity.HasIndex(e => e.CreatedUtc).HasDatabaseName("IX_audit_Events_CreatedUtc");
            entity.HasOne(e => e.ActorUser).WithMany().HasForeignKey(e => e.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_audit_Events_ActorUser");
        });
    }

    private bool IsInMemoryProvider() =>
        string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.InMemory", StringComparison.Ordinal);

    private static string ToDbRole(UserRole role) => role.ToCode();

    private static UserRole FromDbRole(string value) =>
        UserRoleCodes.TryParse(value, out var role)
            ? role
            : throw new InvalidOperationException("Unknown role code.");

    private static string ToDbStatus(OrderStatus status) => status.ToCode();

    private static OrderStatus FromDbStatus(string value) =>
        OrderStatusCodes.TryParse(value, out var status)
            ? status
            : throw new InvalidOperationException("Unknown order status code.");

    private sealed class NoOpAppTransaction : IAppTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class EfAppTransaction : IAppTransaction
    {
        private readonly IDbContextTransaction _transaction;

        public EfAppTransaction(IDbContextTransaction transaction)
        {
            _transaction = transaction;
        }

        public Task CommitAsync(CancellationToken cancellationToken = default) => _transaction.CommitAsync(cancellationToken);

        public Task RollbackAsync(CancellationToken cancellationToken = default) => _transaction.RollbackAsync(cancellationToken);

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
