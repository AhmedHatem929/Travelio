using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Moderation;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/reviews")]
public sealed class ReviewsController : ControllerBase
{
    private readonly IModerationService _moderation;
    private readonly ICurrentUserService _currentUser;

    public ReviewsController(IModerationService moderation, ICurrentUserService currentUser)
    {
        _moderation = moderation;
        _currentUser = currentUser;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResult<ReviewDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ReviewDto>>> GetReviews(
        [FromQuery] TargetEntityType targetType,
        [FromQuery] Guid targetId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default) =>
        Ok(await _moderation.GetReviewsAsync(targetType, targetId, new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpPost]
    [Authorize]
    [EnableRateLimiting("reporting")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ReviewDto>> SubmitReview([FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var result = await _moderation.SubmitReviewAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}

[ApiController]
[Route("api/v1")]
[EnableRateLimiting("reporting")]
public sealed class ReportsController : ControllerBase
{
    private readonly IModerationService _moderation;

    public ReportsController(IModerationService moderation)
    {
        _moderation = moderation;
    }

    [HttpPost("reports")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ReportCaseDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ReportCaseDto>> SubmitReport([FromBody] CreateReportRequest request, CancellationToken ct)
    {
        var result = await _moderation.SubmitReportAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("disputes")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(DisputeRequestDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DisputeRequestDto>> SubmitDispute([FromBody] CreateDisputeRequest request, CancellationToken ct)
    {
        var result = await _moderation.SubmitDisputeAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
