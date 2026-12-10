using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Catalogs;
using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Domain.Platform;
using EvoPdp.Infrastructure.Audit;
using EvoPdp.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EvoPdp.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant, AuditCollector audit, TimeProvider clock)
    : IdentityUserContext<AppUser, Guid>(options), IAppDbContext
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<UserRoleUnit> UserRoleUnits => Set<UserRoleUnit>();

    public DbSet<UserSession> Sessions => Set<UserSession>();

    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<OrgUnit> OrgUnits => Set<OrgUnit>();

    public DbSet<Process> Processes => Set<Process>();

    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();

    public IQueryable<UserSummary> UserSummaries => Users.Select(u => new UserSummary
    {
        Id = u.Id,
        TenantId = u.TenantId,
        FullName = u.FullName,
        Email = u.Email ?? string.Empty,
        Position = u.Position,
        TwoFactorEnabled = u.TwoFactorEnabled,
        Status = u.Status,
        LastLoginAtUtc = u.LastLoginAtUtc,
    });

    /// <summary>Used by the global query filters; EF evaluates it per query.</summary>
    internal Guid? CurrentTenantId => tenant.TenantId;

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync.");

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantAndAuditColumns();
        audit.CollectChanges(ChangeTracker);
        foreach (var entry in audit.Drain())
        {
            AuditEntries.Add(entry);
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public Task<int> RebaseOrgPathAsync(string oldPath, string newPath, CancellationToken ct) =>
        Database.ExecuteSqlRawAsync(
            """
            UPDATE org_units SET path = @new::ltree || subpath(path, nlevel(@old::ltree)), updated_at_utc = now()
            WHERE path <@ @old::ltree AND path <> @old::ltree
            """,
            [new NpgsqlParameter("new", newPath), new NpgsqlParameter("old", oldPath)],
            ct);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasPostgresExtension("ltree");
        ModelConfiguration.Apply(builder, this);
    }

    private void ApplyTenantAndAuditColumns()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is ITenantOwned owned)
            {
                GuardTenant(entry.State, owned);
            }

            if (entry.Entity is not BaseEntity entity)
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entity.CreatedAtUtc = now;
                    entity.CreatedBy = tenant.UserId;
                    break;
                case EntityState.Modified:
                    entity.UpdatedAtUtc = now;
                    entity.UpdatedBy = tenant.UserId;
                    break;
                case EntityState.Deleted:
                    // Nothing is physically deleted: Remove() becomes an archive (soft delete).
                    entry.State = EntityState.Modified;
                    entity.Archive(tenant.UserId, now);
                    break;
                default:
                    break;
            }
        }
    }

    private void GuardTenant(EntityState state, ITenantOwned owned)
    {
        if (state is EntityState.Detached or EntityState.Unchanged)
        {
            return;
        }

        var current = tenant.TenantId ?? throw new InvalidOperationException("Writes require a tenant context.");
        if (state == EntityState.Added && owned.TenantId == Guid.Empty)
        {
            owned.TenantId = current;
        }

        if (owned.TenantId != current)
        {
            throw new InvalidOperationException("Cross-tenant write rejected.");
        }
    }
}
