using DealerTrack.Application.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DealerTrack.Web.Security;

public sealed class SessionCookieEvents : CookieAuthenticationEvents
{
    private readonly SessionService _sessions;

    public SessionCookieEvents(SessionService sessions)
    {
        _sessions = sessions;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var userId = principal?.GetUserId();
        var token = principal?.GetSessionToken();
        if (userId is null || token is null)
        {
            await RejectAsync(context);
            return;
        }

        SessionValidationResult? validation;
        try
        {
            validation = await _sessions.ValidateAsync(userId.Value, token, context.HttpContext.RequestAborted);
        }
        catch
        {
            validation = null;
        }

        if (validation is null)
        {
            await RejectAsync(context);
            return;
        }

        context.ReplacePrincipal(SessionPrincipal.Build(
            validation.UserId,
            validation.DisplayName,
            validation.Role,
            validation.DealerId,
            validation.SessionToken));
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.Redirect("/auth/login", permanent: false);
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }

        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        try
        {
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        catch (InvalidOperationException)
        {
            // Response sudah dimulai; cookie akan ditolak pada request berikutnya.
        }
    }
}
