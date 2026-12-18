using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Common;
using DealerTrack.Application.Orders;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.Application.Dashboard;

public sealed record DealerDashboardDto(
    int TotalOrders,
    int ProcessingCount,
    int ShippedCount,
    int CompletedCount,
    IReadOnlyList<OrderListItemDto> RecentOrders);

public sealed record SalesDashboardDto(
    int IncomingCount,
    int ProcessingCount,
    int ReadyCount,
    int RejectedCount,
    IReadOnlyList<OrderListItemDto> RecentOrders);

public sealed record WarehouseDashboardDto(
    int ReadyCount,
    int PackingCount,
    int ShippedCount,
    int DeliveredCount,
    IReadOnlyList<OrderListItemDto> RecentOrders);

public sealed class DashboardService
{
    private static readonly OrderStatus[] WarehouseStatuses =
    {
        OrderStatus.ReadyForFulfillment,
        OrderStatus.Packing,
        OrderStatus.Shipped,
        OrderStatus.Delivered
    };

    private readonly IDealerTrackDbContext _db;

    public DashboardService(IDealerTrackDbContext db)
    {
        _db = db;
    }

    public async Task<OperationResult<DealerDashboardDto>> GetDealerAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Dealer || actor.DealerId is null)
        {
            return OperationResult<DealerDashboardDto>.Fail(ErrorKind.Forbidden, "Dashboard ini hanya untuk dealer.");
        }

        var dealerId = actor.DealerId.Value;
        var scoped = _db.Orders.AsNoTracking().Where(o => o.DealerId == dealerId);
        var total = await scoped.CountAsync(cancellationToken);
        var processing = await scoped.CountAsync(o => o.Status == OrderStatus.Processing, cancellationToken);
        var shipped = await scoped.CountAsync(o => o.Status == OrderStatus.Shipped, cancellationToken);
        var completed = await scoped.CountAsync(o => o.Status == OrderStatus.Delivered, cancellationToken);
        var recent = await QueryRecentAsync(scoped, cancellationToken);

        return OperationResult<DealerDashboardDto>.Ok(
            new DealerDashboardDto(total, processing, shipped, completed, recent));
    }

    public async Task<OperationResult<SalesDashboardDto>> GetSalesAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.SalesAdmin)
        {
            return OperationResult<SalesDashboardDto>.Fail(ErrorKind.Forbidden, "Dashboard ini hanya untuk admin penjualan.");
        }

        var scoped = _db.Orders.AsNoTracking();
        var incoming = await scoped.CountAsync(o => o.Status == OrderStatus.Submitted, cancellationToken);
        var processing = await scoped.CountAsync(o => o.Status == OrderStatus.Processing, cancellationToken);
        var ready = await scoped.CountAsync(o => o.Status == OrderStatus.ReadyForFulfillment, cancellationToken);
        var rejected = await scoped.CountAsync(o => o.Status == OrderStatus.Rejected, cancellationToken);
        var recent = await QueryRecentAsync(scoped, cancellationToken);

        return OperationResult<SalesDashboardDto>.Ok(
            new SalesDashboardDto(incoming, processing, ready, rejected, recent));
    }

    public async Task<OperationResult<WarehouseDashboardDto>> GetWarehouseAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Warehouse)
        {
            return OperationResult<WarehouseDashboardDto>.Fail(ErrorKind.Forbidden, "Dashboard ini hanya untuk petugas gudang.");
        }

        var scoped = _db.Orders.AsNoTracking().Where(o => WarehouseStatuses.Contains(o.Status));
        var ready = await scoped.CountAsync(o => o.Status == OrderStatus.ReadyForFulfillment, cancellationToken);
        var packing = await scoped.CountAsync(o => o.Status == OrderStatus.Packing, cancellationToken);
        var shipped = await scoped.CountAsync(o => o.Status == OrderStatus.Shipped, cancellationToken);
        var delivered = await scoped.CountAsync(o => o.Status == OrderStatus.Delivered, cancellationToken);
        var recent = await QueryRecentAsync(scoped, cancellationToken);

        return OperationResult<WarehouseDashboardDto>.Ok(
            new WarehouseDashboardDto(ready, packing, shipped, delivered, recent));
    }

    private async Task<IReadOnlyList<OrderListItemDto>> QueryRecentAsync(
        IQueryable<Order> scoped,
        CancellationToken cancellationToken)
    {
        var joined = from o in scoped
                     join d in _db.Dealers.AsNoTracking() on o.DealerId equals d.DealerId
                     select new { o, DealerName = d.Name };

        return await joined
            .OrderByDescending(x => x.o.UpdatedUtc)
            .ThenByDescending(x => x.o.OrderId)
            .Take(5)
            .Select(x => new OrderListItemDto(
                x.o.OrderId,
                x.o.OrderNo,
                x.DealerName,
                x.o.TotalQty,
                x.o.Status,
                x.o.CreatedUtc,
                x.o.UpdatedUtc,
                _db.Shipments
                    .Where(s => s.OrderId == x.o.OrderId)
                    .Select(s => s.TrackingNo)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);
    }
}
