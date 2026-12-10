using System.Net.Http.Json;
using EvoPdp.Api.Cli;
using EvoPdp.Application.Abstractions;
using EvoPdp.Application.Platform;
using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace EvoPdp.Api.Tests.Support;

/// <summary>
/// One PostgreSQL 16 container for the whole run. Tenant A = demo seed (manual data, all fictitious);
/// tenant B = a second entity with its own admin, used by the isolation tests.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string Password = "Prueba-larga-2026-xyz";
    public const string AppRolePassword = "app-role-test-only";
    public const string TenantA = "demo-a";
    public const string TenantB = "entidad-b";
    public const string AdminB = "admin.b@ejemplo.gob.ec";

    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("evopdp")
        .WithUsername("evopdp_owner")
        .WithPassword("owner-test-only")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public string AdminConnection => _pg.GetConnectionString();

    public string AppConnection => new NpgsqlConnectionStringBuilder(AdminConnection) { Username = "evopdp_app", Password = AppRolePassword }.ConnectionString;

    public Guid TenantAId { get; private set; }

    public Guid TenantBId { get; private set; }

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        Factory = Build(AppConnection);
        _ = Factory.Server; // starts the host and applies migrations

        await using var admin = Build(AdminConnection);
        await using (var scope = admin.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(TenantA, Password, CancellationToken.None);
        }

        await using (var scope = admin.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var tenant = await sp.GetRequiredService<TenantProvisioner>().ProvisionAsync(TenantB, "Entidad B de prueba", null, CancellationToken.None);
            TenantBId = tenant.Id;
            await sp.GetRequiredService<UserAdminService>().CreateAsync(
                new CreateUserCommand(AdminB, "Administradora B", null, null, Password, [SystemRoles.Admin, SystemRoles.Dpo]), CancellationToken.None);
        }

        TenantAId = await ScalarAsync<Guid>($"SELECT id FROM tenants WHERE slug = '{TenantA}'");
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _pg.DisposeAsync();
    }

    public HttpClient CreateClient()
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true, AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-EvoPdp-Client", "1");
        return client;
    }

    /// <summary>Runs SQL as the table owner (bypasses RLS) — only for arranging and asserting.</summary>
    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task<int> ExecAsync(string sql, string? connection = null)
    {
        await using var conn = new NpgsqlConnection(connection ?? AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return await cmd.ExecuteNonQueryAsync();
    }

    private WebApplicationFactory<Program> Build(string appConnection) => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    {
        b.UseEnvironment("Testing");
        b.UseSetting("ConnectionStrings:App", appConnection);
        b.UseSetting("ConnectionStrings:Admin", AdminConnection);
        b.UseSetting("Database:MigrateOnStartup", "true");
        b.UseSetting("Database:AppRolePassword", AppRolePassword);
        b.UseSetting("RateLimiting:LoginPerMinute", "100000");
    });
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
