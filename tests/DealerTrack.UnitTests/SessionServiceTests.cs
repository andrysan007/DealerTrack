using DealerTrack.Application.Auth;
using DealerTrack.Domain;
using DealerTrack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.UnitTests;

public sealed class SessionServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    private static async Task<(Session Session, string Token, FixedTimeProvider Clock, string DbName)> CreateAsync(bool seedSession = true)
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FixedTimeProvider(new DateTimeOffset(Start));
        var crypto = TestDb.Crypto();
        var token = DealerTrack.Application.Security.SecureTokens.NewToken(32);
        await using var db = TestDb.NewContext(dbName);
        db.Dealers.Add(new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Aurora Simulasi", Address = "Alamat", IsActive = true });
        db.Users.Add(new User { UserId = 10, Phone = "+12025550101", DisplayName = "Dealer Demo A", Role = UserRole.Dealer, DealerId = 1, IsActive = true, CreatedUtc = Start });
        var session = new Session
        {
            SessionKeyHash = crypto.ComputeSessionHash(token),
            UserId = 10,
            CreatedUtc = Start,
            LastSeenUtc = Start,
            AbsoluteExpiresUtc = Start.AddHours(8),
            RevokedUtc = null
        };
        if (seedSession)
        {
            db.Sessions.Add(session);
        }

        await db.SaveChangesAsync();
        return (session, token, clock, dbName);
    }

    [Fact]
    public async Task Validate_ReturnsCurrentUserAndRole_AndTouchesAfterInterval()
    {
        var setup = await CreateAsync();
        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);

        var valid = await service.ValidateAsync(10, setup.Token);
        Assert.NotNull(valid);
        Assert.Equal(10, valid!.UserId);
        Assert.Equal(UserRole.Dealer, valid.Role);
        Assert.Equal(1, valid.DealerId);
        Assert.Equal("Dealer Demo A", valid.DisplayName);

        var untouched = await db.Sessions.AsNoTracking().SingleAsync();
        Assert.Equal(Start, untouched.LastSeenUtc);

        setup.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.NotNull(await service.ValidateAsync(10, setup.Token));
        var touched = await db.Sessions.AsNoTracking().SingleAsync();
        Assert.Equal(Start.AddSeconds(61), touched.LastSeenUtc);
    }

    [Fact]
    public async Task Validate_ReflectsRoleChangeFromDatabase_NotCookieClaims()
    {
        var setup = await CreateAsync();
        await using (var seed = TestDb.NewContext(setup.DbName))
        {
            var user = await seed.Users.SingleAsync(u => u.UserId == 10);
            user.Role = UserRole.SalesAdmin;
            user.DealerId = null;
            await seed.SaveChangesAsync();
        }

        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);
        var valid = await service.ValidateAsync(10, setup.Token);
        Assert.NotNull(valid);
        Assert.Equal(UserRole.SalesAdmin, valid!.Role);
        Assert.Null(valid.DealerId);
    }

    [Fact]
    public async Task Validate_RejectsWrongToken_AndUnknownUserBinding()
    {
        var setup = await CreateAsync();
        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);

        Assert.Null(await service.ValidateAsync(10, "wrong-token"));
        Assert.Null(await service.ValidateAsync(99, setup.Token));
        Assert.Null(await service.ValidateAsync(10, null));
        Assert.Null(await service.ValidateAsync(0, setup.Token));
    }

    [Fact]
    public async Task Validate_IdleExpiry_RevokesSession()
    {
        var setup = await CreateAsync();
        setup.Clock.Advance(TimeSpan.FromMinutes(30).Add(TimeSpan.FromSeconds(1)));
        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);

        Assert.Null(await service.ValidateAsync(10, setup.Token));
        var session = await db.Sessions.AsNoTracking().SingleAsync();
        Assert.NotNull(session.RevokedUtc);
    }

    [Fact]
    public async Task Validate_AbsoluteExpiry_RevokesSession()
    {
        var setup = await CreateAsync();
        await using (var seed = TestDb.NewContext(setup.DbName))
        {
            var s = await seed.Sessions.SingleAsync();
            s.LastSeenUtc = Start.AddHours(8).AddMinutes(-1);
            s.AbsoluteExpiresUtc = Start.AddHours(8);
            await seed.SaveChangesAsync();
        }

        setup.Clock.Advance(TimeSpan.FromHours(8));
        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);
        Assert.Null(await service.ValidateAsync(10, setup.Token));
        Assert.NotNull((await db.Sessions.AsNoTracking().SingleAsync()).RevokedUtc);
    }

    [Fact]
    public async Task Validate_RevokedOrInactive_IsRejected()
    {
        var setup = await CreateAsync();
        await using (var seed = TestDb.NewContext(setup.DbName))
        {
            var user = await seed.Users.SingleAsync();
            user.IsActive = false;
            await seed.SaveChangesAsync();
        }

        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);
        Assert.Null(await service.ValidateAsync(10, setup.Token));

        await using var db2 = TestDb.NewContext(setup.DbName);
        var service2 = new SessionService(db2, TestDb.Crypto(), setup.Clock);
        Assert.Null(await service2.ValidateAsync(10, setup.Token));
    }

    [Fact]
    public async Task Revoke_MarksSessionRevoked_AndAuditsLogout_WithoutTokenOrPhone()
    {
        var setup = await CreateAsync();
        await using var db = TestDb.NewContext(setup.DbName);
        var service = new SessionService(db, TestDb.Crypto(), setup.Clock);

        var result = await service.RevokeAsync(10, setup.Token, "corr-logout");
        Assert.True(result.Success);

        var session = await db.Sessions.AsNoTracking().SingleAsync();
        Assert.Equal(Start, session.RevokedUtc);

        var audit = await db.AuditEvents.AsNoTracking().SingleAsync();
        Assert.Equal("LOGOUT", audit.EventCode);
        Assert.Equal(10, audit.ActorUserId);
        Assert.Equal("SESSION", audit.ResourceType);
        Assert.Equal("10", audit.ResourceId);
        Assert.Equal("corr-logout", audit.CorrelationId);
        Assert.DoesNotContain(setup.Token, audit.ResourceId ?? string.Empty);
        Assert.Null(audit.Detail);
        Assert.Null(await service.ValidateAsync(10, setup.Token));

        var invalid = await service.RevokeAsync(0, "x", "c");
        Assert.False(invalid.Success);
        Assert.Equal(ErrorKind.Unauthorized, invalid.ErrorKind);
    }
}
