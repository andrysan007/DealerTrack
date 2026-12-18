using System.Globalization;
using DealerTrack.Application.Catalog;
using DealerTrack.Application.Common;
using DealerTrack.Application.Orders;

namespace DealerTrack.Web.Models;

public sealed class LoginViewModel
{
    public string? Phone { get; set; }
    public string? ErrorMessage { get; set; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; set; } = new Dictionary<string, string>();
}

public sealed class OtpVerifyFormModel
{
    public Guid ChallengeId { get; set; }
    public string? Code { get; set; }
}

public sealed class OtpResendFormModel
{
    public Guid ChallengeId { get; set; }
}

public sealed class OtpChallengeViewModel
{
    public Guid ChallengeId { get; set; }
    public string? PhoneMasked { get; set; }
    public string? Code { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed class OrderItemFormRow
{
    public long? ProductId { get; set; }
    public int? Qty { get; set; }
}

public sealed class CreateOrderFormModel
{
    public Guid ClientRequestId { get; set; }
    public List<OrderItemFormRow> Items { get; set; } = new();
}

public sealed class OrderNewViewModel
{
    public Guid ClientRequestId { get; set; } = Guid.NewGuid();
    public string ShippingAddress { get; set; } = string.Empty;
    public IReadOnlyList<ProductOptionDto> Products { get; set; } = Array.Empty<ProductOptionDto>();
    public List<OrderItemFormRow> Items { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; set; } = new Dictionary<string, string>();
}

public sealed class CatalogViewModel
{
    public required PagedResult<ProductDto> Page { get; init; }
    public string? Q { get; init; }
    public required PagerModel Pager { get; init; }
}

public sealed class OrderListViewModel
{
    public required PagedResult<OrderListItemDto> Page { get; init; }
    public string? Q { get; init; }
    public string? Status { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public required PagerModel Pager { get; init; }
}

public sealed class OrderDetailViewModel
{
    public required OrderDetailDto Order { get; init; }
    public string? ErrorMessage { get; init; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; init; } = new Dictionary<string, string>();
    public ErrorKind? ErrorKind { get; init; }
    public string? Reason { get; init; }
    public string? TrackingNo { get; init; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage) || FieldErrors.Count > 0;
}

public sealed class PagerModel
{
    public string Path { get; init; } = "/";
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public IReadOnlyDictionary<string, string?> Query { get; init; } = new Dictionary<string, string?>();

    public string UrlFor(int page)
    {
        var pairs = new List<string>();
        foreach (var pair in Query)
        {
            if (!string.IsNullOrEmpty(pair.Value))
            {
                pairs.Add($"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}");
            }
        }

        pairs.Add("page=" + page.ToString(CultureInfo.InvariantCulture));
        return Path + "?" + string.Join("&", pairs);
    }
}

public sealed class ErrorPageViewModel
{
    public int StatusCode { get; init; }
    public string Title { get; init; } = "Terjadi kesalahan";
    public string Message { get; init; } = "Permintaan tidak dapat diproses.";
    public string CorrelationId { get; init; } = string.Empty;
}

public sealed class ValidationSummaryModel
{
    public string? Message { get; init; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; init; } = new Dictionary<string, string>();

    public bool HasErrors => !string.IsNullOrWhiteSpace(Message) || FieldErrors.Count > 0;
}
