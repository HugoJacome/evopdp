using System.Net;
using System.Net.Http.Json;
using EvoPdp.Api.Tests.Support;
using EvoPdp.Shared;
using Npgsql;

namespace EvoPdp.Api.Tests;

/// <summary>AC-ID-07: a user of tenant B never sees or touches data of tenant A (404, never 403), plus the RLS barrier.</summary>
[Collection(ApiCollection.Name)]
public sealed class TenantIsolationTests(ApiFixture fx)
{
    [Fact]
    public async Task Org_units_of_another_tenant_are_not_found_by_id_and_not_listed()
    {
        var a = await Session.LoginAsync(fx, DemoUsers.Admin);
        var unitsA = (await a.GetFromJsonAsync<List<OrgUnitDto>>("/api/org/units"))!;
        var target = unitsA.First(u => u.Code == "DTH");

        var b = await Session.LoginAsync(fx, ApiFixture.AdminB);
        var unitsB = (await b.GetFromJsonAsync<List<OrgUnitDto>>("/api/org/units"))!;
        Assert.DoesNotContain(unitsB, u => u.Id == target.Id);

        var edit = new SaveOrgUnitRequest("DTH", "Intento de cambio", "direccion", null, null, null);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"/api/org/units/{target.Id}", edit)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/api/org/units/{target.Id}/move", new MoveOrgUnitRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/api/org/units/{target.Id}")).StatusCode);

        var asChild = new SaveOrgUnitRequest("B-HIJA", "Hija de unidad ajena", "unidad", target.Id, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync("/api/org/units", asChild)).StatusCode);

        var after = (await a.GetFromJsonAsync<List<OrgUnitDto>>("/api/org/units"))!.Single(u => u.Id == target.Id);
        Assert.Equal("Dirección de Talento Humano", after.Name);
    }

    [Fact]
    public async Task Processes_users_catalogs_and_audit_trail_are_scoped_to_the_tenant()
    {
        var b = await Session.LoginAsync(fx, ApiFixture.AdminB);
        Assert.Empty((await b.GetFromJsonAsync<List<ProcessDto>>("/api/org/processes"))!);

        var users = (await b.GetFromJsonAsync<PagedResult<UserListItemDto>>("/api/users"))!;
        Assert.Equal(1, users.Total);
        Assert.Equal(ApiFixture.AdminB, Assert.Single(users.Items).Email);

        var catalogsB = (await b.GetFromJsonAsync<List<CatalogItemDto>>("/api/catalogs"))!;
        var a = await Session.LoginAsync(fx, DemoUsers.Admin);
        var catalogsA = (await a.GetFromJsonAsync<List<CatalogItemDto>>("/api/catalogs"))!;
        Assert.Equal(catalogsA.Count, catalogsB.Count);
        Assert.Empty(catalogsA.Select(c => c.Id).Intersect(catalogsB.Select(c => c.Id)));

        var auditB = (await b.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?size=100"))!;
        var auditA = (await a.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?size=100"))!;
        Assert.Empty(auditA.Items.Select(x => x.Id).Intersect(auditB.Items.Select(x => x.Id)));
    }

    [Fact]
    public async Task Row_level_security_hides_rows_when_the_app_role_queries_directly()
    {
        await using var conn = new NpgsqlConnection(fx.AppConnection);
        await conn.OpenAsync();

        Assert.Equal(0L, await Scalar<long>(conn, "SELECT count(*) FROM org_units"));
        Assert.Equal(0L, await Scalar<long>(conn, "SELECT count(*) FROM users"));

        await Exec(conn, $"SELECT set_config('app.tenant_id', '{fx.TenantBId}', false)");
        Assert.Equal(0L, await Scalar<long>(conn, $"SELECT count(*) FROM org_units WHERE tenant_id = '{fx.TenantAId}'"));
        Assert.Equal(0L, await Scalar<long>(conn, "SELECT count(*) FROM tenants WHERE slug = 'demo-a'"));

        var ex = await Assert.ThrowsAsync<PostgresException>(() => Exec(conn,
            $"INSERT INTO org_units (id, tenant_id, code, name, unit_type, path, status, created_at_utc, is_deleted) VALUES (gen_random_uuid(), '{fx.TenantAId}', 'HACK', 'x', 'unidad', 'hack', 'active', now(), false)"));
        Assert.Equal("42501", ex.SqlState); // new row violates row-level security policy
    }

    [Fact]
    public async Task App_role_cannot_bypass_rls_or_own_tables()
    {
        Assert.False(await fx.ScalarAsync<bool>("SELECT rolbypassrls FROM pg_roles WHERE rolname = 'evopdp_app'"));
        Assert.False(await fx.ScalarAsync<bool>("SELECT rolsuper FROM pg_roles WHERE rolname = 'evopdp_app'"));
        Assert.Equal(0L, await fx.ScalarAsync<long>("SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tableowner = 'evopdp_app'"));
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task Exec(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
