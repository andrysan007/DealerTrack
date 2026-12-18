using DealerTrack.Application.Auth;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.UnitTests;

public sealed class AuthServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    private sealed class Harness : IAsyncDisposable
    {
        public string DbName { get; } = Guid.NewGuid().ToString("N");
        public DealerTrackDbContext Db { get; }
        public FixedTimeProvider Clock { get; } = new(new DateTimeOffset(Start));
        public FakeRateLimiter Limiter { get; } = new();
        public DealerTrack.Infrastructure.Security.OtpCrypto Crypto { get; } = TestDb.Crypto();
        public AuthService Service { get; }

        public Harness(bool seed = true)
        {
            Db = TestDb.NewContext(DbName);
            if (seed)
            {
                Db.Dealers.Add(new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Aurora Simulasi", Address = "Blok Simulasi A-01, Kota Latihan", IsActive = true });
                Db.Users.Add(new User { UserId = 10, Phone = "+12025550101", DisplayName = "Dealer Demo A", Role = UserRole.Dealer, DealerId = 1, IsActive = true, CreatedUtc = Start });
                Db.Users.Add(new User { UserId = 11, Phone = "+12025550103", DisplayName = "Sales Demo A", Role = UserRole.SalesAdmin, DealerId = null, IsActive = true, CreatedUtc = Start });
                Db.SaveChanges();
                Db.ChangeTracker.Clear();
            }

            Service = new AuthService(Db, Crypto, Limiter, Clock);
        }

        public AuthService NewService(DealerTrackDbContext context) => new(context, Crypto, Limiter, Clock);

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task RequestOtp_KnownUser_StoresOnlyHmac_AndReturnsSixDigitCode()
    {
        await using var h = new Harness();
        var result = await h.Service.RequestOtpAsync("+1 (202) 555-0101", "127.0.0.1", "binding-token-abcdefghijklmnop", "corr-1");

        Assert.True(result.Success);
        Assert.Equal("+12025550101", Assert.Single(h.Limiter.Observed).Phone);
        var payload = result.Value!;
        Assert.Matches("^[0-9]{6}$", payload.Code);
        Assert.Equal(Start.AddSeconds(120), payload.ExpiresUtc);
        var x = ("+1******0101");
        Assert.Equal(x, payload.PhoneMasked);

        var challenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Equal(payload.ChallengeId, challenge.ChallengeId);
        Assert.Equal(10, challenge.UserId);
        Assert.Equal(Start, challenge.CreatedUtc);
        Assert.Equal(Start.AddSeconds(120), challenge.ExpiresUtc);
        Assert.Equal(0, challenge.Attempts);
        Assert.Null(challenge.ConsumedUtc);
        Assert.Null(challenge.RevokedUtc);
        Assert.DoesNotContain(payload.Code, System.Text.Encoding.UTF8.GetString(challenge.CodeMac));
        Assert.Equal(32, challenge.CodeMac.Length);
        Assert.Equal(32, challenge.BindingHash.Length);

        var audit = await h.Db.AuditEvents.AsNoTracking().SingleAsync();
        Assert.Equal("OTP_REQUESTED", audit.EventCode);
        Assert.Equal("AUTH", audit.ResourceType);
        Assert.Null(audit.ResourceId);
        Assert.Null(audit.Detail);
        Assert.Equal(10, audit.ActorUserId);

        var serialized = string.Join("|", h.Db.ChangeTracker.Entries().Select(e => e.DebugView.LongView));
        Assert.DoesNotContain(payload.Code, serialized);
    }

    [Fact]
    public async Task RequestOtp_UnknownPhone_CreatesDummyChallenge_ThatNeverLogsIn()
    {
        await using var h = new Harness();
        var result = await h.Service.RequestOtpAsync("+12025559999", "127.0.0.1", "binding-token-abcdefghijklmnop", "corr-1");
        Assert.True(result.Success);
        var payload = result.Value!;

        var challenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Null(challenge.UserId);

        var verify = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, "binding-token-abcdefghijklmnop", "127.0.0.1", "corr-2");
        Assert.False(verify.Success);
        Assert.Equal(ErrorKind.Validation, verify.ErrorKind);
        Assert.Equal(0, await h.Db.Sessions.CountAsync());
        var failed = await h.Db.AuditEvents.AsNoTracking().SingleAsync(a => a.EventCode == "OTP_VERIFY_FAILED");
        Assert.Null(failed.ResourceId);
        Assert.Equal("user_unavailable", failed.Detail);
    }

    [Fact]
    public async Task VerifyOtp_Success_CreatesSession_ConsumesChallenge_AndReplayFails()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        var payload = request.Value!;
        var verify = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-2");

        Assert.True(verify.Success);
        var verified = verify.Value!;
        Assert.Equal(10, verified.UserId);
        Assert.Equal(UserRole.Dealer, verified.Role);
        Assert.Equal(1, verified.DealerId);
        Assert.Equal("Dealer Demo A", verified.DisplayName);
        Assert.Equal(Start.AddHours(8), verified.AbsoluteExpiresUtc);
        Assert.True(verified.SessionToken.Length >= 32);

        var session = await h.Db.Sessions.AsNoTracking().SingleAsync();
        Assert.Equal(10, session.UserId);
        Assert.Equal(Start, session.CreatedUtc);
        Assert.Equal(Start.AddHours(8), session.AbsoluteExpiresUtc);
        Assert.Null(session.RevokedUtc);
        Assert.True(h.Crypto.FixedTimeEquals(session.SessionKeyHash, h.Crypto.ComputeSessionHash(verified.SessionToken)));
        Assert.NotEqual(verified.SessionToken, Convert.ToBase64String(session.SessionKeyHash));

        var challenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Equal(Start, challenge.ConsumedUtc);
        Assert.NotNull(challenge.ConsumedUtc);

        var audit = await h.Db.AuditEvents.AsNoTracking().SingleAsync(a => a.EventCode == "LOGIN_SUCCESS");
        Assert.Equal(10, audit.ActorUserId);
        Assert.Null(audit.ResourceId);
        Assert.Null(audit.Detail);

        var replay = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-3");
        Assert.False(replay.Success);
        Assert.Equal(ErrorKind.Validation, replay.ErrorKind);
        Assert.Equal("Kode verifikasi tidak valid atau sudah kedaluwarsa. Minta kode baru untuk mencoba lagi.", replay.Message);
        Assert.Equal(1, await h.Db.Sessions.CountAsync());
    }

    [Fact]
    public async Task VerifyOtp_WrongBinding_Fails_WithoutConsumingChallenge()
    {
        await using var h = new Harness();
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", "binding-owner-abcdefghijklmnop", "corr-1");
        var payload = request.Value!;

        var verify = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, "binding-attacker-abcdefghij", "127.0.0.1", "corr-2");
        Assert.False(verify.Success);
        Assert.Equal(ErrorKind.Validation, verify.ErrorKind);
        Assert.Equal(0, verify.ErrorKind == ErrorKind.Validation ? await h.Db.Sessions.CountAsync() : -1);

        var challenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Null(challenge.ConsumedUtc);
        Assert.Equal(0, challenge.Attempts);
        var failed = await h.Db.AuditEvents.AsNoTracking().SingleAsync(a => a.EventCode == "OTP_VERIFY_FAILED");
        Assert.Equal("binding_mismatch", failed.Detail);
    }

    [Fact]
    public async Task VerifyOtp_WrongCode_IncrementsAttempts_AndLocksAfterFive()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        var payload = request.Value!;
        var wrong = payload.Code == "000000" ? "111111" : "000000";

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var result = await h.Service.VerifyOtpAsync(payload.ChallengeId, wrong, binding, "127.0.0.1", $"corr-{attempt}");
            Assert.False(result.Success);
            Assert.Equal(ErrorKind.Validation, result.ErrorKind);
        }

        var challenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Equal(5, challenge.Attempts);
        Assert.Null(challenge.ConsumedUtc);

        var withCorrectCode = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-6");
        Assert.False(withCorrectCode.Success);
        Assert.Equal(0, await h.Db.Sessions.CountAsync());
    }

    [Fact]
    public async Task VerifyOtp_Expired_FailsGenerically_AndDoesNotCreateSession()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        var payload = request.Value!;
        h.Clock.Advance(TimeSpan.FromSeconds(121));

        var verify = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-2");
        Assert.False(verify.Success);
        Assert.Equal(ErrorKind.Validation, verify.ErrorKind);
        Assert.Equal(0, await h.Db.Sessions.CountAsync());
    }

    [Fact]
    public async Task VerifyOtp_InactiveUser_Fails_AndRecordsFailureWithoutOtp()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        var payload = request.Value!;

        var user = await h.Db.Users.SingleAsync(u => u.UserId == 10);
        user.IsActive = false;
        await h.Db.SaveChangesAsync();

        var verify = await h.Service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-2");
        Assert.False(verify.Success);
        Assert.Equal(0, await h.Db.Sessions.CountAsync());

        foreach (var audit in await h.Db.AuditEvents.AsNoTracking().ToListAsync())
        {
            Assert.DoesNotContain(payload.Code, audit.Detail ?? string.Empty);
            Assert.DoesNotContain("+12025550101", audit.ResourceId ?? string.Empty);
            Assert.DoesNotContain("+12025550101", audit.CorrelationId);
        }
    }

    [Fact]
    public async Task VerifyOtp_MalformedInput_FailsBeforeRateLimiter()
    {
        await using var h = new Harness();
        var badId = await h.Service.VerifyOtpAsync(Guid.Empty, "123456", "binding-token-abcdefghijklmnop", "127.0.0.1", "c");
        var badCode = await h.Service.VerifyOtpAsync(Guid.NewGuid(), "12345a", "binding-token-abcdefghijklmnop", "127.0.0.1", "c");
        var noBinding = await h.Service.VerifyOtpAsync(Guid.NewGuid(), "123456", "", "127.0.0.1", "c");

        Assert.False(badId.Success);
        Assert.False(badCode.Success);
        Assert.False(noBinding.Success);
        Assert.Equal(0, h.Limiter.Calls);
        Assert.All(new[] { badId, badCode, noBinding }, r => Assert.Equal(ErrorKind.Validation, r.ErrorKind));
    }

    [Fact]
    public async Task RequestOtp_NewRequestFromSameBrowser_RevokesPreviousChallenge()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var first = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        h.Clock.Advance(TimeSpan.FromSeconds(61));
        var second = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-2");

        Assert.True(first.Success && second.Success);
        var oldChallenge = await h.Db.OtpChallenges.AsNoTracking().SingleAsync(c => c.ChallengeId == first.Value!.ChallengeId);
        Assert.Equal(h.Clock.GetUtcNow().UtcDateTime, oldChallenge.RevokedUtc);

        var oldVerify = await h.Service.VerifyOtpAsync(first.Value!.ChallengeId, first.Value!.Code, binding, "127.0.0.1", "corr-3");
        Assert.False(oldVerify.Success);

        var newVerify = await h.Service.VerifyOtpAsync(second.Value!.ChallengeId, second.Value!.Code, binding, "127.0.0.1", "corr-4");
        Assert.True(newVerify.Success);
    }

    [Fact]
    public async Task ResendOtp_SameBrowserCreatesFreshChallengeAndRevokesPrevious()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var first = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");

        h.Clock.Advance(TimeSpan.FromSeconds(61));
        var resent = await h.Service.ResendOtpAsync(first.Value!.ChallengeId, binding, "127.0.0.1", "corr-2");

        Assert.True(resent.Success);
        Assert.NotEqual(first.Value.ChallengeId, resent.Value!.ChallengeId);
        Assert.Matches("^[0-9]{6}$", resent.Value.Code);
        Assert.Equal("+1******0101", resent.Value.PhoneMasked);

        var oldChallenge = await h.Db.OtpChallenges.AsNoTracking()
            .SingleAsync(c => c.ChallengeId == first.Value.ChallengeId);
        Assert.Equal(h.Clock.GetUtcNow().UtcDateTime, oldChallenge.RevokedUtc);
        Assert.Null(oldChallenge.ConsumedUtc);

        var newChallenge = await h.Db.OtpChallenges.AsNoTracking()
            .SingleAsync(c => c.ChallengeId == resent.Value.ChallengeId);
        Assert.Null(newChallenge.RevokedUtc);
        Assert.Null(newChallenge.ConsumedUtc);
        Assert.DoesNotContain(resent.Value.Code, System.Text.Encoding.UTF8.GetString(newChallenge.CodeMac));
        Assert.Equal(2, await h.Db.AuditEvents.CountAsync(a => a.EventCode == "OTP_REQUESTED"));
    }

    [Fact]
    public async Task ResendOtp_RequiresCurrentChallengeAndMatchingBrowserBinding()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var first = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");

        var wrongBrowser = await h.Service.ResendOtpAsync(
            first.Value!.ChallengeId,
            "another-browser-binding-token",
            "127.0.0.1",
            "corr-2");

        Assert.False(wrongBrowser.Success);
        Assert.Equal(ErrorKind.Validation, wrongBrowser.ErrorKind);
        Assert.Single(h.Limiter.Observed);
        Assert.Equal(1, await h.Db.OtpChallenges.CountAsync());

        var resend = await h.Service.ResendOtpAsync(first.Value.ChallengeId, binding, "127.0.0.1", "corr-3");
        Assert.True(resend.Success);

        var staleChallenge = await h.Service.ResendOtpAsync(first.Value.ChallengeId, binding, "127.0.0.1", "corr-4");
        Assert.False(staleChallenge.Success);
        Assert.Equal(ErrorKind.Validation, staleChallenge.ErrorKind);
        Assert.Equal(2, await h.Db.OtpChallenges.CountAsync());
    }

    [Fact]
    public async Task ResendOtp_ThrottledRequestKeepsCurrentChallengeActive()
    {
        await using var h = new Harness();
        const string binding = "binding-token-abcdefghijklmnop";
        var request = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1");
        h.Limiter.ForcedDecision = new RateLimitDecision(false, 37, "PHONE");

        var resend = await h.Service.ResendOtpAsync(request.Value!.ChallengeId, binding, "127.0.0.1", "corr-2");

        Assert.False(resend.Success);
        Assert.Equal(ErrorKind.TooManyRequests, resend.ErrorKind);
        Assert.Equal(37, resend.RetryAfterSeconds);
        Assert.Equal(1, await h.Db.OtpChallenges.CountAsync());
        var current = await h.Db.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.Null(current.RevokedUtc);
        Assert.Null(current.ConsumedUtc);
    }

    [Fact]
    public async Task RateLimiter_Throttled_Returns429WithRetryAfter_NoOtpCreated()
    {
        await using var h = new Harness();
        h.Limiter.ForcedDecision = new RateLimitDecision(false, 42, "PHONE");
        var result = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", "binding-token-abcdefghijklmnop", "corr");
        Assert.False(result.Success);
        Assert.Equal(ErrorKind.TooManyRequests, result.ErrorKind);
        Assert.Equal(42, result.RetryAfterSeconds);
        Assert.Equal(0, await h.Db.OtpChallenges.CountAsync());
    }

    [Fact]
    public async Task RateLimiter_Error_FailsClosedAsUnavailable()
    {
        await using var h = new Harness();
        h.Limiter.ThrowOnCall = new InvalidOperationException("db down");
        var result = await h.Service.RequestOtpAsync("+12025550101", "127.0.0.1", "binding-token-abcdefghijklmnop", "corr");
        Assert.False(result.Success);
        Assert.Equal(ErrorKind.Unavailable, result.ErrorKind);
        Assert.Equal(0, await h.Db.OtpChallenges.CountAsync());

        var verify = await h.Service.VerifyOtpAsync(Guid.NewGuid(), "123456", "binding-token-abcdefghijklmnop", "127.0.0.1", "corr");
        Assert.False(verify.Success);
        Assert.Equal(ErrorKind.Unavailable, verify.ErrorKind);
    }

    [Fact]
    public async Task ConcurrentVerification_AllowsOnlyOneSession()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FixedTimeProvider(new DateTimeOffset(Start));
        var limiter = new FakeRateLimiter();
        var crypto = TestDb.Crypto();

        await using (var seed = TestDb.NewContext(dbName))
        {
            seed.Dealers.Add(new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Aurora Simulasi", Address = "Alamat", IsActive = true });
            seed.Users.Add(new User { UserId = 10, Phone = "+12025550101", DisplayName = "Dealer Demo A", Role = UserRole.Dealer, DealerId = 1, IsActive = true, CreatedUtc = Start });
            await seed.SaveChangesAsync();
        }

        const string binding = "binding-token-abcdefghijklmnop";
        OtpRequestResult payload;
        await using (var requestDb = TestDb.NewContext(dbName))
        {
            var requestService = new AuthService(requestDb, crypto, limiter, clock);
            payload = (await requestService.RequestOtpAsync("+12025550101", "127.0.0.1", binding, "corr-1")).Value!;
        }

        async Task<bool> AttemptAsync()
        {
            await using var db = TestDb.NewContext(dbName);
            var service = new AuthService(db, crypto, limiter, clock);
            var result = await service.VerifyOtpAsync(payload.ChallengeId, payload.Code, binding, "127.0.0.1", "corr-c");
            return result.Success;
        }

        var outcomes = await Task.WhenAll(AttemptAsync(), AttemptAsync());
        Assert.Equal(1, outcomes.Count(x => x));
        Assert.Equal(1, outcomes.Count(x => !x));

        await using var check = TestDb.NewContext(dbName);
        Assert.Equal(1, await check.Sessions.CountAsync());
        var challenge = await check.OtpChallenges.AsNoTracking().SingleAsync();
        Assert.NotNull(challenge.ConsumedUtc);
    }
}
