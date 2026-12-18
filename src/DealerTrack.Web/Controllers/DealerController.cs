using DealerTrack.Application.Catalog;
using DealerTrack.Application.Orders;

namespace DealerTrack.Web.Controllers;

[Authorize(Roles = UserRoleCodes.Dealer)]
public sealed class DealerController : Controller
{
    private readonly CatalogService _catalogService;
    private readonly OrderService _orderService;

    public DealerController(CatalogService catalogService, OrderService orderService)
    {
        _catalogService = catalogService;
        _orderService = orderService;
    }

    [HttpGet("/dealer/catalog")]
    public async Task<IActionResult> Catalog(
        [FromQuery] string? q,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var result = await _catalogService.SearchAsync(q, page ?? 1, pageSize ?? 20, cancellationToken);
        if (!result.Success)
        {
            return BadRequest();
        }

        var paged = result.Value!;
        return View(new CatalogViewModel
        {
            Page = paged,
            Q = q,
            Pager = ControllerHelpers.BuildPager(
                "/dealer/catalog",
                paged.Page,
                paged.PageSize,
                paged.TotalPages,
                paged.TotalCount,
                q,
                includeStatus: false)
        });
    }

    [HttpGet("/dealer/orders/new")]
    public async Task<IActionResult> OrderNew([FromQuery] long? productId, CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var formData = await _orderService.GetDealerOrderFormAsync(actor, cancellationToken);
        if (!formData.Success)
        {
            return MapFailure(formData.ErrorKind);
        }

        var data = formData.Value!;
        var rows = new List<OrderItemFormRow> { new(), new() };
        if (productId is not null && data.Products.Any(p => p.ProductId == productId.Value))
        {
            rows[0].ProductId = productId;
            rows[0].Qty = 1;
        }

        return View("OrderNew", new OrderNewViewModel
        {
            ClientRequestId = Guid.NewGuid(),
            ShippingAddress = data.ShippingAddress,
            Products = data.Products,
            Items = rows
        });
    }

    [HttpPost("/dealer/orders")]
    public async Task<IActionResult> CreateOrder([FromForm] CreateOrderFormModel form, CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var items = form.Items
            .Where(row => row.Qty is not null)
            .Select(row => new CreateOrderItemInput(row.ProductId ?? 0, row.Qty ?? 0))
            .ToList();

        var result = await _orderService.CreateAsync(
            actor,
            new CreateOrderCommand(form.ClientRequestId, items),
            HttpContext.GetCorrelationId(),
            cancellationToken);

        if (result.Success)
        {
            return this.SeeOther($"/dealer/orders/{result.Value!.OrderId}");
        }

        if (result.ErrorKind == ErrorKind.Forbidden || result.ErrorKind == ErrorKind.Unauthorized)
        {
            return MapFailure(result.ErrorKind);
        }

        var formData = await _orderService.GetDealerOrderFormAsync(actor, cancellationToken);
        if (!formData.Success)
        {
            return MapFailure(formData.ErrorKind);
        }

        var data = formData.Value!;
        Response.StatusCode = ControllerHelpers.MapFailureStatus(result.ErrorKind);
        return View("OrderNew", new OrderNewViewModel
        {
            ClientRequestId = form.ClientRequestId == Guid.Empty ? Guid.NewGuid() : form.ClientRequestId,
            ShippingAddress = data.ShippingAddress,
            Products = data.Products,
            Items = form.Items.Count > 0 ? form.Items : new List<OrderItemFormRow> { new() },
            ErrorMessage = result.Message,
            FieldErrors = result.FieldErrors
        });
    }

    [HttpGet("/dealer/orders")]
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

        var result = await _orderService.ListForDealerAsync(
            actor,
            new OrderListQuery(q, status, fromDate, toDate, page ?? 1, pageSize ?? 20),
            cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        var paged = result.Value!;
        return View("Orders", new OrderListViewModel
        {
            Page = paged,
            Q = q,
            Status = status,
            From = from,
            To = to,
            Pager = ControllerHelpers.BuildPager(
                "/dealer/orders",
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

    [HttpGet("/dealer/orders/{id:long}")]
    public async Task<IActionResult> OrderDetail(long id, CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        var result = await _orderService.GetForDealerAsync(actor, id, cancellationToken);
        if (!result.Success)
        {
            return MapFailure(result.ErrorKind);
        }

        return View("OrderDetail", new OrderDetailViewModel { Order = result.Value! });
    }

    private IActionResult MapFailure(ErrorKind kind)
    {
        var status = ControllerHelpers.MapFailureStatus(kind);
        return kind switch
        {
            ErrorKind.Forbidden => Forbid(),
            ErrorKind.Unauthorized => StatusCode(StatusCodes.Status401Unauthorized),
            ErrorKind.NotFound => NotFound(),
            _ => StatusCode(status)
        };
    }
}
