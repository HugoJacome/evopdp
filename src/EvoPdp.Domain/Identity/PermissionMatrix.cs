namespace EvoPdp.Domain.Identity;

/// <summary>
/// Seed of the six predefined roles, transcribed from the permission matrix in section 2 of the user manual.
/// Letters: V view, E edit, A approve/close, X export, U only own units.
/// </summary>
public static class PermissionMatrix
{
    public sealed record RoleSeed(string Name, bool RequiresTwoFactor, IReadOnlyDictionary<string, string> Grants);

    public static readonly IReadOnlyList<RoleSeed> Roles =
    [
        new(SystemRoles.Admin, true, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "V", [Modules.Org] = "VE", [Modules.Ropa] = "V", [Modules.Assets] = "V",
            [Modules.Risk] = "V", [Modules.Controls] = "V", [Modules.Plans] = "V", [Modules.Assurance] = "V",
            [Modules.Reporting] = "VX", [Modules.Files] = "V", [Modules.Users] = "VE",
            [Modules.AuditTrail] = "VX", [Modules.Settings] = "VEX",
        }),
        new(SystemRoles.Dpo, true, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "V", [Modules.Org] = "V", [Modules.Ropa] = "VEAX", [Modules.Assets] = "V",
            [Modules.Risk] = "VEA", [Modules.Dpia] = "VEAX", [Modules.Controls] = "V", [Modules.Plans] = "VE",
            [Modules.Assurance] = "V", [Modules.Rights] = "VEAX", [Modules.Breaches] = "VEAX",
            [Modules.Reporting] = "VEX", [Modules.Files] = "VE", [Modules.AuditTrail] = "V", [Modules.Settings] = "V",
        }),
        new(SystemRoles.Ciso, true, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "V", [Modules.Org] = "V", [Modules.Ropa] = "V", [Modules.Assets] = "VEAX",
            [Modules.Risk] = "VEAX", [Modules.Dpia] = "V", [Modules.Controls] = "VEAX", [Modules.Plans] = "VEAX",
            [Modules.Assurance] = "V", [Modules.Rights] = "V", [Modules.Breaches] = "VE",
            [Modules.Reporting] = "VEX", [Modules.Files] = "VE", [Modules.AuditTrail] = "V", [Modules.Settings] = "V",
        }),
        new(SystemRoles.ProcessOwner, false, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "VU", [Modules.Org] = "V", [Modules.Ropa] = "VEU", [Modules.Assets] = "VEU",
            [Modules.Risk] = "VU", [Modules.Dpia] = "VU", [Modules.Controls] = "V", [Modules.Plans] = "VEU",
            [Modules.Assurance] = "VEU", [Modules.Rights] = "VEU", [Modules.Breaches] = "VEU",
            [Modules.Reporting] = "VU", [Modules.Files] = "VEU",
        }),
        new(SystemRoles.Auditor, true, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "V", [Modules.Org] = "V", [Modules.Ropa] = "V", [Modules.Assets] = "V",
            [Modules.Risk] = "V", [Modules.Dpia] = "V", [Modules.Controls] = "V", [Modules.Plans] = "V",
            [Modules.Assurance] = "VEAX", [Modules.Rights] = "V", [Modules.Breaches] = "V",
            [Modules.Reporting] = "VX", [Modules.Files] = "VX", [Modules.Users] = "V", [Modules.AuditTrail] = "VX",
        }),
        new(SystemRoles.Viewer, false, new Dictionary<string, string>
        {
            [Modules.Dashboard] = "V", [Modules.Reporting] = "VX", [Modules.Files] = "V",
        }),
    ];

    public static RolePermission ToPermission(Guid roleId, string module, string letters) => new()
    {
        RoleId = roleId,
        Module = module,
        CanView = letters.Contains('V'),
        CanEdit = letters.Contains('E'),
        CanApprove = letters.Contains('A'),
        CanExport = letters.Contains('X'),
        UnitsOnly = letters.Contains('U'),
    };
}
