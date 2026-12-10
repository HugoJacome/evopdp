using System.Net;
using System.Net.Http.Json;
using EvoPdp.Api.Tests.Support;
using EvoPdp.Shared;
using Npgsql;

namespace EvoPdp.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuditAndOrgTests(ApiFixture fx)
{
    [Fact]
    public async Task AC_AT_01_writes_and_logins_leave_a_trail_with_user_ip_module_and_diff()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var code = $"AT{Random.Shared.Next(100000)}";
        var res = await admin.PostAsJsonAsync("/api/org/units", new SaveOrgUnitRequest(code, "Unidad auditada", "unidad", null, null, null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var page = (await admin.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?module=org&size=100"))!;
        var entry = page.Items.First(e => e.EntityCode == code);
        Assert.Equal("create", entry.Action);
        Assert.Equal("Paola Cueva", entry.UserName);
        Assert.Contains("Unidad auditada", entry.Diff, StringComparison.Ordinal);

        var logins = (await admin.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?action=login&size=5"))!;
        Assert.NotEmpty(logins.Items);
    }

    [Fact]
    public async Task AC_AT_01_secrets_never_reach_the_trail()
    {
        Assert.Equal(0L, await fx.ScalarAsync<long>("SELECT count(*) FROM audit_entries WHERE diff::text ILIKE '%passwordhash%' OR diff::text ILIKE '%AQAAAA%' OR diff::text ILIKE '%@ejemplo.gob.ec%'"));
    }

    [Fact]
    public async Task AC_AT_02_app_role_cannot_update_or_delete_the_trail_and_chain_verifies()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var status = (await admin.GetFromJsonAsync<AuditChainStatusDto>("/api/audit/verify"))!;
        Assert.True(status.IsValid);
        Assert.True(status.Checked > 0);

        await using var conn = new NpgsqlConnection(fx.AppConnection);
        await conn.OpenAsync();
        await using (var set = new NpgsqlCommand($"SELECT set_config('app.tenant_id', '{fx.TenantAId}', false)", conn))
        {
            await set.ExecuteNonQueryAsync();
        }

        foreach (var sql in new[] { "UPDATE audit_entries SET action = 'x'", "DELETE FROM audit_entries", "TRUNCATE audit_entries" })
        {
            await using var cmd = new NpgsqlCommand(sql, conn);
            var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Equal("42501", ex.SqlState); // permission denied
        }
    }

    [Fact]
    public async Task AC_AT_02_tampering_by_a_superuser_is_detected_by_the_verifier()
    {
        var b = await Session.LoginAsync(fx, ApiFixture.AdminB);
        await b.PostAsJsonAsync("/api/org/units", new SaveOrgUnitRequest($"TB{Random.Shared.Next(100000)}", "Unidad B", "unidad", null, null, null));
        var id = await fx.ScalarAsync<long>($"SELECT min(id) FROM audit_entries WHERE tenant_id = '{fx.TenantBId}'");
        await fx.ExecAsync($"ALTER TABLE audit_entries DISABLE TRIGGER trg_audit_entries_chain; UPDATE audit_entries SET action = 'alterado' WHERE id = {id}; ALTER TABLE audit_entries ENABLE TRIGGER trg_audit_entries_chain;");

        var status = (await b.GetFromJsonAsync<AuditChainStatusDto>("/api/audit/verify"))!;
        Assert.False(status.IsValid);
        Assert.Equal(id, status.FirstBrokenId);
    }

    [Fact]
    public async Task AC_ORG_01_moving_a_unit_keeps_its_descendants()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var suffix = Random.Shared.Next(100000);
        var parent = await CreateAsync(admin, $"MP{suffix}", null);
        var child = await CreateAsync(admin, $"MC{suffix}", parent);
        var grandChild = await CreateAsync(admin, $"MG{suffix}", child);
        var newParent = await CreateAsync(admin, $"MN{suffix}", null);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/org/units/{child}/move", new MoveOrgUnitRequest(newParent))).StatusCode);

        var tree = (await admin.GetFromJsonAsync<List<OrgUnitDto>>("/api/org/units"))!;
        Assert.Equal(newParent, tree.Single(u => u.Id == child).ParentId);
        Assert.Equal(child, tree.Single(u => u.Id == grandChild).ParentId);
        Assert.Equal(2, tree.Single(u => u.Id == grandChild).Depth);
        var path = await fx.ScalarAsync<string>($"SELECT path::text FROM org_units WHERE id = '{grandChild}'");
        Assert.StartsWith("u" + newParent.ToString("N"), path, StringComparison.Ordinal);

        var cycle = await admin.PostAsJsonAsync($"/api/org/units/{newParent}/move", new MoveOrgUnitRequest(grandChild));
        Assert.Equal(HttpStatusCode.BadRequest, cycle.StatusCode);
    }

    [Fact]
    public async Task Org_tree_and_processes_of_the_demo_are_seeded()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var tree = (await admin.GetFromJsonAsync<List<OrgUnitDto>>("/api/org/units"))!;
        Assert.Contains(tree, u => u.Code == "PRE" && u.Depth == 0);
        Assert.Equal("Sofía Ruiz", tree.Single(u => u.Code == "DTH").HeadName);
        var processes = (await admin.GetFromJsonAsync<List<ProcessDto>>("/api/org/processes"))!;
        Assert.Contains(processes, p => p.Code == "P-DTH-01" && p.OrgUnitName == "Unidad de Nómina");
    }

    [Fact]
    public async Task AC_CAT_01_catalogs_are_seeded_per_tenant_and_editable_independently()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var items = (await admin.GetFromJsonAsync<List<CatalogItemDto>>("/api/catalogs?catalog=data_category"))!;
        Assert.Contains(items, i => i.Code == "DC-SAL" && i.IsSensitive);
        Assert.Contains(items, i => i.Code == "DC-CON" && !i.IsSensitive);

        await fx.ExecAsync($"UPDATE catalog_items SET name = 'Salud (editado A)' WHERE tenant_id = '{fx.TenantAId}' AND code = 'DC-SAL'");
        Assert.Equal("Salud", await fx.ScalarAsync<string>($"SELECT name FROM catalog_items WHERE tenant_id = '{fx.TenantBId}' AND code = 'DC-SAL'"));
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string code, Guid? parent)
    {
        var res = await client.PostAsJsonAsync("/api/org/units", new SaveOrgUnitRequest(code, "Unidad " + code, "unidad", parent, null, null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<IdDto>())!.Id;
    }

    private sealed record IdDto(Guid Id);
}
