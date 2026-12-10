using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Catalogs;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Application.Platform;

/// <summary>
/// Creates a tenant with its settings, the six predefined roles (manual §2) and its own copy of the catalogs (AC-CAT-01).
/// Runs on the platform-operator connection; never from a tenant request.
/// </summary>
public sealed class TenantProvisioner(IAppDbContext db, ITenantContext tenant, TimeProvider clock)
{
    public async Task<Tenant> ProvisionAsync(string slug, string legalName, string? ruc, CancellationToken ct)
    {
        var existing = await db.Tenants.FirstOrDefaultAsync(t => t.Slug == slug, ct);
        if (existing is not null)
        {
            return existing;
        }

        var entity = new Tenant { Slug = slug, LegalName = legalName, Ruc = ruc, CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
        db.Tenants.Add(entity);
        tenant.Set(entity.Id, null);
        db.TenantSettings.Add(new TenantSettings { TenantId = entity.Id });

        foreach (var seed in PermissionMatrix.Roles)
        {
            var role = new Role { Name = seed.Name, IsSystem = true, RequiresTwoFactor = seed.RequiresTwoFactor };
            role.Permissions.AddRange(seed.Grants.Select(g => PermissionMatrix.ToPermission(role.Id, g.Key, g.Value)));
            db.Roles.Add(role);
        }

        var order = 0;
        foreach (var item in CatalogSeed.Items)
        {
            db.CatalogItems.Add(new CatalogItem
            {
                Catalog = item.Catalog,
                Code = item.Code,
                Name = item.Name,
                IsSensitive = item.IsSensitive,
                Description = item.Description,
                IsSystem = true,
                SortOrder = order++,
            });
        }

        await db.SaveChangesAsync(ct);
        return entity;
    }
}
