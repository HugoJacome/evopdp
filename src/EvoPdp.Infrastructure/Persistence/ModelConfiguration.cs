using System.Linq.Expressions;
using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Catalogs;
using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Domain.Platform;
using EvoPdp.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace EvoPdp.Infrastructure.Persistence;

internal static class ModelConfiguration
{
    public static void Apply(ModelBuilder b, AppDbContext ctx)
    {
        ConfigureIdentity(b, ctx);
        ConfigurePlatform(b, ctx);
        ConfigureAccess(b, ctx);
        ConfigureOrg(b, ctx);

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_entries");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Diff).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });

        b.Entity<CatalogItem>(e =>
        {
            e.ToTable("catalog_items");
            BaseEntityConfig(e, ctx);
            e.HasIndex(x => new { x.TenantId, x.Catalog, x.Code }).IsUnique().HasFilter("is_deleted = false");
        });
    }

    private static void ConfigureIdentity(ModelBuilder b, AppDbContext ctx)
    {
        b.Entity<AppUser>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasIndex(x => x.TenantId);
            // Login is by e-mail only, so the normalized e-mail is unique across tenants (see CLAUDE.md).
            e.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("ux_users_normalized_email");
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>().ToTable("user_claims");
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().ToTable("user_logins");
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>().ToTable("user_tokens");

        b.Entity<UserSession>(e =>
        {
            e.ToTable("sessions");
            e.HasIndex(x => new { x.TenantId, x.UserId });
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
        b.Entity<RecoveryCode>(e =>
        {
            e.ToTable("recovery_codes");
            e.HasIndex(x => new { x.TenantId, x.UserId });
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
    }

    private static void ConfigurePlatform(ModelBuilder b, AppDbContext ctx)
    {
        b.Entity<Tenant>(e =>
        {
            e.ToTable("tenants");
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(60);
        });
        b.Entity<TenantSettings>(e =>
        {
            e.ToTable("tenant_settings");
            e.HasKey(x => x.TenantId);
            e.Property(x => x.ComplianceWeights).HasColumnType("jsonb");
            e.HasOne<Tenant>().WithOne().HasForeignKey<TenantSettings>(x => x.TenantId);
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
    }

    private static void ConfigureAccess(ModelBuilder b, AppDbContext ctx)
    {
        b.Entity<Role>(e =>
        {
            e.ToTable("roles");
            BaseEntityConfig(e, ctx);
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasFilter("is_deleted = false");
            e.HasMany(x => x.Permissions).WithOne().HasForeignKey(x => x.RoleId);
        });
        b.Entity<RolePermission>(e =>
        {
            e.ToTable("role_permissions");
            e.HasKey(x => new { x.RoleId, x.Module });
        });
        b.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles");
            e.HasKey(x => new { x.UserId, x.RoleId });
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
            e.HasIndex(x => new { x.TenantId, x.RoleId });
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
        b.Entity<UserRoleUnit>(e =>
        {
            e.ToTable("user_role_units");
            e.HasKey(x => new { x.UserId, x.RoleId, x.OrgUnitId });
            e.HasOne<OrgUnit>().WithMany().HasForeignKey(x => x.OrgUnitId);
            e.HasIndex(x => new { x.TenantId, x.OrgUnitId });
            e.HasQueryFilter(x => x.TenantId == ctx.CurrentTenantId);
        });
    }

    private static void ConfigureOrg(ModelBuilder b, AppDbContext ctx)
    {
        b.Entity<OrgUnit>(e =>
        {
            e.ToTable("org_units");
            BaseEntityConfig(e, ctx);
            e.Property(x => x.Path).HasColumnType("ltree").HasConversion(v => new LTree(v), v => v.ToString());
            e.HasIndex(x => x.Path).HasMethod("gist");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasOne<OrgUnit>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ParentId);
        });
        b.Entity<Process>(e =>
        {
            e.ToTable("processes");
            BaseEntityConfig(e, ctx);
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasOne<OrgUnit>().WithMany().HasForeignKey(x => x.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrgUnitId);
        });
    }

    private static void BaseEntityConfig<T>(EntityTypeBuilder<T> e, AppDbContext ctx)
        where T : BaseEntity
    {
        e.HasKey(x => x.Id);
        e.Property(x => x.Version).IsRowVersion();
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        Expression<Func<T, bool>> filter = x => x.TenantId == ctx.CurrentTenantId && !x.IsDeleted;
        e.HasQueryFilter(filter);
    }
}
