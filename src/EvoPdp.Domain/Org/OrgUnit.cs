using EvoPdp.Domain.Common;

namespace EvoPdp.Domain.Org;

[AuditModule(Identity.Modules.Org)]
public sealed class OrgUnit : BaseEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string UnitType { get; set; } = "direccion";
    public Guid? ParentId { get; set; }

    /// <summary>Materialized path (ltree) built from the compact ids of the ancestors and this unit.</summary>
    public string Path { get; set; } = string.Empty;

    public Guid? HeadUserId { get; set; }
    public string? Email { get; set; }
    public string Status { get; set; } = "active";

    public static string Label(Guid id) => "u" + id.ToString("N");

    public void PlaceUnder(OrgUnit? parent)
    {
        ParentId = parent?.Id;
        Path = parent is null ? Label(Id) : parent.Path + "." + Label(Id);
    }
}

[AuditModule(Identity.Modules.Org)]
public sealed class Process : BaseEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string ProcessType { get; set; } = "apoyo";
    public Guid OrgUnitId { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string? Description { get; set; }
}

public static class UnitTypes
{
    public static readonly IReadOnlyList<string> All =
        ["prefectura", "coordinacion", "direccion", "jefatura", "unidad", "empresa_publica"];
}

public static class ProcessTypes
{
    public static readonly IReadOnlyList<string> All = ["gobernante", "agregador_valor", "apoyo", "asesoria"];
}
