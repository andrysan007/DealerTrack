using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace DealerTrack.Infrastructure.Persistence;

/// <summary>
/// Development demo helper: creates the configured database if missing and applies the
/// idempotent scripts from the database folder (embedded at build time) in order.
/// Gated to Development by the Web startup policy; never used in tests/production.
/// </summary>
public sealed partial class DatabaseInitializer
{
    private static readonly (string ScriptName, string ResourceName)[] Scripts =
    {
        ("001_schema.sql", "DealerTrack.Infrastructure.Database.001_schema.sql"),
        ("002_constraints_indexes.sql", "DealerTrack.Infrastructure.Database.002_constraints_indexes.sql"),
        ("003_seed_demo.sql", "DealerTrack.Infrastructure.Database.003_seed_demo.sql"),
        ("004_verify.sql", "DealerTrack.Infrastructure.Database.004_verify.sql")
    };

    private readonly string _connectionString;

    public DatabaseInitializer(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DealerTrack") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            throw new InvalidOperationException(
                "Connection string ConnectionStrings:DealerTrack belum diatur. Gunakan appsettings.Development.json atau user-secrets lokal.");
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            throw new InvalidOperationException("Connection string harus memiliki nama database (InitialCatalog/Database).");
        }

        await EnsureDatabaseExistsAsync(builder, cancellationToken);

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        foreach (var (scriptName, resourceName) in Scripts)
        {
            var sql = ReadScript(resourceName);
            foreach (var batch in SplitBatches(sql))
            {
                try
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = batch;
                    command.CommandTimeout = 60;
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
                catch (SqlException ex)
                {
                    throw new InvalidOperationException(
                        $"Auto-inisialisasi database gagal saat menjalankan {scriptName} (batch {batch[..Math.Min(80, batch.Length)].ReplaceLineEndings(" ")}). " +
                        "Periksa database server, izin database owner, dan log server. Detail: " + ex.Message,
                        ex);
                }
            }
        }
    }

    private static async Task EnsureDatabaseExistsAsync(SqlConnectionStringBuilder target, CancellationToken cancellationToken)
    {
        var databaseName = target.InitialCatalog;
        if (databaseName.Length > 128)
        {
            throw new InvalidOperationException("Nama database melebihi 128 karakter.");
        }

        var masterBuilder = new SqlConnectionStringBuilder(target.ConnectionString)
        {
            InitialCatalog = "master"
        };

        await using var connection = new SqlConnection(masterBuilder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            IF DB_ID(@databaseName) IS NULL
            BEGIN
                DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@databaseName);
                EXEC sys.sp_executesql @sql;
            END
            """;
        command.CommandTimeout = 60;
        command.Parameters.Add(new SqlParameter("@databaseName", SqlDbType.NVarChar, 128) { Value = databaseName });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string ReadScript(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded database script tidak ditemukan: {resourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static IEnumerable<string> SplitBatches(string sql)
    {
        var parts = GoSeparatorRegex().Split(sql);
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (trimmed.Length > 0)
            {
                yield return trimmed;
            }
        }
    }

    [GeneratedRegex(@"^\s*GO\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoSeparatorRegex();
}
