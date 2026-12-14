using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Travelio.Application.Features.Auth;
using Travelio.API.Services;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly AuthCookieManager _cookies;
    private readonly IAntiforgery _antiforgery;

    public AuthController(IAuthService auth, AuthCookieManager cookies, IAntiforgery antiforgery)
    {
        _auth = auth;
        _cookies = cookies;
        _antiforgery = antiforgery;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RegistrationResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<RegistrationResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, ct);
        return CreatedAtAction(nameof(UsersController.GetMe), "Users", null, result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var auth = await _auth.LoginAsync(request, ct);
        return Ok(_cookies.Apply(Response, auth));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(
        [FromBody] RefreshTokenRequest? request,
        CancellationToken ct)
    {
        var refreshToken = _cookies.Enabled
            ? _cookies.GetRefreshToken(Request)
            : request?.RefreshToken;
        var auth = await _auth.RefreshAsync(new RefreshTokenRequest(refreshToken), ct);
        return Ok(_cookies.Apply(Response, auth));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequest? request,
        CancellationToken ct)
    {
        var refreshToken = _cookies.Enabled
            ? _cookies.GetRefreshToken(Request)
            : request?.RefreshToken;
        await _auth.RevokeRefreshTokenAsync(refreshToken, ct);
        _cookies.Clear(Response);
        return NoContent();
    }

    [HttpGet("csrf-token")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetCsrfToken()
    {
        if (!_cookies.Enabled)
        {
            return NotFound();
        }

        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { requestToken = tokens.RequestToken });
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken ct)
    {
        await _auth.VerifyEmailAsync(request, ct);
        return Ok(new { verified = true });
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendVerification(
        [FromBody] ResendVerificationRequest request,
        CancellationToken ct)
    {
        await _auth.RequestEmailVerificationAsync(request.Email, ct);
        return Accepted(new { message = "If the account needs verification, a confirmation email will be sent." });
    }

    [HttpPost("guest-session")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GuestSessionResponse), StatusCodes.Status200OK)]
    public ActionResult<GuestSessionResponse> CreateGuestSession() =>
        Ok(_auth.IssueGuestSession());
}
