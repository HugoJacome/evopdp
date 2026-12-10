using System.Security.Claims;
using EvoPdp.Api.Infrastructure;
using EvoPdp.Application.Abstractions;
using EvoPdp.Infrastructure.Identity;
using EvoPdp.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EvoPdp.Api.Endpoints;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/auth").WithTags("Autenticación");
        g.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting("login");
        g.MapPost("/login/2fa", TwoFactorAsync).AllowAnonymous().RequireRateLimiting("login");
        g.MapPost("/logout", LogoutAsync).RequireAuthorization();
        g.MapGet("/me", MeAsync).RequireAuthorization();
        g.MapGet("/2fa/setup", SetupAsync).RequireAuthorization();
        g.MapPost("/2fa/enable", EnableAsync).RequireAuthorization();
        return g;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, AuthService auth, HttpContext http, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        if (!result.IsSuccess)
        {
            var status = result.Error == "locked_out" ? StatusCodes.Status423Locked : StatusCodes.Status401Unauthorized;
            return Problems.Result(result.Error, status);
        }

        var outcome = result.Value!;
        await http.SignInAsync(outcome.AuthScheme, outcome.Principal!);
        return TypedResults.Ok(new LoginResponse(outcome.Status));
    }

    private static async Task<IResult> TwoFactorAsync(TwoFactorRequest request, AuthService auth, ITenantContext tenant, HttpContext http, CancellationToken ct)
    {
        var pending = await http.AuthenticateAsync(AuthClaims.PendingScheme);
        if (!pending.Succeeded
            || !Guid.TryParse(pending.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || !Guid.TryParse(pending.Principal.FindFirstValue(AuthClaims.TenantId), out var tenantId))
        {
            return Problems.Result("invalid_credentials", StatusCodes.Status401Unauthorized);
        }

        tenant.Set(tenantId, null);
        var result = await auth.CompleteTwoFactorAsync(userId, request, ct);
        if (!result.IsSuccess)
        {
            if (result.Error == "locked_out")
            {
                await http.SignOutAsync(AuthClaims.PendingScheme);
                return Problems.Result(result.Error, StatusCodes.Status423Locked);
            }

            return Problems.Result(result.Error, StatusCodes.Status401Unauthorized);
        }

        await http.SignOutAsync(AuthClaims.PendingScheme);
        await http.SignInAsync(AuthClaims.AuthScheme, result.Value!);
        return TypedResults.Ok(new LoginResponse("ok"));
    }

    private static async Task<NoContent> LogoutAsync(AuthService auth, HttpContext http, CancellationToken ct)
    {
        await auth.LogoutAsync(http.User.SessionId(), ct);
        await http.SignOutAsync(AuthClaims.AuthScheme);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<MeDto>> MeAsync(ClaimsPrincipal user, UserAdminService users, CancellationToken ct) =>
        TypedResults.Ok(await users.GetMeAsync(user.UserId(), user.FindFirstValue(AuthClaims.Mfa) == "1", ct));

    private static async Task<Ok<TwoFactorSetupDto>> SetupAsync(ClaimsPrincipal user, AuthService auth, CancellationToken ct) =>
        TypedResults.Ok(await auth.BeginTwoFactorSetupAsync(user.UserId(), ct));

    private static async Task<IResult> EnableAsync(EnableTwoFactorRequest request, ClaimsPrincipal user, AuthService auth, HttpContext http, CancellationToken ct)
    {
        var result = await auth.EnableTwoFactorAsync(user.UserId(), user.SessionId(), request.Code, ct);
        if (!result.IsSuccess)
        {
            return Problems.Result(result.Error);
        }

        await http.SignInAsync(AuthClaims.AuthScheme, result.Value.Principal);
        return TypedResults.Ok(new RecoveryCodesDto(result.Value.Codes));
    }
}
