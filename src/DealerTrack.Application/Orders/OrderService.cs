using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.Application.Orders;

public sealed record CreateOrderItemInput(long ProductId, int Qty);

public sealed record CreateOrderCommand(Guid ClientRequestId, IReadOnlyList<CreateOrderItemInput> Items);

public sealed record OrderCreatedResult(long OrderId, string OrderNo, bool AlreadyExists);

public sealed record OrderListQuery(string? Q, string? Status, DateOnly? From, DateOnly? To, int Page, int PageSize);

public sealed record OrderListItemDto(
    long OrderId,
    string OrderNo,
    string DealerName,
    int TotalQty,
    OrderStatus Status,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string? TrackingNo);

public sealed record ProductOptionDto(long ProductId, string ProductCode, string ProductName, string Unit);

public sealed record DealerOrderFormDto(string ShippingAddress, IReadOnlyList<ProductOptionDto> Products);

public sealed record OrderItemDto(long ProductId, string ProductCode, string ProductName, string Unit, int Qty);

public sealed record TimelineEntryDto(
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    DateTime ChangedUtc,
    string ActorRole,
    string? Note);

public sealed record ShipmentDto(string TrackingNo, DateTime ShippedUtc, DateTime? DeliveredUtc);

public sealed record OrderDetailDto(
    long OrderId,
    string OrderNo,
    string DealerName,
    string DealerCode,
    string ShippingAddress,
    int TotalQty,
    OrderStatus Status,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string RowVersion,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<TimelineEntryDto> Timeline,
    ShipmentDto? Shipment);

public sealed class OrderService
{
    private static readonly OrderStatus[] WarehouseStatuses =
    {
        OrderStatus.ReadyForFulfillment,
        OrderStatus.Packing,
        OrderStatus.Shipped,
        OrderStatus.Delivered
    };

    private readonly IDealerTrackDbContext _db;
    private readonly TimeProvider _timeProvider;

    public OrderService(IDealerTrackDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<OperationResult<DealerOrderFormDto>> GetDealerOrderFormAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Dealer || actor.DealerId is null)
        {
            return OperationResult<DealerOrderFormDto>.Fail(ErrorKind.Forbidden, "Hanya dealer yang dapat membuat pesanan.");
        }

        var dealer = await _db.Dealers
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DealerId == actor.DealerId.Value && d.IsActive, cancellationToken);
        if (dealer is null)
        {
            return OperationResult<DealerOrderFormDto>.Fail(ErrorKind.Forbidden, "Akun dealer tidak aktif.");
        }

        var products = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.ProductName)
            .ThenBy(p => p.ProductId)
            .Take(BusinessLimits.MaxPageSize)
            .Select(p => new ProductOptionDto(p.ProductId, p.ProductCode, p.ProductName, p.Unit))
            .ToListAsync(cancellationToken);

        return OperationResult<DealerOrderFormDto>.Ok(new DealerOrderFormDto(dealer.Address, products));
    }

    public async Task<OperationResult<OrderCreatedResult>> CreateAsync(
        Actor actor,
        CreateOrderCommand command,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Dealer || actor.DealerId is null)
        {
            return OperationResult<OrderCreatedResult>.Fail(ErrorKind.Forbidden, "Hanya dealer yang dapat membuat pesanan.");
        }

        var dealer = await _db.Dealers
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DealerId == actor.DealerId.Value && d.IsActive, cancellationToken);
        if (dealer is null)
        {
            return OperationResult<OrderCreatedResult>.Fail(ErrorKind.Forbidden, "Akun dealer tidak aktif.");
        }

        var items = command.Items ?? Array.Empty<CreateOrderItemInput>();
        var fieldErrors = new Dictionary<string, string>();
        if (command.ClientRequestId == Guid.Empty)
        {
            fieldErrors["ClientRequestId"] = "ID permintaan tidak valid. Muat ulang halaman.";
        }

        if (items.Count is < BusinessLimits.MinOrderItems or > BusinessLimits.MaxOrderItems)
        {
            fieldErrors["Items"] = $"Pesanan harus berisi {BusinessLimits.MinOrderItems}-{BusinessLimits.MaxOrderItems} produk.";
        }

        var seenProducts = new HashSet<long>();
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item.ProductId <= 0)
            {
                fieldErrors[$"Items[{index}].ProductId"] = "Produk tidak valid.";
            }
            else if (!seenProducts.Add(item.ProductId))
            {
                fieldErrors["Items"] = "Produk yang sama tidak boleh dipilih lebih dari sekali.";
            }

            if (item.Qty is < BusinessLimits.MinQty or > BusinessLimits.MaxQty)
            {
                fieldErrors[$"Items[{index}].Qty"] = $"Jumlah harus bilangan bulat {BusinessLimits.MinQty}-{BusinessLimits.MaxQty}.";
            }
        }

        if (fieldErrors.Count > 0)
        {
            return OperationResult<OrderCreatedResult>.Fail(ErrorKind.Validation, "Periksa kembali data pesanan.", fieldErrors);
        }

        var existing = await FindExistingOrderAsync(actor.DealerId.Value, command.ClientRequestId, cancellationToken);
        if (existing is not null)
        {
            return ItemsMatch(existing, items)
                ? OperationResult<OrderCreatedResult>.Ok(new OrderCreatedResult(existing.OrderId, existing.OrderNo, true))
                : OperationResult<OrderCreatedResult>.Fail(
                    ErrorKind.Conflict,
                    "Permintaan dengan ID yang sama sudah pernah diproses dengan isi berbeda.");
        }

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.ProductId))
            .ToListAsync(cancellationToken);

        if (products.Count != productIds.Count || products.Any(p => !p.IsActive))
        {
            return OperationResult<OrderCreatedResult>.Fail(
                ErrorKind.Validation,
                "Salah satu produk tidak tersedia atau sudah nonaktif.",
                new Dictionary<string, string> { ["Items"] = "Produk tidak tersedia atau sudah nonaktif." });
        }

        var productsById = products.ToDictionary(p => p.ProductId);
        var now = UtcNow();
        var orderNo = OrderNumberGenerator.NewOrderNumber();
        var totalQty = items.Sum(i => i.Qty);

        var order = new Order
        {
            OrderNo = orderNo,
            DealerId = dealer.DealerId,
            CreatedByUserId = actor.UserId,
            ClientRequestId = command.ClientRequestId,
            Status = OrderStatus.Submitted,
            ShippingAddress = dealer.Address,
            TotalQty = totalQty,
            CreatedUtc = now,
            UpdatedUtc = now
        };

        foreach (var item in items)
        {
            var product = productsById[item.ProductId];
            order.Items.Add(new OrderItem
            {
                ProductId = product.ProductId,
                ProductCodeSnapshot = product.ProductCode,
                ProductNameSnapshot = product.ProductName,
                UnitSnapshot = product.Unit,
                Qty = item.Qty
            });
        }

        order.History.Add(new OrderHistory
        {
            FromStatus = null,
            ToStatus = OrderStatus.Submitted,
            ChangedByUserId = actor.UserId,
            Note = "Pesanan dibuat",
            ChangedUtc = now
        });

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);
        _db.Orders.Add(order);
        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = actor.UserId,
            EventCode = "ORDER_CREATED",
            ResourceType = "ORDER",
            ResourceId = orderNo,
            Outcome = "SUCCESS",
            CorrelationId = correlationId,
            CreatedUtc = now,
            Detail = null
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            var raced = await FindExistingOrderAsync(actor.DealerId.Value, command.ClientRequestId, cancellationToken);
            if (raced is not null)
            {
                return ItemsMatch(raced, items)
                    ? OperationResult<OrderCreatedResult>.Ok(new OrderCreatedResult(raced.OrderId, raced.OrderNo, true))
                    : OperationResult<OrderCreatedResult>.Fail(
                        ErrorKind.Conflict,
                        "Permintaan dengan ID yang sama sudah pernah diproses dengan isi berbeda.");
            }

            return OperationResult<OrderCreatedResult>.Fail(
                ErrorKind.Conflict,
                "Pesanan tidak dapat disimpan saat ini. Muat ulang halaman lalu coba lagi.");
        }

        return OperationResult<OrderCreatedResult>.Ok(new OrderCreatedResult(order.OrderId, order.OrderNo, false));
    }

    public async Task<OperationResult<PagedResult<OrderListItemDto>>> ListForDealerAsync(
        Actor actor,
        OrderListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Dealer || actor.DealerId is null)
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Forbidden, "Hanya dealer yang dapat melihat pesanan ini.");
        }

        if (!TryNormalizeListQuery(query, out var normalized, out var errorKind, out var errorMessage))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(errorKind, errorMessage!);
        }

        var orders = _db.Orders.AsNoTracking().Where(o => o.DealerId == actor.DealerId.Value);
        orders = ApplyCommonFilters(orders, normalized);
        var page = await QueryListAsync(orders, normalized.Search, normalized.Page, normalized.PageSize, false, false, cancellationToken);
        return OperationResult<PagedResult<OrderListItemDto>>.Ok(page);
    }

    public async Task<OperationResult<OrderDetailDto>> GetForDealerAsync(
        Actor actor,
        long orderId,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Dealer || actor.DealerId is null)
        {
            return OperationResult<OrderDetailDto>.Fail(ErrorKind.Forbidden, "Hanya dealer yang dapat melihat pesanan ini.");
        }

        var scoped = _db.Orders.AsNoTracking().Where(o => o.DealerId == actor.DealerId.Value);
        var detail = await LoadDetailAsync(scoped, orderId, cancellationToken);
        return detail is null
            ? OperationResult<OrderDetailDto>.Fail(ErrorKind.NotFound, "Pesanan tidak ditemukan.")
            : OperationResult<OrderDetailDto>.Ok(detail);
    }

    public async Task<OperationResult<PagedResult<OrderListItemDto>>> ListSalesInboxAsync(
        Actor actor,
        string? rawQuery,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.SalesAdmin)
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Forbidden, "Hanya admin penjualan yang dapat melihat antrean ini.");
        }

        if (!InputValidation.TryNormalizeSearch(rawQuery, out var search, out var error))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Validation, error!);
        }

        var (normalizedPage, normalizedSize) = Paging.Normalize(page, pageSize);
        var orders = _db.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.Submitted);
        var result = await QueryListAsync(orders, search, normalizedPage, normalizedSize, false, false, cancellationToken);
        return OperationResult<PagedResult<OrderListItemDto>>.Ok(result);
    }

    public async Task<OperationResult<PagedResult<OrderListItemDto>>> ListForSalesAsync(
        Actor actor,
        OrderListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.SalesAdmin)
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Forbidden, "Hanya admin penjualan yang dapat melihat semua pesanan.");
        }

        if (!TryNormalizeListQuery(query, out var normalized, out var errorKind, out var errorMessage))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(errorKind, errorMessage!);
        }

        IQueryable<Order> orders = _db.Orders.AsNoTracking();
        orders = ApplyCommonFilters(orders, normalized);
        var page = await QueryListAsync(orders, normalized.Search, normalized.Page, normalized.PageSize, false, false, cancellationToken);
        return OperationResult<PagedResult<OrderListItemDto>>.Ok(page);
    }

    public async Task<OperationResult<OrderDetailDto>> GetForSalesAsync(
        Actor actor,
        long orderId,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.SalesAdmin)
        {
            return OperationResult<OrderDetailDto>.Fail(ErrorKind.Forbidden, "Hanya admin penjualan yang dapat melihat pesanan ini.");
        }

        var detail = await LoadDetailAsync(_db.Orders.AsNoTracking(), orderId, cancellationToken);
        return detail is null
            ? OperationResult<OrderDetailDto>.Fail(ErrorKind.NotFound, "Pesanan tidak ditemukan.")
            : OperationResult<OrderDetailDto>.Ok(detail);
    }

    public async Task<OperationResult<PagedResult<OrderListItemDto>>> ListWarehouseQueueAsync(
        Actor actor,
        string? rawQuery,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Warehouse)
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Forbidden, "Hanya petugas gudang yang dapat melihat antrean ini.");
        }

        if (!InputValidation.TryNormalizeSearch(rawQuery, out var search, out var error))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Validation, error!);
        }

        var (normalizedPage, normalizedSize) = Paging.Normalize(page, pageSize);
        var statuses = new[] { OrderStatus.ReadyForFulfillment, OrderStatus.Packing };
        var orders = _db.Orders.AsNoTracking().Where(o => statuses.Contains(o.Status));
        var result = await QueryListAsync(orders, search, normalizedPage, normalizedSize, false, true, cancellationToken);
        return OperationResult<PagedResult<OrderListItemDto>>.Ok(result);
    }

    public async Task<OperationResult<PagedResult<OrderListItemDto>>> ListWarehouseShipmentsAsync(
        Actor actor,
        string? rawQuery,
        string? rawStatus,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Warehouse)
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Forbidden, "Hanya petugas gudang yang dapat melihat pengiriman.");
        }

        if (!InputValidation.TryNormalizeSearch(rawQuery, out var search, out var error))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Validation, error!);
        }

        if (!InputValidation.TryParseStatusFilter(rawStatus, out var status, out var statusError))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(ErrorKind.Validation, statusError!);
        }

        if (status is not null && status is not (OrderStatus.Shipped or OrderStatus.Delivered))
        {
            return OperationResult<PagedResult<OrderListItemDto>>.Fail(
                ErrorKind.Validation,
                "Filter status pengiriman tidak valid.");
        }

        var (normalizedPage, normalizedSize) = Paging.Normalize(page, pageSize);
        var statuses = new[] { OrderStatus.Shipped, OrderStatus.Delivered };
        var orders = _db.Orders.AsNoTracking().Where(o => statuses.Contains(o.Status));
        if (status is not null)
        {
            var selected = status.Value;
            orders = orders.Where(o => o.Status == selected);
        }

        var result = await QueryListAsync(orders, search, normalizedPage, normalizedSize, true, false, cancellationToken);
        return OperationResult<PagedResult<OrderListItemDto>>.Ok(result);
    }

    public async Task<OperationResult<OrderDetailDto>> GetForWarehouseAsync(
        Actor actor,
        long orderId,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != UserRole.Warehouse)
        {
            return OperationResult<OrderDetailDto>.Fail(ErrorKind.Forbidden, "Hanya petugas gudang yang dapat melihat pesanan ini.");
        }

        var scoped = _db.Orders.AsNoTracking().Where(o => WarehouseStatuses.Contains(o.Status));
        var detail = await LoadDetailAsync(scoped, orderId, cancellationToken);
        return detail is null
            ? OperationResult<OrderDetailDto>.Fail(ErrorKind.NotFound, "Pesanan tidak ditemukan.")
            : OperationResult<OrderDetailDto>.Ok(detail);
    }

    public Task<OperationResult<long>> ProcessAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.StartProcessing, null, null, correlationId, cancellationToken);

    public Task<OperationResult<long>> HandoffAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.Handoff, null, null, correlationId, cancellationToken);

    public Task<OperationResult<long>> RejectAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string? reason,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.Reject, reason, null, correlationId, cancellationToken);

    public Task<OperationResult<long>> PackAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.Pack, null, null, correlationId, cancellationToken);

    public Task<OperationResult<long>> ShipAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string? trackingNo,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.Ship, null, trackingNo, correlationId, cancellationToken);

    public Task<OperationResult<long>> DeliverAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(actor, orderId, rowVersionBase64, OrderCommand.Deliver, null, null, correlationId, cancellationToken);

    private async Task<OperationResult<long>> ExecuteCommandAsync(
        Actor actor,
        long orderId,
        string? rowVersionBase64,
        OrderCommand command,
        string? reasonInput,
        string? trackingInput,
        string correlationId,
        CancellationToken cancellationToken)
    {
        if (!OrderWorkflow.CanExecute(actor.Role, command))
        {
            return OperationResult<long>.Fail(ErrorKind.Forbidden, "Anda tidak memiliki akses untuk aksi ini.");
        }

        if (!TryParseRowVersion(rowVersionBase64, out var suppliedVersion))
        {
            return OperationResult<long>.Fail(
                ErrorKind.Validation,
                "Token versi data tidak valid. Muat ulang halaman.",
                new Dictionary<string, string> { ["RowVersion"] = "Token versi data tidak valid." });
        }

        string? rejectReason = null;
        if (command == OrderCommand.Reject)
        {
            rejectReason = reasonInput?.Trim();
            if (string.IsNullOrEmpty(rejectReason)
                || rejectReason.Length < BusinessLimits.RejectReasonMinLength
                || rejectReason.Length > BusinessLimits.RejectReasonMaxLength)
            {
                var message = $"Alasan penolakan harus {BusinessLimits.RejectReasonMinLength}-{BusinessLimits.RejectReasonMaxLength} karakter.";
                return OperationResult<long>.Fail(
                    ErrorKind.Validation,
                    message,
                    new Dictionary<string, string> { ["Reason"] = message });
            }
        }

        string? trackingNo = null;
        if (command == OrderCommand.Ship)
        {
            if (!InputValidation.TryNormalizeTracking(trackingInput, out trackingNo, out var trackingError))
            {
                return OperationResult<long>.Fail(
                    ErrorKind.Validation,
                    trackingError!,
                    new Dictionary<string, string> { ["TrackingNo"] = trackingError! });
            }
        }

        var now = UtcNow();
        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);
        try
        {
            Order? order;
            if (command is OrderCommand.Pack or OrderCommand.Ship or OrderCommand.Deliver)
            {
                order = await _db.Orders
                    .Include(o => o.Shipment)
                    .FirstOrDefaultAsync(o => o.OrderId == orderId && WarehouseStatuses.Contains(o.Status), cancellationToken);
            }
            else
            {
                order = await _db.Orders
                    .Include(o => o.Shipment)
                    .FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);
            }

            if (order is null)
            {
                return OperationResult<long>.Fail(ErrorKind.NotFound, "Pesanan tidak ditemukan.");
            }

            if (!order.RowVersion.AsSpan().SequenceEqual(suppliedVersion))
            {
                _db.ChangeTracker.Clear();
                return OperationResult<long>.Fail(
                    ErrorKind.Conflict,
                    "Pesanan telah diperbarui oleh pengguna lain. Muat ulang halaman sebelum melanjutkan.");
            }

            var nextStatus = OrderWorkflow.GetNextStatus(order.Status, command);
            if (nextStatus is null)
            {
                _db.ChangeTracker.Clear();
                return OperationResult<long>.Fail(
                    ErrorKind.Conflict,
                    "Perubahan status tidak diizinkan dari status pesanan saat ini.");
            }

            if (command == OrderCommand.Ship)
            {
                if (order.Shipment is not null)
                {
                    _db.ChangeTracker.Clear();
                    return OperationResult<long>.Fail(ErrorKind.Conflict, "Data pengiriman untuk pesanan ini sudah ada.");
                }

                var duplicateTracking = await _db.Shipments
                    .AsNoTracking()
                    .AnyAsync(s => s.TrackingNo == trackingNo, cancellationToken);
                if (duplicateTracking)
                {
                    _db.ChangeTracker.Clear();
                    return OperationResult<long>.Fail(
                        ErrorKind.Conflict,
                        "Nomor resi sudah digunakan.",
                        new Dictionary<string, string> { ["TrackingNo"] = "Nomor resi sudah digunakan." });
                }

                var shipment = new Shipment
                {
                    OrderId = order.OrderId,
                    TrackingNo = trackingNo!,
                    ShippedByUserId = actor.UserId,
                    ShippedUtc = now
                };
                order.Shipment = shipment;
                _db.Shipments.Add(shipment);
            }
            else if (command == OrderCommand.Deliver)
            {
                if (order.Shipment is null)
                {
                    _db.ChangeTracker.Clear();
                    return OperationResult<long>.Fail(ErrorKind.Conflict, "Data pengiriman tidak ditemukan untuk pesanan ini.");
                }

                order.Shipment.DeliveredByUserId = actor.UserId;
                order.Shipment.DeliveredUtc = now;
            }

            var previousStatus = order.Status;
            order.Status = nextStatus.Value;
            order.UpdatedUtc = now;

            _db.OrderHistory.Add(new OrderHistory
            {
                OrderId = order.OrderId,
                FromStatus = previousStatus,
                ToStatus = nextStatus.Value,
                ChangedByUserId = actor.UserId,
                Note = command == OrderCommand.Reject ? rejectReason : null,
                ChangedUtc = now
            });

            _db.AuditEvents.Add(new AuditEvent
            {
                ActorUserId = actor.UserId,
                EventCode = OrderWorkflow.ToAuditEventCode(command),
                ResourceType = "ORDER",
                ResourceId = order.OrderNo,
                Outcome = "SUCCESS",
                CorrelationId = correlationId,
                CreatedUtc = now,
                Detail = null
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return OperationResult<long>.Ok(order.OrderId);
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();
            return OperationResult<long>.Fail(
                ErrorKind.Conflict,
                "Pesanan telah diperbarui oleh pengguna lain. Muat ulang halaman sebelum melanjutkan.");
        }
        catch (DbUpdateException) when (command == OrderCommand.Ship)
        {
            _db.ChangeTracker.Clear();
            return OperationResult<long>.Fail(
                ErrorKind.Conflict,
                "Nomor resi sudah digunakan atau pesanan berubah. Muat ulang halaman.",
                new Dictionary<string, string> { ["TrackingNo"] = "Nomor resi sudah digunakan." });
        }
    }

    private async Task<Order?> FindExistingOrderAsync(long dealerId, Guid clientRequestId, CancellationToken cancellationToken)
    {
        return await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.DealerId == dealerId && o.ClientRequestId == clientRequestId, cancellationToken);
    }

    private static bool ItemsMatch(Order existing, IReadOnlyList<CreateOrderItemInput> requested)
    {
        var existingItems = existing.Items.OrderBy(i => i.ProductId).ThenBy(i => i.Qty).ToList();
        var requestedItems = requested.OrderBy(i => i.ProductId).ThenBy(i => i.Qty).ToList();
        if (existingItems.Count != requestedItems.Count)
        {
            return false;
        }

        for (var index = 0; index < existingItems.Count; index++)
        {
            if (existingItems[index].ProductId != requestedItems[index].ProductId
                || existingItems[index].Qty != requestedItems[index].Qty)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryNormalizeListQuery(
        OrderListQuery query,
        out NormalizedListQuery normalized,
        out ErrorKind errorKind,
        out string? errorMessage)
    {
        normalized = default!;
        errorKind = ErrorKind.None;
        errorMessage = null;

        if (!InputValidation.TryNormalizeSearch(query.Q, out var search, out var searchError))
        {
            errorKind = ErrorKind.Validation;
            errorMessage = searchError;
            return false;
        }

        if (!InputValidation.TryParseStatusFilter(query.Status, out var status, out var statusError))
        {
            errorKind = ErrorKind.Validation;
            errorMessage = statusError;
            return false;
        }

        if (query.From is not null && query.To is not null && query.From > query.To)
        {
            errorKind = ErrorKind.Validation;
            errorMessage = "Rentang tanggal tidak valid: tanggal awal melebihi tanggal akhir.";
            return false;
        }

        var (page, pageSize) = Paging.Normalize(query.Page, query.PageSize);
        normalized = new NormalizedListQuery(
            search,
            status,
            query.From is not null ? WibTime.StartOfDayUtc(query.From.Value) : null,
            query.To is not null ? WibTime.EndOfDayExclusiveUtc(query.To.Value) : null,
            page,
            pageSize);
        return true;
    }

    private static IQueryable<Order> ApplyCommonFilters(IQueryable<Order> orders, NormalizedListQuery normalized)
    {
        if (normalized.Status is not null)
        {
            var status = normalized.Status.Value;
            orders = orders.Where(o => o.Status == status);
        }

        if (normalized.FromUtc is not null)
        {
            var from = normalized.FromUtc.Value;
            orders = orders.Where(o => o.CreatedUtc >= from);
        }

        if (normalized.ToUtcExclusive is not null)
        {
            var to = normalized.ToUtcExclusive.Value;
            orders = orders.Where(o => o.CreatedUtc < to);
        }

        return orders;
    }

    private async Task<PagedResult<OrderListItemDto>> QueryListAsync(
        IQueryable<Order> orders,
        string? search,
        int page,
        int pageSize,
        bool searchTracking,
        bool oldestFirst,
        CancellationToken cancellationToken)
    {
        var joined = from o in orders
                     join d in _db.Dealers.AsNoTracking() on o.DealerId equals d.DealerId
                     select new { Order = o, DealerName = d.Name };

        if (search is not null)
        {
            var term = search.ToLowerInvariant();
            if (searchTracking)
            {
                joined = joined.Where(x =>
                    x.Order.OrderNo.ToLower().Contains(term)
                    || x.DealerName.ToLower().Contains(term)
                    || _db.Shipments.Any(s => s.OrderId == x.Order.OrderId && s.TrackingNo.ToLower().Contains(term)));
            }
            else
            {
                joined = joined.Where(x =>
                    x.Order.OrderNo.ToLower().Contains(term) || x.DealerName.ToLower().Contains(term));
            }
        }

        var total = await joined.CountAsync(cancellationToken);
        var ordered = oldestFirst
            ? joined.OrderBy(x => x.Order.UpdatedUtc).ThenBy(x => x.Order.OrderId)
            : joined.OrderByDescending(x => x.Order.CreatedUtc).ThenByDescending(x => x.Order.OrderId);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new OrderListItemDto(
                x.Order.OrderId,
                x.Order.OrderNo,
                x.DealerName,
                x.Order.TotalQty,
                x.Order.Status,
                x.Order.CreatedUtc,
                x.Order.UpdatedUtc,
                _db.Shipments
                    .Where(s => s.OrderId == x.Order.OrderId)
                    .Select(s => s.TrackingNo)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderListItemDto>(items, page, pageSize, total);
    }

    private async Task<OrderDetailDto?> LoadDetailAsync(IQueryable<Order> scoped, long orderId, CancellationToken cancellationToken)
    {
        var order = await scoped
            .Include(o => o.Dealer)
            .Include(o => o.Items)
            .Include(o => o.Shipment)
            .Include(o => o.History)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);
        if (order is null)
        {
            return null;
        }

        var actorIds = order.History.Select(h => h.ChangedByUserId).Distinct().ToList();
        var roles = await _db.Users
            .AsNoTracking()
            .Where(u => actorIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.Role, cancellationToken);

        var items = order.Items
            .OrderBy(i => i.OrderItemId)
            .Select(i => new OrderItemDto(
                i.ProductId,
                i.ProductCodeSnapshot,
                i.ProductNameSnapshot,
                i.UnitSnapshot,
                i.Qty))
            .ToList();

        var timeline = order.History
            .OrderBy(h => h.HistoryId)
            .Select(h => new TimelineEntryDto(
                h.FromStatus,
                h.ToStatus,
                h.ChangedUtc,
                roles.TryGetValue(h.ChangedByUserId, out var role) ? role.ToLabel() : "Sistem",
                h.Note))
            .ToList();

        var shipment = order.Shipment is null
            ? null
            : new ShipmentDto(order.Shipment.TrackingNo, order.Shipment.ShippedUtc, order.Shipment.DeliveredUtc);

        return new OrderDetailDto(
            order.OrderId,
            order.OrderNo,
            order.Dealer?.Name ?? string.Empty,
            order.Dealer?.Code ?? string.Empty,
            order.ShippingAddress,
            order.TotalQty,
            order.Status,
            order.CreatedUtc,
            order.UpdatedUtc,
            Convert.ToBase64String(order.RowVersion ?? Array.Empty<byte>()),
            items,
            timeline,
            shipment);
    }

    private static bool TryParseRowVersion(string? base64, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (string.IsNullOrWhiteSpace(base64) || base64.Length > 64)
        {
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(base64.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        return bytes.Length == 8;
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;

    private sealed record NormalizedListQuery(
        string? Search,
        OrderStatus? Status,
        DateTime? FromUtc,
        DateTime? ToUtcExclusive,
        int Page,
        int PageSize);
}
