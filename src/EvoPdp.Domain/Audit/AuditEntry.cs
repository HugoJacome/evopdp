namespace EvoPdp.Domain.Audit;

/// <summary>
/// Append-only trail row. The database role of the app has no UPDATE/DELETE on this table and a
/// trigger chains <see cref="Hash"/> to the previous row of the same tenant.
/// </summary>
public sealed class AuditEntry : Common.ITenantOwned
{
    public long Id { get; init; }
    public Guid TenantId { get; set; }
    public DateTime OccurredAtUtc { get; init; }
    public Guid? UserId { get; init; }
    public string? Ip { get; init; }
    public string? UserAgent { get; init; }
    public required string Module { get; init; }
    public required string Action { get; init; }
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
    public string? EntityCode { get; init; }
    public string? Diff { get; init; }
    public string? TraceId { get; init; }
    public byte[]? PrevHash { get; init; }
    public byte[]? Hash { get; init; }
}

public static class AuditActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Archive = "archive";
    public const string Login = "login";
    public const string LoginFailed = "login_failed";
    public const string LoginLockedOut = "login_locked_out";
    public const string Logout = "logout";
    public const string TwoFactorEnabled = "2fa_enabled";
    public const string RecoveryCodeUsed = "recovery_code_used";
    public const string Move = "move";
    public const string Export = "export";
}
