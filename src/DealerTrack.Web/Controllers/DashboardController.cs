using DealerTrack.Application.Dashboard;

namespace DealerTrack.Web.Controllers;

public sealed class DashboardController : Controller
{
    private readonly DashboardService _dashboardService;

    public DashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [Authorize]
    [HttpGet("/dashboard")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        if (actor is null)
        {
            return Forbid();
        }

        switch (actor.Role)
        {
            case UserRole.Dealer:
            {
                var result = await _dashboardService.GetDealerAsync(actor, cancellationToken);
                if (!result.Success)
                {
                    return MapFailure(result.ErrorKind);
                }

                return View("Dealer", result.Value!);
            }
            case UserRole.SalesAdmin:
            {
                var result = await _dashboardService.GetSalesAsync(actor, cancellationToken);
                if (!result.Success)
                {
                    return MapFailure(result.ErrorKind);
                }

                return View("Sales", result.Value!);
            }
            case UserRole.Warehouse:
            {
                var result = await _dashboardService.GetWarehouseAsync(actor, cancellationToken);
                if (!result.Success)
                {
                    return MapFailure(result.ErrorKind);
                }

                return View("Warehouse", result.Value!);
            }
            default:
                return Forbid();
        }
    }

    private IActionResult MapFailure(ErrorKind kind) => kind switch
    {
        ErrorKind.Forbidden => Forbid(),
        ErrorKind.Unauthorized => StatusCode(StatusCodes.Status401Unauthorized),
        ErrorKind.Validation => BadRequest(),
        _ => BadRequest()
    };
}
