using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Activities;
using Travelio.Application.Features.Guides;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/providers/me")]
[Authorize]
public sealed class ProviderOfferingsController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;
    private readonly IGuideAndProviderService _providers;
    private readonly IActivityService _activities;
    private readonly ISouvenirShopService _shops;

    public ProviderOfferingsController(
        ICurrentUserService currentUser,
        IGuideAndProviderService providers,
        IActivityService activities,
        ISouvenirShopService shops)
    {
        _currentUser = currentUser;
        _providers = providers;
        _activities = activities;
        _shops = shops;
    }

    [HttpGet("activities")]
    [ProducesResponseType(typeof(PagedResult<ActivityDetailDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ActivityDetailDto>>> GetActivities(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string locale = "en",
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _activities.GetMyProviderActivitiesAsync(
            userId, new PaginationParams { Page = page, PageSize = pageSize }, locale, ct));
    }

    [HttpPost("activities")]
    [ProducesResponseType(typeof(ActivityDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActivityDetailDto>> CreateActivity(
        [FromBody] CreateActivityRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var result = await _activities.CreateProviderActivityAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("activities/{id:guid}")]
    [ProducesResponseType(typeof(ActivityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActivityDetailDto>> UpdateActivity(
        Guid id,
        [FromBody] UpdateActivityRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _activities.UpdateProviderActivityAsync(userId, id, request, ct));
    }

    [HttpDelete("activities/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveActivity(Guid id, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        await _activities.ArchiveProviderActivityAsync(userId, id, ct);
        return NoContent();
    }

    [HttpGet("souvenir-shops")]
    [ProducesResponseType(typeof(PagedResult<SouvenirShopDetailDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SouvenirShopDetailDto>>> GetShops(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string locale = "en",
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _shops.GetMyProviderShopsAsync(
            userId, new PaginationParams { Page = page, PageSize = pageSize }, locale, ct));
    }

    [HttpPost("souvenir-shops")]
    [ProducesResponseType(typeof(SouvenirShopDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<SouvenirShopDetailDto>> CreateShop(
        [FromBody] CreateSouvenirShopRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var result = await _shops.CreateProviderShopAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("souvenir-shops/{id:guid}")]
    [ProducesResponseType(typeof(SouvenirShopDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SouvenirShopDetailDto>> UpdateShop(
        Guid id,
        [FromBody] UpdateSouvenirShopRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _shops.UpdateProviderShopAsync(userId, id, request, ct));
    }

    [HttpDelete("souvenir-shops/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveShop(Guid id, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        await _shops.ArchiveProviderShopAsync(userId, id, ct);
        return NoContent();
    }

    [HttpPost("souvenir-shops/{shopId:guid}/products")]
    [ProducesResponseType(typeof(SouvenirProductDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<SouvenirProductDto>> AddProduct(
        Guid shopId,
        [FromBody] CreateSouvenirProductRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var result = await _shops.AddProviderProductAsync(userId, shopId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("souvenir-shops/{shopId:guid}/products/{productId:guid}")]
    [ProducesResponseType(typeof(SouvenirProductDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SouvenirProductDto>> UpdateProduct(
        Guid shopId,
        Guid productId,
        [FromBody] CreateSouvenirProductRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _shops.UpdateProviderProductAsync(userId, shopId, productId, request, ct));
    }

    [HttpDelete("souvenir-shops/{shopId:guid}/products/{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveProduct(Guid shopId, Guid productId, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        await _shops.ArchiveProviderProductAsync(userId, shopId, productId, ct);
        return NoContent();
    }
}
