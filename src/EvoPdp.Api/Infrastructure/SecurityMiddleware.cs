using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EvoPdp.Api.Infrastructure;

/// <summary>
/// CSRF defence for the cookie API: unsafe methods must carry the <c>X-EvoPdp-Client</c> header, which a cross-site form
/// cannot send and a cross-origin script cannot send without a CORS preflight (CORS is not enabled). Cookies are
/// SameSite=Strict as well. Also adds the security headers of RNF-04.
/// </summary>
public static partial class SecurityMiddleware
{
    public const string ClientHeader = "X-EvoPdp-Client";

    public static IApplicationBuilder UseEvoPdpSecurity(this IApplicationBuilder app)
    {
        var env = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>();
        var csp = BuildCsp(env);
        return app.Use(async (ctx, next) =>
        {
            var headers = ctx.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers.ContentSecurityPolicy = csp;

            var unsafeMethod = !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) && !HttpMethods.IsOptions(ctx.Request.Method);
            if (unsafeMethod && ctx.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) && !ctx.Request.Headers.ContainsKey(ClientHeader))
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                await ctx.Response.WriteAsJsonAsync(Problems.From("csrf"), ctx.RequestAborted);
                return;
            }

            await next(ctx);
        });
    }

    /// <summary>
    /// Scripts are limited to 'self' plus the SHA-256 of the inline import map that the .NET build writes into index.html
    /// (it changes with every build, so it is computed at startup). MudBlazor needs inline styles.
    /// </summary>
    private static string BuildCsp(IWebHostEnvironment env)
    {
        var hashes = new StringBuilder();
        var index = env.WebRootFileProvider.GetFileInfo("index.html");
        if (index.Exists)
        {
            using var reader = new StreamReader(index.CreateReadStream());
            foreach (Match m in InlineScript().Matches(reader.ReadToEnd()))
            {
                hashes.Append(" 'sha256-").Append(Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(m.Groups[1].Value)))).Append('\'');
            }
        }

#pragma warning disable S7039 // MudBlazor applies inline styles; scripts stay restricted to 'self', WebAssembly and hashed inline JSON.
        return $"default-src 'self'; script-src 'self' 'wasm-unsafe-eval'{hashes}; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
#pragma warning restore S7039
    }

    [GeneratedRegex("<script type=\"importmap\">(.*?)</script>", RegexOptions.Singleline, 1000)]
    private static partial Regex InlineScript();
}
