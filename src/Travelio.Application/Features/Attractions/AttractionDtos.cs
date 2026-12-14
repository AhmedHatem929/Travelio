using FluentValidation;
using Travelio.Application.Common.Models;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Attractions;

public sealed record RegionDto(
    int Id,
    string Code,
    string NameEn,
    string NameAr,
    string DescriptionEn,
    bool IsActiveInMvp);

public sealed record FactSourceDto(
    Guid Id,
    TargetEntityType EntityType,
    Guid EntityId,
    string FactCategory,
    string FactValue,
    string SourceUrl,
    SourceType SourceType,
    DateTimeOffset VerifiedAt,
    DateTimeOffset ReviewDueAt,
    bool IsStale,
    string? Notes);

public sealed record CostEstimateDto(
    Guid Id,
    CostCategory CostCategory,
    decimal? MinAmount,
    decimal? MaxAmount,
    string? Currency,
    PriceBasis? PriceBasis,
    string? InclusionsNote,
    PriceConfidence Confidence,
    bool IsUnknown,
    DateTimeOffset? PriceUpdatedAt,
    string? SourceUrl);

public sealed record MediaAssetDto(
    Guid Id,
    string Url,
    string AltText,
    string LicenseType,
    string? Attribution,
    int DisplayOrder);

public sealed record DestinationListDto(
    Guid Id,
    string Slug,
    string RegionCode,
    string RegionName,
    string Name,
    string Summary,
    string Category,
    IReadOnlyList<string> Interests,
    string AreaName,
    decimal Latitude,
    decimal Longitude,
    int? EstimatedVisitMinutes,
    bool AccessibilityKnown,
    bool? WheelchairAccessible,
    string? OfficialTicketUrl,
    bool HasExternalTicketDisclosure,
    DateTimeOffset? LastReviewedAt,
    bool IsStale,
    CostEstimateDto? AdmissionEstimate);

public sealed record DestinationDetailDto(
    Guid Id,
    string Slug,
    int RegionId,
    string RegionCode,
    string RegionName,
    string Locale,
    string Name,
    string Summary,
    string Description,
    IReadOnlyList<string> Highlights,
    string PracticalTips,
    string Category,
    IReadOnlyList<string> Interests,
    string AreaName,
    decimal Latitude,
    decimal Longitude,
    int? EstimatedVisitMinutes,
    string? OpeningHoursSummary,
    string? SeasonalClosureNotes,
    bool AccessibilityKnown,
    bool? WheelchairAccessible,
    string? AccessibilityNotes,
    string? OfficialTicketUrl,
    string ExternalTicketDisclosure,
    ListingStatus Status,
    DateTimeOffset? LastReviewedAt,
    DateTimeOffset? ReviewDueAt,
    bool IsStale,
    IReadOnlyList<MediaAssetDto> Media,
    IReadOnlyList<FactSourceDto> FactSources,
    IReadOnlyList<CostEstimateDto> CostEstimates);

public sealed record DestinationFilterQuery(
    string? Search,
    string? RegionCode,
    string? Category,
    string? Interest,
    int? MaxVisitMinutes,
    bool? WheelchairAccessibleOnly,
    string Locale = "en",
    int Page = 1,
    int PageSize = 12);

public sealed record DestinationTranslationInput(
    string Locale,
    string Name,
    string Summary,
    string Description,
    IReadOnlyList<string> Highlights,
    string PracticalTips,
    string? AccessibilityNotes);

public sealed record CreateDestinationRequest(
    int RegionId,
    string Slug,
    string Category,
    IReadOnlyList<string> Interests,
    string AreaName,
    decimal Latitude,
    decimal Longitude,
    int? EstimatedVisitMinutes,
    string? OpeningHoursSummary,
    string? SeasonalClosureNotes,
    bool AccessibilityKnown,
    bool? WheelchairAccessible,
    string? OfficialTicketUrl,
    DateTimeOffset? ReviewDueAt,
    IReadOnlyList<DestinationTranslationInput> Translations,
    decimal? AdmissionMinCost,
    decimal? AdmissionMaxCost,
    string? AdmissionCurrency,
    PriceBasis? AdmissionPriceBasis,
    string? AdmissionInclusions,
    string SourceUrl,
    SourceType SourceType);

public sealed record UpdateDestinationRequest(
    int RegionId,
    string Category,
    IReadOnlyList<string> Interests,
    string AreaName,
    decimal Latitude,
    decimal Longitude,
    int? EstimatedVisitMinutes,
    string? OpeningHoursSummary,
    string? SeasonalClosureNotes,
    bool AccessibilityKnown,
    bool? WheelchairAccessible,
    string? OfficialTicketUrl,
    ListingStatus Status,
    DateTimeOffset? ReviewDueAt,
    IReadOnlyList<DestinationTranslationInput> Translations);

public sealed record CreateFactSourceRequest(
    TargetEntityType EntityType,
    Guid EntityId,
    string FactCategory,
    string FactValue,
    string SourceUrl,
    SourceType SourceType,
    DateTimeOffset ReviewDueAt,
    string? Notes);

public sealed record TrustGuideArticleDto(
    Guid Id,
    string Slug,
    string Category,
    string Title,
    string Body,
    string? OfficialReferenceUrl,
    DateTimeOffset LastReviewedAt);

public sealed class CreateDestinationRequestValidator : AbstractValidator<CreateDestinationRequest>
{
    public CreateDestinationRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(150).Matches("^[a-z0-9-]+$");
        RuleFor(x => x.Category).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AreaName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m);
        RuleFor(x => x.SourceUrl).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(tr => tr.Locale == "en"))
            .WithMessage("English ('en') translation is required for the MVP.");
        RuleFor(x => x.AdmissionMinCost).GreaterThanOrEqualTo(0).When(x => x.AdmissionMinCost.HasValue);
        RuleFor(x => x.AdmissionMaxCost).GreaterThanOrEqualTo(x => x.AdmissionMinCost ?? 0).When(x => x.AdmissionMaxCost.HasValue);
        RuleFor(x => x.AdmissionCurrency).Length(3).When(x => x.AdmissionMinCost.HasValue || x.AdmissionMaxCost.HasValue);
    }
}

public sealed class CreateFactSourceRequestValidator : AbstractValidator<CreateFactSourceRequest>
{
    public CreateFactSourceRequestValidator()
    {
        RuleFor(x => x.FactCategory).NotEmpty().MaximumLength(50);
        RuleFor(x => x.FactValue).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.SourceUrl).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ReviewDueAt).GreaterThan(DateTimeOffset.UtcNow.AddHours(-1));
    }
}

public sealed class UpdateDestinationRequestValidator : AbstractValidator<UpdateDestinationRequest>
{
    public UpdateDestinationRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AreaName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m);
        RuleFor(x => x.EstimatedVisitMinutes).GreaterThan(0).When(x => x.EstimatedVisitMinutes.HasValue);
        RuleFor(x => x.OpeningHoursSummary).MaximumLength(300);
        RuleFor(x => x.SeasonalClosureNotes).MaximumLength(500);
        RuleFor(x => x.OfficialTicketUrl).MaximumLength(500);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(tr => string.Equals(tr.Locale, "en", StringComparison.OrdinalIgnoreCase)))
            .WithMessage("English ('en') translation is required for the MVP.");
        RuleForEach(x => x.Translations).ChildRules(tr =>
        {
            tr.RuleFor(i => i.Locale).NotEmpty().MaximumLength(10);
            tr.RuleFor(i => i.Name).NotEmpty().MaximumLength(200);
            tr.RuleFor(i => i.Summary).NotEmpty().MaximumLength(600);
            tr.RuleFor(i => i.Description).NotEmpty();
            tr.RuleFor(i => i.PracticalTips).MaximumLength(2000);
            tr.RuleFor(i => i.AccessibilityNotes).MaximumLength(1000);
        });
    }
}
