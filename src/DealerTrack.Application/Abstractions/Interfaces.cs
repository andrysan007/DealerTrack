using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using DealerTrack.Domain;

namespace DealerTrack.Application.Abstractions;

public interface IDealerTrackDbContext
{
    DbSet<Dealer> Dealers { get; }
    DbSet<User> Users { get; }
    DbSet<OtpChallenge> OtpChallenges { get; }
    DbSet<RateLimitEvent> RateLimitEvents { get; }
    DbSet<Session> Sessions { get; }
    DbSet<Product> Products { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderHistory> OrderHistory { get; }
    DbSet<Shipment> Shipments { get; }
    DbSet<AuditEvent> AuditEvents { get; }
    Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<IAppTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}

public interface IAppTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
    Task RollbackAsync(CancellationToken cancellationToken = default);
}

public interface IOtpCrypto
{
    byte[] ComputeCodeMac(Guid challengeId, string phone, string code);
    byte[] ComputeBindingHash(string bindingToken);
    byte[] ComputeRateKey(string purpose, string value);
    byte[] ComputeSessionHash(string sessionToken);
    bool FixedTimeEquals(byte[] left, byte[] right);
}

public enum RateLimitKind
{
    Request,
    Verify
}

public sealed record RateLimitDecision(bool Allowed, int RetryAfterSeconds, string? Scope);

public interface IRateLimiter
{
    Task<RateLimitDecision> TryConsumeAsync(
        RateLimitKind kind,
        string? phone,
        string? ipAddress,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);
}
