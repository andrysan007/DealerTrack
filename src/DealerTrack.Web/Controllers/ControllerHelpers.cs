using System.Globalization;
using DealerTrack.Application.Common;
using DealerTrack.Application.Orders;
using DealerTrack.Web.Models;

namespace DealerTrack.Web.Controllers;

public static class ControllerHelpers
{
    public const int DefaultPageSize = 20;

    public static bool TryParseDate(string? raw, out DateOnly? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = parsed;
            return true;
        }

        return false;
    }

    public static PagerModel BuildPager(
        string path,
        int page,
        int pageSize,
        int totalPages,
        int totalCount,
        string? q = null,
        string? status = null,
        string? from = null,
        string? to = null,
        bool includeStatus = true)
    {
        var query = new Dictionary<string, string?>
        {
            ["q"] = q,
            ["from"] = from,
            ["to"] = to,
            ["pageSize"] = pageSize != DefaultPageSize ? pageSize.ToString(CultureInfo.InvariantCulture) : null
        };
        if (includeStatus)
        {
            query["status"] = status;
        }

        return new PagerModel
        {
            Path = path,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            TotalCount = totalCount,
            Query = query
        };
    }

    public static int MapFailureStatus(ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.TooManyRequests => StatusCodes.Status429TooManyRequests,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest
    };
}
