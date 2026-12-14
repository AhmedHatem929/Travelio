using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;
using Travelio.Infrastructure.Persistence.Seed;

namespace Travelio.IntegrationTests;

public sealed class TravelioWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly string _evidenceDir = Path.Combine(Path.GetTempPath(), "travelio-test-evidence-" + Guid.NewGuid().ToString("N"));
    public string EnvironmentName { get; set; } = "Testing";
    public bool UseHttpOnlyCookies { get; set; }
    public bool SeedCoreDataOnStartup { get; set; }
    public bool SeedTestData { get; set; } = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var isProduction = string.Equals(EnvironmentName, "Production", StringComparison.OrdinalIgnoreCase);
        builder.UseEnvironment(EnvironmentName);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["AllowedHosts"] = isProduction ? "localhost;127.0.0.1" : "*",
                ["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=unused;",
                ["Jwt:SigningKey"] = "TestOnlySigningKey_MustBeAtLeast32CharactersLong_12345!",
                ["Jwt:Issuer"] = "Travelio.API",
                ["Jwt:Audience"] = "Travelio.Clients",
                ["Auth:UseHttpOnlyCookies"] = (UseHttpOnlyCookies || isProduction).ToString(),
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = "false",
                ["Database:SeedCoreDataOnStartup"] = (SeedCoreDataOnStartup || isProduction).ToString(),
                ["RateLimiting:AuthPermitLimit"] = "500",
                ["RateLimiting:PlanningPermitLimit"] = "500",
                ["RateLimiting:ReportingPermitLimit"] = "500",
                ["EvidenceStorage:RootPath"] = _evidenceDir,
                ["DataProtection:KeyRingPath"] = Path.Combine(_evidenceDir, "dp-keys"),
                ["AiPlanner:Enabled"] = "false",
                ["MapService:Enabled"] = "false",
                ["Email:Enabled"] = isProduction.ToString(),
                ["Email:SmtpHost"] = isProduction ? "smtp.example.invalid" : "",
                ["Email:SmtpPort"] = "587",
                ["Email:FromAddress"] = isProduction ? "noreply@example.invalid" : "",
                ["Email:UseSsl"] = isProduction.ToString(),
                ["ForwardedHeaders:KnownProxies:0"] = isProduction ? "127.0.0.1" : null
            };
            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<TravelioDbContext>>();
            services.RemoveAll<DbContextOptions<TravelioDbContext>>();
            services.RemoveAll<TravelioDbContext>();
            services.RemoveAll<DbConnection>();

            services.AddDbContext<TravelioDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TravelioDbContext>()
            .UseSqlite(_connection)
            .Options;
        await using (var setupDb = new TravelioDbContext(options))
        {
            await setupDb.Database.EnsureCreatedAsync();
        }

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
        if (!SeedTestData)
        {
            return;
        }

        var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleMgr = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await TravelioDataSeeder.SeedAsync(db, userMgr, roleMgr, includeDemoUsersAndSampleCatalog: true);
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        if (Directory.Exists(_evidenceDir))
        {
            Directory.Delete(_evidenceDir, recursive: true);
        }
        await base.DisposeAsync();
    }
}
