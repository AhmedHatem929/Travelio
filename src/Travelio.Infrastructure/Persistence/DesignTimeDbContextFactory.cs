using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Travelio.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TravelioDbContext>
{
    public TravelioDbContext CreateDbContext(string[] args)
    {
        var envConnectionString = Environment.GetEnvironmentVariable("TRAVELIO_CONNECTION_STRING");
        var connectionString = !string.IsNullOrWhiteSpace(envConnectionString)
            ? envConnectionString
            : ResolveDevelopmentConnectionString();

        var optionsBuilder = new DbContextOptionsBuilder<TravelioDbContext>();
        optionsBuilder.UseSqlServer(connectionString, b => b.MigrationsAssembly(typeof(TravelioDbContext).Assembly.FullName));

        return new TravelioDbContext(optionsBuilder.Options);
    }

    private static string ResolveDevelopmentConnectionString()
    {
        foreach (var path in GetDevelopmentSettingsCandidatePaths())
        {
            if (!File.Exists(path))
            {
                continue;
            }

            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var connStrings) &&
                connStrings.TryGetProperty("DefaultConnection", out var defaultConn))
            {
                var value = defaultConn.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }

        throw new InvalidOperationException(
            "Design-time SQL Server connection string not found. Set TRAVELIO_CONNECTION_STRING or configure ConnectionStrings:DefaultConnection in appsettings.Development.json.");
    }

    private static IEnumerable<string> GetDevelopmentSettingsCandidatePaths()
    {
        var cwd = Directory.GetCurrentDirectory();
        yield return Path.Combine(cwd, "appsettings.Development.json");
        yield return Path.Combine(cwd, "src", "Travelio.API", "appsettings.Development.json");
        yield return Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json");

        var dir = new DirectoryInfo(cwd);
        for (var i = 0; i < 5 && dir is not null; i++, dir = dir.Parent)
        {
            yield return Path.Combine(dir.FullName, "src", "Travelio.API", "appsettings.Development.json");
        }
    }
}
