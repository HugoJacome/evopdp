using EvoPdp.Infrastructure.Persistence;

namespace EvoPdp.Api.Cli;

public static class CliCommands
{
    public static async Task<int> RunAsync(WebApplication app, string command, string[] args)
    {
        var admin = app.Configuration.GetConnectionString("Admin")
            ?? throw new InvalidOperationException("ConnectionStrings:Admin is required.");
        switch (command)
        {
            case "migrate":
                await DatabaseMigrator.MigrateAsync(admin, app.Configuration["Database:AppRolePassword"], CancellationToken.None);
                await Console.Out.WriteLineAsync("Migraciones aplicadas.");
                return 0;
            case "seed-demo":
                var slug = ArgValue(args, "--tenant") ?? "demo-tungurahua";
                await using (var scope = app.Services.CreateAsyncScope())
                {
                    var seeder = scope.ServiceProvider.GetRequiredService<DemoSeeder>();
                    var password = await seeder.SeedAsync(slug, app.Configuration["Demo:Password"], CancellationToken.None);
                    await Console.Out.WriteLineAsync($"Entidad de demostración '{slug}' lista. Contraseña de los usuarios de demo: {password}");
                }

                return 0;
            default:
                await Console.Error.WriteLineAsync($"Comando desconocido: {command}. Use: migrate | seed-demo --tenant <slug>");
                return 1;
        }
    }

    private static string? ArgValue(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
