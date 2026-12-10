using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using Microsoft.AspNetCore.Identity;

namespace EvoPdp.Infrastructure.Identity;

[AuditModule(Modules.Users)]
public sealed class AppUser : IdentityUser<Guid>, ITenantOwned
{
    public AppUser() => Id = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string? Position { get; set; }

    public Guid? OrgUnitId { get; set; }

    /// <summary>invited, active, disabled.</summary>
    public string Status { get; set; } = "active";

    public DateTime? LastLoginAtUtc { get; set; }

    public string? LastLoginIp { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
