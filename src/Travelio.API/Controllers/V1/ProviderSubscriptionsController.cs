using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Subscriptions;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Controllers.V1;

[ApiController]
[Route("api/v1/provider-subscriptions")]
public sealed class ProviderSubscriptionsController : ControllerBase
{
    private readonly IProviderSubscriptionService _subscriptions;
    private readonly ICurrentUserService _currentUser;
    private readonly IHostEnvironment _environment;

    public ProviderSubscriptionsController(
        IProviderSubscriptionService subscriptions,
        ICurrentUserService currentUser,
        IHostEnvironment environment)
    {
        _subscriptions = subscriptions;
        _currentUser = currentUser;
        _environment = environment;
    }

    [HttpGet("plans")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ProviderSubscriptionPlanDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProviderSubscriptionPlanDto>>> GetPlans(CancellationToken ct) =>
        Ok(await _subscriptions.GetPublicPlansAsync(ct));

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(PagedResult<ProviderSubscriptionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProviderSubscriptionDto>>> GetMine(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _subscriptions.GetMySubscriptionsAsync(
            userId, new PaginationParams { Page = page, PageSize = pageSize }, ct));
    }

    [HttpPost("me")]
    [Authorize]
    [ProducesResponseType(typeof(ProviderSubscriptionCheckoutDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ProviderSubscriptionCheckoutDto>> StartOrRenew(CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        var checkout = await _subscriptions.StartOrRenewAsync(userId, ct);
        return StatusCode(StatusCodes.Status201Created, checkout);
    }

    [HttpDelete("me/{subscriptionId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ProviderSubscriptionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderSubscriptionDto>> Cancel(Guid subscriptionId, CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _subscriptions.CancelAsync(userId, subscriptionId, ct));
    }

    [HttpPost("me/{subscriptionId:guid}/simulate-payment")]
    [Authorize]
    [ProducesResponseType(typeof(ProviderSubscriptionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderSubscriptionDto>> SimulatePayment(Guid subscriptionId, CancellationToken ct)
    {
        if (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"))
        {
            return NotFound();
        }

        var userId = _currentUser.UserId ?? throw new ForbiddenException();
        return Ok(await _subscriptions.SimulateDevelopmentPaymentAsync(userId, subscriptionId, ct));
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(ProviderSubscriptionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProviderSubscriptionDto>> Webhook(CancellationToken ct)
    {
        await using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        var headers = Request.Headers.ToDictionary(
            header => header.Key,
            header => header.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);
        return Ok(await _subscriptions.ProcessWebhookAsync(buffer.ToArray(), headers, ct));
    }
}
