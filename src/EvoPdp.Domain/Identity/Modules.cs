namespace EvoPdp.Domain.Identity;

/// <summary>Functional modules used by the permission matrix (manual §2).</summary>
public static class Modules
{
    public const string Dashboard = "dashboard";
    public const string Org = "org";
    public const string Ropa = "ropa";
    public const string Assets = "assets";
    public const string Risk = "risk";
    public const string Dpia = "dpia";
    public const string Controls = "controls";
    public const string Plans = "plans";
    public const string Assurance = "assurance";
    public const string Rights = "rights";
    public const string Breaches = "breaches";
    public const string Reporting = "reporting";
    public const string Files = "files";
    public const string Users = "users";
    public const string AuditTrail = "audit";
    public const string Settings = "settings";

    public static readonly IReadOnlyList<string> All =
    [
        Dashboard, Org, Ropa, Assets, Risk, Dpia, Controls, Plans, Assurance,
        Rights, Breaches, Reporting, Files, Users, AuditTrail, Settings,
    ];
}

public enum PermissionAction
{
    View,
    Edit,
    Approve,
    Export,
}

public static class SystemRoles
{
    public const string Admin = "Administrador";
    public const string Dpo = "DPD";
    public const string Ciso = "OSI";
    public const string ProcessOwner = "Dueño de proceso";
    public const string Auditor = "Auditor";
    public const string Viewer = "Consulta";
}
