using DealerTrack.Application.Orders;

namespace DealerTrack.Web.Controllers;

[Authorize(Roles = UserRoleCodes.SalesAdmin)]
public sealed class SalesController : Controller
{
    private readonly OrderService _orderService;

    public SalesController(OrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet("/sales/inbox")]
    public async Task<IActionResult> Inbox(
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

        var result = await _orderService.ListSalesInboxAsync(actor, q, page ?? 1, pageSize ?? 20, cancellationToken);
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
                "/sales/inbox",
                paged.Page,
                paged.PageSize,
                paged.TotalPages,
                paged.TotalCount,
                q,
                includeStatus: false)
        });
    }

    [HttpGet("/sales/orders")]
    public async Task<IActionResult> Orders(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        if (!ControllerHelpers.TryParseDate(from, out var fromDate) || !ControllerHelpers.TryParseDate(to, out var toDate))
        {
            return BadRequest();
        }

        var result = await _orderService.ListForSalesAsync(
            actor,
            new OrderListQuery(q, status, fromDate, toDate, page ?? 1, pageSize ?? 20),
            cancellationToken);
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
            From = from,
            To = to,
            Pager = ControllerHelpers.BuildPager(
                "/sales/orders",
                paged.Page,
                paged.PageSize,
                paged.TotalPages,
                paged.TotalCount,
                q,
                status,
                from,
                to)
        });
    }

    [HttpGet("/sales/orders/{id:long}")]
    public async Task<IActionResult> OrderDetail(long id, CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await _orderService.GetForSalesAsync(actor, id, cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        return View("OrderDetail", new OrderDetailViewModel { Order = result.Value! });
    }

    [HttpPost("/sales/orders/{id:long}/process")]
    public Task<IActionResult> Process(long id, [FromForm] string? rowVersion, CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.ProcessAsync(actor, id, rowVersion, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken);

    [HttpPost("/sales/orders/{id:long}/handoff")]
    public Task<IActionResult> Handoff(long id, [FromForm] string? rowVersion, CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.HandoffAsync(actor, id, rowVersion, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken);

    [HttpPost("/sales/orders/{id:long}/reject")]
    public Task<IActionResult> Reject(
        long id,
        [FromForm] string? rowVersion,
        [FromForm] string? reason,
        CancellationToken cancellationToken) =>
        RunCommandAsync(
            id,
            actor => _orderService.RejectAsync(actor, id, rowVersion, reason, HttpContext.GetCorrelationId(), cancellationToken),
            cancellationToken,
            reason);

    private async Task<IActionResult> RunCommandAsync(
        long id,
        Func<Actor, Task<OperationResult<long>>> command,
        CancellationToken cancellationToken,
        string? reason = null,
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
            return this.SeeOther($"/sales/orders/{id}");
        }

        if (result.ErrorKind is ErrorKind.NotFound or ErrorKind.Forbidden or ErrorKind.Unauthorized)
        {
            return MapFailure(result.ErrorKind);
        }

        var detail = await _orderService.GetForSalesAsync(actor, id, cancellationToken);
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
            Reason = reason,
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
