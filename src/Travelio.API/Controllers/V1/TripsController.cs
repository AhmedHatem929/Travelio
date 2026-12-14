using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Planning;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1")]
public sealed class TripsController : ControllerBase
{
    private readonly ITripPlanningService _planning;
    private readonly ICurrentUserService _currentUser;

    public TripsController(ITripPlanningService planning, ICurrentUserService currentUser)
    {
        _planning = planning;
        _currentUser = currentUser;
    }

    [HttpPost("trips/plan")]
    [AllowAnonymous]
    [EnableRateLimiting("planning")]
    [ProducesResponseType(typeof(ItineraryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ItineraryDto>> GeneratePlan([FromBody] GeneratePlanRequest request, CancellationToken ct)
    {
        var result = await _planning.GeneratePlanAsync(request, ct);
        return CreatedAtAction(nameof(GetItinerary), new { id = result.Id }, result);
    }

    [HttpGet("itineraries")]
    [Authorize]
    [ProducesResponseType(typeof(PagedResult<ItineraryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ItineraryDto>>> GetMyItineraries(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _planning.GetMyItinerariesAsync(userId, new PaginationParams { Page = page, PageSize = pageSize }, ct));
    }

    [HttpGet("itineraries/{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ItineraryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ItineraryDto>> GetItinerary(Guid id, CancellationToken ct) =>
        Ok(await _planning.GetItineraryAsync(id, ct));

    [HttpGet("itineraries/shared/{shareCode}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ItineraryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ItineraryDto>> GetSharedItinerary(string shareCode, CancellationToken ct) =>
        Ok(await _planning.GetSharedItineraryAsync(shareCode, ct));

    [HttpPut("itineraries/{id:guid}/stops")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ItineraryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ItineraryDto>> UpdateStops(
        Guid id,
        [FromBody] UpdateItineraryStopsRequest request,
        CancellationToken ct) =>
        Ok(await _planning.UpdateStopsAsync(id, request, ct));

    [HttpPatch("itineraries/{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ItineraryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ItineraryDto>> RenameItinerary(
        Guid id,
        [FromBody] RenameItineraryRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _planning.RenameItineraryAsync(id, userId, request, ct));
    }

    [HttpDelete("itineraries/{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteItinerary(Guid id, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        await _planning.DeleteItineraryAsync(id, userId, ct);
        return NoContent();
    }

    [HttpGet("itineraries/{id:guid}/export")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OfflineItineraryExportDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OfflineItineraryExportDto>> ExportOfflineSummary(Guid id, CancellationToken ct) =>
        Ok(await _planning.ExportOfflineSummaryAsync(id, ct));
}
