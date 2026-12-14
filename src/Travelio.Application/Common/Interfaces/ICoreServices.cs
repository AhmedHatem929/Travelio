using Travelio.Domain.Enums;

namespace Travelio.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    IReadOnlyList<string> Roles { get; }
    string? GuestToken { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}

public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}

public interface ITokenService
{
    string GenerateJwtToken(Guid userId, string email, IReadOnlyList<string> roles);
    (string PlainToken, string TokenHash) GenerateOpaqueToken();
    string HashToken(string plainToken);
}

public sealed record EmailMessage(
    string ToEmail,
    string Subject,
    string BodyText);

public interface IEmailService
{
    Task<EmailDeliveryStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed record StoredEvidenceResult(
    string StorageKey,
    string OriginalFileName,
    string ContentType);

public interface IEvidenceStorageService
{
    Task<StoredEvidenceResult> SaveEncryptedAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<(Stream Content, string ContentType, string FileName)> OpenDecryptedAsync(
        string storageKey,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default);
}

public sealed record PaymentCheckoutRequest(
    Guid SubscriptionId,
    Guid PaymentAttemptId,
    decimal Amount,
    string Currency,
    string Description);

public sealed record PaymentCheckoutResult(string ProviderReference, string? CheckoutUrl);

public sealed record VerifiedPaymentEvent(
    string EventId,
    string ProviderReference,
    decimal Amount,
    string Currency,
    bool Succeeded,
    DateTimeOffset OccurredAt);

public interface IProviderPaymentGateway
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<PaymentCheckoutResult> CreateCheckoutAsync(
        PaymentCheckoutRequest request,
        CancellationToken cancellationToken = default);
    Task<VerifiedPaymentEvent?> VerifyWebhookAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default);
    Task<VerifiedPaymentEvent> CreateDevelopmentPaymentEventAsync(
        string providerReference,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default);
}

public sealed record GeoDistanceResult(
    double DistanceKm,
    bool UsedExternalMapService,
    string? Notice);

public interface IMapGeocodingService
{
    Task<GeoDistanceResult> EstimateDistanceAsync(
        decimal fromLat,
        decimal fromLon,
        decimal toLat,
        decimal toLon,
        CancellationToken cancellationToken = default);
}
