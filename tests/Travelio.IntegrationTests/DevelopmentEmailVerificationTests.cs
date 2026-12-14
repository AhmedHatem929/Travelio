using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Travelio.Application.Features.Auth;
using Travelio.Infrastructure.Identity;

namespace Travelio.IntegrationTests;

public sealed class DevelopmentEmailVerificationTests : IAsyncLifetime
{
    private readonly TravelioWebApplicationFactory _factory = new()
    {
        EnvironmentName = "Development"
    };
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _factory.InitializeAsync();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task LocalTokenEndpointCanVerifyNewAccountWithoutReturningTokenFromRegistration()
    {
        var email = $"dev-verify-{Guid.NewGuid():N}@example.test";
        const string password = "TravelioPass123!";
        var registrationResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, password, "Development Verification", "en", true));

        Assert.Equal(HttpStatusCode.Created, registrationResponse.StatusCode);
        var registrationBody = await registrationResponse.Content.ReadAsStringAsync();
        var registration = JsonSerializer.Deserialize<RegistrationResponse>(
            registrationBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(registration);
        Assert.Equal("SkippedNotConfigured", registration.EmailVerificationStatus);
        Assert.DoesNotContain("\"token\"", registrationBody, StringComparison.OrdinalIgnoreCase);

        var unverifiedLogin = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password));
        Assert.NotEqual(HttpStatusCode.OK, unverifiedLogin.StatusCode);

        using var crossOriginRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "/_development/email-verification-token")
        {
            Content = JsonContent.Create(new ResendVerificationRequest(email))
        };
        crossOriginRequest.Headers.TryAddWithoutValidation("Origin", "https://untrusted.example");
        var crossOriginResponse = await _client.SendAsync(crossOriginRequest);
        Assert.Equal(HttpStatusCode.NotFound, crossOriginResponse.StatusCode);

        var tokenResponse = await _client.PostAsJsonAsync(
            "/_development/email-verification-token",
            new ResendVerificationRequest(email));
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        Assert.Contains("no-store", tokenResponse.Headers.CacheControl?.ToString());
        var tokenPayload = await tokenResponse.Content
            .ReadFromJsonAsync<DevelopmentEmailVerificationTokenResponse>();
        Assert.NotNull(tokenPayload);
        Assert.Equal(registration.UserId, tokenPayload.UserId);
        Assert.False(string.IsNullOrWhiteSpace(tokenPayload.Token));

        var verificationResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(tokenPayload.UserId, tokenPayload.Token));
        Assert.Equal(HttpStatusCode.OK, verificationResponse.StatusCode);

        var verifiedLogin = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, verifiedLogin.StatusCode);
    }

    private sealed record DevelopmentEmailVerificationTokenResponse(Guid UserId, string Token);
}

public sealed class ProductionEmailVerificationTests : IAsyncLifetime
{
    private const string Email = "unverified-production-test@example.test";
    private const string Password = "TravelioPass123!";
    private readonly TravelioWebApplicationFactory _factory = new()
    {
        EnvironmentName = "Production",
        SeedTestData = false
    };
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = Email,
            Email = Email,
            EmailConfirmed = false,
            FullName = "Unverified Production Test"
        };
        var createResult = await userManager.CreateAsync(user, Password);
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Code)));
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ProductionDoesNotExposeDevelopmentTokenEndpointOrAllowUnverifiedLogin()
    {
        var tokenResponse = await _client.PostAsJsonAsync(
            "/_development/email-verification-token",
            new ResendVerificationRequest(Email));
        Assert.Equal(HttpStatusCode.NotFound, tokenResponse.StatusCode);

        var csrfResponse = await _client.GetAsync("/api/v1/auth/csrf-token");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var csrfToken = await csrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(csrfToken);

        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(Email, Password))
        };
        loginRequest.Headers.TryAddWithoutValidation("X-CSRF-Token", csrfToken.RequestToken);
        var loginResponse = await _client.SendAsync(loginRequest);
        Assert.NotEqual(HttpStatusCode.OK, loginResponse.StatusCode);
        Assert.Contains(
            "Confirm your email address before signing in",
            await loginResponse.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    private sealed record CsrfTokenResponse(string RequestToken);
}
