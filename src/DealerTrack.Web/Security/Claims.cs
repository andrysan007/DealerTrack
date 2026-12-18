using System.Globalization;
using System.Security.Claims;
using DealerTrack.Application.Common;
using DealerTrack.Domain;

namespace DealerTrack.Web.Security;

public static class SessionPrincipal
{
    public const string SessionTokenClaim = "sid";
    public const string DealerIdClaim = "dealer_id";
    public const string ChallengeCookieName = "dt_challenge";

    public static ClaimsPrincipal Build(long userId, string displayName, UserRole role, long? dealerId, string sessionToken)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, displayName),
            new(ClaimTypes.Role, role.ToCode()),
            new(SessionTokenClaim, sessionToken)
        };
        if (dealerId.HasValue)
        {
            claims.Add(new Claim(DealerIdClaim, dealerId.Value.ToString(CultureInfo.InvariantCulture)));
        }

        var identity = new ClaimsIdentity(claims, "DealerTrackCookie");
        return new ClaimsPrincipal(identity);
    }
}

public static class ClaimsPrincipalExtensions
{
    public static long? GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }

    public static string? GetSessionToken(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(SessionPrincipal.SessionTokenClaim);

    public static UserRole? GetRole(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.Role);
        return UserRoleCodes.TryParse(raw, out var role) ? role : null;
    }

    public static long? GetDealerId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(SessionPrincipal.DealerIdClaim);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }

    public static Actor? ToActor(this ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var role = principal.GetRole();
        if (userId is null || role is null)
        {
            return null;
        }

        return new Actor(userId.Value, role.Value, principal.GetDealerId());
    }

    public static string GetDisplayName(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.Name) ?? "Pengguna";

    public static string GetRoleLabel(this ClaimsPrincipal principal)
    {
        var role = principal.GetRole();
        return role?.ToLabel() ?? "Pengguna";
    }
}
