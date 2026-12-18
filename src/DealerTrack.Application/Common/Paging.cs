using System.Globalization;

namespace DealerTrack.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class Paging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedSize = pageSize <= 0
            ? BusinessLimits.DefaultPageSize
            : Math.Min(pageSize, BusinessLimits.MaxPageSize);
        return (normalizedPage, normalizedSize);
    }
}

public static class WibTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    private static readonly string[] MonthNames =
    {
        "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des"
    };

    public static DateTime ToWib(DateTime utc)
    {
        var normalized = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return normalized.Add(Offset);
    }

    public static DateTime StartOfDayUtc(DateOnly date) =>
        DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified) - Offset;

    public static DateTime EndOfDayExclusiveUtc(DateOnly date) =>
        DateTime.SpecifyKind(date.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified) - Offset;

    public static string FormatDateTime(DateTime utc)
    {
        var wib = ToWib(utc);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{wib.Day:00} {MonthNames[wib.Month - 1]} {wib.Year:0000} · {wib.Hour:00}:{wib.Minute:00} WIB");
    }

    public static string FormatDate(DateTime utc)
    {
        var wib = ToWib(utc);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{wib.Day:00} {MonthNames[wib.Month - 1]} {wib.Year:0000}");
    }

    public static string FormatShortDateTime(DateTime utc)
    {
        var wib = ToWib(utc);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{wib.Day:00}/{wib.Month:00}/{wib.Year:0000} {wib.Hour:00}:{wib.Minute:00}");
    }
}

public static class InputValidation
{
    public const string GenericOtpFailure = "Kode verifikasi tidak valid atau sudah kedaluwarsa. Minta kode baru untuk mencoba lagi.";

    public static bool TryNormalizeSearch(string? raw, out string? normalized, out string? error)
    {
        normalized = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > BusinessLimits.MaxSearchLength)
        {
            error = $"Kata kunci maksimal {BusinessLimits.MaxSearchLength} karakter.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryParseStatusFilter(string? raw, out OrderStatus? status, out string? error)
    {
        status = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var candidate = raw.Trim().ToUpperInvariant();
        if (!OrderStatusCodes.TryParse(candidate, out var parsed))
        {
            error = "Filter status tidak valid.";
            return false;
        }

        status = parsed;
        return true;
    }

    public static bool TryNormalizeTracking(string? raw, out string? trackingNo, out string? error)
    {
        trackingNo = TrackingNumber.Normalize(raw);
        error = null;
        if (trackingNo is null)
        {
            error = "Format resi simulasi harus SIM- diikuti 6-20 huruf atau angka.";
            return false;
        }

        return true;
    }
}
