using EvoPdp.Domain.Common;

namespace EvoPdp.Domain.Identity;

[AuditModule(Modules.Users)]
public sealed class Role : BaseEntity
{
    public required string Name { get; set; }
    public bool IsSystem { get; set; }
    public bool RequiresTwoFactor { get; set; }
    public List<RolePermission> Permissions { get; init; } = [];
}

/// <summary>Role × module × action. <see cref="UnitsOnly"/> restricts to the user's units (letter U in the manual).</summary>
public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public required string Module { get; set; }
    public bool CanView { get; set; }
    public bool CanEdit { get; set; }
    public bool CanApprove { get; set; }
    public bool CanExport { get; set; }
    public bool UnitsOnly { get; set; }

    public bool Allows(PermissionAction action) => action switch
    {
        PermissionAction.View => CanView,
        PermissionAction.Edit => CanEdit,
        PermissionAction.Approve => CanApprove,
        PermissionAction.Export => CanExport,
        _ => false,
    };
}

public sealed class UserRole : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public bool ScopeAll { get; set; } = true;
    public Role? Role { get; set; }
}

public sealed class UserRoleUnit : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid OrgUnitId { get; set; }
}
