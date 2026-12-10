using EvoPdp.Application.Abstractions;
using EvoPdp.Infrastructure.Audit;
using EvoPdp.Infrastructure.Identity;
using EvoPdp.Infrastructure.Persistence;
using EvoPdp.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EvoPdp.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence and identity. <c>ConnectionStrings:App</c> must use the <c>evopdp_app</c> role
    /// (no BYPASSRLS, not table owner); <c>ConnectionStrings:Admin</c> (owner) is used only for migrations and provisioning.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<AuditCollector>();
        services.AddScoped<IAuditTrail>(sp => sp.GetRequiredService<AuditCollector>());

        services.AddDbContext<AppDbContext>((sp, o) => o
            .UseNpgsql(config.GetConnectionString("App"), npg => npg.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<TenantConnectionInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<AppUser>(o =>
            {
                o.Password.RequiredLength = 12;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireDigit = false;
                o.User.RequireUniqueEmail = true;
                o.Lockout.AllowedForNewUsers = false; // lockout is applied per tenant by AuthService
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddPasswordValidator<CommonPasswordValidator>();

        services.AddScoped<AuthService>();
        services.AddScoped<PermissionService>();
        services.AddScoped<SessionValidator>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<AuditChainService>();
        return services;
    }
}
