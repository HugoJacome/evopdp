using EvoPdp.Application.Audit;
using EvoPdp.Application.Catalogs;
using EvoPdp.Application.Org;
using EvoPdp.Application.Platform;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace EvoPdp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<SaveOrgUnitValidator>(ServiceLifetime.Singleton);
        services.AddScoped<OrgService>();
        services.AddScoped<AuditQueries>();
        services.AddScoped<CatalogQueries>();
        services.AddScoped<TenantProvisioner>();
        return services;
    }
}
