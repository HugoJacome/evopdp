using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using EvoPdp.Shared;

namespace EvoPdp.Api.Tests.Support;

public static class Session
{
    private static readonly ConcurrentDictionary<string, string> Keys = new();

    public static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password = ApiFixture.Password) =>
        await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    /// <summary>Logs in and completes (or first configures) the second factor when needed.</summary>
    public static async Task<HttpClient> LoginAsync(ApiFixture fx, string email)
    {
        var client = fx.CreateClient();
        var res = await PostLoginAsync(client, email);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var status = (await res.Content.ReadFromJsonAsync<LoginResponse>())!.Status;
        if (status == "2fa_required")
        {
            var code = Totp.Code(Keys[email]);
            var r2 = await client.PostAsJsonAsync("/api/auth/login/2fa", new TwoFactorRequest(code));
            Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        }
        else if (status == "2fa_setup_required")
        {
            await EnableTwoFactorAsync(client, email);
        }

        return client;
    }

    public static async Task<IReadOnlyList<string>> EnableTwoFactorAsync(HttpClient client, string email)
    {
        var setup = (await client.GetFromJsonAsync<TwoFactorSetupDto>("/api/auth/2fa/setup"))!;
        Keys[email] = setup.SharedKey;
        var res = await client.PostAsJsonAsync("/api/auth/2fa/enable", new EnableTwoFactorRequest(Totp.Code(setup.SharedKey)));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<RecoveryCodesDto>())!.Codes;
    }

    public static string KeyOf(string email) => Keys[email];
}

public static class DemoUsers
{
    public const string Admin = "paola.cueva@ejemplo.gob.ec";
    public const string Dpo = "carla.mena@ejemplo.gob.ec";
    public const string Ciso = "diego.paredes@ejemplo.gob.ec";
    public const string Owner = "sofia.ruiz@ejemplo.gob.ec";
    public const string Auditor = "andres.toapanta@ejemplo.gob.ec";
    public const string Viewer = "luis.freire@ejemplo.gob.ec";
}
