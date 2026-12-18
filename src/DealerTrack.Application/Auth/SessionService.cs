using System.Globalization;
using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Common;
using DealerTrack.Application.Security;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.Application.Auth;

public sealed record SessionValidationResult(
    long UserId,
    UserRole Role,
    long? DealerId,
    string DisplayName,
    string SessionToken,
    DateTime AbsoluteExpiresUtc);

public sealed class SessionService
{
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    private readonly IDealerTrackDbContext _db;
    private readonly IOtpCrypto _crypto;
    private readonly TimeProvider _timeProvider;

    public SessionService(IDealerTrackDbContext db, IOtpCrypto crypto, TimeProvider timeProvider)
    {
        _db = db;
        _crypto = crypto;
        _timeProvider = timeProvider;
    }

    public async Task<SessionValidationResult?> ValidateAsync(
        long userId,
        string? sessionToken,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(sessionToken) || sessionToken.Length > 256)
        {
            return null;
        }

        var now = UtcNow();
        var tokenHash = _crypto.ComputeSessionHash(sessionToken);

        var sessions = await _db.Sessions
            .Where(s => s.UserId == userId && s.RevokedUtc == null)
            .ToListAsync(cancellationToken);

        Session? matched = null;
        foreach (var candidate in sessions)
        {
            if (_crypto.FixedTimeEquals(candidate.SessionKeyHash, tokenHash))
            {
                matched = candidate;
                break;
            }
        }

        if (matched is null)
        {
            return null;
        }

        var idleExpired = now - matched.LastSeenUtc > TimeSpan.FromMinutes(BusinessLimits.SessionIdleMinutes);
        if (matched.AbsoluteExpiresUtc <= now || idleExpired)
        {
            matched.RevokedUtc = now;
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
            }

            return null;
        }

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            matched.RevokedUtc = now;
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
            }

            return null;
        }

        if (now - matched.LastSeenUtc >= TouchInterval)
        {
            matched.LastSeenUtc = now;
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                return null;
            }
        }

        return new SessionValidationResult(
            user.UserId,
            user.Role,
            user.DealerId,
            user.DisplayName,
            sessionToken,
            matched.AbsoluteExpiresUtc);
    }

    public async Task<OperationResult> RevokeAsync(
        long userId,
        string? sessionToken,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(sessionToken) || sessionToken.Length > 256)
        {
            return OperationResult.Fail(ErrorKind.Unauthorized, "Sesi tidak ditemukan.");
        }

        var now = UtcNow();
        var tokenHash = _crypto.ComputeSessionHash(sessionToken);
        var sessions = await _db.Sessions
            .Where(s => s.UserId == userId && s.RevokedUtc == null)
            .ToListAsync(cancellationToken);

        Session? matched = null;
        foreach (var candidate in sessions)
        {
            if (_crypto.FixedTimeEquals(candidate.SessionKeyHash, tokenHash))
            {
                matched = candidate;
                break;
            }
        }

        if (matched is not null)
        {
            matched.RevokedUtc = now;
        }

        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = userId,
            EventCode = "LOGOUT",
            ResourceType = "SESSION",
            ResourceId = userId.ToString(CultureInfo.InvariantCulture),
            Outcome = "SUCCESS",
            CorrelationId = correlationId,
            CreatedUtc = now,
            Detail = null
        });

        await _db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok();
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;
}
