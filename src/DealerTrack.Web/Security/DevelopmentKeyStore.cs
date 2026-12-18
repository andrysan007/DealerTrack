using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DealerTrack.Web.Security;

/// <summary>
/// Local demo convenience: in Development with simulation enabled, provision two
/// distinct random HMAC keys outside the repository if configuration does not
/// already provide them (for example via user-secrets or environment variables).
/// Existing configured values are never overwritten.
/// </summary>
public static class DevelopmentKeyStore
{
    public const string OtpKeyName = "Security:OtpHmacKey";
    public const string RateKeyName = "Security:RateLimitHmacKey";
    private const int KeyBytes = 32;

    public static string DefaultKeyFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DealerTrack",
        "dev-keys",
        "hmac-keys.json");

    public static void EnsureDevelopmentKeys(ConfigurationManager configuration, IHostEnvironment environment, string? keyFilePath = null)
    {
        if (!environment.IsDevelopment() || !SimulationRuntimeGuard.IsEnabled(configuration))
        {
            return;
        }

        var otpMissing = string.IsNullOrWhiteSpace(configuration[OtpKeyName]);
        var rateMissing = string.IsNullOrWhiteSpace(configuration[RateKeyName]);
        if (!otpMissing && !rateMissing)
        {
            return;
        }

        var (otpKey, rateKey) = LoadOrCreate(keyFilePath ?? DefaultKeyFilePath);
        var values = new Dictionary<string, string?>();
        if (otpMissing)
        {
            values[OtpKeyName] = otpKey;
        }

        if (rateMissing)
        {
            values[RateKeyName] = rateKey;
        }

        configuration.AddInMemoryCollection(values);
    }

    public static (string OtpKey, string RateKey) LoadOrCreate(string path)
    {
        if (File.Exists(path))
        {
            return ReadAndValidate(path);
        }

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("Path key Development tidak valid.");
        }

        Directory.CreateDirectory(directory);

        var otpKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        var rateKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        while (rateKey == otpKey)
        {
            rateKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
        }

        var json = JsonSerializer.Serialize(new KeyFile(otpKey, rateKey));
        var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            try
            {
                File.Move(tempPath, path, overwrite: false);
                return (otpKey, rateKey);
            }
            catch (IOException) when (File.Exists(path))
            {
                return ReadAndValidate(path);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static (string OtpKey, string RateKey) ReadAndValidate(string path)
    {
        KeyFile? file;
        try
        {
            file = JsonSerializer.Deserialize<KeyFile>(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                $"File key Development tidak valid: {path}. Hapus file tersebut untuk membuat key baru.");
        }

        if (file is null || !IsValidKey(file.OtpHmacKey) || !IsValidKey(file.RateLimitHmacKey))
        {
            throw new InvalidOperationException(
                $"File key Development tidak berisi dua HMAC key Base64 minimal {KeyBytes} byte: {path}. " +
                "Hapus file tersebut untuk membuat key baru.");
        }

        if (file.OtpHmacKey == file.RateLimitHmacKey)
        {
            throw new InvalidOperationException(
                $"File key Development harus berisi dua key berbeda: {path}. " +
                "Hapus file tersebut untuk membuat key baru.");
        }

        return (file.OtpHmacKey, file.RateLimitHmacKey);
    }

    private static bool IsValidKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        try
        {
            return Convert.FromBase64String(raw).Length >= KeyBytes;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed record KeyFile(string OtpHmacKey, string RateLimitHmacKey);
}
