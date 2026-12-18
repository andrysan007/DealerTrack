using System.Net;
using System.Text.RegularExpressions;
using DealerTrack.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace DealerTrack.IntegrationTests;

public sealed class EndToEndFlowTests : IDisposable
{
    private readonly DealerTrackTestFactory _factory = new(simulationEnabled: true);

    public void Dispose()
    {
        _factory.Dispose();
        Environment.SetEnvironmentVariable("Simulation__Enabled", "false");
    }

    [Fact]
    public async Task LoginPage_RendersSecurityHeaders_AndNoInlineScripts()
    {
        using var client = _factory.CreateHttpsClient();
        var response = await client.GetAsync("/auth/login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Masuk ke DealerTrack", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick=", html, StringComparison.OrdinalIgnoreCase);

        Assert.True(response.Headers.TryGetValues("Content-Security-Policy", out var csp));
        var cspValue = string.Join(";", csp);
        Assert.Contains("default-src 'self'", cspValue);
        Assert.DoesNotContain("unsafe-inline", cspValue);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.True(response.Headers.Contains("X-Correlation-ID"));
    }

    [Fact]
    public async Task Unauthenticated_ProtectedRequests_RedirectOr401_AndForbiddenRoleGets403Audit()
    {
        using var anonymous = _factory.CreateHttpsClient();
        var get = await anonymous.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
        Assert.Equal("/auth/login", get.Headers.Location?.ToString());

        var post = await anonymous.PostAsync("/sales/orders/1/process", new FormUrlEncodedContent(new Dictionary<string, string> { ["rowVersion"] = "x" }));
        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);

        using var dealer = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(dealer, "+12025550101");
        var forbidden = await dealer.GetAsync("/sales/inbox");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DealerTrack.Infrastructure.Persistence.DealerTrackDbContext>();
        Assert.True(await db.AuditEvents.AnyAsync(a => a.EventCode == "ACCESS_DENIED" && a.ActorUserId == 10 && a.Outcome == "DENIED"));
    }

    [Fact]
    public async Task OtpLogin_InvalidCodeReturns400Generic_AndValidCodeCreatesSessionWithNoStore()
    {
        using var client = _factory.CreateHttpsClient();
        var login = await client.GetAsync("/auth/login");
        var loginHtml = await login.Content.ReadAsStringAsync();
        var token = HttpTestHelpers.ExtractAntiforgery(loginHtml);

        var request = await HttpTestHelpers.PostFormAsync(client, "/auth/otp/request", new Dictionary<string, string>
        {
            ["Phone"] = "+12025550101"
        }, token);
        Assert.Equal(HttpStatusCode.OK, request.StatusCode);
        var challengeHtml = await request.Content.ReadAsStringAsync();
        var code = HttpTestHelpers.ExtractOtpCode(challengeHtml);
        var challengeId = HttpTestHelpers.ExtractInputValue(challengeHtml, "ChallengeId");
        var verifyToken = HttpTestHelpers.ExtractAntiforgery(challengeHtml);
        Assert.Contains("no-store", request.Headers.CacheControl?.ToString());

        var wrongCode = code == "000000" ? "111111" : "000000";
        var invalid = await HttpTestHelpers.PostFormAsync(client, "/auth/otp/verify", new Dictionary<string, string>
        {
            ["ChallengeId"] = challengeId,
            ["Code"] = wrongCode
        }, verifyToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidHtml = await invalid.Content.ReadAsStringAsync();
        Assert.Contains("Kode verifikasi tidak valid atau sudah kedaluwarsa", invalidHtml);
        Assert.DoesNotContain(code, invalidHtml);
        Assert.False(string.IsNullOrEmpty(challengeHtml) ? false : invalidHtml.Contains(challengeId + "|" + code));

        var verifyAgainToken = HttpTestHelpers.ExtractAntiforgery(invalidHtml);
        var valid = await HttpTestHelpers.PostFormAsync(client, "/auth/otp/verify", new Dictionary<string, string>
        {
            ["ChallengeId"] = challengeId,
            ["Code"] = code
        }, verifyAgainToken);
        Assert.Equal(HttpStatusCode.SeeOther, valid.StatusCode);
        Assert.Equal("/dashboard", valid.Headers.Location?.ToString());

        var dashboard = await client.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var dashboardHtml = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains("Dashboard Dealer", dashboardHtml);
        Assert.Contains("Dealer Demo A", dashboardHtml);
        Assert.Contains("no-store", dashboard.Headers.CacheControl?.ToString());

        // Antiforgery token missing on POST must be rejected with 400.
        var noToken = await client.PostAsync("/auth/logout", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        // Logout form token from dashboard layout.
        var logoutToken = HttpTestHelpers.ExtractAntiforgery(dashboardHtml);
        var logout = await HttpTestHelpers.PostFormAsync(client, "/auth/logout", new Dictionary<string, string>(), logoutToken);
        Assert.Equal(HttpStatusCode.SeeOther, logout.StatusCode);
        Assert.Equal("/auth/login", logout.Headers.Location?.ToString());

        var afterLogout = await client.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode);
    }

    [Fact]
    public async Task OtpResend_IsAntiforgeryProtectedAndBoundToTheRequestingBrowser()
    {
        using var owner = _factory.CreateHttpsClient();
        var login = await owner.GetAsync("/auth/login");
        var loginHtml = await login.Content.ReadAsStringAsync();
        var request = await HttpTestHelpers.PostFormAsync(owner, "/auth/otp/request", new Dictionary<string, string>
        {
            ["Phone"] = "+12025550101"
        }, HttpTestHelpers.ExtractAntiforgery(loginHtml));
        Assert.Equal(HttpStatusCode.OK, request.StatusCode);
        var firstHtml = await request.Content.ReadAsStringAsync();
        var firstChallengeId = HttpTestHelpers.ExtractInputValue(firstHtml, "ChallengeId");
        var firstCode = HttpTestHelpers.ExtractOtpCode(firstHtml);
        var firstToken = HttpTestHelpers.ExtractAntiforgery(firstHtml);
        Assert.Contains("action=\"/auth/otp/resend\"", firstHtml);
        Assert.Contains("Kirim ulang kode", firstHtml);

        using var noAntiforgery = await owner.PostAsync(
            "/auth/otp/resend",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["ChallengeId"] = firstChallengeId }));
        Assert.Equal(HttpStatusCode.BadRequest, noAntiforgery.StatusCode);

        var resend = await HttpTestHelpers.PostFormAsync(owner, "/auth/otp/resend", new Dictionary<string, string>
        {
            ["ChallengeId"] = firstChallengeId
        }, firstToken);
        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);
        Assert.Contains("no-store", resend.Headers.CacheControl?.ToString());
        var resentHtml = await resend.Content.ReadAsStringAsync();
        var resentChallengeId = HttpTestHelpers.ExtractInputValue(resentHtml, "ChallengeId");
        var resentCode = HttpTestHelpers.ExtractOtpCode(resentHtml);
        var resentToken = HttpTestHelpers.ExtractAntiforgery(resentHtml);
        Assert.NotEqual(firstChallengeId, resentChallengeId);
        Assert.Matches("^[0-9]{6}$", resentCode);

        using var otherBrowser = _factory.CreateHttpsClient();
        var otherLogin = await otherBrowser.GetAsync("/auth/login");
        var foreignResend = await HttpTestHelpers.PostFormAsync(
            otherBrowser,
            "/auth/otp/resend",
            new Dictionary<string, string> { ["ChallengeId"] = HttpTestHelpers.ExtractInputValue(resentHtml, "ChallengeId") },
            HttpTestHelpers.ExtractAntiforgery(await otherLogin.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.BadRequest, foreignResend.StatusCode);
        Assert.Contains("no-store", foreignResend.Headers.CacheControl?.ToString());
        var foreignHtml = await foreignResend.Content.ReadAsStringAsync();
        Assert.DoesNotContain("class=\"otp-code\"", foreignHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Kode verifikasi tidak valid atau sudah kedaluwarsa", foreignHtml);

        var staleVerify = await HttpTestHelpers.PostFormAsync(owner, "/auth/otp/verify", new Dictionary<string, string>
        {
            ["ChallengeId"] = firstChallengeId,
            ["Code"] = firstCode
        }, resentToken);
        Assert.Equal(HttpStatusCode.BadRequest, staleVerify.StatusCode);
        var staleHtml = await staleVerify.Content.ReadAsStringAsync();
        Assert.Contains("Kode verifikasi tidak valid atau sudah kedaluwarsa", staleHtml);

        var verifyResent = await HttpTestHelpers.PostFormAsync(owner, "/auth/otp/verify", new Dictionary<string, string>
        {
            ["ChallengeId"] = resentChallengeId,
            ["Code"] = resentCode
        }, HttpTestHelpers.ExtractAntiforgery(staleHtml));
        Assert.Equal(HttpStatusCode.SeeOther, verifyResent.StatusCode);
        Assert.Equal("/dashboard", verifyResent.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Overposting_AndOrderOwnership_AreEnforced_OnDealerRoutes()
    {
        using var dealerA = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(dealerA, "+12025550101");
        var formPage = await dealerA.GetAsync("/dealer/orders/new");
        Assert.Equal(HttpStatusCode.OK, formPage.StatusCode);
        var formHtml = await formPage.Content.ReadAsStringAsync();
        var token = HttpTestHelpers.ExtractAntiforgery(formHtml);
        var requestId = HttpTestHelpers.ExtractInputValue(formHtml, "ClientRequestId");

        var create = await HttpTestHelpers.PostFormAsync(dealerA, "/dealer/orders", new Dictionary<string, string>
        {
            ["ClientRequestId"] = requestId,
            ["Items[0].ProductId"] = "100",
            ["Items[0].Qty"] = "2",
            ["Items[1].ProductId"] = "102",
            ["Items[1].Qty"] = "",
            ["DealerId"] = "2",
            ["Status"] = "DELIVERED",
            ["TotalQty"] = "999"
        }, token);
        Assert.Equal(HttpStatusCode.SeeOther, create.StatusCode);
        var location = create.Headers.Location!.ToString();
        Assert.Matches("^/dealer/orders/[0-9]+$", location);

        var detail = await dealerA.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var detailHtml = await detail.Content.ReadAsStringAsync();
        Assert.Contains("Dealer Aurora Simulasi", detailHtml);
        Assert.Contains("Blok Simulasi A-01, Kota Latihan", detailHtml);
        Assert.Contains("Pesanan Masuk", detailHtml);
        Assert.DoesNotContain("Blok Simulasi B-02", detailHtml);

        using var dealerB = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(dealerB, "+12025550102");
        var foreign = await dealerB.GetAsync(location);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        var inactiveOnly = await HttpTestHelpers.PostFormAsync(dealerA, "/dealer/orders", new Dictionary<string, string>
        {
            ["ClientRequestId"] = Guid.NewGuid().ToString(),
            ["Items[0].ProductId"] = "102",
            ["Items[0].Qty"] = "1"
        }, token);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveOnly.StatusCode);
    }

    [Fact]
    public async Task FullOrderWorkflow_ThroughHttpForAllRoles()
    {
        using var dealerA = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(dealerA, "+12025550101");

        string CreateOrderForm(string html) => HttpTestHelpers.ExtractInputValue(html, "ClientRequestId");

        var newPage = await dealerA.GetAsync("/dealer/orders/new");
        var newHtml = await newPage.Content.ReadAsStringAsync();
        var createToken = HttpTestHelpers.ExtractAntiforgery(newHtml);
        var create = await HttpTestHelpers.PostFormAsync(dealerA, "/dealer/orders", new Dictionary<string, string>
        {
            ["ClientRequestId"] = CreateOrderForm(newHtml),
            ["Items[0].ProductId"] = "100",
            ["Items[0].Qty"] = "2",
            ["Items[1].ProductId"] = "101",
            ["Items[1].Qty"] = "3"
        }, createToken);
        Assert.Equal(HttpStatusCode.SeeOther, create.StatusCode);
        var orderPath = create.Headers.Location!.ToString();
        var orderId = orderPath.Split('/').Last();

        using var sales = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(sales, "+12025550103");
        var inbox = await sales.GetAsync("/sales/inbox");
        Assert.Equal(HttpStatusCode.OK, inbox.StatusCode);
        var inboxHtml = await inbox.Content.ReadAsStringAsync();
        Assert.Contains($"/sales/orders/{orderId}", inboxHtml);

        var salesDetail = await sales.GetAsync($"/sales/orders/{orderId}");
        Assert.Equal(HttpStatusCode.OK, salesDetail.StatusCode);
        var salesHtml = await salesDetail.Content.ReadAsStringAsync();
        Assert.Contains("Mulai Proses", salesHtml);
        var salesToken = HttpTestHelpers.ExtractAntiforgery(salesHtml);
        var rv = HttpTestHelpers.ExtractInputValue(salesHtml, "rowVersion");

        var process = await HttpTestHelpers.PostFormAsync(sales, $"/sales/orders/{orderId}/process", new Dictionary<string, string>
        {
            ["rowVersion"] = rv
        }, salesToken);
        Assert.Equal(HttpStatusCode.SeeOther, process.StatusCode);

        salesDetail = await sales.GetAsync($"/sales/orders/{orderId}");
        salesHtml = await salesDetail.Content.ReadAsStringAsync();
        Assert.Contains("Diproses", salesHtml);
        Assert.Contains("Serahkan ke Gudang", salesHtml);
        salesToken = HttpTestHelpers.ExtractAntiforgery(salesHtml);
        rv = HttpTestHelpers.ExtractInputValue(salesHtml, "rowVersion");
        var handoff = await HttpTestHelpers.PostFormAsync(sales, $"/sales/orders/{orderId}/handoff", new Dictionary<string, string>
        {
            ["rowVersion"] = rv
        }, salesToken);
        Assert.Equal(HttpStatusCode.SeeOther, handoff.StatusCode);

        using var warehouse = _factory.CreateHttpsClient();
        await HttpTestHelpers.LoginAsync(warehouse, "+12025550105");
        var queue = await warehouse.GetAsync("/warehouse/queue");
        Assert.Equal(HttpStatusCode.OK, queue.StatusCode);
        Assert.Contains(orderPath.Replace("/dealer/orders/", "/warehouse/orders/"), await queue.Content.ReadAsStringAsync());

        var whDetail = await warehouse.GetAsync($"/warehouse/orders/{orderId}");
        Assert.Equal(HttpStatusCode.OK, whDetail.StatusCode);
        var whHtml = await whDetail.Content.ReadAsStringAsync();
        Assert.Contains("Tandai Dikemas", whHtml);
        var whToken = HttpTestHelpers.ExtractAntiforgery(whHtml);
        rv = HttpTestHelpers.ExtractInputValue(whHtml, "rowVersion");
        var pack = await HttpTestHelpers.PostFormAsync(warehouse, $"/warehouse/orders/{orderId}/pack", new Dictionary<string, string>
        {
            ["rowVersion"] = rv
        }, whToken);
        Assert.Equal(HttpStatusCode.SeeOther, pack.StatusCode);

        whDetail = await warehouse.GetAsync($"/warehouse/orders/{orderId}");
        whHtml = await whDetail.Content.ReadAsStringAsync();
        Assert.Contains("Tandai Dikirim", whHtml);
        whToken = HttpTestHelpers.ExtractAntiforgery(whHtml);
        rv = HttpTestHelpers.ExtractInputValue(whHtml, "rowVersion");
        var badShip = await HttpTestHelpers.PostFormAsync(warehouse, $"/warehouse/orders/{orderId}/ship", new Dictionary<string, string>
        {
            ["rowVersion"] = rv,
            ["trackingNo"] = "invalid"
        }, whToken);
        Assert.Equal(HttpStatusCode.BadRequest, badShip.StatusCode);
        var badShipHtml = await badShip.Content.ReadAsStringAsync();
        Assert.Contains("Format resi simulasi", badShipHtml);

        var shipToken = HttpTestHelpers.ExtractAntiforgery(badShipHtml);
        var shippingId = "SIM-HTTP" + orderId.PadLeft(4, '0');
        var ship = await HttpTestHelpers.PostFormAsync(warehouse, $"/warehouse/orders/{orderId}/ship", new Dictionary<string, string>
        {
            ["rowVersion"] = rv,
            ["trackingNo"] = shippingId
        }, shipToken);
        Assert.Equal(HttpStatusCode.SeeOther, ship.StatusCode);

        whDetail = await warehouse.GetAsync($"/warehouse/orders/{orderId}");
        whHtml = await whDetail.Content.ReadAsStringAsync();
        Assert.Contains("Konfirmasi Diterima", whHtml);
        Assert.Contains(shippingId, whHtml);
        whToken = HttpTestHelpers.ExtractAntiforgery(whHtml);
        rv = HttpTestHelpers.ExtractInputValue(whHtml, "rowVersion");
        var deliver = await HttpTestHelpers.PostFormAsync(warehouse, $"/warehouse/orders/{orderId}/deliver", new Dictionary<string, string>
        {
            ["rowVersion"] = rv
        }, whToken);
        Assert.Equal(HttpStatusCode.SeeOther, deliver.StatusCode);

        var finalWarehouse = await warehouse.GetAsync($"/warehouse/orders/{orderId}");
        var finalWhHtml = await finalWarehouse.Content.ReadAsStringAsync();
        Assert.Contains("Selesai", finalWhHtml);
        Assert.Contains(shippingId, finalWhHtml);

        var shipments = await warehouse.GetAsync("/warehouse/shipments?q=" + Uri.EscapeDataString(shippingId));
        Assert.Equal(HttpStatusCode.OK, shipments.StatusCode);
        Assert.Contains(shippingId, await shipments.Content.ReadAsStringAsync());

        var dealerFinal = await dealerA.GetAsync(orderPath);
        Assert.Equal(HttpStatusCode.OK, dealerFinal.StatusCode);
        var dealerHtml = await dealerFinal.Content.ReadAsStringAsync();
        Assert.Contains("Selesai", dealerHtml);
        Assert.Contains(shippingId, dealerHtml);

        // Stale rowVersion after delivered must conflict (409) for warehouse attempt to pack.
        var stale = await HttpTestHelpers.PostFormAsync(warehouse, $"/warehouse/orders/{orderId}/pack", new Dictionary<string, string>
        {
            ["rowVersion"] = rv
        }, whToken);
        Assert.True(stale.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound);

        // Wrong role accessing warehouse detail is forbidden.
        var dealerWarehouse = await dealerA.GetAsync($"/warehouse/orders/{orderId}");
        Assert.Equal(HttpStatusCode.Forbidden, dealerWarehouse.StatusCode);
    }

    [Fact]
    public async Task SimulationOff_Returns404ForAuthRoutes_AndDoesNotRevealSimulation()
    {
        using var disabled = new DealerTrackTestFactory(simulationEnabled: false);
        using var client = disabled.CreateHttpsClient();
        var login = await client.GetAsync("/auth/login");
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
        var request = await client.PostAsync("/auth/otp/request", new FormUrlEncodedContent(new Dictionary<string, string> { ["Phone"] = "+12025550101" }));
        Assert.Equal(HttpStatusCode.NotFound, request.StatusCode);
    }
}
