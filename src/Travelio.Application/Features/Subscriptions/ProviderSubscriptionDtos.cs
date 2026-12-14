using FluentValidation;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Subscriptions;

public sealed record ProviderSubscriptionPlanDto(
    Guid? Id,
    ProviderType ProviderType,
    decimal? MonthlyPrice,
    string Currency,
    bool IsCommerciallyApproved,
    bool IsEnabled);

public sealed record UpdateProviderSubscriptionPlanRequest(
    decimal? MonthlyPrice,
    string Currency,
    bool IsCommerciallyApproved,
    bool IsEnabled);

public sealed record ProviderSubscriptionDto(
    Guid Id,
    Guid PlanId,
    ProviderType ProviderType,
    ProviderSubscriptionStatus Status,
    ProviderPaymentStatus PaymentStatus,
    decimal MonthlyPrice,
    string Currency,
    DateTimeOffset? StartsAt,
    DateTimeOffset? RenewalAt,
    DateTimeOffset? CancelledAt);

public sealed record ProviderSubscriptionCheckoutDto(
    ProviderSubscriptionDto Subscription,
    Guid PaymentAttemptId,
    string GatewayName,
    string ProviderReference,
    string? CheckoutUrl);

public sealed class UpdateProviderSubscriptionPlanRequestValidator
    : AbstractValidator<UpdateProviderSubscriptionPlanRequest>
{
    public UpdateProviderSubscriptionPlanRequestValidator()
    {
        RuleFor(request => request.MonthlyPrice)
            .GreaterThan(0)
            .When(request => request.MonthlyPrice.HasValue);
        RuleFor(request => request.Currency)
            .NotEmpty()
            .Length(3)
            .Matches("^[A-Za-z]{3}$");
        RuleFor(request => request)
            .Must(request => !request.IsEnabled || (request.MonthlyPrice.HasValue && request.IsCommerciallyApproved))
            .WithMessage("A plan can be enabled only after a positive price is entered and commercially approved.");
        RuleFor(request => request)
            .Must(request => !request.IsCommerciallyApproved || request.MonthlyPrice.HasValue)
            .WithMessage("Commercial approval requires a configured monthly price.");
    }
}
