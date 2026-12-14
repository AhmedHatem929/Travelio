using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Travelio.Application.Features.Auth;

namespace Travelio.IntegrationTests;

public sealed class CookieAuthIntegrationTests : IAsyncLifetime
{
    private readonly TravelioWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory.UseHttpOnlyCookies = true;
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task CookieAuthenticationRequiresCsrfAndSupportsLoginRefreshAndLogout()
    {
        var csrfResponse = await _client.GetAsync("/api/v1/auth/csrf-token");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var csrf = await csrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(csrf);
        Assert.False(string.IsNullOrWhiteSpace(csrf.RequestToken));
        var csrfCookie = string.Join("\n", csrfResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("__Host-TravelioCsrf=", csrfCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", csrfCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", csrfCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", csrfCookie, StringComparison.OrdinalIgnoreCase);

        using (var missingTokenRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout")
        {
            Content = JsonContent.Create(new RefreshTokenRequest(null))
        })
        {
            var missingTokenResponse = await _client.SendAsync(missingTokenRequest);
            Assert.Equal(HttpStatusCode.BadRequest, missingTokenResponse.StatusCode);
        }

        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("admin@travelio.demo", "Travelio@Demo123!"))
        };
        loginRequest.Headers.Add("X-CSRF-Token", csrf.RequestToken);
        var loginResponse = await _client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.Null(auth.AccessToken);
        Assert.Null(auth.RefreshToken);

        var setCookies = string.Join("\n", loginResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("__Host-TravelioAccess=", setCookies, StringComparison.Ordinal);
        Assert.Contains("__Host-TravelioRefresh=", setCookies, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", setCookies, StringComparison.OrdinalIgnoreCase);

        var profile = await _client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);

        using (var staleTokenRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout")
        {
            Content = JsonContent.Create(new RefreshTokenRequest(null))
        })
        {
            staleTokenRequest.Headers.Add("X-CSRF-Token", csrf.RequestToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(staleTokenRequest)).StatusCode);
        }

        csrf = await GetCsrfTokenAsync();
        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh")
        {
            Content = JsonContent.Create(new RefreshTokenRequest(null))
        };
        refreshRequest.Headers.Add("X-CSRF-Token", csrf.RequestToken);
        var refreshResponse = await _client.SendAsync(refreshRequest);
        Assert.True(
            refreshResponse.StatusCode == HttpStatusCode.OK,
            $"Expected refresh success but got {(int)refreshResponse.StatusCode}: {await refreshResponse.Content.ReadAsStringAsync()}");
        var refreshedAuth = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(refreshedAuth);
        Assert.Null(refreshedAuth.AccessToken);
        Assert.Null(refreshedAuth.RefreshToken);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout")
        {
            Content = JsonContent.Create(new RefreshTokenRequest(null))
        };
        logoutRequest.Headers.Add("X-CSRF-Token", csrf.RequestToken);
        var logoutResponse = await _client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/users/me")).StatusCode);

        csrf = await GetCsrfTokenAsync();
        using var secondLoginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("admin@travelio.demo", "Travelio@Demo123!"))
        };
        secondLoginRequest.Headers.Add("X-CSRF-Token", csrf.RequestToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(secondLoginRequest)).StatusCode);
    }

    private async Task<CsrfTokenResponse> GetCsrfTokenAsync()
    {
        var response = await _client.GetAsync("/api/v1/auth/csrf-token");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(token);
        return token;
    }

    private sealed record CsrfTokenResponse(string RequestToken);
}
