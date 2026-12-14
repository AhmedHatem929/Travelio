using FluentValidation;
using Travelio.Application.Common.Models;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Activities;

public sealed record ActivityListDto(
    Guid Id,
    string RegionCode,
    string RegionName,
    Guid? DestinationId,
    string Name,
    string Description,
    string Category,
    string LocationName,
    int? DurationMinutes,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    PriceBasis? PriceBasis,
    bool IsPriceUnknown,
    Guid? ProviderId,
    string? ProviderName,
    VerificationStatus? ProviderVerificationStatus,
    DateTimeOffset? LastReviewedAt);

public sealed record ActivityDetailDto(
    Guid Id,
    int RegionId,
    string RegionCode,
    string RegionName,
    Guid? DestinationId,
    string? DestinationSlug,
    string Locale,
    string Name,
    string Description,
    string? PracticalNotes,
    string Category,
    string LocationName,
    decimal? Latitude,
    decimal? Longitude,
    int? DurationMinutes,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    PriceBasis? PriceBasis,
    bool IsPriceUnknown,
    Guid? ProviderId,
    string? ProviderName,
    VerificationStatus? ProviderVerificationStatus,
    ListingStatus Status,
    string? SourceUrl,
    SourceType? SourceType,
    DateTimeOffset? LastReviewedAt);

public sealed record ActivityFilterQuery(
    string? Search,
    string? RegionCode,
    Guid? DestinationId,
    string? Category,
    int? MaxDurationMinutes,
    decimal? MaxIndicativePrice,
    string? Currency,
    string Locale = "en",
    int Page = 1,
    int PageSize = 12);

public sealed record ActivityTranslationInput(
    string Locale,
    string Name,
    string Description,
    string? PracticalNotes);

public sealed record CreateActivityRequest(
    int RegionId,
    Guid? DestinationId,
    Guid? ProviderId,
    string Category,
    string LocationName,
    decimal? Latitude,
    decimal? Longitude,
    int? DurationMinutes,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    PriceBasis? PriceBasis,
    string? SourceUrl,
    SourceType? SourceType,
    IReadOnlyList<ActivityTranslationInput> Translations);

public sealed record UpdateActivityRequest(
    int RegionId,
    Guid? DestinationId,
    Guid? ProviderId,
    string Category,
    string LocationName,
    decimal? Latitude,
    decimal? Longitude,
    int? DurationMinutes,
    decimal? IndicativeMinPrice,
    decimal? IndicativeMaxPrice,
    string? Currency,
    PriceBasis? PriceBasis,
    ListingStatus Status,
    IReadOnlyList<ActivityTranslationInput> Translations);

public sealed class CreateActivityRequestValidator : AbstractValidator<CreateActivityRequest>
{
    public CreateActivityRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(60);
        RuleFor(x => x.LocationName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.DurationMinutes).GreaterThan(0).When(x => x.DurationMinutes.HasValue);
        RuleFor(x => x.IndicativeMinPrice).GreaterThanOrEqualTo(0).When(x => x.IndicativeMinPrice.HasValue);
        RuleFor(x => x.IndicativeMaxPrice).GreaterThanOrEqualTo(x => x.IndicativeMinPrice ?? 0).When(x => x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.IndicativeMinPrice.HasValue || x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Translations).NotEmpty().Must(t => t.Any(tr => tr.Locale == "en"));
    }
}

public sealed class UpdateActivityRequestValidator : AbstractValidator<UpdateActivityRequest>
{
    public UpdateActivityRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(60);
        RuleFor(x => x.LocationName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.DurationMinutes).GreaterThan(0).When(x => x.DurationMinutes.HasValue);
        RuleFor(x => x.IndicativeMinPrice).GreaterThanOrEqualTo(0).When(x => x.IndicativeMinPrice.HasValue);
        RuleFor(x => x.IndicativeMaxPrice).GreaterThanOrEqualTo(x => x.IndicativeMinPrice ?? 0).When(x => x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.IndicativeMinPrice.HasValue || x.IndicativeMaxPrice.HasValue);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(tr => string.Equals(tr.Locale, "en", StringComparison.OrdinalIgnoreCase)))
            .WithMessage("English ('en') translation is required for the MVP.");
        RuleForEach(x => x.Translations).ChildRules(tr =>
        {
            tr.RuleFor(i => i.Locale).NotEmpty().MaximumLength(10);
            tr.RuleFor(i => i.Name).NotEmpty().MaximumLength(200);
            tr.RuleFor(i => i.Description).NotEmpty().MaximumLength(2000);
            tr.RuleFor(i => i.PracticalNotes).MaximumLength(1000);
        });
    }
}
