using DealerTrack.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.IntegrationTests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string EnvName = "DEALERTRACK_TEST_CONNECTION";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvName)))
        {
            Skip = $"NOT RUN: set {EnvName} to an explicitly disposable test database that already has scripts 001-004 applied.";
        }
    }
}

public sealed class SqlServerIntegrationTests
{
    [SqlServerFact]
    public async Task DisposableTestDatabase_HasExpectedSchemaScriptsApplied()
    {
        var connectionString = Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvName)!;
        var options = new DbContextOptionsBuilder<DealerTrackDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        await using var db = new DealerTrackDbContext(options);

        Assert.True(await db.Database.CanConnectAsync());

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*) FROM sys.tables WHERE object_id IN (
                OBJECT_ID(N'dbo.SchemaVersions'), OBJECT_ID(N'auth.Dealers'), OBJECT_ID(N'auth.Users'),
                OBJECT_ID(N'auth.OtpChallenges'), OBJECT_ID(N'auth.RateLimitEvents'), OBJECT_ID(N'auth.Sessions'),
                OBJECT_ID(N'catalog.Products'), OBJECT_ID(N'sales.Orders'), OBJECT_ID(N'sales.OrderItems'),
                OBJECT_ID(N'sales.OrderHistory'), OBJECT_ID(N'logistics.Shipments'), OBJECT_ID(N'audit.Events'));
            """;
        var tableCount = Convert.ToInt32(await command.ExecuteScalarAsync());
        Assert.Equal(12, tableCount);

        command.CommandText = "SELECT MAX(Version) FROM dbo.SchemaVersions WHERE Version IN (1,2,3);";
        Assert.Equal(3, Convert.ToInt32(await command.ExecuteScalarAsync()));

        command.CommandText = "SELECT COUNT(*) FROM auth.Users WHERE Phone IN ('+12025550101','+12025550102','+12025550103','+12025550104','+12025550105','+12025550106');";
        Assert.Equal(6, Convert.ToInt32(await command.ExecuteScalarAsync()));

        command.CommandText = "SELECT COUNT(*) FROM catalog.Products WHERE ProductCode = 'SIM-P06' AND IsActive = 0;";
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync()));

        command.CommandText = "SELECT COUNT(*) FROM sys.foreign_keys WHERE is_not_trusted = 1 AND name LIKE N'FK_%';";
        Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
    }
}
