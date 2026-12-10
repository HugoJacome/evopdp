using EvoPdp.Domain.Common;

namespace EvoPdp.Domain.Catalogs;

[AuditModule(Identity.Modules.Settings)]
public sealed class CatalogItem : BaseEntity
{
    public required string Catalog { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool IsSensitive { get; set; }
    public int SortOrder { get; set; }
    public bool IsSystem { get; set; }
}

public static class Catalogs
{
    public const string LegalBasis = "legal_basis";
    public const string DataCategory = "data_category";
    public const string SubjectCategory = "subject_category";
    public const string AssetType = "asset_type";
    public const string Classification = "classification";
    public const string RecipientType = "recipient_type";
    public const string Threat = "threat";
    public const string Vulnerability = "vulnerability";
}
