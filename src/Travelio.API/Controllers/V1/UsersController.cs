using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.API.Services;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Features.Auth;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly ICurrentUserService _currentUser;
    private readonly AuthCookieManager _cookies;

    public UsersController(
        IAuthService auth,
        ICurrentUserService currentUser,
        AuthCookieManager cookies)
    {
        _auth = auth;
        _currentUser = currentUser;
        _cookies = cookies;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _auth.GetCurrentUserProfileAsync(userId, ct));
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> UpdateMe([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _auth.UpdateCurrentUserProfileAsync(userId, request, ct));
    }

    [HttpDelete("me")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteMe(CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        await _auth.DeleteCurrentUserAccountAsync(userId, ct);
        _cookies.Clear(Response);
        return NoContent();
    }
}
