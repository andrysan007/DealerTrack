using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Common;
using DealerTrack.Application.Security;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DealerTrack.Application.Auth;

public sealed record OtpRequestResult(Guid ChallengeId, string Code, DateTime ExpiresUtc, string PhoneMasked);

public sealed record OtpVerifyResult(
    string SessionToken,
    long UserId,
    UserRole Role,
    long? DealerId,
    string DisplayName,
    DateTime AbsoluteExpiresUtc);

public sealed class AuthService
{
    private const string GenericUnavailable = "Layanan verifikasi sementara tidak tersedia. Coba lagi beberapa saat lagi.";

    private readonly IDealerTrackDbContext _db;
    private readonly IOtpCrypto _crypto;
    private readonly IRateLimiter _rateLimiter;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthService>? _logger;

    public AuthService(
        IDealerTrackDbContext db,
        IOtpCrypto crypto,
        IRateLimiter rateLimiter,
        TimeProvider timeProvider,
        ILogger<AuthService>? logger = null)
    {
        _db = db;
        _crypto = crypto;
        _rateLimiter = rateLimiter;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<OperationResult<OtpRequestResult>> RequestOtpAsync(
        string? phoneInput,
        string? ipAddress,
        string bindingToken,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        RequestOtpCoreAsync(phoneInput, ipAddress, bindingToken, correlationId, expectedChallengeId: null, cancellationToken);

    public async Task<OperationResult<OtpRequestResult>> ResendOtpAsync(
        Guid challengeId,
        string? bindingToken,
        string? ipAddress,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        if (challengeId == Guid.Empty
            || string.IsNullOrWhiteSpace(bindingToken)
            || bindingToken.Length > 256)
        {
            return OperationResult<OtpRequestResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
        }

        var challenge = await _db.OtpChallenges
            .AsNoTracking()
            .Where(c => c.ChallengeId == challengeId)
            .Select(c => new { c.Phone, c.BindingHash, c.ConsumedUtc, c.RevokedUtc })
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null
            || challenge.ConsumedUtc is not null
            || challenge.RevokedUtc is not null
            || !_crypto.FixedTimeEquals(challenge.BindingHash, _crypto.ComputeBindingHash(bindingToken)))
        {
            return OperationResult<OtpRequestResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
        }

        return await RequestOtpCoreAsync(
            challenge.Phone,
            ipAddress,
            bindingToken,
            correlationId,
            challengeId,
            cancellationToken);
    }

    private async Task<OperationResult<OtpRequestResult>> RequestOtpCoreAsync(
        string? phoneInput,
        string? ipAddress,
        string bindingToken,
        string correlationId,
        Guid? expectedChallengeId,
        CancellationToken cancellationToken)
    {
        var now = UtcNow();
        var phone = PhoneNormalizer.Normalize(phoneInput);
        if (phone is null)
        {
            return OperationResult<OtpRequestResult>.Fail(
                ErrorKind.Validation,
                "Masukkan nomor HP yang valid.",
                new Dictionary<string, string> { ["Phone"] = "Masukkan nomor HP yang valid." });
        }

        if (string.IsNullOrWhiteSpace(bindingToken) || bindingToken.Length > 256)
        {
            return OperationResult<OtpRequestResult>.Fail(
                ErrorKind.Validation,
                "Sesi formulir tidak valid. Muat ulang halaman lalu coba lagi.");
        }

        RateLimitDecision decision;
        try
        {
            decision = await _rateLimiter.TryConsumeAsync(RateLimitKind.Request, phone, ipAddress, now, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("Rate limiter unavailable for OTP request ({ErrorType}).", ex.GetType().Name);
            return OperationResult<OtpRequestResult>.Fail(ErrorKind.Unavailable, GenericUnavailable);
        }

        if (!decision.Allowed)
        {
            return OperationResult<OtpRequestResult>.Fail(
                ErrorKind.TooManyRequests,
                $"Terlalu banyak permintaan kode. Coba lagi dalam {Math.Max(1, decision.RetryAfterSeconds)} detik.",
                retryAfterSeconds: Math.Max(1, decision.RetryAfterSeconds));
        }

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Phone == phone && u.IsActive, cancellationToken);
        var userId = user?.UserId;
        var bindingHash = _crypto.ComputeBindingHash(bindingToken);
        var challengeId = Guid.NewGuid();
        var code = SecureTokens.NewOtpCode();
        var expiresUtc = now.AddSeconds(BusinessLimits.OtpValiditySeconds);

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        if (expectedChallengeId is Guid expectedId)
        {
            var expectedChallenge = await _db.OtpChallenges
                .FirstOrDefaultAsync(c => c.ChallengeId == expectedId, cancellationToken);
            var expectedBinding = _crypto.ComputeBindingHash(bindingToken);
            if (expectedChallenge is null
                || expectedChallenge.Phone != phone
                || expectedChallenge.ConsumedUtc is not null
                || expectedChallenge.RevokedUtc is not null
                || !_crypto.FixedTimeEquals(expectedChallenge.BindingHash, expectedBinding))
            {
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();
                return OperationResult<OtpRequestResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
            }
        }

        // Challenge terbaru untuk browser + nomor yang sama menggantikan challenge lama.
        var activeForPhone = await _db.OtpChallenges
            .Where(c => c.Phone == phone && c.ConsumedUtc == null && c.RevokedUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var existing in activeForPhone)
        {
            if (_crypto.FixedTimeEquals(existing.BindingHash, bindingHash))
            {
                existing.RevokedUtc = now;
            }
        }

        var challenge = new OtpChallenge
        {
            ChallengeId = challengeId,
            Phone = phone,
            UserId = userId,
            BindingHash = bindingHash,
            CodeMac = _crypto.ComputeCodeMac(challengeId, phone, code),
            CreatedUtc = now,
            ExpiresUtc = expiresUtc,
            ConsumedUtc = null,
            RevokedUtc = null,
            Attempts = 0
        };
        _db.OtpChallenges.Add(challenge);

        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = userId,
            EventCode = "OTP_REQUESTED",
            ResourceType = "AUTH",
            ResourceId = null,
            Outcome = "SUCCESS",
            CorrelationId = correlationId,
            CreatedUtc = now,
            Detail = null
        });

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return OperationResult<OtpRequestResult>.Ok(
            new OtpRequestResult(challengeId, code, expiresUtc, PhoneNormalizer.Mask(phone)));
    }

    public async Task<OperationResult<OtpVerifyResult>> VerifyOtpAsync(
        Guid challengeId,
        string? codeInput,
        string? bindingToken,
        string? ipAddress,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var now = UtcNow();
        var code = codeInput?.Trim() ?? string.Empty;

        if (challengeId == Guid.Empty
            || !SecureTokens.IsValidOtpFormat(code)
            || string.IsNullOrWhiteSpace(bindingToken)
            || bindingToken.Length > 256)
        {
            return OperationResult<OtpVerifyResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
        }

        var challengePhone = await _db.OtpChallenges
            .AsNoTracking()
            .Where(c => c.ChallengeId == challengeId)
            .Select(c => c.Phone)
            .FirstOrDefaultAsync(cancellationToken);

        RateLimitDecision decision;
        try
        {
            decision = await _rateLimiter.TryConsumeAsync(RateLimitKind.Verify, challengePhone, ipAddress, now, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("Rate limiter unavailable for OTP verify ({ErrorType}).", ex.GetType().Name);
            return OperationResult<OtpVerifyResult>.Fail(ErrorKind.Unavailable, GenericUnavailable);
        }

        if (!decision.Allowed)
        {
            return OperationResult<OtpVerifyResult>.Fail(
                ErrorKind.TooManyRequests,
                $"Terlalu banyak percobaan verifikasi. Coba lagi dalam {Math.Max(1, decision.RetryAfterSeconds)} detik.",
                retryAfterSeconds: Math.Max(1, decision.RetryAfterSeconds));
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);
        var challenge = await _db.OtpChallenges.FirstOrDefaultAsync(c => c.ChallengeId == challengeId, cancellationToken);

        async Task<OperationResult<OtpVerifyResult>> FailAsync(
            string detail,
            bool incrementAttempts,
            bool audit = true)
        {
            if (incrementAttempts && challenge is not null && challenge.Attempts < BusinessLimits.OtpMaxAttempts)
            {
                challenge.Attempts = (short)(challenge.Attempts + 1);
            }

            if (audit)
            {
                _db.AuditEvents.Add(new AuditEvent
                {
                    ActorUserId = challenge?.UserId,
                    EventCode = "OTP_VERIFY_FAILED",
                    ResourceType = "AUTH",
                    ResourceId = null,
                    Outcome = "FAILURE",
                    CorrelationId = correlationId,
                    CreatedUtc = now,
                    Detail = detail
                });
            }

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _db.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex)
            {
                _logger?.LogWarning("OTP failure audit unavailable ({ErrorType}).", ex.GetType().Name);
                _db.ChangeTracker.Clear();
            }

            return OperationResult<OtpVerifyResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
        }

        if (challenge is null)
        {
            return await FailAsync("challenge_not_found", incrementAttempts: false);
        }

        var expectedBinding = _crypto.ComputeBindingHash(bindingToken);
        if (!_crypto.FixedTimeEquals(challenge.BindingHash, expectedBinding))
        {
            return await FailAsync("binding_mismatch", incrementAttempts: false);
        }

        if (challenge.ConsumedUtc is not null
            || challenge.RevokedUtc is not null
            || challenge.ExpiresUtc <= now
            || challenge.Attempts >= BusinessLimits.OtpMaxAttempts)
        {
            return await FailAsync("challenge_unavailable", incrementAttempts: false);
        }

        User? user = null;
        if (challenge.UserId.HasValue)
        {
            user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == challenge.UserId.Value, cancellationToken);
        }

        if (user is null || !user.IsActive)
        {
            // Dummy challenge untuk nomor tidak dikenal / user nonaktif tetap tidak pernah login.
            return await FailAsync("user_unavailable", incrementAttempts: true);
        }

        var expectedMac = _crypto.ComputeCodeMac(challenge.ChallengeId, challenge.Phone, code);
        if (!_crypto.FixedTimeEquals(challenge.CodeMac, expectedMac))
        {
            return await FailAsync("invalid_code", incrementAttempts: true);
        }

        challenge.ConsumedUtc = now;

        var otherChallenges = await _db.OtpChallenges
            .Where(c => c.Phone == challenge.Phone && c.ChallengeId != challenge.ChallengeId && c.ConsumedUtc == null && c.RevokedUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var other in otherChallenges)
        {
            other.RevokedUtc = now;
        }

        var sessionToken = SecureTokens.NewToken(32);
        var session = new Session
        {
            SessionKeyHash = _crypto.ComputeSessionHash(sessionToken),
            UserId = user.UserId,
            CreatedUtc = now,
            LastSeenUtc = now,
            AbsoluteExpiresUtc = now.AddHours(BusinessLimits.SessionAbsoluteHours),
            RevokedUtc = null
        };
        _db.Sessions.Add(session);

        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = user.UserId,
            EventCode = "LOGIN_SUCCESS",
            ResourceType = "AUTH",
            ResourceId = null,
            Outcome = "SUCCESS",
            CorrelationId = correlationId,
            CreatedUtc = now,
            Detail = null
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();
            return OperationResult<OtpVerifyResult>.Fail(ErrorKind.Validation, InputValidation.GenericOtpFailure);
        }
        catch (DbUpdateException ex)
        {
            _logger?.LogWarning("OTP success persistence failed ({ErrorType}).", ex.GetType().Name);
            _db.ChangeTracker.Clear();
            return OperationResult<OtpVerifyResult>.Fail(ErrorKind.Unavailable, GenericUnavailable);
        }

        return OperationResult<OtpVerifyResult>.Ok(new OtpVerifyResult(
            sessionToken,
            user.UserId,
            user.Role,
            user.DealerId,
            user.DisplayName,
            session.AbsoluteExpiresUtc));
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;
}
