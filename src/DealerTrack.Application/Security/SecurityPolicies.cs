using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DealerTrack.Application.Security;

public static class PhoneNormalizer
{
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 64)
        {
            return null;
        }

        var trimmed = input.Trim();
        var builder = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed)
        {
            if (ch is >= '0' and <= '9')
            {
                builder.Append(ch);
            }
            else if (ch is ' ' or '-' or '(' or ')' or '.')
            {
                continue;
            }
            else if (ch == '+')
            {
                if (builder.Length != 0)
                {
                    return null;
                }

                builder.Append(ch);
            }
            else
            {
                return null;
            }
        }

        var compact = builder.ToString();
        if (compact.StartsWith("00", StringComparison.Ordinal))
        {
            compact = "+" + compact[2..];
        }

        var digits = compact.StartsWith('+') ? compact[1..] : compact;
        if (digits.Length is < 10 or > 15)
        {
            return null;
        }

        if (digits[0] == '0')
        {
            return null;
        }

        foreach (var digit in digits)
        {
            if (digit is < '0' or > '9')
            {
                return null;
            }
        }

        return "+" + digits;
    }

    public static string Mask(string normalizedPhone)
    {
        if (normalizedPhone.Length <= 4)
        {
            return "****";
        }

        var prefixLength = Math.Min(2, normalizedPhone.Length);
        var visibleTail = Math.Min(4, normalizedPhone.Length - prefixLength);
        var maskedLength = Math.Max(4, normalizedPhone.Length - prefixLength - visibleTail);
        return normalizedPhone[..prefixLength]
               + new string('*', maskedLength)
               + normalizedPhone[^visibleTail..];
    }
}

public static class SecureTokens
{
    public static string NewToken(int byteCount = 32) =>
        Base64UrlEncode(RandomNumberGenerator.GetBytes(byteCount));

    public static string NewOtpCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    public static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static bool IsValidOtpFormat(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != 6)
        {
            return false;
        }

        foreach (var ch in code)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}

public static class RateLimitPolicy
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public const int RequestCooldownSeconds = 60;
    public const int RequestPhoneMax = 5;
    public const int RequestIpMax = 30;
    public const int RequestGlobalMax = 100;
    public const int VerifyPhoneMax = 10;
    public const int VerifyIpMax = 60;
    public const int VerifyGlobalMax = 200;

    public static RateLimitDecision Decide(
        RateLimitKind kind,
        DateTime nowUtc,
        IReadOnlyList<DateTime> phoneEvents,
        IReadOnlyList<DateTime> ipEvents,
        IReadOnlyList<DateTime> globalEvents)
    {
        var violations = new List<(string Scope, int RetryAfter)>();

        if (phoneEvents.Count > 0)
        {
            var phoneMax = kind == RateLimitKind.Request ? RequestPhoneMax : VerifyPhoneMax;
            AddWindowViolation(violations, "PHONE", phoneEvents, phoneMax, nowUtc);

            if (kind == RateLimitKind.Request)
            {
                var last = phoneEvents.Max();
                var elapsed = nowUtc - last;
                if (elapsed.TotalSeconds < RequestCooldownSeconds)
                {
                    var retry = (int)Math.Ceiling(RequestCooldownSeconds - elapsed.TotalSeconds);
                    violations.Add(("PHONE_COOLDOWN", Math.Max(1, retry)));
                }
            }
        }

        if (ipEvents.Count > 0)
        {
            var ipMax = kind == RateLimitKind.Request ? RequestIpMax : VerifyIpMax;
            AddWindowViolation(violations, "IP", ipEvents, ipMax, nowUtc);
        }

        var globalMax = kind == RateLimitKind.Request ? RequestGlobalMax : VerifyGlobalMax;
        AddWindowViolation(violations, "GLOBAL", globalEvents, globalMax, nowUtc);

        if (violations.Count == 0)
        {
            return new RateLimitDecision(true, 0, null);
        }

        var worst = violations.OrderByDescending(v => v.RetryAfter).ThenBy(v => v.Scope, StringComparer.Ordinal).First();
        return new RateLimitDecision(false, Math.Max(1, worst.RetryAfter), worst.Scope);
    }

    private static void AddWindowViolation(
        List<(string Scope, int RetryAfter)> violations,
        string scope,
        IReadOnlyList<DateTime> events,
        int max,
        DateTime nowUtc)
    {
        if (events.Count < max)
        {
            return;
        }

        var ordered = events.OrderBy(e => e).ToList();
        var index = Math.Max(0, ordered.Count - max);
        var boundary = ordered[index] + Window;
        var retry = (int)Math.Ceiling((boundary - nowUtc).TotalSeconds);
        violations.Add((scope, Math.Max(1, retry)));
    }
}
