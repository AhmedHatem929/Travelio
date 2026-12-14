using System.Net;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Travelio.Application.Common.Interfaces;
using Travelio.Domain.Enums;
using Travelio.Infrastructure.Services;

namespace Travelio.UnitTests;

public class ProductionReadinessTests
{
    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Travelio.API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }

    [Fact]
    public void ProductionConfigurationValidator_InProduction_RejectsMissingSecretsWildcardCorsAndDemoSeeding()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "",
                ["Jwt:SigningKey"] = "too-short",
                ["DataProtection:KeyRingPath"] = "",
                ["EvidenceStorage:RootPath"] = "",
                ["Database:MigrateOnStartup"] = "true",
                ["Database:SeedOnStartup"] = "true",
                ["Auth:UseHttpOnlyCookies"] = "false",
                ["Email:Enabled"] = "false",
                ["Cors:AllowedOrigins:0"] = "*"
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationValidator.Validate(new StubHostEnvironment(Environments.Production), config));

        Assert.Contains("DefaultConnection", ex.Message);
        Assert.Contains("Jwt:SigningKey", ex.Message);
        Assert.Contains("DataProtection:KeyRingPath", ex.Message);
        Assert.Contains("EvidenceStorage:RootPath", ex.Message);
        Assert.Contains("SeedOnStartup", ex.Message);
        Assert.Contains("SeedCoreDataOnStartup", ex.Message);
        Assert.Contains("MigrateOnStartup", ex.Message);
        Assert.Contains("AllowedHosts", ex.Message);
        Assert.Contains("UseHttpOnlyCookies", ex.Message);
        Assert.Contains("Email delivery", ex.Message);
        Assert.Contains("KnownProxies", ex.Message);
        Assert.Contains("AllowedOrigins", ex.Message);
    }

    [Fact]
    public void ProductionConfigurationValidator_InProduction_RejectsPlainHttpNonLoopbackCors()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=prod-sql;Database=TravelioDb;Trusted_Connection=True;",
                ["Jwt:SigningKey"] = "A_Secure_Random_Key_With_At_Least_32_Characters!",
                ["DataProtection:KeyRingPath"] = "/var/keys",
                ["EvidenceStorage:RootPath"] = "/var/evidence",
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = "false",
                ["Database:SeedCoreDataOnStartup"] = "true",
                ["AllowedHosts"] = "travelio.example.com",
                ["Auth:UseHttpOnlyCookies"] = "true",
                ["Email:Enabled"] = "true",
                ["Email:SmtpHost"] = "smtp.example.net",
                ["Email:SmtpPort"] = "587",
                ["Email:FromAddress"] = "no-reply@example.com",
                ["Email:UseSsl"] = "true",
                ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.2",
                ["Cors:AllowedOrigins:0"] = "http://travelio.example.com"
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationValidator.Validate(new StubHostEnvironment(Environments.Production), config));

        Assert.Contains("must use HTTPS", ex.Message);
    }

    [Fact]
    public void ProductionConfigurationValidator_InProduction_AcceptsValidConfiguration()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=prod-sql;Database=TravelioDb;Trusted_Connection=True;",
                ["Jwt:SigningKey"] = "A_Secure_Random_Key_With_At_Least_32_Characters!",
                ["DataProtection:KeyRingPath"] = "/var/keys",
                ["EvidenceStorage:RootPath"] = "/var/evidence",
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = "false",
                ["Database:SeedCoreDataOnStartup"] = "true",
                ["AllowedHosts"] = "app.example.com",
                ["Auth:UseHttpOnlyCookies"] = "true",
                ["Email:Enabled"] = "true",
                ["Email:SmtpHost"] = "smtp.example.net",
                ["Email:SmtpPort"] = "587",
                ["Email:FromAddress"] = "no-reply@example.com",
                ["Email:UseSsl"] = "true",
                ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.2"
            })
            .Build();

        ProductionConfigurationValidator.Validate(new StubHostEnvironment(Environments.Production), config);
    }

    [Fact]
    public void ProductionConfigurationValidator_RejectsRelativePersistentStoragePaths()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DataProtection:KeyRingPath"] = "keys",
                ["EvidenceStorage:RootPath"] = "evidence"
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationValidator.Validate(new StubHostEnvironment(Environments.Production), config));

        Assert.Contains("DataProtection:KeyRingPath", ex.Message);
        Assert.Contains("EvidenceStorage:RootPath", ex.Message);
    }

    [Fact]
    public void ProductionConfigurationValidator_AllowsEmptyCorsForSameOriginHosting()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=prod-sql;Database=TravelioDb;Trusted_Connection=True;",
                ["Jwt:SigningKey"] = "A_Secure_Random_Key_With_At_Least_32_Characters!",
                ["DataProtection:KeyRingPath"] = "/var/keys",
                ["EvidenceStorage:RootPath"] = "/var/evidence",
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = "false",
                ["Database:SeedCoreDataOnStartup"] = "true",
                ["AllowedHosts"] = "app.example.com",
                ["Auth:UseHttpOnlyCookies"] = "true",
                ["Email:Enabled"] = "true",
                ["Email:SmtpHost"] = "smtp.example.net",
                ["Email:SmtpPort"] = "587",
                ["Email:FromAddress"] = "no-reply@example.com",
                ["Email:UseSsl"] = "true",
                ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.2",
                ["Cors:AllowedOrigins"] = ""
            })
            .Build();

        ProductionConfigurationValidator.Validate(new StubHostEnvironment(Environments.Production), config);
    }

    [Fact]
    public async Task AiPlanner_WhenEnabledAndMockReturnsValidJson_ParsesSuggestedStops()
    {
        var destId = Guid.NewGuid();
        var innerJson = $$"""
            {
              "planningSummary": "Curated Cairo itinerary",
              "stops": [
                {
                  "entityId": "{{destId}}",
                  "stopType": "Destination",
                  "dayNumber": 1,
                  "orderIndex": 1,
                  "rationale": "Matches history interest"
                }
              ]
            }
            """;
        var openAiEnvelope = System.Text.Json.JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content = innerJson } } }
        });

        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(openAiEnvelope, Encoding.UTF8, "application/json")
            }));

        var service = new GroundedOpenAiCompatiblePlannerService(
            http,
            Options.Create(new AiPlannerOptions
            {
                Enabled = true,
                Endpoint = "https://mock-ai.local/v1/chat/completions",
                ApiKey = "mock-key",
                Model = "gpt-4o-mini",
                TimeoutSeconds = 5
            }),
            NullLogger<GroundedOpenAiCompatiblePlannerService>.Instance);

        var output = await service.SuggestItineraryAsync(new AiPlanningInput(
            "Cairo & Giza", "Giza", 1, 2, 1500m, "EGP", ["history"], TripPace.Moderate, false,
            [new GroundedCatalogCandidate(destId, ItineraryStopType.Destination, "Giza Pyramids", "Monument", "Giza", 120, 540m, 540m, "EGP", "08:00-17:00", "https://egymonuments.gov.eg/", true, false)]));

        Assert.True(output.Available);
        Assert.Equal("Curated Cairo itinerary", output.PlanningSummary);
        Assert.Single(output.SuggestedStops);
        Assert.Equal(destId, output.SuggestedStops[0].EntityId);
    }

    [Fact]
    public async Task AiPlanner_WhenMockFails_DegradesGracefullyWithoutThrowing()
    {
        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        var service = new GroundedOpenAiCompatiblePlannerService(
            http,
            Options.Create(new AiPlannerOptions
            {
                Enabled = true,
                Endpoint = "https://mock-ai.local/v1/chat/completions",
                ApiKey = "mock-key",
                TimeoutSeconds = 2
            }),
            NullLogger<GroundedOpenAiCompatiblePlannerService>.Instance);

        var output = await service.SuggestItineraryAsync(new AiPlanningInput(
            "Cairo & Giza", "Giza", 1, 2, 1500m, "EGP", ["history"], TripPace.Moderate, false, []));

        Assert.False(output.Available);
        Assert.Empty(output.SuggestedStops);
        Assert.Contains("HTTP 503", output.FallbackReason);
    }

    [Fact]
    public async Task MapService_UsesMockRouteWhenAvailable_AndFallsBackToHaversineOnError()
    {
        using var okHttp = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"routes":[{"distance":12340}]}""", Encoding.UTF8, "application/json")
            }));

        var okService = new MapGeocodingService(
            okHttp,
            Options.Create(new MapServiceOptions { Enabled = true, RoutingEndpoint = "https://mock-map.local/route/v1/driving" }));

        var okResult = await okService.EstimateDistanceAsync(30.0m, 31.2m, 29.98m, 31.13m);
        Assert.True(okResult.UsedExternalMapService);
        Assert.Equal(12.34, okResult.DistanceKm);

        using var failHttp = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.BadGateway)));

        var fallbackService = new MapGeocodingService(
            failHttp,
            Options.Create(new MapServiceOptions { Enabled = true, RoutingEndpoint = "https://mock-map.local/route/v1/driving" }));

        var fallbackResult = await fallbackService.EstimateDistanceAsync(30.0444m, 31.2357m, 29.9792m, 31.1342m);
        Assert.False(fallbackResult.UsedExternalMapService);
        Assert.True(fallbackResult.DistanceKm > 5.0 && fallbackResult.DistanceKm < 25.0);
    }

    [Fact]
    public async Task SmtpEmailService_SkipsWhenUnconfigured_AndReturnsFallbackWhenUnreachable()
    {
        var skippedService = new SmtpEmailService(
            Options.Create(new EmailOptions { Enabled = false }),
            NullLogger<SmtpEmailService>.Instance);

        var skipped = await skippedService.SendAsync(new EmailMessage("user@example.com", "Test", "Body"));
        Assert.Equal(EmailDeliveryStatus.SkippedNotConfigured, skipped);

        var unreachableService = new SmtpEmailService(
            Options.Create(new EmailOptions
            {
                Enabled = true,
                SmtpHost = "127.0.0.1",
                SmtpPort = 65432,
                FromAddress = "noreply@travelio.invalid",
                UseSsl = false
            }),
            NullLogger<SmtpEmailService>.Instance);

        var failed = await unreachableService.SendAsync(new EmailMessage("user@example.com", "Test", "Body"));
        Assert.Equal(EmailDeliveryStatus.FailedFallback, failed);
    }

    [Fact]
    public async Task LocalEncryptedEvidenceStorage_EncryptsAndDecryptsAcrossPersistentKeyRing()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "travelio-dp-unit-" + Guid.NewGuid().ToString("N"));
        var keyDir = Path.Combine(tempRoot, "keys");
        var evDir = Path.Combine(tempRoot, "evidence");

        try
        {
            var services = new ServiceCollection();
            services.AddDataProtection()
                .SetApplicationName("Travelio.API")
                .PersistKeysToFileSystem(new DirectoryInfo(keyDir));
            using var sp = services.BuildServiceProvider();
            var dp = sp.GetRequiredService<IDataProtectionProvider>();

            var storage = new LocalEncryptedEvidenceStorageService(
                Options.Create(new EvidenceStorageOptions { RootPath = evDir }), dp);

            var payload = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 };
            await using var input = new MemoryStream(payload);
            var stored = await storage.SaveEncryptedAsync(input, "test.pdf", "application/pdf");

            var (decryptedStream, contentType, fileName) = await storage.OpenDecryptedAsync(
                stored.StorageKey, stored.OriginalFileName, stored.ContentType);

            await using var ms = new MemoryStream();
            await decryptedStream.CopyToAsync(ms);

            Assert.Equal("application/pdf", contentType);
            Assert.Equal("test.pdf", fileName);
            Assert.Equal(payload, ms.ToArray());
            Assert.NotEmpty(Directory.GetFiles(keyDir, "*.xml"));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
