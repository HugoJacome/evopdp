using System.Security.Claims;
using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Identity;

namespace EvoPdp.Api.Infrastructure;

/// <summary>
/// Endpoint filter for role × module × action (AC-ID-06). Also blocks business endpoints for roles that demand
/// 2FA until the session was opened with a second factor (AC-ID-02).
/// </summary>
public static class PermissionFilter
{
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string module, PermissionAction action)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return TypedResults.Unauthorized();
            }

            var perms = http.RequestServices.GetRequiredService<PermissionService>();
            if (http.User.FindFirstValue(AuthClaims.Mfa) != "1" && await perms.RequiresTwoFactorAsync(userId, http.RequestAborted))
            {
                return Problems.Result("2fa_required", StatusCodes.Status403Forbidden);
            }

            if (!await perms.HasAsync(userId, module, action, http.RequestAborted))
            {
                return Problems.Result("forbidden", StatusCodes.Status403Forbidden);
            }

            return await next(ctx);
        });

    public static Guid UserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static Guid SessionId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(AuthClaims.SessionId)!);
}
