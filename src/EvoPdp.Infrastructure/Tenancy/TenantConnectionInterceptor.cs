using System.Data.Common;
using EvoPdp.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace EvoPdp.Infrastructure.Tenancy;

/// <summary>
/// Second barrier: every time EF opens a connection it sets <c>app.tenant_id</c>, which the PostgreSQL
/// Row Level Security policies compare against. An empty value means "no tenant" and matches no row.
/// </summary>
public sealed class TenantConnectionInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var cmd = BuildCommand(connection);
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var cmd = BuildCommand(connection);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private NpgsqlCommand BuildCommand(DbConnection connection)
    {
        var cmd = new NpgsqlCommand("SELECT set_config('app.tenant_id', @t, false)", (NpgsqlConnection)connection);
        cmd.Parameters.AddWithValue("t", tenant.TenantId?.ToString() ?? string.Empty);
        return cmd;
    }
}
