using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Catalogs;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Application.Abstractions;

/// <summary>
/// Current tenant and user for this request or job. Set from the authenticated cookie (never from
/// headers, body or query) or explicitly by background jobs and the login flow.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    Guid? UserId { get; }

    void Set(Guid tenantId, Guid? userId);

    Guid RequireTenant() => TenantId ?? throw new InvalidOperationException("Tenant context is not set.");
}

public interface IRequestInfo
{
    string? Ip { get; }

    string? UserAgent { get; }

    string? TraceId { get; }
}

public interface IAppDbContext
{
    DbSet<Tenant> Tenants { get; }

    DbSet<TenantSettings> TenantSettings { get; }

    DbSet<Role> Roles { get; }

    DbSet<RolePermission> RolePermissions { get; }

    DbSet<UserRole> UserRoles { get; }

    DbSet<UserRoleUnit> UserRoleUnits { get; }

    DbSet<UserSession> Sessions { get; }

    DbSet<RecoveryCode> RecoveryCodes { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    DbSet<OrgUnit> OrgUnits { get; }

    DbSet<Process> Processes { get; }

    DbSet<CatalogItem> CatalogItems { get; }

    IQueryable<UserSummary> UserSummaries { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Moves every descendant of a unit after its path changed (single UPDATE on the ltree path).</summary>
    Task<int> RebaseOrgPathAsync(string oldPath, string newPath, CancellationToken ct);
}

/// <summary>Read model over the users table that Application can query without depending on Identity.</summary>
public sealed class UserSummary
{
    public Guid Id { get; init; }

    public Guid TenantId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Position { get; init; }

    public bool TwoFactorEnabled { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTime? LastLoginAtUtc { get; init; }
}

/// <summary>Explicit audit events (login, export, moves…). Entity changes are recorded automatically on save.</summary>
public interface IAuditTrail
{
    void Record(string module, string action, string? entityType = null, string? entityId = null, string? entityCode = null, object? data = null);
}
