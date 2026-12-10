using System.Reflection;
using System.Text.Json;
using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace EvoPdp.Infrastructure.Audit;

/// <summary>
/// Collects audit rows for the current scope: explicit events (<see cref="IAuditTrail.Record"/>) and one row per
/// created/updated/archived entity marked with <see cref="AuditModuleAttribute"/>. Rows are inserted in the same
/// transaction as the change. Sensitive values are masked; secrets are never written.
/// </summary>
public sealed class AuditCollector(ITenantContext tenant, IRequestInfo request, TimeProvider clock) : IAuditTrail
{
    private const string Masked = "***";

    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        "Version", "CreatedAtUtc", "CreatedBy", "UpdatedAtUtc", "UpdatedBy", "DeletedAtUtc", "DeletedBy", "TenantId",
        "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "NormalizedEmail", "NormalizedUserName",
        "AccessFailedCount", "LockoutEnd", "LastLoginAtUtc", "LastLoginIp", "Path",
    };

    private static readonly HashSet<string> MaskedNames = new(StringComparer.Ordinal) { "Email", "UserName", "PhoneNumber" };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly List<AuditEntry> _pending = [];

    public void Record(string module, string action, string? entityType = null, string? entityId = null, string? entityCode = null, object? data = null)
    {
        if (tenant.TenantId is not { } tenantId)
        {
            return;
        }

        _pending.Add(Build(tenantId, module, action, entityType, entityId, entityCode, data is null ? null : JsonSerializer.Serialize(data, Json)));
    }

    public void CollectChanges(ChangeTracker tracker)
    {
        if (tenant.TenantId is not { } tenantId)
        {
            return;
        }

        foreach (var entry in tracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            var module = entry.Entity.GetType().GetCustomAttribute<AuditModuleAttribute>()?.Module;
            if (module is null)
            {
                continue;
            }

            var diff = BuildDiff(entry);
            if (diff.Count == 0)
            {
                continue;
            }

            var action = ActionFor(entry);
            var id = entry.Property("Id").CurrentValue?.ToString();
            var code = entry.Metadata.FindProperty("Code") is not null ? entry.Property("Code").CurrentValue as string : null;
            _pending.Add(Build(tenantId, module, action, entry.Metadata.ClrType.Name, id, code, JsonSerializer.Serialize(diff, Json)));
        }
    }

    private static string ActionFor(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
        {
            return AuditActions.Create;
        }

        var archived = entry.Entity is BaseEntity { IsDeleted: true } && entry.Property(nameof(BaseEntity.IsDeleted)).IsModified;
        return archived ? AuditActions.Archive : AuditActions.Update;
    }

    public IReadOnlyList<AuditEntry> Drain()
    {
        var items = _pending.ToList();
        _pending.Clear();
        return items;
    }

    private static Dictionary<string, object?> BuildDiff(EntityEntry entry)
    {
        var diff = new Dictionary<string, object?>();
        foreach (var prop in entry.Properties)
        {
            var name = prop.Metadata.Name;
            if (Ignored.Contains(name) || prop.Metadata.IsShadowProperty() || (entry.State == EntityState.Modified && !prop.IsModified))
            {
                continue;
            }

            var sensitive = MaskedNames.Contains(name) || prop.Metadata.PropertyInfo?.GetCustomAttribute<SensitiveAttribute>() is not null;
            object? Value(object? v) => sensitive && v is not null ? Masked : v;
            diff[name] = entry.State == EntityState.Added
                ? Value(prop.CurrentValue)
                : new[] { Value(prop.OriginalValue), Value(prop.CurrentValue) };
        }

        return diff;
    }

    private AuditEntry Build(Guid tenantId, string module, string action, string? type, string? id, string? code, string? diff) => new()
    {
        TenantId = tenantId,
        OccurredAtUtc = clock.GetUtcNow().UtcDateTime,
        UserId = tenant.UserId,
        Ip = request.Ip,
        UserAgent = request.UserAgent is { Length: > 300 } ua ? ua[..300] : request.UserAgent,
        Module = module,
        Action = action,
        EntityType = type,
        EntityId = id,
        EntityCode = code,
        Diff = diff,
        TraceId = request.TraceId,
    };
}
