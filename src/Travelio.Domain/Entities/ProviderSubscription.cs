using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public sealed class ProviderSubscriptionPlan : AuditableEntity
{
    public ProviderType ProviderType { get; set; }
    public decimal? MonthlyPrice { get; set; }
    public string Currency { get; set; } = "EGP";
    public bool IsCommerciallyApproved { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class ProviderSubscription : AuditableEntity
{
    public Guid ProviderId { get; set; }
    public Provider Provider { get; set; } = null!;
    public Guid PlanId { get; set; }
    public ProviderSubscriptionPlan Plan { get; set; } = null!;
    public ProviderType ProviderType { get; set; }
    public ProviderSubscriptionStatus Status { get; set; } = ProviderSubscriptionStatus.PendingPayment;
    public ProviderPaymentStatus PaymentStatus { get; set; } = ProviderPaymentStatus.Pending;
    public decimal MonthlyPriceSnapshot { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? RenewalAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public ICollection<ProviderPaymentAttempt> PaymentAttempts { get; set; } = new List<ProviderPaymentAttempt>();
}

public sealed class ProviderPaymentAttempt : AuditableEntity
{
    public Guid SubscriptionId { get; set; }
    public ProviderSubscription Subscription { get; set; } = null!;
    public string GatewayName { get; set; } = string.Empty;
    public string ProviderReference { get; set; } = string.Empty;
    public string? CheckoutUrl { get; set; }
    public string? VerifiedEventId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public ProviderPaymentStatus Status { get; set; } = ProviderPaymentStatus.Pending;
    public DateTimeOffset? PaidAt { get; set; }
}
