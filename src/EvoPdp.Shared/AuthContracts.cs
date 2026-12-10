namespace EvoPdp.Shared;

public sealed record LoginRequest(string Email, string Password);

public sealed record TwoFactorRequest(string Code, bool IsRecoveryCode = false);

/// <summary>Status: "ok", "2fa_required" (enter code) or "2fa_setup_required" (role demands 2FA, not configured yet).</summary>
public sealed record LoginResponse(string Status);

public sealed record TwoFactorSetupDto(string SharedKey, string AuthenticatorUri);

public sealed record EnableTwoFactorRequest(string Code);

public sealed record RecoveryCodesDto(IReadOnlyList<string> Codes);

public sealed record ModulePermissionDto(string Module, bool View, bool Edit, bool Approve, bool Export, bool UnitsOnly);

public sealed record MeDto(
    Guid UserId,
    string FullName,
    string Email,
    string TenantName,
    IReadOnlyList<string> Roles,
    bool TwoFactorEnabled,
    bool TwoFactorRequired,
    IReadOnlyList<ModulePermissionDto> Permissions);
