using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Identity;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;
using Travelio.Infrastructure.Persistence.Seed;
using ApiProgram = global::Program;

namespace Travelio.PlaywrightTestHost;

internal sealed class TestApiFactory : WebApplicationFactory<ApiProgram>
{
    private readonly string _connectionString;
    private readonly SqliteConnection _keeperConnection;
    private readonly string _evidenceDir;

    public TestApiFactory()
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"travelio-playwright-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString();
        _keeperConnection = new SqliteConnection(_connectionString);
        _evidenceDir = Path.Combine(
            Path.GetTempPath(),
            "travelio-playwright-test-" + Guid.NewGuid().ToString("N"));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var apiContentRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "src",
            "Travelio.API"));
        builder.UseContentRoot(apiContentRoot);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=unused;",
                ["Jwt:SigningKey"] = "PlaywrightTestOnlySigningKey_AtLeast32Characters_Long!",
                ["Jwt:Issuer"] = "Travelio.API",
                ["Jwt:Audience"] = "Travelio.Clients",
                ["Auth:UseHttpOnlyCookies"] = "false",
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = "false",
                ["Database:SeedCoreDataOnStartup"] = "false",
                ["EvidenceStorage:RootPath"] = _evidenceDir,
                ["DataProtection:KeyRingPath"] = Path.Combine(_evidenceDir, "dp-keys"),
                ["AiPlanner:Enabled"] = "false",
                ["MapService:Enabled"] = "false",
                ["Email:Enabled"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<TravelioDbContext>>();
            services.RemoveAll<DbContextOptions<TravelioDbContext>>();
            services.RemoveAll<TravelioDbContext>();
            services.RemoveAll<DbConnection>();
            services.AddDbContext<TravelioDbContext>(options => options.UseSqlite(_connectionString));
        });
    }

    public async Task InitializeAsync()
    {
        await _keeperConnection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
        await db.Database.EnsureCreatedAsync();

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await TravelioDataSeeder.SeedAsync(db, userManager, roleManager, includeDemoUsersAndSampleCatalog: true);
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keeperConnection.DisposeAsync();
        if (Directory.Exists(_evidenceDir))
        {
            Directory.Delete(_evidenceDir, recursive: true);
        }
    }
}
