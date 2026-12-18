using DealerTrack.Application.Security;
using DealerTrack.Domain;
using DealerTrack.Infrastructure.Security;

namespace DealerTrack.UnitTests;

public sealed class DomainAndSecurityTests
{
    [Theory]
    [InlineData("+1 (202) 555-0101", "+12025550101")]
    [InlineData("  +12025550101  ", "+12025550101")]
    [InlineData("0012025550101", "+12025550101")]
    [InlineData("12025550101", "+12025550101")]
    [InlineData("+1.202.555.0101", "+12025550101")]
    public void PhoneNormalizer_Accepts_Fictitious_Formats(string input, string expected)
    {
        Assert.Equal(expected, PhoneNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("+0123456789")]
    [InlineData("+12345")]
    [InlineData("+1234567890123456")]
    [InlineData("+12025550101;DROP TABLE")]
    [InlineData("1+2025550101")]
    public void PhoneNormalizer_Rejects_Invalid_Input(string? input)
    {
        Assert.Null(PhoneNormalizer.Normalize(input));
    }

    [Fact]
    public void PhoneNormalizer_Mask_Hides_Middle_Digits()
    {
        var masked = PhoneNormalizer.Mask("+12025550101");
        Assert.StartsWith("+1", masked);
        Assert.EndsWith("0101", masked);
        Assert.Contains('*', masked);
        Assert.DoesNotContain("202555", masked);
    }

    [Fact]
    public void SecureTokens_Generate_Unique_Base64Url_And_Six_Digit_Otp()
    {
        var tokens = Enumerable.Range(0, 50).Select(_ => SecureTokens.NewToken(32)).ToList();
        Assert.Equal(50, tokens.Distinct().Count());
        Assert.All(tokens, t => Assert.DoesNotContain('+', t));
        Assert.All(tokens, t => Assert.DoesNotContain('/', t));
        Assert.All(tokens, t => Assert.DoesNotContain('=', t));

        for (var i = 0; i < 200; i++)
        {
            var code = SecureTokens.NewOtpCode();
            Assert.True(SecureTokens.IsValidOtpFormat(code));
        }
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData("000000", true)]
    [InlineData("12345", false)]
    [InlineData("12345a", false)]
    [InlineData("1234567", false)]
    [InlineData(null, false)]
    public void OtpFormat_Is_Strictly_Six_Digits(string? code, bool expected)
    {
        Assert.Equal(expected, SecureTokens.IsValidOtpFormat(code));
    }

    [Theory]
    [InlineData("SIM-ABC123", "SIM-ABC123")]
    [InlineData(" sim-abc123 ", "SIM-ABC123")]
    [InlineData("SIM-DEMO001", "SIM-DEMO001")]
    public void TrackingNumber_Normalizes_Valid(string raw, string expected)
    {
        Assert.Equal(expected, TrackingNumber.Normalize(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SIM-")]
    [InlineData("SIM-12345")]
    [InlineData("ABC-123456")]
    [InlineData("SIM-123456789012345678901")]
    [InlineData("SIM-ABC 123")]
    public void TrackingNumber_Rejects_Invalid(string? raw)
    {
        Assert.Null(TrackingNumber.Normalize(raw));
    }

    [Theory]
    [InlineData(OrderStatus.Submitted, OrderCommand.StartProcessing, OrderStatus.Processing)]
    [InlineData(OrderStatus.Processing, OrderCommand.Handoff, OrderStatus.ReadyForFulfillment)]
    [InlineData(OrderStatus.Submitted, OrderCommand.Reject, OrderStatus.Rejected)]
    [InlineData(OrderStatus.Processing, OrderCommand.Reject, OrderStatus.Rejected)]
    [InlineData(OrderStatus.ReadyForFulfillment, OrderCommand.Pack, OrderStatus.Packing)]
    [InlineData(OrderStatus.Packing, OrderCommand.Ship, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Shipped, OrderCommand.Deliver, OrderStatus.Delivered)]
    public void Workflow_Allows_Valid_Transitions(OrderStatus from, OrderCommand command, OrderStatus expected)
    {
        Assert.Equal(expected, OrderWorkflow.GetNextStatus(from, command));
    }

    [Theory]
    [InlineData(OrderStatus.Submitted, OrderCommand.Pack)]
    [InlineData(OrderStatus.Submitted, OrderCommand.Handoff)]
    [InlineData(OrderStatus.Submitted, OrderCommand.Ship)]
    [InlineData(OrderStatus.Processing, OrderCommand.StartProcessing)]
    [InlineData(OrderStatus.ReadyForFulfillment, OrderCommand.Ship)]
    [InlineData(OrderStatus.Delivered, OrderCommand.Reject)]
    [InlineData(OrderStatus.Rejected, OrderCommand.StartProcessing)]
    [InlineData(OrderStatus.Shipped, OrderCommand.Ship)]
    public void Workflow_Rejects_Invalid_Transitions(OrderStatus from, OrderCommand command)
    {
        Assert.Null(OrderWorkflow.GetNextStatus(from, command));
    }

    [Theory]
    [InlineData(UserRole.SalesAdmin, OrderCommand.StartProcessing, true)]
    [InlineData(UserRole.SalesAdmin, OrderCommand.Handoff, true)]
    [InlineData(UserRole.SalesAdmin, OrderCommand.Reject, true)]
    [InlineData(UserRole.SalesAdmin, OrderCommand.Pack, false)]
    [InlineData(UserRole.Warehouse, OrderCommand.Pack, true)]
    [InlineData(UserRole.Warehouse, OrderCommand.Ship, true)]
    [InlineData(UserRole.Warehouse, OrderCommand.Deliver, true)]
    [InlineData(UserRole.Warehouse, OrderCommand.Reject, false)]
    [InlineData(UserRole.Dealer, OrderCommand.StartProcessing, false)]
    [InlineData(UserRole.Dealer, OrderCommand.Pack, false)]
    public void Workflow_Enforces_Role_Command_Matrix(UserRole role, OrderCommand command, bool expected)
    {
        Assert.Equal(expected, OrderWorkflow.CanExecute(role, command));
    }

    [Fact]
    public void Status_Labels_And_Warehouse_Visibility()
    {
        Assert.Equal("Pesanan Masuk", OrderStatus.Submitted.ToLabel());
        Assert.Equal("Diproses", OrderStatus.Processing.ToLabel());
        Assert.Equal("Siap Gudang", OrderStatus.ReadyForFulfillment.ToLabel());
        Assert.Equal("Dikemas", OrderStatus.Packing.ToLabel());
        Assert.Equal("Dikirim", OrderStatus.Shipped.ToLabel());
        Assert.Equal("Selesai", OrderStatus.Delivered.ToLabel());
        Assert.Equal("Ditolak", OrderStatus.Rejected.ToLabel());
        Assert.True(OrderStatus.Delivered.IsTerminal());
        Assert.True(OrderStatus.Rejected.IsTerminal());
        Assert.False(OrderStatus.Submitted.IsTerminal());
        Assert.True(OrderStatus.ReadyForFulfillment.IsWarehouseVisible());
        Assert.False(OrderStatus.Processing.IsWarehouseVisible());
    }

    [Fact]
    public void OrderNumber_Is_Prefixed_And_Within_Column_Length()
    {
        var no = OrderNumberGenerator.NewOrderNumber();
        Assert.StartsWith("DT-", no);
        Assert.True(no.Length <= BusinessLimits.OrderNoMaxLength);
        Assert.NotEqual(no, OrderNumberGenerator.NewOrderNumber());
    }

    [Fact]
    public void RateLimit_Request_Cooldown_And_Phone_Window()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        var decision = RateLimitPolicy.Decide(
            RateLimitKind.Request,
            now,
            new[] { now.AddSeconds(-20) },
            Array.Empty<DateTime>(),
            Array.Empty<DateTime>());
        Assert.False(decision.Allowed);
        Assert.Equal("PHONE_COOLDOWN", decision.Scope);
        Assert.Equal(40, decision.RetryAfterSeconds);

        var allowed = RateLimitPolicy.Decide(
            RateLimitKind.Request,
            now,
            new[] { now.AddSeconds(-61) },
            Array.Empty<DateTime>(),
            Array.Empty<DateTime>());
        Assert.True(allowed.Allowed);

        var five = Enumerable.Range(0, 5).Select(i => now.AddMinutes(-10).AddMinutes(i)).ToList();
        var blocked = RateLimitPolicy.Decide(RateLimitKind.Request, now, five, Array.Empty<DateTime>(), Array.Empty<DateTime>());
        Assert.False(blocked.Allowed);
        Assert.Equal("PHONE", blocked.Scope);
        Assert.True(blocked.RetryAfterSeconds > 40);
    }

    [Fact]
    public void RateLimit_Verify_Enforces_Ip_And_Global_Limits()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        var ipEvents = Enumerable.Range(0, 60).Select(i => now.AddSeconds(-i)).ToList();
        var ipDecision = RateLimitPolicy.Decide(RateLimitKind.Verify, now, Array.Empty<DateTime>(), ipEvents, Array.Empty<DateTime>());
        Assert.False(ipDecision.Allowed);
        Assert.Equal("IP", ipDecision.Scope);

        var globalEvents = Enumerable.Range(0, 200).Select(i => now.AddMinutes(-5)).ToList();
        var globalDecision = RateLimitPolicy.Decide(RateLimitKind.Verify, now, Array.Empty<DateTime>(), Array.Empty<DateTime>(), globalEvents);
        Assert.False(globalDecision.Allowed);
        Assert.Equal("GLOBAL", globalDecision.Scope);
    }

    [Fact]
    public void OtpCrypto_Produces_Stable_Keyed_Mac_And_Independent_Keys()
    {
        var crypto = TestDb.Crypto();
        var id = Guid.NewGuid();
        var first = crypto.ComputeCodeMac(id, "+12025550101", "123456");
        var second = crypto.ComputeCodeMac(id, "+12025550101", "123456");
        var otherCode = crypto.ComputeCodeMac(id, "+12025550101", "123457");
        var otherPhone = crypto.ComputeCodeMac(id, "+12025550102", "123456");

        Assert.Equal(32, first.Length);
        Assert.True(crypto.FixedTimeEquals(first, second));
        Assert.False(crypto.FixedTimeEquals(first, otherCode));
        Assert.False(crypto.FixedTimeEquals(first, otherPhone));
        Assert.False(crypto.FixedTimeEquals(first, crypto.ComputeBindingHash("123456")));
        Assert.False(crypto.FixedTimeEquals(crypto.ComputeRateKey("phone", "+12025550101"), crypto.ComputeRateKey("ip", "+12025550101")));
    }

    [Fact]
    public void OtpCrypto_Rejects_Missing_Or_Short_Keys()
    {
        var empty = new TestConfiguration(new Dictionary<string, string?>());
        Assert.Throws<InvalidOperationException>(() => new OtpCrypto(empty));

        var shortKey = new TestConfiguration(new Dictionary<string, string?>
        {
            ["Security:OtpHmacKey"] = Convert.ToBase64String(new byte[16]),
            ["Security:RateLimitHmacKey"] = TestKeys.RateKey
        });
        Assert.Throws<InvalidOperationException>(() => new OtpCrypto(shortKey));
    }
}
