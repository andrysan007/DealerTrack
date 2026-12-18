using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Auth;
using DealerTrack.Application.Catalog;
using DealerTrack.Application.Dashboard;
using DealerTrack.Application.Orders;
using DealerTrack.Infrastructure.Persistence;
using DealerTrack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DealerTrack.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDealerTrackInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DealerTrack");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string ConnectionStrings:DealerTrack belum diatur. Gunakan user-secrets lokal.");
        }

        services.AddDbContext<DealerTrackDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IDealerTrackDbContext>(sp => sp.GetRequiredService<DealerTrackDbContext>());
        services.AddScoped<DatabaseInitializer>();
        services.AddSingleton<IOtpCrypto, OtpCrypto>();
        services.AddScoped<IRateLimiter, SqlRateLimiter>();

        services.AddScoped<AuthService>();
        services.AddScoped<SessionService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<OrderService>();
        services.AddScoped<DashboardService>();

        return services;
    }
}
