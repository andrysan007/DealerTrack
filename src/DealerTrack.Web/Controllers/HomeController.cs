namespace DealerTrack.Web.Controllers;

public sealed class HomeController : Controller
{
    [AllowAnonymous]
    [HttpGet("/")]
    public IActionResult Index()
    {
        return User.Identity?.IsAuthenticated == true
            ? Redirect("/dashboard")
            : Redirect("/auth/login");
    }
}
