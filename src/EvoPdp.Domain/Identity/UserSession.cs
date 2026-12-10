using EvoPdp.Domain.Common;

namespace EvoPdp.Domain.Identity;

/// <summary>Server-side session so logout and inactivity really revoke access.</summary>
public sealed class UserSession : ITenantOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime LastSeenAtUtc { get; set; }
    public string? Ip { get; init; }
    public string? UserAgent { get; init; }
    public DateTime? RevokedAtUtc { get; set; }

    public bool IsActive(DateTime nowUtc, TimeSpan idleTimeout) =>
        RevokedAtUtc is null && nowUtc - LastSeenAtUtc <= idleTimeout;
}

/// <summary>One-time recovery code, stored only as a SHA-256 hash.</summary>
public sealed class RecoveryCode : ITenantOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; init; }
    public required byte[] CodeHash { get; init; }
    public DateTime? UsedAtUtc { get; set; }
}
