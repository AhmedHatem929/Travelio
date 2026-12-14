using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Guides;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/guides")]
[AllowAnonymous]
public sealed class GuidesController : ControllerBase
{
    private readonly IGuideAndProviderService _guides;

    public GuidesController(IGuideAndProviderService guides)
    {
        _guides = guides;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<GuideListDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<GuideListDto>>> SearchGuides(
        [FromQuery] string? search,
        [FromQuery] string? regionCode,
        [FromQuery] string? language,
        [FromQuery] string? specialty,
        [FromQuery] PriceBasis? priceBasis,
        [FromQuery] decimal? minRating,
        [FromQuery] bool? verifiedOnly,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var query = new GuideFilterQuery(
            search, regionCode, language, specialty, priceBasis, minRating, verifiedOnly, page, pageSize);
        return Ok(await _guides.SearchGuidesAsync(query, ct));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GuideDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GuideDetailDto>> GetGuide(Guid id, CancellationToken ct) =>
        Ok(await _guides.GetGuideAsync(id, ct));
}

[ApiController]
[Route("api/v1/providers")]
[Authorize]
public sealed class ProvidersController : ControllerBase
{
    private static readonly JsonSerializerOptions OnboardingJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IGuideAndProviderService _guides;
    private readonly ICurrentUserService _currentUser;

    public ProvidersController(IGuideAndProviderService guides, ICurrentUserService currentUser)
    {
        _guides = guides;
        _currentUser = currentUser;
    }

    [HttpPost("onboarding")]
    [EnableRateLimiting("reporting")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(GuideDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<GuideDetailDto>> SubmitOnboarding(
        [FromForm] string metadataJson,
        IFormFile evidenceFile,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        if (evidenceFile is null || evidenceFile.Length == 0)
        {
            throw new DomainException("Verification evidence file is required.");
        }

        ProviderOnboardingRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<ProviderOnboardingRequest>(
                metadataJson,
                OnboardingJsonOptions);
        }
        catch (JsonException)
        {
            throw new DomainException("Invalid metadataJson payload.");
        }

        if (request is null)
        {
            throw new DomainException("Onboarding metadata is required.");
        }

        var validator = new ProviderOnboardingRequestValidator();
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        await using var stream = evidenceFile.OpenReadStream();
        var result = await _guides.SubmitOnboardingAsync(
            userId, request, stream, evidenceFile.FileName, evidenceFile.ContentType, ct);

        return CreatedAtAction(nameof(GuidesController.GetGuide), "Guides", new { id = result.Id }, result);
    }

    [HttpGet("me/application")]
    [Authorize]
    [ProducesResponseType(typeof(ProviderApplicationDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderApplicationDto>> GetOwnApplication(CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _guides.GetOwnApplicationAsync(userId, ct));
    }

    [HttpPut("me")]
    [Authorize]
    [ProducesResponseType(typeof(GuideDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GuideDetailDto>> UpdateOwnProfile(
        [FromBody] UpdateProviderProfileRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _guides.UpdateOwnProfileAsync(userId, request, ct));
    }
}

[ApiController]
[Route("api/v1/inquiries")]
[Authorize]
public sealed class InquiriesController : ControllerBase
{
    private readonly IGuideAndProviderService _guides;
    private readonly ICurrentUserService _currentUser;

    public InquiriesController(IGuideAndProviderService guides, ICurrentUserService currentUser)
    {
        _guides = guides;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Roles = "Traveler,Admin")]
    [EnableRateLimiting("reporting")]
    [ProducesResponseType(typeof(InquiryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<InquiryDto>> CreateInquiry([FromBody] CreateInquiryRequest request, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var result = await _guides.CreateInquiryAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("sent")]
    [ProducesResponseType(typeof(PagedResult<InquiryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<InquiryDto>>> GetSent(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _guides.GetMyInquiriesAsync(userId, asProvider: false, new PaginationParams { Page = page, PageSize = pageSize }, ct));
    }

    [HttpGet("received")]
    [Authorize]
    [ProducesResponseType(typeof(PagedResult<InquiryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<InquiryDto>>> GetReceived(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _guides.GetMyInquiriesAsync(userId, asProvider: true, new PaginationParams { Page = page, PageSize = pageSize }, ct));
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize]
    [ProducesResponseType(typeof(InquiryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InquiryDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateInquiryStatusRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _guides.UpdateInquiryStatusAsync(userId, id, request, ct));
    }
}
