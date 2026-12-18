using System.Net;
using System.Net.Http.Headers;
using DealerTrack.Application.Abstractions;
using DealerTrack.Domain;
using DealerTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DealerTrack.IntegrationTests;

public sealed class FakeRateLimiter : IRateLimiter
{
    public Task<RateLimitDecision> TryConsumeAsync(RateLimitKind kind, string? phone, string? ipAddress, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(new RateLimitDecision(true, 0, null));
}

public sealed class LoopbackStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
            await nextMiddleware();
        });
        next(app);
    };
}

public sealed class DealerTrackTestFactory : WebApplicationFactory<Program>
{
    private readonly bool _simulationEnabled;
    private readonly string _dbName = "dt-test-" + Guid.NewGuid().ToString("N");
    private bool _seeded;

    public DealerTrackTestFactory(bool simulationEnabled = true)
    {
        _simulationEnabled = simulationEnabled;
        DataProtectionKeysPath = Path.Combine(Path.GetTempPath(), "DealerTrackTests", "DPKeys-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", Environments.Development);
        Environment.SetEnvironmentVariable("ConnectionStrings__DealerTrack", "Server=unused;Database=DealerTrack_Test;Trusted_Connection=True;TrustServerCertificate=True");
        Environment.SetEnvironmentVariable("Security__OtpHmacKey", TestOtpKey);
        Environment.SetEnvironmentVariable("Security__RateLimitHmacKey", TestRateKey);
        Environment.SetEnvironmentVariable("Simulation__Enabled", simulationEnabled ? "true" : "false");
        Environment.SetEnvironmentVariable("Database__AutoInitialize", "false");
        Environment.SetEnvironmentVariable("DataProtection__KeysPath", DataProtectionKeysPath);
        EnsureSeeded();
    }

    public string DataProtectionKeysPath { get; }

    public FakeRateLimiter RateLimiter { get; } = new();

    public static string TestOtpKey => Convert.ToBase64String(Enumerable.Repeat((byte)0x33, 32).ToArray());
    public static string TestRateKey => Convert.ToBase64String(Enumerable.Repeat((byte)0x44, 32).ToArray());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.UseContentRoot(FindWebProjectPath());
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DealerTrack"] = "Server=unused;Database=DealerTrack_Test;Trusted_Connection=True;TrustServerCertificate=True",
                ["Database:AutoInitialize"] = "false",
                ["Simulation:Enabled"] = _simulationEnabled.ToString(),
                ["Security:OtpHmacKey"] = TestOtpKey,
                ["Security:RateLimitHmacKey"] = TestRateKey,
                ["AllowedHosts"] = "localhost;127.0.0.1;[::1]"
            });
        });

        builder.ConfigureServices(services =>
        {
            var toRemove = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<DealerTrackDbContext>)
                || d.ServiceType == typeof(DbContextOptions)
                || d.ServiceType == typeof(DealerTrackDbContext)
                || d.ServiceType == typeof(IDealerTrackDbContext)
                || (d.ServiceType.IsGenericType && d.ServiceType.GetGenericTypeDefinition().Name.StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal))).ToList();
            foreach (var descriptor in toRemove)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<DealerTrackDbContext>(options => options.UseInMemoryDatabase(_dbName));
            services.AddScoped<IDealerTrackDbContext>(sp => sp.GetRequiredService<DealerTrackDbContext>());
            services.AddSingleton<IRateLimiter>(RateLimiter);
            services.AddSingleton<IStartupFilter, LoopbackStartupFilter>();
        });
    }

    public HttpClient CreateHttpsClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public void EnsureSeeded()
    {
        lock (this)
        {
            if (_seeded)
            {
                return;
            }

            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DealerTrackDbContext>();
            if (!db.Dealers.Any())
            {
                Seed(db);
            }

            _seeded = true;
        }
    }

    private static void Seed(DealerTrackDbContext db)
    {
        var now = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
        db.Dealers.AddRange(
            new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Aurora Simulasi", Address = "Blok Simulasi A-01, Kota Latihan", IsActive = true },
            new Dealer { DealerId = 2, Code = "DLR-B", Name = "Dealer Bintang Simulasi", Address = "Blok Simulasi B-02, Kota Latihan", IsActive = true });
        db.Users.AddRange(
            new User { UserId = 10, Phone = "+12025550101", DisplayName = "Dealer Demo A", Role = UserRole.Dealer, DealerId = 1, IsActive = true, CreatedUtc = now },
            new User { UserId = 11, Phone = "+12025550102", DisplayName = "Dealer Demo B", Role = UserRole.Dealer, DealerId = 2, IsActive = true, CreatedUtc = now },
            new User { UserId = 12, Phone = "+12025550103", DisplayName = "Sales Demo A", Role = UserRole.SalesAdmin, DealerId = null, IsActive = true, CreatedUtc = now },
            new User { UserId = 13, Phone = "+12025550105", DisplayName = "Gudang Demo A", Role = UserRole.Warehouse, DealerId = null, IsActive = true, CreatedUtc = now });
        db.Products.AddRange(
            new Product { ProductId = 100, ProductCode = "SIM-P01", ProductName = "Produk Simulasi Alpha", Unit = "BOX", Description = "Fiktif", IsActive = true },
            new Product { ProductId = 101, ProductCode = "SIM-P02", ProductName = "Produk Simulasi Beta", Unit = "PCS", Description = "Fiktif", IsActive = true },
            new Product { ProductId = 102, ProductCode = "SIM-P06", ProductName = "Produk Simulasi Nonaktif", Unit = "PCS", Description = "Fiktif", IsActive = false });
        db.SaveChanges();
    }

    private static string FindWebProjectPath()
    {
        var candidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "DealerTrack.Web"));
        if (!Directory.Exists(candidate))
        {
            throw new DirectoryNotFoundException("Web project directory not found: " + candidate);
        }

        return candidate;
    }
}
