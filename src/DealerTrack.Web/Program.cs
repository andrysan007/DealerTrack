using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Auth;
using DealerTrack.Infrastructure;
using DealerTrack.Infrastructure.Persistence;
using DealerTrack.Web.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;

var builder = WebApplication.CreateBuilder(args);

DevelopmentKeyStore.EnsureDevelopmentKeys(builder.Configuration, builder.Environment);
SimulationRuntimeGuard.ValidateStartup(builder.Environment, builder.Configuration);
var autoInitializeDatabase = DatabaseInitializationPolicy.ValidateStartup(builder.Environment, builder.Configuration);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 128 * 1024;
});

var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    dataProtectionKeysPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DealerTrack",
        "DataProtection-Keys");
}

dataProtectionKeysPath = Path.GetFullPath(dataProtectionKeysPath);
Directory.CreateDirectory(dataProtectionKeysPath);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new SimulationState(SimulationRuntimeGuard.IsEnabled(builder.Configuration)));
builder.Services.AddDataProtection()
    .SetApplicationName("DealerTrack")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
builder.Services.AddDealerTrackInfrastructure(builder.Configuration);

builder.Services.Configure<FormOptions>(options =>
{
    options.ValueCountLimit = 200;
    options.ValueLengthLimit = 1000;
    options.MultipartBodyLengthLimit = 128 * 1024;
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new AuthorizeFilter());
});

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".DealerTrack.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.HeaderName = "X-CSRF-TOKEN";
});

builder.Services.AddScoped<SessionCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".DealerTrack.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/auth/login";
        options.LogoutPath = "/auth/logout";
        options.AccessDeniedPath = "/error/403";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
        options.EventsType = typeof(SessionCookieEvents);
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AuditingAuthorizationMiddlewareResultHandler>();

var app = builder.Build();

if (autoInitializeDatabase)
{
    using var initializationScope = app.Services.CreateScope();
    var initializer = initializationScope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
    app.Logger.LogInformation("Database demo siap (auto-initialize Development selesai).");
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler("/error/500");
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseMiddleware<SimulationGuardMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program
{
}
