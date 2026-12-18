using DealerTrack.Application.Orders;

namespace DealerTrack.Web.Controllers;

[Authorize(Roles = UserRoleCodes.Warehouse)]
public sealed class WarehouseController : Controller
{
    private readonly OrderService _orderService;

    public WarehouseController(OrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet("/warehouse/queue")]
    public async Task<IActionResult> Queue(
        [FromQuery] string? q,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await _orderService.ListWarehouseQueueAsync(actor, q, page ?? 1, pageSize ?? 20, cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        var paged = result.Value!;
        return View(new OrderListViewModel
        {
            Page = paged,
            Q = q,
            Pager = ControllerHelpers.BuildPager(
                "/warehouse/queue",
                paged.Page,
                paged.PageSize,
                paged.TotalPages,
                paged.TotalCount,
                q,
                includeStatus: false)
        });
    }

    [HttpGet("/warehouse/shipments")]
    public async Task<IActionResult> Shipments(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await _orderService.ListWarehouseShipmentsAsync(actor, q, status, page ?? 1, pageSize ?? 20, cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        var paged = result.Value!;
        return View(new OrderListViewModel
        {
            Page = paged,
            Q = q,
            Status = status,
            Pager = ControllerHelpers.BuildPager(
                "/warehouse/shipments",
                paged.Page,
                paged.PageSize,
                paged.TotalPages,
                paged.TotalCount,
                q,
                status)
        });
    }

    [HttpGet("/warehouse/orders/{id:long}")]
    public async Task<IActionResult> OrderDetail(long id, CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await _orderService.GetForWarehouseAsync(actor, id, cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        return View("OrderDetail", new OrderDetailViewModel { Order = result.Value! });
    }

    [HttpPost("/warehouse/orders/{id:long}/pack")]
    public Task<IActionResult> Pack(long id, [FromForm] string? rowVersion, CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.PackAsync(actor, id, rowVersion, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken);

    [HttpPost("/warehouse/orders/{id:long}/ship")]
    public Task<IActionResult> Ship(
        long id,
        [FromForm] string? rowVersion,
        [FromForm] string? trackingNo,
        CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.ShipAsync(actor, id, rowVersion, trackingNo, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken,
            trackingNo: trackingNo);

    [HttpPost("/warehouse/orders/{id:long}/deliver")]
    public Task<IActionResult> Deliver(long id, [FromForm] string? rowVersion, CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.DeliverAsync(actor, id, rowVersion, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken);

    private async Task<IActionResult> RunCommandAsync(
        long id,
        Func<Actor, Task<OperationResult<long>>> command,
        CancellationToken cancellationToken,
        string? trackingNo = null)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await command(actor);
        if (result.Success)
        {
            return this.SeeOther($"/warehouse/orders/{id}");
        }

        if (result.ErrorKind is ErrorKind.NotFound or ErrorKind.Forbidden or ErrorKind.Unauthorized)
        {
            return MapFailure(result.ErrorKind);
        }

        var detail = await _orderService.GetForWarehouseAsync(actor, id, cancellationToken);
        if (!detail.Success)
        {
            return MapFailure(detail.ErrorKind);
        }

        Response.StatusCode = ControllerHelpers.MapFailureStatus(result.ErrorKind);
        return View("OrderDetail", new OrderDetailViewModel
        {
            Order = detail.Value!,
            ErrorMessage = result.Message,
            FieldErrors = result.FieldErrors,
            ErrorKind = result.ErrorKind,
            TrackingNo = trackingNo
        });
    }

    private IActionResult MapFailure(ErrorKind kind) => kind switch
    {
        ErrorKind.Forbidden => Forbid(),
        ErrorKind.Unauthorized => StatusCode(StatusCodes.Status401Unauthorized),
        ErrorKind.NotFound => NotFound(),
        _ => StatusCode(ControllerHelpers.MapFailureStatus(kind))
    };
}
