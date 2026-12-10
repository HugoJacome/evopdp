using EvoPdp.Application.Abstractions;
using EvoPdp.Shared;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Application.Audit;

public sealed record AuditFilter(string? Module, string? Action, Guid? UserId, DateTime? FromUtc, DateTime? ToUtc);

public sealed class AuditQueries(IAppDbContext db)
{
    public async Task<PagedResult<AuditEntryDto>> SearchAsync(AuditFilter filter, PageRequest page, CancellationToken ct)
    {
        var q = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrEmpty(filter.Module))
        {
            q = q.Where(a => a.Module == filter.Module);
        }

        if (!string.IsNullOrEmpty(filter.Action))
        {
            q = q.Where(a => a.Action == filter.Action);
        }

        if (filter.UserId is { } uid)
        {
            q = q.Where(a => a.UserId == uid);
        }

        if (filter.FromUtc is { } from)
        {
            q = q.Where(a => a.OccurredAtUtc >= from);
        }

        if (filter.ToUtc is { } to)
        {
            q = q.Where(a => a.OccurredAtUtc < to);
        }

        var total = await q.LongCountAsync(ct);
        var items = await q.OrderByDescending(a => a.Id)
            .Skip(page.Skip).Take(page.SafeSize)
            .Select(a => new AuditEntryDto(
                a.Id, a.OccurredAtUtc,
                db.UserSummaries.Where(u => u.Id == a.UserId).Select(u => u.FullName).FirstOrDefault(),
                a.Ip, a.Module, a.Action, a.EntityType, a.EntityId, a.EntityCode, a.Diff))
            .ToListAsync(ct);
        return new PagedResult<AuditEntryDto>(items, page.SafePage, page.SafeSize, total);
    }
}
