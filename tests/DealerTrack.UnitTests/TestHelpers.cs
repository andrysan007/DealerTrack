using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Security;
using DealerTrack.Domain;
using DealerTrack.Infrastructure.Persistence;
using DealerTrack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace DealerTrack.UnitTests;

internal sealed class TestConfiguration : IConfiguration
{
    private readonly Dictionary<string, string?> _values;

    public TestConfiguration(Dictionary<string, string?> values)
    {
        _values = new Dictionary<string, string?>(values, StringComparer.OrdinalIgnoreCase);
    }

    public string? this[string key]
    {
        get => _values.TryGetValue(key, out var value) ? value : null;
        set => _values[key] = value;
    }

    public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();

    public IChangeToken GetReloadToken() => NeverChangeToken.Instance;

    public IConfigurationSection GetSection(string key) => new EmptySection(key);

    private sealed class NeverChangeToken : IChangeToken
    {
        public static readonly NeverChangeToken Instance = new();
        public bool HasChanged => false;
        public bool ActiveChangeCallbacks => false;
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => EmptyDisposable.Instance;
    }

    private sealed class EmptyDisposable : IDisposable
    {
        public static readonly EmptyDisposable Instance = new();
        public void Dispose() { }
    }

    private sealed class EmptySection : IConfigurationSection
    {
        public EmptySection(string key) { Key = key; }
        public string Key { get; }
        public string Path => Key;
        public string? Value { get; set; }
        public string? this[string key] { get => null; set { } }
        public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
        public IChangeToken GetReloadToken() => NeverChangeToken.Instance;
        public IConfigurationSection GetSection(string key) => new EmptySection(Key + ":" + key);
    }
}

internal static class TestKeys
{
    // Deterministic unit-test-only keys; never used outside tests.
    public static readonly string OtpKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x11, 32).ToArray());
    public static readonly string RateKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x22, 32).ToArray());

    public static TestConfiguration Configuration() => new(new Dictionary<string, string?>
    {
        ["Security:OtpHmacKey"] = OtpKey,
        ["Security:RateLimitHmacKey"] = RateKey
    });
}

internal sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan delta) => _now = _now.Add(delta);

    public void Set(DateTimeOffset value) => _now = value;
}

internal sealed class FakeRateLimiter : IRateLimiter
{
    public int Calls { get; private set; }
    public RateLimitDecision? ForcedDecision { get; set; }
    public Exception? ThrowOnCall { get; set; }
    public List<(RateLimitKind Kind, string? Phone, string? Ip, DateTime NowUtc)> Observed { get; } = new();

    public Task<RateLimitDecision> TryConsumeAsync(
        RateLimitKind kind,
        string? phone,
        string? ipAddress,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        Observed.Add((kind, phone, ipAddress, nowUtc));
        if (ThrowOnCall is not null)
        {
            throw ThrowOnCall;
        }

        return Task.FromResult(ForcedDecision ?? new RateLimitDecision(true, 0, null));
    }
}

internal static class TestDb
{
    public static DbContextOptions<DealerTrackDbContext> Options(string? name = null) =>
        new DbContextOptionsBuilder<DealerTrackDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString("N"))
            .Options;

    public static DealerTrackDbContext NewContext(string? name = null) =>
        new(Options(name));

    public static DealerTrackDbContext NewContextWithSeed(string name, Action<DealerTrackDbContext> seed)
    {
        var context = NewContext(name);
        seed(context);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return context;
    }

    public static OtpCrypto Crypto() => new(TestKeys.Configuration());
}
