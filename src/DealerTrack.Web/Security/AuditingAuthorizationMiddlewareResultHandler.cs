using DealerTrack.Application.Abstractions;
using DealerTrack.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace DealerTrack.Web.Security;

public sealed class AuditingAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();
    private readonly ILogger<AuditingAuthorizationMiddlewareResultHandler> _logger;

    public AuditingAuthorizationMiddlewareResultHandler(ILogger<AuditingAuthorizationMiddlewareResultHandler> logger)
    {
        _logger = logger;
    }

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden && context.User.Identity?.IsAuthenticated == true)
        {
            try
            {
                var actorId = context.User.GetUserId();
                var db = context.RequestServices.GetRequiredService<IDealerTrackDbContext>();
                var path = context.Request.Path.Value ?? "/";
                if (path.Length > 64)
                {
                    path = path[..64];
                }

                db.AuditEvents.Add(new AuditEvent
                {
                    ActorUserId = actorId,
                    EventCode = "ACCESS_DENIED",
                    ResourceType = "ROUTE",
                    ResourceId = path,
                    Outcome = "DENIED",
                    CorrelationId = context.GetCorrelationId(),
                    CreatedUtc = DateTime.UtcNow,
                    Detail = null
                });
                await db.SaveChangesAsync(context.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Audit ACCESS_DENIED fallback log ({ErrorType}).", ex.GetType().Name);
            }
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }
}

public static class HttpContextExtensions
{
    public static string GetCorrelationId(this HttpContext context)
    {
        return context.Items[CorrelationIdMiddleware.ItemKey] as string ?? context.TraceIdentifier;
    }
}
