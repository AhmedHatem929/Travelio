using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Attractions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/regions")]
[AllowAnonymous]
public sealed class RegionsController : ControllerBase
{
    private readonly IAttractionService _attractions;

    public RegionsController(IAttractionService attractions)
    {
        _attractions = attractions;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RegionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RegionDto>>> GetRegions(CancellationToken ct) =>
        Ok(await _attractions.GetRegionsAsync(ct));
}

[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public sealed class AttractionsController : ControllerBase
{
    private readonly IAttractionService _attractions;

    public AttractionsController(IAttractionService attractions)
    {
        _attractions = attractions;
    }

    [HttpGet("attractions")]
    [ProducesResponseType(typeof(PagedResult<DestinationListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DestinationListDto>>> SearchAttractions(
        [FromQuery] string? search,
        [FromQuery] string? regionCode,
        [FromQuery] string? category,
        [FromQuery] string? interest,
        [FromQuery] int? maxVisitMinutes,
        [FromQuery] bool? wheelchairAccessibleOnly,
        [FromQuery] string locale = "en",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var query = new DestinationFilterQuery(
            search, regionCode, category, interest, maxVisitMinutes, wheelchairAccessibleOnly, locale, page, pageSize);
        return Ok(await _attractions.SearchDestinationsAsync(query, ct));
    }

    [HttpGet("attractions/{slugOrId}")]
    [ProducesResponseType(typeof(DestinationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DestinationDetailDto>> GetAttraction(
        string slugOrId,
        [FromQuery] string locale = "en",
        CancellationToken ct = default) =>
        Ok(await _attractions.GetDestinationAsync(slugOrId, locale, ct));

    [HttpGet("trust-guide")]
    [ProducesResponseType(typeof(IReadOnlyList<TrustGuideArticleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TrustGuideArticleDto>>> GetTrustGuide(
        [FromQuery] string locale = "en",
        CancellationToken ct = default) =>
        Ok(await _attractions.GetTrustGuideArticlesAsync(locale, ct));
}
