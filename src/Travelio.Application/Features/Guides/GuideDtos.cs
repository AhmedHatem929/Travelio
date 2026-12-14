using FluentValidation;
using Travelio.Application.Common.Models;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Guides;

public sealed record GuideListDto(
    Guid Id,
    string DisplayName,
    string Bio,
    string ServiceRegionCode,
    string ServiceRegionName,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Specialties,
    PriceBasis? PriceBasis,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    bool IsPriceUnknown,
    VerificationStatus VerificationStatus,
    bool InquiryAvailable,
    string? AvailabilityNotes,
    bool IsAvailabilityConfirmed,
    decimal RatingAverage,
    int ReviewCount,
    DateTimeOffset? LastReviewedAt);

public sealed record GuideDetailDto(
    Guid Id,
    ProviderType ProviderType,
    string DisplayName,
    string Bio,
    int ServiceRegionId,
    string ServiceRegionCode,
    string ServiceRegionName,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Specialties,
    PriceBasis? PriceBasis,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    bool IsPriceUnknown,
    VerificationStatus VerificationStatus,
    DateTimeOffset? VerifiedAt,
    string? VerificationMethod,
    bool InquiryAvailable,
    string? AvailabilityNotes,
    bool IsAvailabilityConfirmed,
    decimal RatingAverage,
    int ReviewCount,
    DateTimeOffset? LastReviewedAt);

public sealed record GuideFilterQuery(
    string? Search,
    string? RegionCode,
    string? Language,
    string? Specialty,
    PriceBasis? PriceBasis,
    decimal? MinRating,
    bool? VerifiedOnly,
    int Page = 1,
    int PageSize = 12);

public sealed record ProviderOnboardingRequest(
    ProviderType ProviderType,
    string DisplayName,
    string Bio,
    int ServiceRegionId,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Specialties,
    PriceBasis? PriceBasis,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    string VerificationMethod,
    string? AvailabilityNotes,
    string ContactEmail,
    string ContactPhone,
    string BusinessAddress,
    string? BusinessDetails,
    string? WebsiteUrl,
    decimal? Latitude,
    decimal? Longitude,
    IReadOnlyList<ProviderImageInput> Images);

public sealed record ProviderImageInput(
    string Url,
    string AltTextEn,
    string? AltTextAr,
    string? Attribution,
    bool RightsConfirmed);

public sealed record ProviderImageDto(
    string Url,
    string AltTextEn,
    string? AltTextAr,
    string? Attribution);

public sealed record ProviderApplicationDto(
    Guid ProviderId,
    Guid UserId,
    ProviderType ProviderType,
    string DisplayName,
    string Bio,
    int ServiceRegionId,
    string ContactEmail,
    string ContactPhone,
    string BusinessAddress,
    string? BusinessDetails,
    string? WebsiteUrl,
    decimal? Latitude,
    decimal? Longitude,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Specialties,
    ProviderApplicationStatus ApplicationStatus,
    VerificationStatus VerificationStatus,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ProviderImageDto> Images);

public sealed record ProviderApplicationDecisionRequest(
    ProviderApplicationStatus Decision,
    string? DecisionNotes);

public sealed record UpdateProviderProfileRequest(
    string DisplayName,
    string Bio,
    int ServiceRegionId,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Specialties,
    PriceBasis? PriceBasis,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    bool InquiryAvailable,
    string? AvailabilityNotes);

public sealed record VerificationDecisionRequest(
    VerificationStatus Decision,
    string? DecisionNotes);

public sealed record ProviderVerificationDto(
    Guid RecordId,
    Guid ProviderId,
    string ProviderName,
    ProviderType ProviderType,
    VerificationStatus ResultingStatus,
    string Method,
    string? OriginalFileName,
    Guid? ReviewerId,
    string? DecisionNotes,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ReviewedAt);

public sealed record CreateInquiryRequest(
    Guid ProviderId,
    Guid? ItineraryId,
    string PreferredDates,
    int PartySize,
    string Message);

public sealed record UpdateInquiryStatusRequest(
    InquiryStatus Status,
    string? ProviderResponseNotes);

public sealed record InquiryDto(
    Guid Id,
    Guid TravelerUserId,
    Guid ProviderId,
    string ProviderName,
    Guid? ItineraryId,
    string PreferredDates,
    int PartySize,
    string Message,
    InquiryStatus Status,
    string ResponseExpectationNote,
    string? ProviderResponseNotes,
    EmailDeliveryStatus EmailDeliveryStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RespondedAt);

public sealed class ProviderOnboardingRequestValidator : AbstractValidator<ProviderOnboardingRequest>
{
    public ProviderOnboardingRequestValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Bio).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ServiceRegionId).GreaterThan(0);
        RuleFor(x => x.VerificationMethod).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ProviderType).IsInEnum();
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(40);
        RuleFor(x => x.BusinessAddress).NotEmpty().MaximumLength(300);
        RuleFor(x => x.BusinessDetails).MaximumLength(1500);
        RuleFor(x => x.BusinessDetails)
            .NotEmpty()
            .When(x => x.ProviderType is ProviderType.ActivityProvider or ProviderType.SouvenirShopOwner);
        RuleFor(x => x.WebsiteUrl).Must(BeHttpsUrl).When(x => !string.IsNullOrWhiteSpace(x.WebsiteUrl));
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.Latitude.HasValue).Equal(x => x.Longitude.HasValue);
        RuleFor(x => x.Languages).NotNull().Must(languages => languages is { Count: <= 20 });
        RuleFor(x => x.Specialties).NotNull()
            .Must(specialties => specialties is { Count: > 0 and <= 20 });
        RuleFor(x => x.Languages).Must(languages => languages is { Count: > 0 })
            .When(x => x.ProviderType == ProviderType.TourGuide);
        RuleFor(x => x.Images).NotNull().Must(images => images is { Count: <= 5 });
        RuleForEach(x => x.Images).ChildRules(image =>
        {
            image.RuleFor(i => i.Url).Must(BeHttpsUrl);
            image.RuleFor(i => i.AltTextEn).NotEmpty().MaximumLength(300);
            image.RuleFor(i => i.AltTextAr).MaximumLength(300);
            image.RuleFor(i => i.Attribution).MaximumLength(300);
            image.RuleFor(i => i.RightsConfirmed).Equal(true);
        });
        RuleFor(x => x.IndicativeMinPrice).GreaterThanOrEqualTo(0).When(x => x.IndicativeMinPrice.HasValue);
        RuleFor(x => x.IndicativeMaxPrice).GreaterThanOrEqualTo(x => x.IndicativeMinPrice ?? 0).When(x => x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.IndicativeMinPrice.HasValue || x.IndicativeMaxPrice.HasValue);
    }

    private static bool BeHttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(uri.UserInfo);
}

public sealed class CreateInquiryRequestValidator : AbstractValidator<CreateInquiryRequest>
{
    public CreateInquiryRequestValidator()
    {
        RuleFor(x => x.ProviderId).NotEmpty();
        RuleFor(x => x.PreferredDates).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PartySize).InclusiveBetween(1, 50);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(2000);
    }
}

public sealed class UpdateProviderProfileRequestValidator : AbstractValidator<UpdateProviderProfileRequest>
{
    public UpdateProviderProfileRequestValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Bio).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ServiceRegionId).GreaterThan(0);
        RuleFor(x => x.IndicativeMinPrice).GreaterThanOrEqualTo(0).When(x => x.IndicativeMinPrice.HasValue);
        RuleFor(x => x.IndicativeMaxPrice).GreaterThanOrEqualTo(x => x.IndicativeMinPrice ?? 0).When(x => x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.IndicativeMinPrice.HasValue || x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.AvailabilityNotes).MaximumLength(500);
    }
}

public sealed class VerificationDecisionRequestValidator : AbstractValidator<VerificationDecisionRequest>
{
    public VerificationDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).IsInEnum();
        RuleFor(x => x.DecisionNotes).MaximumLength(1000);
    }
}

public sealed class ProviderApplicationDecisionRequestValidator : AbstractValidator<ProviderApplicationDecisionRequest>
{
    public ProviderApplicationDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).Must(decision =>
            decision is ProviderApplicationStatus.Approved or ProviderApplicationStatus.Rejected or ProviderApplicationStatus.Suspended);
        RuleFor(x => x.DecisionNotes).MaximumLength(1000);
    }
}

public sealed class UpdateInquiryStatusRequestValidator : AbstractValidator<UpdateInquiryStatusRequest>
{
    public UpdateInquiryStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ProviderResponseNotes).MaximumLength(2000);
    }
}
