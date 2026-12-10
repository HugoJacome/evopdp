using EvoPdp.Infrastructure.Audit;
using EvoPdp.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EvoPdp.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c> to build migrations.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=evopdp_design", npg => npg.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;
        var tenant = new TenantContext();
        return new AppDbContext(options, tenant, new AuditCollector(tenant, NullRequestInfo.Instance, TimeProvider.System), TimeProvider.System);
    }
}
