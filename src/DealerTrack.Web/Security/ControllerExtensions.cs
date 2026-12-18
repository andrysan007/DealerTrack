using Microsoft.AspNetCore.Mvc;

namespace DealerTrack.Web.Security;

public static class ControllerExtensions
{
    public static IActionResult SeeOther(this Controller controller, string location)
    {
        controller.Response.StatusCode = StatusCodes.Status303SeeOther;
        controller.Response.Headers.Location = location;
        return new EmptyResult();
    }
}
