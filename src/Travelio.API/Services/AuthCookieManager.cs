using Microsoft.Extensions.Options;
using Travelio.Application.Features.Auth;
using Travelio.Infrastructure.Identity;

namespace Travelio.API.Services;

public sealed class AuthCookieOptions
{
    public const string SectionName = "Auth";
    public bool UseHttpOnlyCookies { get; set; } = true;
}

public sealed class AuthCookieManager
{
    private readonly AuthCookieOptions _options;
    private readonly JwtOptions _jwtOptions;

    public AuthCookieManager(
        IOptions<AuthCookieOptions> options,
        IOptions<JwtOptions> jwtOptions)
    {
        _options = options.Value;
        _jwtOptions = jwtOptions.Value;
    }

    public bool Enabled => _options.UseHttpOnlyCookies;

    public string? GetRefreshToken(HttpRequest request) =>
        request.Cookies.TryGetValue(AuthCookieDefaults.RefreshTokenName, out var token) ? token : null;

    public AuthResponse Apply(HttpResponse response, AuthResponse auth)
    {
        if (!Enabled)
        {
            return auth;
        }

        response.Cookies.Append(
            AuthCookieDefaults.AccessTokenName,
            auth.AccessToken ?? string.Empty,
            CreateCookieOptions(auth.ExpiresAt));
        response.Cookies.Append(
            AuthCookieDefaults.RefreshTokenName,
            auth.RefreshToken ?? string.Empty,
            CreateCookieOptions(DateTimeOffset.UtcNow.AddDays(_jwtOptions.RefreshTokenDays)));

        return auth with { AccessToken = null, RefreshToken = null };
    }

    public void Clear(HttpResponse response)
    {
        if (!Enabled)
        {
            return;
        }

        response.Cookies.Delete(AuthCookieDefaults.AccessTokenName, CreateCookieOptions());
        response.Cookies.Delete(AuthCookieDefaults.RefreshTokenName, CreateCookieOptions());
    }

    private static CookieOptions CreateCookieOptions(DateTimeOffset? expires = null) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            Expires = expires
        };
}
