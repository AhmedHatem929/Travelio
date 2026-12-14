using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Activities;
using Travelio.Application.Features.Admin;
using Travelio.Application.Features.Attractions;
using Travelio.Application.Features.Auth;
using Travelio.Application.Features.Guides;
using Travelio.Application.Features.Moderation;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Application.Features.Subscriptions;
using Travelio.Domain.Enums;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Editor,Admin")]
public sealed class AdminContentController : ControllerBase
{
    private readonly IAttractionService _attractions;
    private readonly IActivityService _activities;
    private readonly ISouvenirShopService _shops;
    private readonly IAdminManagementService _admin;

    public AdminContentController(
        IAttractionService attractions,
        IActivityService activities,
        ISouvenirShopService shops,
        IAdminManagementService admin)
    {
        _attractions = attractions;
        _activities = activities;
        _shops = shops;
        _admin = admin;
    }

    [HttpPost("attractions")]
    [ProducesResponseType(typeof(DestinationDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DestinationDetailDto>> CreateAttraction([FromBody] CreateDestinationRequest request, CancellationToken ct)
    {
        var result = await _attractions.CreateDestinationAsync(request, ct);
        return CreatedAtAction(nameof(AttractionsController.GetAttraction), "Attractions", new { slugOrId = result.Slug }, result);
    }

    [HttpPut("attractions/{id:guid}")]
    [ProducesResponseType(typeof(DestinationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DestinationDetailDto>> UpdateAttraction(Guid id, [FromBody] UpdateDestinationRequest request, CancellationToken ct) =>
        Ok(await _attractions.UpdateDestinationAsync(id, request, ct));

    [HttpDelete("attractions/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveAttraction(Guid id, CancellationToken ct)
    {
        await _attractions.ArchiveDestinationAsync(id, ct);
        return NoContent();
    }

    [HttpPost("activities")]
    [ProducesResponseType(typeof(ActivityDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActivityDetailDto>> CreateActivity([FromBody] CreateActivityRequest request, CancellationToken ct)
    {
        var result = await _activities.CreateActivityAsync(request, ct);
        return CreatedAtAction(nameof(ActivitiesController.GetActivity), "Activities", new { id = result.Id }, result);
    }

    [HttpPut("activities/{id:guid}")]
    [ProducesResponseType(typeof(ActivityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActivityDetailDto>> UpdateActivity(Guid id, [FromBody] UpdateActivityRequest request, CancellationToken ct) =>
        Ok(await _activities.UpdateActivityAsync(id, request, ct));

    [HttpDelete("activities/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveActivity(Guid id, CancellationToken ct)
    {
        await _activities.ArchiveActivityAsync(id, ct);
        return NoContent();
    }

    [HttpPost("souvenir-shops")]
    [ProducesResponseType(typeof(SouvenirShopDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<SouvenirShopDetailDto>> CreateSouvenirShop([FromBody] CreateSouvenirShopRequest request, CancellationToken ct)
    {
        var result = await _shops.CreateShopAsync(request, ct);
        return CreatedAtAction(nameof(SouvenirShopsController.GetShop), "SouvenirShops", new { id = result.Id }, result);
    }

    [HttpPut("souvenir-shops/{id:guid}")]
    [ProducesResponseType(typeof(SouvenirShopDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SouvenirShopDetailDto>> UpdateSouvenirShop(Guid id, [FromBody] UpdateSouvenirShopRequest request, CancellationToken ct) =>
        Ok(await _shops.UpdateShopAsync(id, request, ct));

    [HttpDelete("souvenir-shops/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveSouvenirShop(Guid id, CancellationToken ct)
    {
        await _shops.ArchiveShopAsync(id, ct);
        return NoContent();
    }

    [HttpPost("souvenir-shops/{shopId:guid}/products")]
    [ProducesResponseType(typeof(SouvenirProductDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<SouvenirProductDto>> AddSouvenirProduct(Guid shopId, [FromBody] CreateSouvenirProductRequest request, CancellationToken ct)
    {
        var result = await _shops.AddProductAsync(shopId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("sources")]
    [ProducesResponseType(typeof(FactSourceDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<FactSourceDto>> AddFactSource([FromBody] CreateFactSourceRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _attractions.AddFactSourceAsync(request, ct));

    [HttpGet("sources/stale")]
    [ProducesResponseType(typeof(StaleContentReportDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StaleContentReportDto>> GetStaleReport(CancellationToken ct) =>
        Ok(await _admin.GetStaleContentReportAsync(ct));
}

[ApiController]
[Route("api/v1/admin/providers")]
[Authorize(Roles = "Admin")]
public sealed class AdminProvidersController : ControllerBase
{
    private readonly IGuideAndProviderService _guides;
    private readonly IProviderSubscriptionService _subscriptions;
    private readonly IAuthService _auth;

    public AdminProvidersController(
        IGuideAndProviderService guides,
        IProviderSubscriptionService subscriptions,
        IAuthService auth)
    {
        _guides = guides;
        _subscriptions = subscriptions;
        _auth = auth;
    }

    [HttpGet("applications")]
    [ProducesResponseType(typeof(PagedResult<ProviderApplicationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProviderApplicationDto>>> GetApplications(
        [FromQuery] ProviderApplicationStatus? status = ProviderApplicationStatus.Pending,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _guides.GetAdminApplicationsAsync(
            status, new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpPost("{providerId:guid}/application-decision")]
    [ProducesResponseType(typeof(ProviderApplicationDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderApplicationDto>> DecideApplication(
        Guid providerId,
        [FromBody] ProviderApplicationDecisionRequest request,
        CancellationToken ct)
    {
        var application = await _guides.DecideApplicationAsync(providerId, request, ct);
        if (application.ApplicationStatus == ProviderApplicationStatus.Approved)
        {
            await _auth.AssignRoleAsync(application.UserId, nameof(UserRole.Provider), ct);
        }

        return Ok(application);
    }

    [HttpGet("subscription-plans")]
    [ProducesResponseType(typeof(IReadOnlyList<ProviderSubscriptionPlanDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProviderSubscriptionPlanDto>>> GetSubscriptionPlans(CancellationToken ct) =>
        Ok(await _subscriptions.GetPlansAsync(ct));

    [HttpPut("subscription-plans/{providerType}")]
    [ProducesResponseType(typeof(ProviderSubscriptionPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderSubscriptionPlanDto>> UpdateSubscriptionPlan(
        ProviderType providerType,
        [FromBody] UpdateProviderSubscriptionPlanRequest request,
        CancellationToken ct) =>
        Ok(await _subscriptions.UpdatePlanAsync(providerType, request, ct));

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ProviderVerificationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProviderVerificationDto>>> GetQueue(
        [FromQuery] VerificationStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _guides.GetAdminProviderQueueAsync(status, new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpGet("{providerId:guid}/evidence")]
    public async Task<IActionResult> DownloadEvidence(Guid providerId, CancellationToken ct)
    {
        var (content, contentType, fileName) = await _guides.DownloadEvidenceAsync(providerId, ct);
        return File(content, contentType, fileName);
    }

    [HttpPost("{providerId:guid}/decision")]
    [ProducesResponseType(typeof(GuideDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GuideDetailDto>> DecideVerification(
        Guid providerId,
        [FromBody] VerificationDecisionRequest request,
        CancellationToken ct) =>
        Ok(await _guides.DecideVerificationAsync(providerId, request, ct));
}

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Moderator,Admin")]
public sealed class AdminModerationController : ControllerBase
{
    private readonly IModerationService _moderation;

    public AdminModerationController(IModerationService moderation)
    {
        _moderation = moderation;
    }

    [HttpGet("reports")]
    [ProducesResponseType(typeof(PagedResult<ReportCaseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ReportCaseDto>>> GetReportsQueue(
        [FromQuery] ReportStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _moderation.GetReportsQueueAsync(status, new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpPatch("reports/{reportId:guid}")]
    [ProducesResponseType(typeof(ReportCaseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportCaseDto>> UpdateReportCase(
        Guid reportId,
        [FromBody] UpdateReportCaseRequest request,
        CancellationToken ct) =>
        Ok(await _moderation.UpdateReportCaseAsync(reportId, request, ct));

    [HttpGet("disputes")]
    [ProducesResponseType(typeof(PagedResult<DisputeRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DisputeRequestDto>>> GetDisputesQueue(
        [FromQuery] DisputeStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _moderation.GetDisputesQueueAsync(status, new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpPatch("disputes/{disputeId:guid}")]
    [ProducesResponseType(typeof(DisputeRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DisputeRequestDto>> UpdateDispute(
        Guid disputeId,
        [FromBody] UpdateDisputeRequest request,
        CancellationToken ct) =>
        Ok(await _moderation.UpdateDisputeAsync(disputeId, request, ct));

    [HttpPatch("reviews/{reviewId:guid}")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReviewDto>> ModerateReview(
        Guid reviewId,
        [FromBody] ModerateReviewRequest request,
        CancellationToken ct) =>
        Ok(await _moderation.ModerateReviewAsync(reviewId, request, ct));
}

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminSystemController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IAdminManagementService _admin;

    public AdminSystemController(IAuthService auth, IAdminManagementService admin)
    {
        _auth = auth;
        _admin = admin;
    }

    [HttpGet("users")]
    [ProducesResponseType(typeof(PagedResult<UserProfileDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<UserProfileDto>>> ListUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _auth.ListUsersAsync(new PaginationParams { Page = page, PageSize = pageSize }, ct));

    [HttpPost("users/{userId:guid}/roles")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> AssignRole(
        Guid userId,
        [FromBody] AssignRoleRequest request,
        CancellationToken ct) =>
        Ok(await _auth.AssignRoleAsync(userId, request.Role, ct));

    [HttpGet("analytics/summary")]
    [ProducesResponseType(typeof(AnalyticsSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AnalyticsSummaryDto>> GetAnalyticsSummary(CancellationToken ct) =>
        Ok(await _admin.GetAnalyticsSummaryAsync(ct));

    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs(
        [FromQuery] string? entityType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.GetAuditLogsAsync(entityType, new PaginationParams { Page = page, PageSize = pageSize }, ct));
}
