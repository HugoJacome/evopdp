using EvoPdp.Application.Abstractions;
using EvoPdp.Shared;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Application.Catalogs;

public sealed class CatalogQueries(IAppDbContext db)
{
    public async Task<IReadOnlyList<CatalogItemDto>> ListAsync(string? catalog, CancellationToken ct)
    {
        var q = db.CatalogItems.AsNoTracking();
        if (!string.IsNullOrEmpty(catalog))
        {
            q = q.Where(c => c.Catalog == catalog);
        }

        return await q.OrderBy(c => c.Catalog).ThenBy(c => c.SortOrder).ThenBy(c => c.Code)
            .Select(c => new CatalogItemDto(c.Id, c.Catalog, c.Code, c.Name, c.IsSensitive, c.IsSystem))
            .ToListAsync(ct);
    }
}
