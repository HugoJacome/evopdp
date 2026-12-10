using EvoPdp.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace EvoPdp.Api.Infrastructure;

public static class AuthSetup
{
    public static IServiceCollection AddEvoPdpAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(AuthClaims.AuthScheme)
            .AddCookie(AuthClaims.AuthScheme, o =>
            {
                o.Cookie.Name = "__Host-evopdp";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                o.Cookie.Path = "/";
                o.ExpireTimeSpan = TimeSpan.FromHours(10);
                o.SlidingExpiration = true;
                o.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = ctx => Status(ctx.Response, StatusCodes.Status401Unauthorized),
                    OnRedirectToAccessDenied = ctx => Status(ctx.Response, StatusCodes.Status403Forbidden),
                    OnValidatePrincipal = async ctx =>
                    {
                        var validator = ctx.HttpContext.RequestServices.GetRequiredService<SessionValidator>();
                        if (ctx.Principal is null || !await validator.ValidateAsync(ctx.Principal, ctx.HttpContext.RequestAborted))
                        {
                            ctx.RejectPrincipal();
                        }
                    },
                };
            })
            .AddCookie(AuthClaims.PendingScheme, o =>
            {
                o.Cookie.Name = "__Host-evopdp-2fa";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                o.SlidingExpiration = false;
            });
        services.AddAuthorization();
        return services;
    }

    private static Task Status(HttpResponse response, int code)
    {
        response.StatusCode = code;
        return Task.CompletedTask;
    }
}
