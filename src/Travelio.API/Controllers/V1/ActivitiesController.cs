using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Activities;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/activities")]
[AllowAnonymous]
public sealed class ActivitiesController : ControllerBase
{
    private readonly IActivityService _activities;

    public ActivitiesController(IActivityService activities)
    {
        _activities = activities;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ActivityListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ActivityListDto>>> SearchActivities(
        [FromQuery] string? search,
        [FromQuery] string? regionCode,
        [FromQuery] Guid? destinationId,
        [FromQuery] string? category,
        [FromQuery] int? maxDurationMinutes,
        [FromQuery] decimal? maxIndicativePrice,
        [FromQuery] string? currency,
        [FromQuery] string locale = "en",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var query = new ActivityFilterQuery(
            search, regionCode, destinationId, category, maxDurationMinutes, maxIndicativePrice, currency, locale, page, pageSize);
        return Ok(await _activities.SearchActivitiesAsync(query, ct));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ActivityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActivityDetailDto>> GetActivity(
        Guid id,
        [FromQuery] string locale = "en",
        CancellationToken ct = default) =>
        Ok(await _activities.GetActivityAsync(id, locale, ct));
}
