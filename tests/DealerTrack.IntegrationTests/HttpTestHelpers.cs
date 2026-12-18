using System.Net;
using System.Text.RegularExpressions;

namespace DealerTrack.IntegrationTests;

internal static class HttpTestHelpers
{
    private static readonly Regex TokenRegex = new(
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex InputRegexTemplate = new(
        "name=\"{0}\"[^>]*value=\"([^\"]*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex OtpCodeRegex = new(
        "class=\"otp-code\"[^>]*>([0-9]{6})<",
        RegexOptions.Compiled);

    public static string ExtractAntiforgery(string html)
    {
        var match = TokenRegex.Match(html);
        Assert.True(match.Success, "Antiforgery token not found in HTML.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    public static string ExtractInputValue(string html, string name)
    {
        var regex = new Regex(string.Format(InputRegexTemplate.ToString(), Regex.Escape(name)), RegexOptions.Compiled | RegexOptions.IgnoreCase);
        var match = regex.Match(html);
        Assert.True(match.Success, $"Hidden input '{name}' not found in HTML.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    public static string ExtractOtpCode(string html)
    {
        var match = OtpCodeRegex.Match(html);
        Assert.True(match.Success, "OTP code panel not found in HTML.");
        return match.Groups[1].Value;
    }

    public static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        return response;
    }

    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, IDictionary<string, string> form, string? antiforgeryToken = null)
    {
        var fields = new List<KeyValuePair<string, string>>(form.Select(kv => new KeyValuePair<string, string>(kv.Key, kv.Value)));
        if (antiforgeryToken is not null)
        {
            fields.Add(new KeyValuePair<string, string>("__RequestVerificationToken", antiforgeryToken));
        }

        using var content = new FormUrlEncodedContent(fields);
        return await client.PostAsync(path, content);
    }

    public static async Task<string> LoginAsync(HttpClient client, string phone)
    {
        var loginPage = await client.GetAsync("/auth/login");
        Assert.Equal(HttpStatusCode.OK, loginPage.StatusCode);
        var loginHtml = await loginPage.Content.ReadAsStringAsync();
        var loginToken = ExtractAntiforgery(loginHtml);

        var requestResponse = await PostFormAsync(client, "/auth/otp/request", new Dictionary<string, string>
        {
            ["Phone"] = phone
        }, loginToken);
        Assert.Equal(HttpStatusCode.OK, requestResponse.StatusCode);
        var challengeHtml = await requestResponse.Content.ReadAsStringAsync();
        var code = ExtractOtpCode(challengeHtml);
        var challengeId = ExtractInputValue(challengeHtml, "ChallengeId");
        var verifyToken = ExtractAntiforgery(challengeHtml);

        var verifyResponse = await PostFormAsync(client, "/auth/otp/verify", new Dictionary<string, string>
        {
            ["ChallengeId"] = challengeId,
            ["Code"] = code
        }, verifyToken);
        Assert.Equal(HttpStatusCode.SeeOther, verifyResponse.StatusCode);
        Assert.Equal("/dashboard", verifyResponse.Headers.Location?.ToString());
        return challengeId;
    }
}
