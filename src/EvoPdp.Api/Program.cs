using System.Threading.RateLimiting;
using EvoPdp.Api.Cli;
using EvoPdp.Api.Endpoints;
using EvoPdp.Api.Infrastructure;
using EvoPdp.Application;
using EvoPdp.Application.Abstractions;
using EvoPdp.Infrastructure;
using EvoPdp.Infrastructure.Identity;
using EvoPdp.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);
var command = args.FirstOrDefault(a => !a.StartsWith('-'));
if (command is "migrate" or "seed-demo")
{
    // CLI commands run as the platform operator (table owner): migrations and tenant provisioning.
    builder.Configuration["ConnectionStrings:App"] = builder.Configuration.GetConnectionString("Admin");
}

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).Enrich.FromLogContext().WriteTo.Console(new RenderedCompactJsonFormatter()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRequestInfo, HttpRequestInfo>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddScoped<DemoSeeder>();

var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrEmpty(keysPath))
{
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath)).SetApplicationName("EvoPdp");
}

builder.Services.AddEvoPdpAuthentication();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var limit = builder.Configuration.GetValue("RateLimiting:LoginPerMinute", 10);
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (command is not null)
{
    return await CliCommands.RunAsync(app, command, args);
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await DatabaseMigrator.MigrateAsync(app.Configuration.GetConnectionString("Admin")!, app.Configuration["Database:AppRolePassword"], CancellationToken.None);
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseEvoPdpSecurity();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapAuth();
api.MapOrg();
api.MapAdmin();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).AllowAnonymous();
app.MapFallbackToFile("index.html");

await app.RunAsync();
return 0;

public partial class Program
{
    protected Program()
    {
    }
}
