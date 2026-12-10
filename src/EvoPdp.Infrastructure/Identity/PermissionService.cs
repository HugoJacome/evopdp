using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Persistence;
using EvoPdp.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace EvoPdp.Infrastructure.Identity;

/// <summary>Effective permissions of a user = union of the permissions of all their roles (AC-ID-06).</summary>
public sealed class PermissionService(AppDbContext db, IMemoryCache cache)
{
    public static string CacheKey(Guid userId) => $"perm:{userId}";

    public async Task<IReadOnlyDictionary<string, ModulePermissionDto>> GetAsync(Guid userId, CancellationToken ct) =>
        await cache.GetOrCreateAsync(CacheKey(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            var rows = await db.UserRoles.AsNoTracking()
                .Where(ur => ur.UserId == userId)
                .SelectMany(ur => ur.Role!.Permissions)
                .ToListAsync(ct);
            return (IReadOnlyDictionary<string, ModulePermissionDto>)rows
                .GroupBy(p => p.Module)
                .ToDictionary(g => g.Key, g => new ModulePermissionDto(
                    g.Key,
                    g.Any(p => p.CanView),
                    g.Any(p => p.CanEdit),
                    g.Any(p => p.CanApprove),
                    g.Any(p => p.CanExport),
                    g.Where(p => p.CanView).All(p => p.UnitsOnly)));
        }) ?? new Dictionary<string, ModulePermissionDto>();

    public async Task<bool> RequiresTwoFactorAsync(Guid userId, CancellationToken ct) =>
        await cache.GetOrCreateAsync($"mfa:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.Role!.RequiresTwoFactor, ct);
        });

    public async Task<bool> HasAsync(Guid userId, string module, PermissionAction action, CancellationToken ct)
    {
        var perms = await GetAsync(userId, ct);
        if (!perms.TryGetValue(module, out var p))
        {
            return false;
        }

        return action switch
        {
            PermissionAction.View => p.View,
            PermissionAction.Edit => p.Edit,
            PermissionAction.Approve => p.Approve,
            PermissionAction.Export => p.Export,
            _ => false,
        };
    }
}
