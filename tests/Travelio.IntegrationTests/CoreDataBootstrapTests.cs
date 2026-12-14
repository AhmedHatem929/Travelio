using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;
using Travelio.Infrastructure.Persistence.Seed;

namespace Travelio.IntegrationTests;

public sealed class CoreDataBootstrapTests : IAsyncLifetime
{
    private readonly TravelioWebApplicationFactory _factory = new()
    {
        SeedCoreDataOnStartup = true,
        SeedTestData = false
    };

    public Task InitializeAsync() => _factory.InitializeAsync();

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task StartupSeedsRequiredRolesAndRegionsWithoutDemoAccountsOrCatalog()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Equal(RoleConstants.AllRoles.Length, await roleManager.Roles.CountAsync());
        Assert.Equal(3, await db.Regions.CountAsync());
        Assert.Empty(await userManager.Users.ToListAsync());
        Assert.Empty(await db.Destinations.ToListAsync());

        var existingRegion = await db.Regions.SingleAsync(region => region.Code == "cairo-giza");
        existingRegion.NameEn = "Existing edited region";
        var missingRegion = await db.Regions.SingleAsync(region => region.Code == "aswan");
        db.Regions.Remove(missingRegion);
        await db.SaveChangesAsync();

        await TravelioDataSeeder.SeedAsync(
            db,
            userManager,
            roleManager,
            includeDemoUsersAndSampleCatalog: false);

        Assert.Equal("Existing edited region", existingRegion.NameEn);
        Assert.Equal(3, await db.Regions.CountAsync());
        Assert.Empty(await userManager.Users.ToListAsync());
    }
}
