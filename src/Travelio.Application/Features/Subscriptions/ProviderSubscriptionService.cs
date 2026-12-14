using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Subscriptions;

public interface IProviderSubscriptionService
{
    Task<IReadOnlyList<ProviderSubscriptionPlanDto>> GetPlansAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProviderSubscriptionPlanDto>> GetPublicPlansAsync(CancellationToken cancellationToken = default);
    Task<ProviderSubscriptionPlanDto> UpdatePlanAsync(
        ProviderType providerType,
        UpdateProviderSubscriptionPlanRequest request,
        CancellationToken cancellationToken = default);
    Task<PagedResult<ProviderSubscriptionDto>> GetMySubscriptionsAsync(
        Guid userId,
        PaginationParams pagination,
        CancellationToken cancellationToken = default);
    Task<ProviderSubscriptionCheckoutDto> StartOrRenewAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<ProviderSubscriptionDto> CancelAsync(
        Guid userId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default);
    Task<ProviderSubscriptionDto> ProcessWebhookAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default);
    Task<ProviderSubscriptionDto> SimulateDevelopmentPaymentAsync(
        Guid userId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default);
}

public sealed class ProviderSubscriptionService : IProviderSubscriptionService
{
    private static readonly ProviderType[] SubscriptionProviderTypes =
    [
        ProviderType.TourGuide,
        ProviderType.SouvenirShopOwner,
        ProviderType.ActivityProvider
    ];

    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IProviderPaymentGateway _gateway;
    private readonly IAuditLogger _audit;

    public ProviderSubscriptionService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IProviderPaymentGateway gateway,
        IAuditLogger audit)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _gateway = gateway;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ProviderSubscriptionPlanDto>> GetPlansAsync(
        CancellationToken cancellationToken = default)
    {
        var plans = await _db.ProviderSubscriptionPlans
            .AsNoTracking()
            .ToDictionaryAsync(plan => plan.ProviderType, cancellationToken);

        return SubscriptionProviderTypes
            .Select(type => plans.TryGetValue(type, out var plan)
                ? MapPlan(plan)
                : new ProviderSubscriptionPlanDto(null, type, null, "EGP", false, false))
            .ToArray();
    }

    public async Task<IReadOnlyList<ProviderSubscriptionPlanDto>> GetPublicPlansAsync(
        CancellationToken cancellationToken = default)
    {
        var plans = await _db.ProviderSubscriptionPlans
            .AsNoTracking()
            .ToDictionaryAsync(plan => plan.ProviderType, cancellationToken);

        return SubscriptionProviderTypes
            .Select(type =>
            {
                if (!plans.TryGetValue(type, out var plan) || !plan.IsCommerciallyApproved)
                {
                    return new ProviderSubscriptionPlanDto(
                        plan?.Id,
                        type,
                        null,
                        plan?.Currency ?? "EGP",
                        false,
                        false);
                }

                return MapPlan(plan);
            })
            .ToArray();
    }

    public async Task<ProviderSubscriptionPlanDto> UpdatePlanAsync(
        ProviderType providerType,
        UpdateProviderSubscriptionPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!SubscriptionProviderTypes.Contains(providerType))
        {
            throw new DomainException("The selected provider type does not have a subscription plan.");
        }

        var plan = await _db.ProviderSubscriptionPlans
            .FirstOrDefaultAsync(item => item.ProviderType == providerType, cancellationToken);
        var now = _clock.UtcNow;
        if (plan is null)
        {
            plan = new ProviderSubscriptionPlan
            {
                ProviderType = providerType,
                CreatedAt = now
            };
            _db.ProviderSubscriptionPlans.Add(plan);
        }

        plan.MonthlyPrice = request.MonthlyPrice;
        plan.Currency = request.Currency.Trim().ToUpperInvariant();
        plan.IsCommerciallyApproved = request.IsCommerciallyApproved;
        plan.IsEnabled = request.IsEnabled;
        plan.UpdatedAt = now;
        plan.LastEditedById = _currentUser.UserId;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(
            "ProviderSubscriptionPlan.Updated",
            nameof(ProviderSubscriptionPlan),
            plan.Id.ToString(),
            new { providerType, plan.MonthlyPrice, plan.Currency, plan.IsCommerciallyApproved, plan.IsEnabled },
            cancellationToken);

        return MapPlan(plan);
    }

    public async Task<PagedResult<ProviderSubscriptionDto>> GetMySubscriptionsAsync(
        Guid userId,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers
            .FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Provider", userId);

        await ExpireOverdueAsync(provider.Id, cancellationToken);
        var query = _db.ProviderSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.ProviderId == provider.Id);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(subscription => subscription.CreatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ProviderSubscriptionDto>(
            items.Select(MapSubscription).ToArray(), total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ProviderSubscriptionCheckoutDto> StartOrRenewAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new ForbiddenException("Submit a provider application before requesting a subscription.");
        if (provider.ApplicationStatus != ProviderApplicationStatus.Approved ||
            provider.VerificationStatus != VerificationStatus.Verified)
        {
            throw new ForbiddenException("Provider approval and verification are required before subscription checkout.");
        }

        var plan = await _db.ProviderSubscriptionPlans
            .FirstOrDefaultAsync(item => item.ProviderType == provider.ProviderType, cancellationToken);
        if (plan is null || !plan.IsEnabled || !plan.IsCommerciallyApproved ||
            !plan.MonthlyPrice.HasValue || plan.MonthlyPrice.Value <= 0)
        {
            throw new ConflictException("No commercially approved subscription plan is configured for this provider type.");
        }

        var now = _clock.UtcNow;
        var existingSubscriptions = await _db.ProviderSubscriptions
            .Include(subscription => subscription.PaymentAttempts)
            .Where(subscription => subscription.ProviderId == provider.Id &&
                (subscription.Status == ProviderSubscriptionStatus.Active ||
                 subscription.Status == ProviderSubscriptionStatus.PendingPayment))
            .OrderByDescending(subscription => subscription.CreatedAt)
            .ToListAsync(cancellationToken);

        foreach (var existing in existingSubscriptions.Where(subscription =>
                     subscription.Status == ProviderSubscriptionStatus.Active &&
                     subscription.RenewalAt <= now))
        {
            existing.Status = ProviderSubscriptionStatus.Expired;
            existing.UpdatedAt = now;
        }

        var subscription = existingSubscriptions.FirstOrDefault(item =>
            item.Status == ProviderSubscriptionStatus.Active && item.RenewalAt > now)
            ?? existingSubscriptions.FirstOrDefault(item => item.Status == ProviderSubscriptionStatus.PendingPayment);

        if (subscription is not null)
        {
            var pendingAttempt = subscription.PaymentAttempts
                .FirstOrDefault(attempt => attempt.Status == ProviderPaymentStatus.Pending);
            if (pendingAttempt is not null)
            {
                return new ProviderSubscriptionCheckoutDto(
                    MapSubscription(subscription),
                    pendingAttempt.Id,
                    pendingAttempt.GatewayName,
                    pendingAttempt.ProviderReference,
                    pendingAttempt.CheckoutUrl);
            }
        }
        else
        {
            subscription = new ProviderSubscription
            {
                ProviderId = provider.Id,
                ProviderType = provider.ProviderType,
                PlanId = plan.Id,
                Status = ProviderSubscriptionStatus.PendingPayment,
                PaymentStatus = ProviderPaymentStatus.Pending,
                MonthlyPriceSnapshot = plan.MonthlyPrice.Value,
                Currency = plan.Currency,
                CreatedAt = now,
                LastEditedById = userId
            };
            _db.ProviderSubscriptions.Add(subscription);
        }

        var attempt = new ProviderPaymentAttempt
        {
            SubscriptionId = subscription.Id,
            GatewayName = _gateway.Name,
            ProviderReference = $"pending-{Guid.NewGuid():N}",
            Amount = plan.MonthlyPrice.Value,
            Currency = plan.Currency,
            Status = ProviderPaymentStatus.Pending,
            CreatedAt = now,
            LastEditedById = userId
        };
        subscription.PlanId = plan.Id;
        subscription.PaymentStatus = ProviderPaymentStatus.Pending;
        subscription.UpdatedAt = now;
        subscription.LastEditedById = userId;
        _db.ProviderPaymentAttempts.Add(attempt);

        var checkout = await _gateway.CreateCheckoutAsync(
            new PaymentCheckoutRequest(
                subscription.Id,
                attempt.Id,
                attempt.Amount,
                attempt.Currency,
                $"TRAVELIO monthly provider subscription ({provider.ProviderType})"),
            cancellationToken);
        attempt.ProviderReference = checkout.ProviderReference;
        attempt.CheckoutUrl = checkout.CheckoutUrl;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(
            "ProviderSubscription.PaymentStarted",
            nameof(ProviderSubscription),
            subscription.Id.ToString(),
            new { attempt.Id, attempt.GatewayName, attempt.Amount, attempt.Currency },
            cancellationToken);

        return new ProviderSubscriptionCheckoutDto(
            MapSubscription(subscription),
            attempt.Id,
            attempt.GatewayName,
            attempt.ProviderReference,
            attempt.CheckoutUrl);
    }

    public async Task<ProviderSubscriptionDto> CancelAsync(
        Guid userId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Provider", userId);
        var subscription = await _db.ProviderSubscriptions.FirstOrDefaultAsync(
            item => item.Id == subscriptionId && item.ProviderId == provider.Id,
            cancellationToken) ?? throw new NotFoundException(nameof(ProviderSubscription), subscriptionId);
        if (subscription.Status is not (ProviderSubscriptionStatus.PendingPayment or ProviderSubscriptionStatus.Active))
        {
            throw new ConflictException("Only a pending or active subscription can be cancelled.");
        }

        var now = _clock.UtcNow;
        subscription.Status = ProviderSubscriptionStatus.Cancelled;
        subscription.CancelledAt = now;
        subscription.UpdatedAt = now;
        subscription.LastEditedById = userId;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            "ProviderSubscription.Cancelled",
            nameof(ProviderSubscription),
            subscription.Id.ToString(),
            new { subscription.ProviderId, subscription.Status },
            cancellationToken);
        return MapSubscription(subscription);
    }

    public async Task<ProviderSubscriptionDto> ProcessWebhookAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default)
    {
        if (!_gateway.IsConfigured)
        {
            throw new PaymentProviderUnavailableException();
        }

        var paymentEvent = await _gateway.VerifyWebhookAsync(body, headers, cancellationToken);
        if (paymentEvent is null)
        {
            throw new ForbiddenException("The payment webhook could not be verified.");
        }

        return await ProcessVerifiedPaymentAsync(paymentEvent, cancellationToken);
    }

    public async Task<ProviderSubscriptionDto> SimulateDevelopmentPaymentAsync(
        Guid userId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Provider", userId);
        var attempt = await _db.ProviderPaymentAttempts
            .Include(item => item.Subscription)
            .FirstOrDefaultAsync(item =>
                item.SubscriptionId == subscriptionId &&
                item.Subscription.ProviderId == provider.Id &&
                item.Status == ProviderPaymentStatus.Pending,
                cancellationToken)
            ?? throw new NotFoundException("PendingProviderPayment", subscriptionId);

        var paymentEvent = await _gateway.CreateDevelopmentPaymentEventAsync(
            attempt.ProviderReference,
            attempt.Amount,
            attempt.Currency,
            cancellationToken);
        return await ProcessVerifiedPaymentAsync(paymentEvent, cancellationToken);
    }

    private async Task<ProviderSubscriptionDto> ProcessVerifiedPaymentAsync(
        VerifiedPaymentEvent paymentEvent,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(paymentEvent.EventId) ||
            string.IsNullOrWhiteSpace(paymentEvent.ProviderReference))
        {
            throw new DomainException("Verified payment event is missing its unique event or payment reference.");
        }

        var attempt = await _db.ProviderPaymentAttempts
            .Include(item => item.Subscription)
            .FirstOrDefaultAsync(item => item.ProviderReference == paymentEvent.ProviderReference, cancellationToken)
            ?? throw new NotFoundException("ProviderPaymentAttempt", paymentEvent.ProviderReference);

        if (!string.Equals(attempt.GatewayName, _gateway.Name, StringComparison.Ordinal))
        {
            throw new ConflictException("The payment event was received from a different payment gateway.");
        }

        if (attempt.VerifiedEventId == paymentEvent.EventId)
        {
            return MapSubscription(attempt.Subscription);
        }

        if (attempt.Status != ProviderPaymentStatus.Pending)
        {
            throw new ConflictException("The payment attempt has already been processed.");
        }

        var reusedEvent = await _db.ProviderPaymentAttempts.AnyAsync(
            item => item.VerifiedEventId == paymentEvent.EventId && item.Id != attempt.Id,
            cancellationToken);
        if (reusedEvent)
        {
            throw new ConflictException("The verified payment event has already been applied to another payment.");
        }

        var subscription = attempt.Subscription;
        var now = _clock.UtcNow;
        var amountMatches = paymentEvent.Amount == attempt.Amount &&
            string.Equals(paymentEvent.Currency, attempt.Currency, StringComparison.OrdinalIgnoreCase);
        attempt.VerifiedEventId = paymentEvent.EventId;
        attempt.PaidAt = paymentEvent.Succeeded && amountMatches ? paymentEvent.OccurredAt : null;
        attempt.UpdatedAt = now;
        if (!paymentEvent.Succeeded || !amountMatches)
        {
            attempt.Status = ProviderPaymentStatus.Failed;
            subscription.PaymentStatus = ProviderPaymentStatus.Failed;
            if (subscription.Status == ProviderSubscriptionStatus.PendingPayment)
            {
                subscription.Status = ProviderSubscriptionStatus.Failed;
            }
        }
        else
        {
            attempt.Status = ProviderPaymentStatus.Succeeded;
            subscription.PaymentStatus = ProviderPaymentStatus.Succeeded;
            subscription.MonthlyPriceSnapshot = attempt.Amount;
            subscription.Currency = attempt.Currency;
            if (subscription.Status == ProviderSubscriptionStatus.PendingPayment)
            {
                subscription.StartsAt = paymentEvent.OccurredAt;
                subscription.RenewalAt = paymentEvent.OccurredAt.AddMonths(1);
                subscription.Status = ProviderSubscriptionStatus.Active;
            }
            else if (subscription.Status == ProviderSubscriptionStatus.Active)
            {
                var renewalBase = subscription.RenewalAt > paymentEvent.OccurredAt
                    ? subscription.RenewalAt.Value
                    : paymentEvent.OccurredAt;
                subscription.RenewalAt = renewalBase.AddMonths(1);
            }
        }

        subscription.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            "ProviderSubscription.PaymentVerified",
            nameof(ProviderSubscription),
            subscription.Id.ToString(),
            new
            {
                attempt.Id,
                paymentEvent.EventId,
                attempt.Status,
                AmountMatched = amountMatches
            },
            cancellationToken);

        return MapSubscription(subscription);
    }

    private async Task ExpireOverdueAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var overdue = await _db.ProviderSubscriptions
            .Where(subscription =>
                subscription.ProviderId == providerId &&
                subscription.Status == ProviderSubscriptionStatus.Active &&
                subscription.RenewalAt <= now)
            .ToListAsync(cancellationToken);
        if (overdue.Count == 0)
        {
            return;
        }

        foreach (var subscription in overdue)
        {
            subscription.Status = ProviderSubscriptionStatus.Expired;
            subscription.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static ProviderSubscriptionPlanDto MapPlan(ProviderSubscriptionPlan plan) =>
        new(plan.Id, plan.ProviderType, plan.MonthlyPrice, plan.Currency, plan.IsCommerciallyApproved, plan.IsEnabled);

    private static ProviderSubscriptionDto MapSubscription(ProviderSubscription subscription) =>
        new(
            subscription.Id,
            subscription.PlanId,
            subscription.ProviderType,
            subscription.Status,
            subscription.PaymentStatus,
            subscription.MonthlyPriceSnapshot,
            subscription.Currency,
            subscription.StartsAt,
            subscription.RenewalAt,
            subscription.CancelledAt);
}
