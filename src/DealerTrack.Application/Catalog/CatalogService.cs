using DealerTrack.Application.Abstractions;
using DealerTrack.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace DealerTrack.Application.Catalog;

public sealed record ProductDto(long ProductId, string ProductCode, string ProductName, string Unit, string Description);

public sealed class CatalogService
{
    private readonly IDealerTrackDbContext _db;

    public CatalogService(IDealerTrackDbContext db)
    {
        _db = db;
    }

    public async Task<OperationResult<PagedResult<ProductDto>>> SearchAsync(
        string? rawQuery,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!InputValidation.TryNormalizeSearch(rawQuery, out var search, out var error))
        {
            return OperationResult<PagedResult<ProductDto>>.Fail(ErrorKind.Validation, error!);
        }

        var (normalizedPage, normalizedSize) = Paging.Normalize(page, pageSize);
        var query = _db.Products.AsNoTracking().Where(p => p.IsActive);
        if (search is not null)
        {
            var term = search.ToLowerInvariant();
            query = query.Where(p => p.ProductCode.ToLower().Contains(term) || p.ProductName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.ProductName)
            .ThenBy(p => p.ProductId)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Select(p => new ProductDto(p.ProductId, p.ProductCode, p.ProductName, p.Unit, p.Description))
            .ToListAsync(cancellationToken);

        return OperationResult<PagedResult<ProductDto>>.Ok(
            new PagedResult<ProductDto>(items, normalizedPage, normalizedSize, total));
    }

    public async Task<IReadOnlyList<ProductDto>> GetActiveProductsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.ProductName)
            .ThenBy(p => p.ProductId)
            .Take(BusinessLimits.MaxPageSize)
            .Select(p => new ProductDto(p.ProductId, p.ProductCode, p.ProductName, p.Unit, p.Description))
            .ToListAsync(cancellationToken);
    }
}
