namespace EvoPdp.Shared;

public sealed record OrgUnitDto(
    Guid Id, string Code, string Name, string UnitType, Guid? ParentId, int Depth, string? HeadName, int ProcessCount);

public sealed record SaveOrgUnitRequest(string Code, string Name, string UnitType, Guid? ParentId, Guid? HeadUserId, string? Email);

public sealed record MoveOrgUnitRequest(Guid? NewParentId);

public sealed record ProcessDto(Guid Id, string Code, string Name, string ProcessType, Guid OrgUnitId, string OrgUnitName, string? OwnerName);

public sealed record SaveProcessRequest(string Code, string Name, string ProcessType, Guid OrgUnitId, Guid? OwnerUserId, string? Description);

public sealed record CatalogItemDto(Guid Id, string Catalog, string Code, string Name, bool IsSensitive, bool IsSystem);

public sealed record AuditEntryDto(
    long Id, DateTime OccurredAtUtc, string? UserName, string? Ip, string Module, string Action,
    string? EntityType, string? EntityId, string? EntityCode, string? Diff);

public sealed record AuditChainStatusDto(bool IsValid, long? FirstBrokenId, long Checked);

public sealed record UserListItemDto(
    Guid Id, string FullName, string Email, string? Position, IReadOnlyList<string> Roles, bool TwoFactorEnabled, string Status, DateTime? LastLoginAtUtc);
