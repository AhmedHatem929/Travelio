using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Domain.Enums;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public sealed class SouvenirShopsController : ControllerBase
{
    private readonly ISouvenirShopService _shops;

    public SouvenirShopsController(ISouvenirShopService shops)
    {
        _shops = shops;
    }

    [HttpGet("souvenir-shops")]
    [ProducesResponseType(typeof(PagedResult<SouvenirShopListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SouvenirShopListDto>>> SearchShops(
        [FromQuery] string? search,
        [FromQuery] string? regionCode,
        [FromQuery] Guid? destinationId,
        [FromQuery] CommercialStatus? commercialStatus,
        [FromQuery] string locale = "en",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var query = new SouvenirShopFilterQuery(
            search, regionCode, destinationId, commercialStatus, locale, page, pageSize);
        return Ok(await _shops.SearchShopsAsync(query, ct));
    }

    [HttpGet("souvenir-shops/{id:guid}")]
    [ProducesResponseType(typeof(SouvenirShopDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SouvenirShopDetailDto>> GetShop(
        Guid id,
        [FromQuery] string locale = "en",
        CancellationToken ct = default) =>
        Ok(await _shops.GetShopAsync(id, locale, ct));

    [HttpPost("referrals/{attributionCode}/click")]
    [ProducesResponseType(typeof(ReferralClickResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReferralClickResponse>> TrackReferralClick(
        string attributionCode,
        [FromQuery] string? sessionHash,
        CancellationToken ct = default) =>
        Ok(await _shops.TrackReferralClickAsync(attributionCode, sessionHash, ct));
}
