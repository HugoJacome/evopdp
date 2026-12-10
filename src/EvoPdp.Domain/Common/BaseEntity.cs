namespace EvoPdp.Domain.Common;

/// <summary>Base for every tenant-owned business row: tenant, audit columns and soft delete.</summary>
public abstract class BaseEntity : ITenantOwned
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }
    public Guid? DeletedBy { get; private set; }
    /// <summary>Optimistic concurrency token mapped to PostgreSQL xmin.</summary>
    public uint Version { get; set; }

    public void Archive(Guid? by, DateTime nowUtc)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedAtUtc = nowUtc;
        DeletedBy = by;
    }
}

public interface ITenantOwned
{
    Guid TenantId { get; set; }
}

/// <summary>Marks a property whose value must be masked in the audit trail.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SensitiveAttribute : Attribute;

/// <summary>Names the functional module of an entity for the audit trail.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AuditModuleAttribute(string module) : Attribute
{
    public string Module { get; } = module;
}
