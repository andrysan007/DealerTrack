using System.Data;
using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Security;
using DealerTrack.Domain;
using DealerTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.Infrastructure.Security;

public sealed class SqlRateLimiter : IRateLimiter
{
    private const string AppLockResource = "DealerTrack:RateLimit";

    private readonly DealerTrackDbContext _db;
    private readonly IOtpCrypto _crypto;

    public SqlRateLimiter(DealerTrackDbContext db, IOtpCrypto crypto)
    {
        _db = db;
        _crypto = crypto;
    }

    public async Task<RateLimitDecision> TryConsumeAsync(
        RateLimitKind kind,
        string? phone,
        string? ipAddress,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var eventKind = kind == RateLimitKind.Request ? "REQUEST" : "VERIFY";
        var windowStart = nowUtc - RateLimitPolicy.Window;
        var phoneKey = phone is null ? null : _crypto.ComputeRateKey("phone", phone);
        var ipKey = string.IsNullOrWhiteSpace(ipAddress) ? null : _crypto.ComputeRateKey("ip", ipAddress);
        var globalKey = _crypto.ComputeRateKey("global", "global");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var lockResults = await _db.Database
            .SqlQueryRaw<int>(
                "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000; SELECT @result AS [Value];",
                AppLockResource)
            .ToListAsync(cancellationToken);
        if (lockResults.Count == 0 || lockResults[0] < 0)
        {
            throw new InvalidOperationException("Rate limit lock tidak tersedia.");
        }

        var phoneEvents = phoneKey is null
            ? new List<DateTime>()
            : await LoadEventsAsync(eventKind, "PHONE", phoneKey, windowStart, nowUtc, cancellationToken);
        var ipEvents = ipKey is null
            ? new List<DateTime>()
            : await LoadEventsAsync(eventKind, "IP", ipKey, windowStart, nowUtc, cancellationToken);
        var globalEvents = await LoadEventsAsync(eventKind, "GLOBAL", globalKey, windowStart, nowUtc, cancellationToken);

        var decision = RateLimitPolicy.Decide(kind, nowUtc, phoneEvents, ipEvents, globalEvents);
        if (!decision.Allowed)
        {
            await transaction.RollbackAsync(cancellationToken);
            return decision;
        }

        if (phoneKey is not null)
        {
            AddEvent(eventKind, "PHONE", phoneKey, nowUtc);
        }

        if (ipKey is not null)
        {
            AddEvent(eventKind, "IP", ipKey, nowUtc);
        }

        if (globalEvents is not null)
        {
            AddEvent(eventKind, "GLOBAL", globalKey, nowUtc);
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return decision;
    }

    private async Task<List<DateTime>> LoadEventsAsync(
        string eventKind,
        string scopeKind,
        byte[] scopeKey,
        DateTime windowStart,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        return await _db.RateLimitEvents
            .AsNoTracking()
            .Where(e => e.EventKind == eventKind
                        && e.ScopeKind == scopeKind
                        && e.ScopeKey == scopeKey
                        && e.OccurredUtc > windowStart
                        && e.OccurredUtc <= nowUtc)
            .Select(e => e.OccurredUtc)
            .ToListAsync(cancellationToken);
    }

    private void AddEvent(string eventKind, string scopeKind, byte[] scopeKey, DateTime nowUtc)
    {
        _db.RateLimitEvents.Add(new RateLimitEvent
        {
            EventKind = eventKind,
            ScopeKind = scopeKind,
            ScopeKey = scopeKey,
            OccurredUtc = nowUtc
        });
    }
}
