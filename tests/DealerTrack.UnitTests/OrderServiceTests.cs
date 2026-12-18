using DealerTrack.Application.Catalog;
using DealerTrack.Application.Dashboard;
using DealerTrack.Application.Orders;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.UnitTests;

public sealed class OrderServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Actor DealerA = new(10, UserRole.Dealer, 1);
    private static readonly Actor DealerB = new(11, UserRole.Dealer, 2);
    private static readonly Actor Sales = new(12, UserRole.SalesAdmin, null);
    private static readonly Actor Warehouse = new(13, UserRole.Warehouse, null);
    private static readonly CreateOrderCommand DefaultCommand = new(
        Guid.NewGuid(),
        new[]
        {
            new CreateOrderItemInput(100, 2),
            new CreateOrderItemInput(101, 3)
        });

    private sealed class Harness : IAsyncDisposable
    {
        public string DbName { get; } = Guid.NewGuid().ToString("N");
        public DealerTrackDbContext Db { get; }
        public FixedTimeProvider Clock { get; } = new(new DateTimeOffset(Start));
        public OrderService Service { get; }
        public DashboardService Dashboard { get; }
        public CatalogService Catalog { get; }

        public Harness()
        {
            Db = TestDb.NewContext(DbName);
            Seed(Db);
            Service = new OrderService(Db, Clock);
            Dashboard = new DashboardService(Db);
            Catalog = new CatalogService(Db);
        }

        public OrderService NewService(DealerTrackDbContext context) => new(context, Clock);

        public OrderService FreshService(out DealerTrackDbContext context)
        {
            context = TestDb.NewContext(DbName);
            return new OrderService(context, Clock);
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static void Seed(DealerTrackDbContext db)
    {
        db.Dealers.AddRange(
            new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Aurora Simulasi", Address = "Blok Simulasi A-01, Kota Latihan", IsActive = true },
            new Dealer { DealerId = 2, Code = "DLR-B", Name = "Dealer Bintang Simulasi", Address = "Blok Simulasi B-02, Kota Latihan", IsActive = true });
        db.Users.AddRange(
            new User { UserId = 10, Phone = "+12025550101", DisplayName = "Dealer Demo A", Role = UserRole.Dealer, DealerId = 1, IsActive = true, CreatedUtc = Start },
            new User { UserId = 11, Phone = "+12025550102", DisplayName = "Dealer Demo B", Role = UserRole.Dealer, DealerId = 2, IsActive = true, CreatedUtc = Start },
            new User { UserId = 12, Phone = "+12025550103", DisplayName = "Sales Demo A", Role = UserRole.SalesAdmin, DealerId = null, IsActive = true, CreatedUtc = Start },
            new User { UserId = 13, Phone = "+12025550105", DisplayName = "Gudang Demo A", Role = UserRole.Warehouse, DealerId = null, IsActive = true, CreatedUtc = Start });
        db.Products.AddRange(
            new Product { ProductId = 100, ProductCode = "SIM-P01", ProductName = "Produk Simulasi Alpha", Unit = "BOX", Description = "A", IsActive = true },
            new Product { ProductId = 101, ProductCode = "SIM-P02", ProductName = "Produk Simulasi Beta", Unit = "PCS", Description = "B", IsActive = true },
            new Product { ProductId = 102, ProductCode = "SIM-P06", ProductName = "Produk Simulasi Nonaktif", Unit = "PCS", Description = "C", IsActive = false });
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private static async Task<OrderCreatedResult> CreateAsync(OrderService service, Actor actor, CreateOrderCommand? command = null)
    {
        var result = await service.CreateAsync(actor, command ?? DefaultCommand, "corr-create");
        Assert.True(result.Success, result.Message);
        return result.Value!;
    }

    private static async Task<string> MoveToPackingAsync(Harness h, long orderId)
    {
        var svc = h.FreshService(out var ctx1);
        var detail = (await svc.GetForSalesAsync(Sales, orderId)).Value!;
        Assert.True((await svc.ProcessAsync(Sales, orderId, detail.RowVersion, "c")).Success);
        await ctx1.DisposeAsync();

        svc = h.FreshService(out var ctx2);
        detail = (await svc.GetForSalesAsync(Sales, orderId)).Value!;
        Assert.True((await svc.HandoffAsync(Sales, orderId, detail.RowVersion, "c")).Success);
        await ctx2.DisposeAsync();

        svc = h.FreshService(out var ctx3);
        detail = (await svc.GetForWarehouseAsync(Warehouse, orderId)).Value!;
        Assert.True((await svc.PackAsync(Warehouse, orderId, detail.RowVersion, "c")).Success);
        await ctx3.DisposeAsync();

        svc = h.FreshService(out var ctx4);
        detail = (await svc.GetForWarehouseAsync(Warehouse, orderId)).Value!;
        var rv = detail.RowVersion;
        await ctx4.DisposeAsync();
        return rv;
    }

    [Fact]
    public async Task Create_SetsServerSideDealerAddressSnapshotsHistoryAndAudit()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);

        Assert.False(created.AlreadyExists);
        Assert.StartsWith("DT-", created.OrderNo);

        var order = await h.Db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.History).SingleAsync();
        Assert.Equal(1, order.DealerId);
        Assert.Equal(10, order.CreatedByUserId);
        Assert.Equal(OrderStatus.Submitted, order.Status);
        Assert.Equal("Blok Simulasi A-01, Kota Latihan", order.ShippingAddress);
        Assert.Equal(5, order.TotalQty);
        Assert.Equal(Start, order.CreatedUtc);
        Assert.Equal(8, order.RowVersion.Length);
        Assert.Equal(2, order.Items.Count);
        var item = order.Items.Single(i => i.ProductId == 100);
        Assert.Equal("SIM-P01", item.ProductCodeSnapshot);
        Assert.Equal("Produk Simulasi Alpha", item.ProductNameSnapshot);
        Assert.Equal("BOX", item.UnitSnapshot);
        Assert.Equal(2, item.Qty);
        var history = Assert.Single(order.History);
        Assert.Null(history.FromStatus);
        Assert.Equal(OrderStatus.Submitted, history.ToStatus);
        Assert.Equal(10, history.ChangedByUserId);
        Assert.Equal(Start, history.ChangedUtc);

        var audit = await h.Db.AuditEvents.AsNoTracking().SingleAsync();
        Assert.Equal("ORDER_CREATED", audit.EventCode);
        Assert.Equal("ORDER", audit.ResourceType);
        Assert.Equal(created.OrderNo, audit.ResourceId);
        Assert.Equal("SUCCESS", audit.Outcome);
        Assert.Equal("corr-create", audit.CorrelationId);
        Assert.Equal(10, audit.ActorUserId);
        Assert.Null(audit.Detail);
    }

    [Fact]
    public async Task Create_ForDealerB_UsesDealerBAddressAndScope()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerB);
        var order = await h.Db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == created.OrderId);
        Assert.Equal(2, order.DealerId);
        Assert.Equal("Blok Simulasi B-02, Kota Latihan", order.ShippingAddress);
    }

    [Fact]
    public async Task Create_Rejects_NonDealerRole()
    {
        await using var h = new Harness();
        var sales = await h.Service.CreateAsync(Sales, DefaultCommand, "c");
        var warehouse = await h.Service.CreateAsync(Warehouse, DefaultCommand, "c");
        Assert.False(sales.Success);
        Assert.Equal(ErrorKind.Forbidden, sales.ErrorKind);
        Assert.False(warehouse.Success);
        Assert.Equal(ErrorKind.Forbidden, warehouse.ErrorKind);
        Assert.Equal(0, await h.Db.Orders.CountAsync());
    }

    [Fact]
    public async Task Create_Rejects_InactiveProduct_InvalidQty_Duplicates_And_EmptyItems()
    {
        await using var h = new Harness();
        var inactive = new CreateOrderCommand(Guid.NewGuid(), new[] { new CreateOrderItemInput(102, 1) });
        var r1 = await h.Service.CreateAsync(DealerA, inactive, "c");
        Assert.False(r1.Success);
        Assert.Equal(ErrorKind.Validation, r1.ErrorKind);
        Assert.Contains("Items", r1.FieldErrors.Keys);

        var zeroQty = new CreateOrderCommand(Guid.NewGuid(), new[] { new CreateOrderItemInput(100, 0) });
        var r2 = await h.Service.CreateAsync(DealerA, zeroQty, "c");
        Assert.Equal(ErrorKind.Validation, r2.ErrorKind);
        Assert.Contains(r2.FieldErrors.Keys, k => k.StartsWith("Items["));

        var tooManyQty = new CreateOrderCommand(Guid.NewGuid(), new[] { new CreateOrderItemInput(100, 1000) });
        var r3 = await h.Service.CreateAsync(DealerA, tooManyQty, "c");
        Assert.Equal(ErrorKind.Validation, r3.ErrorKind);

        var duplicate = new CreateOrderCommand(Guid.NewGuid(), new[]
        {
            new CreateOrderItemInput(100, 1),
            new CreateOrderItemInput(100, 2)
        });
        var r4 = await h.Service.CreateAsync(DealerA, duplicate, "c");
        Assert.Equal(ErrorKind.Validation, r4.ErrorKind);

        var empty = new CreateOrderCommand(Guid.NewGuid(), Array.Empty<CreateOrderItemInput>());
        var r5 = await h.Service.CreateAsync(DealerA, empty, "c");
        Assert.Equal(ErrorKind.Validation, r5.ErrorKind);

        var tooManyRows = new CreateOrderCommand(Guid.NewGuid(), Enumerable.Range(1, 21).Select(i => new CreateOrderItemInput(i, 1)).ToArray());
        var r6 = await h.Service.CreateAsync(DealerA, tooManyRows, "c");
        Assert.Equal(ErrorKind.Validation, r6.ErrorKind);
        Assert.Equal(0, await h.Db.Orders.CountAsync());
    }

    [Fact]
    public async Task Create_IsIdempotentPerDealer_AndRejectsPayloadMismatch()
    {
        await using var h = new Harness();
        var requestId = Guid.NewGuid();
        var command = new CreateOrderCommand(requestId, new[]
        {
            new CreateOrderItemInput(100, 2),
            new CreateOrderItemInput(101, 3)
        });
        var first = await CreateAsync(h.Service, DealerA, command);

        var fresh = h.FreshService(out var ctx);
        var same = await fresh.CreateAsync(DealerA, new CreateOrderCommand(requestId, new[]
        {
            new CreateOrderItemInput(101, 3),
            new CreateOrderItemInput(100, 2)
        }), "c");
        Assert.True(same.Success);
        Assert.True(same.Value!.AlreadyExists);
        Assert.Equal(first.OrderId, same.Value!.OrderId);
        Assert.Equal(first.OrderNo, same.Value!.OrderNo);

        var mismatch = await fresh.CreateAsync(DealerA, new CreateOrderCommand(requestId, new[]
        {
            new CreateOrderItemInput(100, 5)
        }), "c");
        Assert.False(mismatch.Success);
        Assert.Equal(ErrorKind.Conflict, mismatch.ErrorKind);
        Assert.Equal(1, await ctx.Orders.CountAsync());
        await ctx.DisposeAsync();

        var otherDealer = await CreateAsync(h.Service, DealerB, command);
        Assert.NotEqual(first.OrderId, otherDealer.OrderId);
        Assert.Equal(2, await h.Db.Orders.CountAsync());
    }

    [Fact]
    public async Task DealerListsAndDetail_AreScopedToOwnDealerId()
    {
        await using var h = new Harness();
        var orderA = await CreateAsync(h.Service, DealerA);
        var orderB = await CreateAsync(h.Service, DealerB);

        var listA = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery(null, null, null, null, 1, 20));
        Assert.True(listA.Success);
        Assert.Equal(orderA.OrderId, Assert.Single(listA.Value!.Items).OrderId);

        var detailBofA = await h.Service.GetForDealerAsync(DealerB, orderA.OrderId);
        Assert.False(detailBofA.Success);
        Assert.Equal(ErrorKind.NotFound, detailBofA.ErrorKind);

        var detailAofA = await h.Service.GetForDealerAsync(DealerA, orderA.OrderId);
        Assert.True(detailAofA.Success);
        Assert.Equal("Blok Simulasi A-01, Kota Latihan", detailAofA.Value!.ShippingAddress);
        Assert.NotEmpty(detailAofA.Value!.RowVersion);

        var salesDetail = await h.Service.GetForSalesAsync(Sales, orderA.OrderId);
        Assert.True(salesDetail.Success);

        var warehouseDetail = await h.Service.GetForWarehouseAsync(Warehouse, orderA.OrderId);
        Assert.Equal(ErrorKind.NotFound, warehouseDetail.ErrorKind);

        var dealerCallingSales = await h.Service.ListSalesInboxAsync(DealerA, null, 1, 20);
        Assert.Equal(ErrorKind.Forbidden, dealerCallingSales.ErrorKind);
        var salesCallingDealer = await h.Service.ListForDealerAsync(Sales, new OrderListQuery(null, null, null, null, 1, 20));
        Assert.Equal(ErrorKind.Forbidden, salesCallingDealer.ErrorKind);
        var dealerCallingWarehouse = await h.Service.ListWarehouseQueueAsync(DealerA, null, 1, 20);
        Assert.Equal(ErrorKind.Forbidden, dealerCallingWarehouse.ErrorKind);
    }

    [Fact]
    public async Task ListFilters_ValidateStatusDatesAndSearch()
    {
        await using var h = new Harness();
        await CreateAsync(h.Service, DealerA);

        var badStatus = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery(null, "BOGUS", null, null, 1, 20));
        Assert.Equal(ErrorKind.Validation, badStatus.ErrorKind);

        var badRange = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery(null, null, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 18), 1, 20));
        Assert.Equal(ErrorKind.Validation, badRange.ErrorKind);

        var longSearch = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery(new string('a', 101), null, null, null, 1, 20));
        Assert.Equal(ErrorKind.Validation, longSearch.ErrorKind);

        var found = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery("aurora", null, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 18), 1, 20));
        Assert.True(found.Success);
        Assert.Single(found.Value!.Items);

        var wrongDay = await h.Service.ListForDealerAsync(DealerA, new OrderListQuery(null, null, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 19), 1, 20));
        Assert.Empty(wrongDay.Value!.Items);
    }

    [Fact]
    public async Task FullHappyPath_TransitionsStatusesShipmentHistoryAndAudit()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);

        var inbox = await h.Service.ListSalesInboxAsync(Sales, null, 1, 20);
        Assert.Single(inbox.Value!.Items);

        var detail = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!;
        var rvSubmitted = detail.RowVersion;

        var wrongRole = await h.Service.ProcessAsync(Warehouse, created.OrderId, rvSubmitted, "c");
        Assert.Equal(ErrorKind.Forbidden, wrongRole.ErrorKind);

        var process = await h.Service.ProcessAsync(Sales, created.OrderId, rvSubmitted, "corr-process");
        Assert.True(process.Success, process.Message);

        var staleProcess = await h.Service.ProcessAsync(Sales, created.OrderId, rvSubmitted, "c");
        Assert.Equal(ErrorKind.Conflict, staleProcess.ErrorKind);

        detail = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.Processing, detail.Status);
        Assert.NotEqual(rvSubmitted, detail.RowVersion);
        Assert.Empty((await h.Service.ListSalesInboxAsync(Sales, null, 1, 20)).Value!.Items);

        var handoff = await h.Service.HandoffAsync(Sales, created.OrderId, detail.RowVersion, "corr-handoff");
        Assert.True(handoff.Success, handoff.Message);

        var queue = await h.Service.ListWarehouseQueueAsync(Warehouse, null, 1, 20);
        Assert.Equal(created.OrderId, Assert.Single(queue.Value!.Items).OrderId);

        detail = (await h.Service.GetForWarehouseAsync(Warehouse, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.ReadyForFulfillment, detail.Status);
        var rvReady = detail.RowVersion;

        var wrongDeliver = await h.Service.DeliverAsync(Warehouse, created.OrderId, rvReady, "c");
        Assert.Equal(ErrorKind.Conflict, wrongDeliver.ErrorKind);

        var pack = await h.Service.PackAsync(Warehouse, created.OrderId, rvReady, "corr-pack");
        Assert.True(pack.Success, pack.Message);

        detail = (await h.Service.GetForWarehouseAsync(Warehouse, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.Packing, detail.Status);
        var rvPacking = detail.RowVersion;

        var badTracking = await h.Service.ShipAsync(Warehouse, created.OrderId, rvPacking, "BAD-123", "c");
        Assert.Equal(ErrorKind.Validation, badTracking.ErrorKind);
        Assert.Contains("TrackingNo", badTracking.FieldErrors.Keys);

        var ship = await h.Service.ShipAsync(Warehouse, created.OrderId, rvPacking, " sim-abc123 ", "corr-ship");
        Assert.True(ship.Success, ship.Message);

        detail = (await h.Service.GetForWarehouseAsync(Warehouse, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.Shipped, detail.Status);
        Assert.NotNull(detail.Shipment);
        Assert.Equal("SIM-ABC123", detail.Shipment!.TrackingNo);
        Assert.Null(detail.Shipment.DeliveredUtc);

        var shipments = await h.Service.ListWarehouseShipmentsAsync(Warehouse, "abc123", null, 1, 20);
        Assert.Single(shipments.Value!.Items);
        Assert.Equal("SIM-ABC123", shipments.Value!.Items[0].TrackingNo);

        var queueAfterShip = await h.Service.ListWarehouseQueueAsync(Warehouse, null, 1, 20);
        Assert.Empty(queueAfterShip.Value!.Items);

        var deliver = await h.Service.DeliverAsync(Warehouse, created.OrderId, detail.RowVersion, "corr-deliver");
        Assert.True(deliver.Success, deliver.Message);

        var final = (await h.Service.GetForDealerAsync(DealerA, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.Delivered, final.Status);
        Assert.NotNull(final.Shipment!.DeliveredUtc);
        Assert.Equal(
            new[]
            {
                OrderStatus.Submitted,
                OrderStatus.Processing,
                OrderStatus.ReadyForFulfillment,
                OrderStatus.Packing,
                OrderStatus.Shipped,
                OrderStatus.Delivered
            },
            final.Timeline.Select(t => t.ToStatus).ToArray());

        var audits = await h.Db.AuditEvents.AsNoTracking().OrderBy(a => a.AuditId).Select(a => a.EventCode).ToListAsync();
        Assert.Equal(
            new[]
            {
                "ORDER_CREATED",
                "ORDER_PROCESSING_STARTED",
                "ORDER_HANDED_OFF",
                "ORDER_PACKED",
                "ORDER_SHIPPED",
                "ORDER_DELIVERED"
            },
            audits);

        var shipmentRow = await h.Db.Shipments.AsNoTracking().SingleAsync();
        Assert.Equal(13, shipmentRow.ShippedByUserId);
        Assert.Equal(13, shipmentRow.DeliveredByUserId);
        Assert.NotNull(shipmentRow.DeliveredUtc);
    }

    [Fact]
    public async Task Reject_ValidatesReason_AndOnlyFromSubmittedOrProcessing()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);
        var detail = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!;

        var shortReason = await h.Service.RejectAsync(Sales, created.OrderId, detail.RowVersion, "1234", "c");
        Assert.Equal(ErrorKind.Validation, shortReason.ErrorKind);
        Assert.Contains("Reason", shortReason.FieldErrors.Keys);

        var longReason = await h.Service.RejectAsync(Sales, created.OrderId, detail.RowVersion, new string('x', 301), "c");
        Assert.Equal(ErrorKind.Validation, longReason.ErrorKind);

        var warehouseReject = await h.Service.RejectAsync(Warehouse, created.OrderId, detail.RowVersion, "Stok tidak tersedia", "c");
        Assert.Equal(ErrorKind.Forbidden, warehouseReject.ErrorKind);

        var reject = await h.Service.RejectAsync(Sales, created.OrderId, detail.RowVersion, "Stok tidak tersedia", "corr-reject");
        Assert.True(reject.Success, reject.Message);

        var rejected = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!;
        Assert.Equal(OrderStatus.Rejected, rejected.Status);
        Assert.Equal("Stok tidak tersedia", rejected.Timeline.Last().Note);

        var process = await h.Service.ProcessAsync(Sales, created.OrderId, rejected.RowVersion, "c");
        Assert.Equal(ErrorKind.Conflict, process.ErrorKind);

        await using var h2 = new Harness();
        var second = await CreateAsync(h2.Service, DealerA);
        var d2 = (await h2.Service.GetForSalesAsync(Sales, second.OrderId)).Value!;
        Assert.True((await h2.Service.ProcessAsync(Sales, second.OrderId, d2.RowVersion, "c")).Success);
        d2 = (await h2.Service.GetForSalesAsync(Sales, second.OrderId)).Value!;
        Assert.True((await h2.Service.HandoffAsync(Sales, second.OrderId, d2.RowVersion, "c")).Success);
        d2 = (await h2.Service.GetForSalesAsync(Sales, second.OrderId)).Value!;
        var rejectReady = await h2.Service.RejectAsync(Sales, second.OrderId, d2.RowVersion, "Alasan cukup panjang", "c");
        Assert.Equal(ErrorKind.Conflict, rejectReady.ErrorKind);
    }

    [Fact]
    public async Task Commands_ValidateRowVersion_AndReturnConflictOnStale()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);

        var malformed = await h.Service.ProcessAsync(Sales, created.OrderId, "not-base64!!", "c");
        Assert.Equal(ErrorKind.Validation, malformed.ErrorKind);
        var empty = await h.Service.ProcessAsync(Sales, created.OrderId, null, "c");
        Assert.Equal(ErrorKind.Validation, empty.ErrorKind);
        var shortVersion = await h.Service.ProcessAsync(Sales, created.OrderId, Convert.ToBase64String(new byte[4]), "c");
        Assert.Equal(ErrorKind.Validation, shortVersion.ErrorKind);

        var detail = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!;
        var stale = await h.Service.ProcessAsync(Sales, created.OrderId, Convert.ToBase64String(new byte[8]), "c");
        Assert.Equal(ErrorKind.Conflict, stale.ErrorKind);
        Assert.NotNull(detail.RowVersion);
    }

    [Fact]
    public async Task DuplicateTrackingNumber_IsRejectedWithConflictFieldError()
    {
        await using var h = new Harness();
        var first = await CreateAsync(h.Service, DealerA);
        var second = await CreateAsync(h.Service, DealerA, new CreateOrderCommand(Guid.NewGuid(), new[] { new CreateOrderItemInput(100, 1) }));

        var rv1 = await MoveToPackingAsync(h, first.OrderId);
        await using (var ctx = TestDb.NewContext(h.DbName))
        {
            var svc = h.NewService(ctx);
            Assert.True((await svc.ShipAsync(Warehouse, first.OrderId, rv1, "SIM-DEMO001", "c")).Success);
        }

        var rv2 = await MoveToPackingAsync(h, second.OrderId);
        await using (var ctx = TestDb.NewContext(h.DbName))
        {
            var svc = h.NewService(ctx);
            var duplicate = await svc.ShipAsync(Warehouse, second.OrderId, rv2, "SIM-DEMO001", "c");
            Assert.False(duplicate.Success);
            Assert.Equal(ErrorKind.Conflict, duplicate.ErrorKind);
            Assert.Contains("TrackingNo", duplicate.FieldErrors.Keys);
        }

        await using var check = TestDb.NewContext(h.DbName);
        Assert.Equal(OrderStatus.Packing, (await check.Orders.AsNoTracking().SingleAsync(o => o.OrderId == second.OrderId)).Status);
        Assert.Equal(1, await check.Shipments.CountAsync());
    }

    [Fact]
    public async Task WarehouseQueries_OnlyExposeValidStatuses_AndListQueriesValidateFilters()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);

        Assert.Empty((await h.Service.ListWarehouseQueueAsync(Warehouse, null, 1, 20)).Value!.Items);
        Assert.Empty((await h.Service.ListWarehouseShipmentsAsync(Warehouse, null, null, 1, 20)).Value!.Items);
        Assert.Equal(ErrorKind.NotFound, (await h.Service.GetForWarehouseAsync(Warehouse, created.OrderId)).ErrorKind);

        Assert.Equal(ErrorKind.Forbidden, (await h.Service.ListWarehouseQueueAsync(Sales, null, 1, 20)).ErrorKind);
        Assert.Equal(ErrorKind.Forbidden, (await h.Service.ListWarehouseShipmentsAsync(DealerA, null, null, 1, 20)).ErrorKind);
        Assert.Equal(ErrorKind.Forbidden, (await h.Service.GetForWarehouseAsync(Sales, created.OrderId)).ErrorKind);
        Assert.Equal(ErrorKind.Validation, (await h.Service.ListWarehouseShipmentsAsync(Warehouse, null, "PROCESSING", 1, 20)).ErrorKind);
        Assert.Equal(ErrorKind.Validation, (await h.Service.ListWarehouseShipmentsAsync(Warehouse, null, "BOGUS", 1, 20)).ErrorKind);
        Assert.Equal(ErrorKind.Validation, (await h.Service.ListSalesInboxAsync(Sales, new string('q', 101), 1, 20)).ErrorKind);
    }

    [Fact]
    public async Task Dashboard_AggregatesAreRoleScoped()
    {
        await using var h = new Harness();
        var orderA = await CreateAsync(h.Service, DealerA);
        await CreateAsync(h.Service, DealerB);

        var dealer = await h.Dashboard.GetDealerAsync(DealerA);
        Assert.True(dealer.Success);
        Assert.Equal(1, dealer.Value!.TotalOrders);
        Assert.Equal(0, dealer.Value.ProcessingCount);
        Assert.Single(dealer.Value.RecentOrders);
        Assert.Equal(ErrorKind.Forbidden, (await h.Dashboard.GetDealerAsync(DealerB with { DealerId = null })).ErrorKind);
        Assert.Equal(ErrorKind.Forbidden, (await h.Dashboard.GetDealerAsync(Sales)).ErrorKind);

        var sales = await h.Dashboard.GetSalesAsync(Sales);
        Assert.Equal(2, sales.Value!.IncomingCount);
        Assert.Equal(2, sales.Value.RecentOrders.Count);
        Assert.Equal(ErrorKind.Forbidden, (await h.Dashboard.GetSalesAsync(Warehouse)).ErrorKind);

        var warehouse = await h.Dashboard.GetWarehouseAsync(Warehouse);
        Assert.Equal(0, warehouse.Value!.ReadyCount);
        Assert.Empty(warehouse.Value.RecentOrders);
        Assert.Equal(ErrorKind.Forbidden, (await h.Dashboard.GetWarehouseAsync(DealerA)).ErrorKind);

        var rv = (await h.Service.GetForSalesAsync(Sales, orderA.OrderId)).Value!.RowVersion;
        await h.Service.ProcessAsync(Sales, orderA.OrderId, rv, "c");
        var salesAfter = await h.Dashboard.GetSalesAsync(Sales);
        Assert.Equal(1, salesAfter.Value!.ProcessingCount);
        Assert.Equal(1, salesAfter.Value.IncomingCount);
    }

    [Fact]
    public async Task Catalog_OnlyReturnsActiveProducts_AndSupportsSearch()
    {
        await using var h = new Harness();
        var all = await h.Catalog.SearchAsync(null, 1, 20);
        Assert.True(all.Success);
        Assert.Equal(2, all.Value!.TotalCount);
        Assert.DoesNotContain(all.Value.Items, p => p.ProductCode == "SIM-P06");

        var search = await h.Catalog.SearchAsync("beta", 1, 20);
        Assert.Equal(1, search.Value!.TotalCount);
        Assert.Equal("SIM-P02", search.Value.Items[0].ProductCode);

        var tooLong = await h.Catalog.SearchAsync(new string('x', 101), 1, 20);
        Assert.Equal(ErrorKind.Validation, tooLong.ErrorKind);

        var form = await h.Service.GetDealerOrderFormAsync(DealerA);
        Assert.True(form.Success);
        Assert.Equal("Blok Simulasi A-01, Kota Latihan", form.Value!.ShippingAddress);
        Assert.Equal(2, form.Value.Products.Count);
        Assert.Equal(ErrorKind.Forbidden, (await h.Service.GetDealerOrderFormAsync(Sales)).ErrorKind);
    }

    [Fact]
    public async Task Order_RowVersionConcurrencyToken_RejectsStaleWrite()
    {
        await using var h = new Harness();
        var created = await CreateAsync(h.Service, DealerA);
        var rv = (await h.Service.GetForSalesAsync(Sales, created.OrderId)).Value!.RowVersion;

        await using var ctx1 = TestDb.NewContext(h.DbName);
        await using var ctx2 = TestDb.NewContext(h.DbName);
        var o1 = await ctx1.Orders.SingleAsync(o => o.OrderId == created.OrderId);
        var o2 = await ctx2.Orders.SingleAsync(o => o.OrderId == created.OrderId);
        o1.Status = OrderStatus.Processing;
        o2.Status = OrderStatus.Rejected;
        await ctx1.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctx2.SaveChangesAsync());
        Assert.NotNull(rv);
    }
}
