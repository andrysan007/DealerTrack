using System.Globalization;
using DealerTrack.Application.Auth;
using DealerTrack.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DealerTrack.Web.Controllers;

public sealed class AuthController : Controller
{
    private readonly AuthService _authService;
    private readonly SessionService _sessionService;
    private readonly SimulationState _simulation;

    public AuthController(AuthService authService, SessionService sessionService, SimulationState simulation)
    {
        _authService = authService;
        _sessionService = sessionService;
        _simulation = simulation;
    }

    [AllowAnonymous]
    [HttpGet("/auth/login")]
    public IActionResult Login()
    {
        if (!_simulation.Enabled)
        {
            return NotFound();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/dashboard");
        }

        return View("Login", new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost("/auth/otp/request")]
    public async Task<IActionResult> RequestOtp([FromForm] LoginViewModel form, CancellationToken cancellationToken)
    {
        if (!_simulation.Enabled)
        {
            return NotFound();
        }

        var bindingToken = EnsureChallengeBinding();
        var result = await _authService.RequestOtpAsync(
            form.Phone,
            RemoteIp(),
            bindingToken,
            HttpContext.GetCorrelationId(),
            cancellationToken);

        if (!result.Success)
        {
            if (result.ErrorKind == ErrorKind.TooManyRequests)
            {
                SetRetryAfter(result.RetryAfterSeconds);
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
            }
            else if (result.ErrorKind == ErrorKind.Unavailable)
            {
                SetRetryAfter(30);
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            }
            else
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
            }

            return View("Login", new LoginViewModel
            {
                Phone = form.Phone,
                ErrorMessage = result.Message,
                FieldErrors = result.FieldErrors
            });
        }

        var payload = result.Value!;
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        return View("OtpChallenge", new OtpChallengeViewModel
        {
            ChallengeId = payload.ChallengeId,
            PhoneMasked = payload.PhoneMasked,
            Code = payload.Code,
            ExpiresUtc = payload.ExpiresUtc
        });
    }

    [AllowAnonymous]
    [HttpPost("/auth/otp/resend")]
    public async Task<IActionResult> ResendOtp([FromForm] OtpResendFormModel form, CancellationToken cancellationToken)
    {
        if (!_simulation.Enabled)
        {
            return NotFound();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return this.SeeOther("/dashboard");
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        var bindingToken = Request.Cookies[SessionPrincipal.ChallengeCookieName];
        var result = await _authService.ResendOtpAsync(
            form.ChallengeId,
            bindingToken,
            RemoteIp(),
            HttpContext.GetCorrelationId(),
            cancellationToken);

        if (!result.Success)
        {
            if (result.ErrorKind == ErrorKind.TooManyRequests)
            {
                SetRetryAfter(result.RetryAfterSeconds);
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
            }
            else if (result.ErrorKind == ErrorKind.Unavailable)
            {
                SetRetryAfter(30);
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            }
            else
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
            }

            return View("OtpChallenge", new OtpChallengeViewModel
            {
                ChallengeId = form.ChallengeId,
                ErrorMessage = result.Message
            });
        }

        var payload = result.Value!;
        return View("OtpChallenge", new OtpChallengeViewModel
        {
            ChallengeId = payload.ChallengeId,
            PhoneMasked = payload.PhoneMasked,
            Code = payload.Code,
            ExpiresUtc = payload.ExpiresUtc
        });
    }

    [AllowAnonymous]
    [HttpPost("/auth/otp/verify")]
    public async Task<IActionResult> VerifyOtp([FromForm] OtpVerifyFormModel form, CancellationToken cancellationToken)
    {
        if (!_simulation.Enabled)
        {
            return NotFound();
        }

        var bindingToken = Request.Cookies[SessionPrincipal.ChallengeCookieName];
        var result = await _authService.VerifyOtpAsync(
            form.ChallengeId,
            form.Code,
            bindingToken,
            RemoteIp(),
            HttpContext.GetCorrelationId(),
            cancellationToken);

        if (!result.Success)
        {
            if (result.ErrorKind == ErrorKind.TooManyRequests)
            {
                SetRetryAfter(result.RetryAfterSeconds);
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
            }
            else if (result.ErrorKind == ErrorKind.Unavailable)
            {
                SetRetryAfter(30);
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            }
            else
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
            }

            return View("OtpChallenge", new OtpChallengeViewModel
            {
                ChallengeId = form.ChallengeId,
                Code = null,
                ErrorMessage = result.Message
            });
        }

        var verified = result.Value!;
        var principal = SessionPrincipal.Build(
            verified.UserId,
            verified.DisplayName,
            verified.Role,
            verified.DealerId,
            verified.SessionToken);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = false,
                ExpiresUtc = verified.AbsoluteExpiresUtc
            });

        DeleteChallengeCookie();
        Response.Headers.CacheControl = "no-store";
        return this.SeeOther("/dashboard");
    }

    [HttpPost("/auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var actor = User.ToActor();
        var sessionToken = User.GetSessionToken();
        if (actor is null || string.IsNullOrEmpty(sessionToken))
        {
            return StatusCode(StatusCodes.Status401Unauthorized);
        }

        var result = await _sessionService.RevokeAsync(
            actor.UserId,
            sessionToken,
            HttpContext.GetCorrelationId(),
            cancellationToken);
        if (!result.Success)
        {
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        DeleteChallengeCookie();
        return this.SeeOther("/auth/login");
    }

    private string EnsureChallengeBinding()
    {
        var existing = Request.Cookies[SessionPrincipal.ChallengeCookieName];
        if (!string.IsNullOrWhiteSpace(existing) && existing.Length is >= 20 and <= 200)
        {
            return existing;
        }

        var token = SecureTokens.NewToken(32);
        Response.Cookies.Append(SessionPrincipal.ChallengeCookieName, token, ChallengeCookieOptions());
        return token;
    }

    private void DeleteChallengeCookie()
    {
        Response.Cookies.Delete(SessionPrincipal.ChallengeCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/auth",
            IsEssential = true
        });
    }

    private static CookieOptions ChallengeCookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/auth",
        IsEssential = true,
        MaxAge = TimeSpan.FromMinutes(10)
    };

    private string? RemoteIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private void SetRetryAfter(int? seconds)
    {
        Response.Headers.RetryAfter = (seconds ?? 60).ToString(CultureInfo.InvariantCulture);
    }
}
