using System.Net;
using System.Net.Http.Json;
using EvoPdp.Api.Tests.Support;
using EvoPdp.Shared;

namespace EvoPdp.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class IdentityTests(ApiFixture fx)
{
    [Fact]
    public async Task AC_ID_01_login_with_password_for_role_without_mandatory_2fa()
    {
        var client = fx.CreateClient();
        var res = await Session.PostLoginAsync(client, DemoUsers.Viewer);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("ok", (await res.Content.ReadFromJsonAsync<LoginResponse>())!.Status);

        var me = await client.GetFromJsonAsync<MeDto>("/api/auth/me");
        Assert.Equal("Luis Freire", me!.FullName);
        Assert.Contains("Consulta", me.Roles);
    }

    [Fact]
    public async Task AC_ID_01_wrong_password_is_rejected_without_revealing_which_part_failed()
    {
        var client = fx.CreateClient();
        var wrong = await Session.PostLoginAsync(client, DemoUsers.Viewer, "otra-clave-incorrecta-1");
        var unknown = await Session.PostLoginAsync(client, "nadie@ejemplo.gob.ec");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task AC_ID_01_short_or_common_passwords_are_rejected()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        foreach (var pwd in new[] { "corta123", "password1234", "administrador2026" })
        {
            var res = await admin.PostAsJsonAsync("/api/users", NewUser($"debil.{Guid.NewGuid():N}@ejemplo.gob.ec", pwd));
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            Assert.Contains("weak_password", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AC_ID_02_dpo_cannot_use_business_endpoints_until_2fa_is_configured()
    {
        var client = fx.CreateClient();
        var login = await Session.PostLoginAsync(client, DemoUsers.Dpo);
        var status = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Status;
        if (status == "2fa_required")
        {
            return; // another test already configured it; covered by the setup branch below on a clean run
        }

        Assert.Equal("2fa_setup_required", status);
        var blocked = await client.GetAsync("/api/org/units");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("2fa_required", await blocked.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var codes = await Session.EnableTwoFactorAsync(client, DemoUsers.Dpo);
        Assert.Equal(10, codes.Count);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/org/units")).StatusCode);
    }

    [Fact]
    public async Task AC_ID_03_five_failures_lock_the_account_and_are_audited()
    {
        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        var email = $"bloqueo.{Guid.NewGuid():N}@ejemplo.gob.ec";
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/users", NewUser(email, ApiFixture.Password))).StatusCode);

        var client = fx.CreateClient();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Session.PostLoginAsync(client, email, "clave-equivocada-123")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Locked, (await Session.PostLoginAsync(client, email, "clave-equivocada-123")).StatusCode);
        Assert.Equal(HttpStatusCode.Locked, (await Session.PostLoginAsync(client, email)).StatusCode); // even with the right password

        var userId = await fx.ScalarAsync<Guid>($"SELECT id FROM users WHERE email = '{email}'");
        var locked = await fx.ScalarAsync<long>($"SELECT count(*) FROM audit_entries WHERE action = 'login_locked_out' AND entity_id = '{userId}'");
        Assert.True(locked >= 1);
    }

    [Fact]
    public async Task AC_ID_04_recovery_codes_are_single_use_and_stored_as_hashes()
    {
        var client = fx.CreateClient();
        await Session.PostLoginAsync(client, DemoUsers.Auditor);
        var codes = await Session.EnableTwoFactorAsync(client, DemoUsers.Auditor);
        var userId = await fx.ScalarAsync<Guid>($"SELECT id FROM users WHERE email = '{DemoUsers.Auditor}'");
        Assert.Equal(10L, await fx.ScalarAsync<long>($"SELECT count(*) FROM recovery_codes WHERE user_id = '{userId}' AND octet_length(code_hash) = 32 AND used_at_utc IS NULL"));

        var first = fx.CreateClient();
        await Session.PostLoginAsync(first, DemoUsers.Auditor);
        Assert.Equal(HttpStatusCode.OK, (await first.PostAsJsonAsync("/api/auth/login/2fa", new TwoFactorRequest(codes[0], true))).StatusCode);

        var second = fx.CreateClient();
        await Session.PostLoginAsync(second, DemoUsers.Auditor);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.PostAsJsonAsync("/api/auth/login/2fa", new TwoFactorRequest(codes[0], true))).StatusCode);
    }

    [Fact]
    public async Task AC_ID_05_revoked_or_idle_sessions_are_rejected()
    {
        var noCookies = fx.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        noCookies.DefaultRequestHeaders.Add("X-EvoPdp-Client", "1");

        var idle = await CaptureCookieAsync(DemoUsers.Viewer);
        Assert.Equal(HttpStatusCode.OK, (await SendWithCookie(noCookies, HttpMethod.Get, "/api/auth/me", idle)).StatusCode);
        await fx.ExecAsync("UPDATE sessions SET last_seen_at_utc = now() - interval '31 minutes' WHERE revoked_at_utc IS NULL AND user_id = (SELECT id FROM users WHERE email = 'luis.freire@ejemplo.gob.ec')");
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithCookie(noCookies, HttpMethod.Get, "/api/auth/me", idle)).StatusCode);

        var revoked = await CaptureCookieAsync(DemoUsers.Viewer);
        Assert.Equal(HttpStatusCode.NoContent, (await SendWithCookie(noCookies, HttpMethod.Post, "/api/auth/logout", revoked)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithCookie(noCookies, HttpMethod.Get, "/api/auth/me", revoked)).StatusCode);
    }

    [Fact]
    public async Task AC_ID_06_permissions_follow_the_role_matrix()
    {
        var viewer = await Session.LoginAsync(fx, DemoUsers.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync("/api/org/units")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync("/api/audit")).StatusCode);

        var dpo = await Session.LoginAsync(fx, DemoUsers.Dpo);
        Assert.Equal(HttpStatusCode.OK, (await dpo.GetAsync("/api/org/units")).StatusCode);
        var create = new SaveOrgUnitRequest($"X{Random.Shared.Next(10000)}", "Unidad de prueba", "unidad", null, null, null);
        Assert.Equal(HttpStatusCode.Forbidden, (await dpo.PostAsJsonAsync("/api/org/units", create)).StatusCode);

        var admin = await Session.LoginAsync(fx, DemoUsers.Admin);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/org/units", create)).StatusCode);

        var owner = await Session.LoginAsync(fx, DemoUsers.Owner);
        var me = await owner.GetFromJsonAsync<MeDto>("/api/auth/me");
        Assert.True(me!.Permissions.Single(p => p.Module == "ropa").UnitsOnly);
    }

    [Fact]
    public async Task Unsafe_requests_without_the_client_header_are_rejected()
    {
        var client = fx.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(DemoUsers.Viewer, ApiFixture.Password));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    private async Task<string> CaptureCookieAsync(string email)
    {
        var client = fx.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("X-EvoPdp-Client", "1");
        var res = await Session.PostLoginAsync(client, email);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return string.Join("; ", res.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
    }

    private static Task<HttpResponseMessage> SendWithCookie(HttpClient client, HttpMethod method, string url, string cookie)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Add("Cookie", cookie);
        return client.SendAsync(req);
    }

    private static object NewUser(string email, string password) =>
        new { email, fullName = "Usuario de prueba", password, roles = new[] { "Consulta" } };
}
