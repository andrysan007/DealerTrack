using DealerTrack.Web.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DealerTrack.IntegrationTests;

public sealed class DevelopmentKeyStoreTests
{
    private sealed class FakeEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "DealerTrack.Web";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static string NewTempKeyPath(out string directory)
    {
        directory = Path.Combine(Path.GetTempPath(), "dt-key-test-" + Guid.NewGuid().ToString("N"));
        return Path.Combine(directory, "dev-keys", "hmac-keys.json");
    }

    [Fact]
    public void LoadOrCreate_CreatesTwoDistinctValidBase64Keys_AndReusesSameFile()
    {
        var path = NewTempKeyPath(out var directory);
        try
        {
            var first = DevelopmentKeyStore.LoadOrCreate(path);
            Assert.True(File.Exists(path));
            Assert.NotEqual(first.OtpKey, first.RateKey);
            Assert.True(Convert.FromBase64String(first.OtpKey).Length >= 32);
            Assert.True(Convert.FromBase64String(first.RateKey).Length >= 32);

            var second = DevelopmentKeyStore.LoadOrCreate(path);
            Assert.Equal(first, second);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void EnsureDevelopmentKeys_InDevelopmentWithSimulationEnabled_LoadsKeysOutsideRepo()
    {
        var path = NewTempKeyPath(out var directory);
        try
        {
            var config = new ConfigurationManager();
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Simulation:Enabled"] = "true"
            });

            DevelopmentKeyStore.EnsureDevelopmentKeys(config, new FakeEnvironment(), path);

            Assert.False(string.IsNullOrWhiteSpace(config[DevelopmentKeyStore.OtpKeyName]));
            Assert.False(string.IsNullOrWhiteSpace(config[DevelopmentKeyStore.RateKeyName]));
            Assert.NotEqual(config[DevelopmentKeyStore.OtpKeyName], config[DevelopmentKeyStore.RateKeyName]);
            Assert.True(File.Exists(path));
            Assert.StartsWith(directory, path, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void EnsureDevelopmentKeys_PreservesExistingConfiguredKey()
    {
        var path = NewTempKeyPath(out var directory);
        try
        {
            var existingOtpKey = Convert.ToBase64String(new byte[32]);
            var config = new ConfigurationManager();
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Simulation:Enabled"] = "true",
                [DevelopmentKeyStore.OtpKeyName] = existingOtpKey
            });

            DevelopmentKeyStore.EnsureDevelopmentKeys(config, new FakeEnvironment(), path);

            Assert.Equal(existingOtpKey, config[DevelopmentKeyStore.OtpKeyName]);
            Assert.False(string.IsNullOrWhiteSpace(config[DevelopmentKeyStore.RateKeyName]));
            Assert.NotEqual(existingOtpKey, config[DevelopmentKeyStore.RateKeyName]);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void EnsureDevelopmentKeys_InProduction_DoesNotCreateOrConfigureKeys()
    {
        var path = NewTempKeyPath(out var directory);
        try
        {
            var config = new ConfigurationManager();
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Simulation:Enabled"] = "true"
            });
            var env = new FakeEnvironment { EnvironmentName = Environments.Production };

            DevelopmentKeyStore.EnsureDevelopmentKeys(config, env, path);

            Assert.False(File.Exists(path));
            Assert.True(string.IsNullOrWhiteSpace(config[DevelopmentKeyStore.OtpKeyName]));
            Assert.True(string.IsNullOrWhiteSpace(config[DevelopmentKeyStore.RateKeyName]));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void LoadOrCreate_RejectsInvalidOrDuplicateKeyFile()
    {
        var path = NewTempKeyPath(out var directory);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"OtpHmacKey\":\"bad\",\"RateLimitHmacKey\":\"bad\"}");
            Assert.Throws<InvalidOperationException>(() => DevelopmentKeyStore.LoadOrCreate(path));

            var same = Convert.ToBase64String(new byte[32]);
            File.WriteAllText(path, $"{{\"OtpHmacKey\":\"{same}\",\"RateLimitHmacKey\":\"{same}\"}}");
            Assert.Throws<InvalidOperationException>(() => DevelopmentKeyStore.LoadOrCreate(path));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
