using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DealerTrack.Web.Security;

public sealed record SimulationState(bool Enabled);

public static class DatabaseInitializationPolicy
{
    public const string ConfigKey = "Database:AutoInitialize";

    /// <summary>
    /// Demo-only convenience: allow automatic database creation/schema setup on startup
    /// exclusively in the Development environment. Fail closed everywhere else.
    /// </summary>
    public static bool ValidateStartup(IHostEnvironment environment, IConfiguration configuration)
    {
        var enabled = configuration.GetValue<bool>(ConfigKey);
        if (enabled && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Database:AutoInitialize hanya diizinkan pada environment Development untuk demo lokal. " +
                "Non-Development harus menjalankan script database secara manual sebagai DB owner.");
        }

        return enabled;
    }
}

public static class SimulationRuntimeGuard
{
    public const string SectionName = "Simulation";
    public const string EnabledKey = "Simulation:Enabled";

    public static bool IsEnabled(IConfiguration configuration) =>
        configuration.GetValue<bool>(EnabledKey);

    public static void ValidateStartup(IHostEnvironment environment, IConfiguration configuration)
    {
        if (!IsEnabled(configuration))
        {
            return;
        }

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Simulasi OTP hanya boleh aktif pada environment Development lokal (loopback). Aplikasi menolak boot.");
        }

        ValidateKey(configuration, "Security:OtpHmacKey");
        ValidateKey(configuration, "Security:RateLimitHmacKey");
    }

    public static bool IsAllowedLocalRequest(HttpRequest request)
    {
        if (!request.IsHttps)
        {
            return false;
        }

        if (!IsAllowedHost(request.Host.Host))
        {
            return false;
        }

        var remoteIp = request.HttpContext.Connection.RemoteIpAddress;
        return remoteIp is not null && IPAddress.IsLoopback(remoteIp);
    }

    public static bool IsAllowedHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
               || host == "127.0.0.1"
               || host == "[::1]"
               || host == "::1";
    }

    private static void ValidateKey(IConfiguration configuration, string keyName)
    {
        var raw = configuration[keyName];
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException($"Konfigurasi {keyName} belum diatur.");
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(raw.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"Konfigurasi {keyName} harus berupa Base64 yang valid.");
        }

        if (decoded.Length < 32)
        {
            throw new InvalidOperationException($"Konfigurasi {keyName} minimal 32 byte acak.");
        }
    }
}

public sealed class SimulationGuardMiddleware
{
    private readonly RequestDelegate _next;
    private readonly SimulationState _state;

    public SimulationGuardMiddleware(RequestDelegate next, SimulationState state)
    {
        _next = next;
        _state = state;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!_state.Enabled)
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/auth/login", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments("/auth/otp", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }
        else if (!SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _next(context);
    }
}

public sealed class SecurityHeadersMiddleware
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = Csp;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Frame-Options"] = "DENY";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        headers["Pragma"] = "no-cache";
        headers["Expires"] = "0";
        await _next(context);
    }
}

public sealed class CorrelationIdMiddleware
{
    public const string ItemKey = "DealerTrack.CorrelationId";

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Guid.NewGuid().ToString("N")[..16];
        context.Items[ItemKey] = correlationId;
        context.TraceIdentifier = correlationId;
        context.Response.Headers["X-Correlation-ID"] = correlationId;
        await _next(context);
    }
}
