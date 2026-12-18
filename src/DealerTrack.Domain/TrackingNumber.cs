using System.Text.RegularExpressions;

namespace DealerTrack.Domain;

public static class TrackingNumber
{
    private static readonly Regex Pattern = new(
        "^SIM-[A-Z0-9]{6,20}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        if (input.Length > 80)
        {
            return null;
        }

        var normalized = input.Trim().ToUpperInvariant();
        return Pattern.IsMatch(normalized) ? normalized : null;
    }
}
