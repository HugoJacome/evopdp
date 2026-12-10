using EvoPdp.Infrastructure.Audit;
using EvoPdp.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EvoPdp.Infrastructure.Persistence;

/// <summary>Applies migrations with the owner connection and enables login for the evopdp_app role.</summary>
public static class DatabaseMigrator
{
    public static async Task MigrateAsync(string adminConnectionString, string? appRolePassword, CancellationToken ct)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(adminConnectionString, npg => npg.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;
        var tenant = new TenantContext();
        await using (var db = new AppDbContext(options, tenant, new AuditCollector(tenant, NullRequestInfo.Instance, TimeProvider.System), TimeProvider.System))
        {
            await db.Database.MigrateAsync(ct);
        }

        if (string.IsNullOrEmpty(appRolePassword))
        {
            return;
        }

        await using var conn = new NpgsqlConnection(adminConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand("SELECT format('ALTER ROLE evopdp_app LOGIN PASSWORD %L', @p)", conn);
        cmd.Parameters.AddWithValue("p", appRolePassword);
        var ddl = (string)(await cmd.ExecuteScalarAsync(ct))!;
        await using var alter = new NpgsqlCommand(ddl, conn);
        await alter.ExecuteNonQueryAsync(ct);
    }
}

public sealed class NullRequestInfo : Application.Abstractions.IRequestInfo
{
    public static readonly NullRequestInfo Instance = new();

    public string? Ip => null;

    public string? UserAgent => null;

    public string? TraceId => null;
}
