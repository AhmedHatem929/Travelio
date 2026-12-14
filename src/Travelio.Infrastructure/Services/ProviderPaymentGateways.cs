using Travelio.Application.Common.Interfaces;
using Travelio.Domain.Exceptions;

namespace Travelio.Infrastructure.Services;

public sealed class UnavailableProviderPaymentGateway : IProviderPaymentGateway
{
    public string Name => "unconfigured";
    public bool IsConfigured => false;

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(
        PaymentCheckoutRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromException<PaymentCheckoutResult>(new PaymentProviderUnavailableException());

    public Task<VerifiedPaymentEvent?> VerifyWebhookAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<VerifiedPaymentEvent?>(null);

    public Task<VerifiedPaymentEvent> CreateDevelopmentPaymentEventAsync(
        string providerReference,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default) =>
        Task.FromException<VerifiedPaymentEvent>(new PaymentProviderUnavailableException());
}

public sealed class DevelopmentProviderPaymentGateway : IProviderPaymentGateway
{
    public string Name => "development-simulator";
    public bool IsConfigured => true;

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(
        PaymentCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PaymentCheckoutResult(
            $"dev-{Guid.NewGuid():N}",
            null));
    }

    public Task<VerifiedPaymentEvent?> VerifyWebhookAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<VerifiedPaymentEvent?>(null);
    }

    public Task<VerifiedPaymentEvent> CreateDevelopmentPaymentEventAsync(
        string providerReference,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new VerifiedPaymentEvent(
            $"dev-event-{Guid.NewGuid():N}",
            providerReference,
            amount,
            currency,
            true,
            DateTimeOffset.UtcNow));
    }
}
