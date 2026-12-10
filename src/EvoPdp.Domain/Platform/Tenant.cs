namespace EvoPdp.Domain.Platform;

/// <summary>Root of multi-tenancy (an entity such as a provincial government). Has no TenantId.</summary>
public sealed class Tenant
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Slug { get; set; }
    public required string LegalName { get; set; }
    public string? Ruc { get; set; }
    public string EntityType { get; set; } = "public";
    public string TimeZoneId { get; set; } = "America/Guayaquil";
    public string Status { get; set; } = "active";
    public DateOnly? SubscriptionStart { get; set; }
    public DateOnly? SubscriptionEnd { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Configurable parameters per tenant. Defaults follow SPEC §2 (to be validated by a lawyer).</summary>
public sealed class TenantSettings : Common.ITenantOwned
{
    public Guid TenantId { get; set; }
    public int ArcoDays { get; set; } = 15;
    public string ArcoDayKind { get; set; } = "business";
    public int BreachNotifyDays { get; set; } = 5;
    public int WarnDays { get; set; } = 5;
    public int SessionTimeoutMinutes { get; set; } = 30;
    public int LockoutAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public int MaxUploadMb { get; set; } = 25;
    public string ComplianceWeights { get; set; } = """{"ropa":25,"risks":20,"controls":25,"plans":15,"findings":15}""";
}
