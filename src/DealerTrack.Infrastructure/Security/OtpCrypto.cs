using System.Security.Cryptography;
using System.Text;
using DealerTrack.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DealerTrack.Infrastructure.Security;

public sealed class OtpCrypto : IOtpCrypto
{
    private const int MinKeyBytes = 32;
    private readonly byte[] _otpKey;
    private readonly byte[] _rateKey;

    public OtpCrypto(IConfiguration configuration)
    {
        _otpKey = ReadKey(configuration, "Security:OtpHmacKey");
        _rateKey = ReadKey(configuration, "Security:RateLimitHmacKey");
    }

    public byte[] ComputeCodeMac(Guid challengeId, string phone, string code)
    {
        var payload = $"otp|{challengeId:N}|{phone}|{code}";
        return Hmac(_otpKey, payload);
    }

    public byte[] ComputeBindingHash(string bindingToken) =>
        Hmac(_otpKey, "binding|" + bindingToken);

    public byte[] ComputeRateKey(string purpose, string value) =>
        Hmac(_rateKey, "rate|" + purpose + "|" + value);

    public byte[] ComputeSessionHash(string sessionToken)
    {
        var bytes = Encoding.UTF8.GetBytes(sessionToken);
        return SHA256.HashData(bytes);
    }

    public bool FixedTimeEquals(byte[] left, byte[] right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static byte[] Hmac(byte[] key, string payload)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
    }

    private static byte[] ReadKey(IConfiguration configuration, string name)
    {
        var raw = configuration[name];
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException($"Konfigurasi {name} belum diatur.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(raw.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"Konfigurasi {name} harus berupa Base64 yang valid.");
        }

        if (key.Length < MinKeyBytes)
        {
            throw new InvalidOperationException($"Konfigurasi {name} minimal {MinKeyBytes} byte acak.");
        }

        return key;
    }
}
