using FluentValidation;
using Travelio.Application.Common.Models;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.SouvenirShops;

public sealed record SouvenirProductDto(
    Guid Id,
    Guid SouvenirShopId,
    string Name,
    string Description,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    bool IsPriceUnknown,
    DateTimeOffset? PriceUpdatedAt,
    string? SellerUrl,
    bool IsActive);

public sealed record SouvenirShopListDto(
    Guid Id,
    string RegionCode,
    string RegionName,
    Guid? DestinationId,
    string Name,
    string Description,
    string AddressOrArea,
    CommercialStatus CommercialStatus,
    string CommercialDisclosureLabel,
    string? ContactOrSellerUrl,
    string? ReferralAttributionCode,
    DateTimeOffset? LastReviewedAt);

public sealed record SouvenirShopDetailDto(
    Guid Id,
    int RegionId,
    string RegionCode,
    string RegionName,
    Guid? DestinationId,
    Guid? ProviderId,
    string Locale,
    string Name,
    string Description,
    string? ShopDetails,
    string AddressOrArea,
    decimal? Latitude,
    decimal? Longitude,
    string? ContactOrSellerUrl,
    CommercialStatus CommercialStatus,
    string CommercialDisclosureLabel,
    bool IsSponsored,
    string? ReferralAttributionCode,
    ListingStatus Status,
    string? SourceUrl,
    DateTimeOffset? LastReviewedAt,
    IReadOnlyList<SouvenirProductDto> Products);

public sealed record SouvenirShopFilterQuery(
    string? Search,
    string? RegionCode,
    Guid? DestinationId,
    CommercialStatus? CommercialStatus,
    string Locale = "en",
    int Page = 1,
    int PageSize = 12);

public sealed record SouvenirShopTranslationInput(
    string Locale,
    string Name,
    string Description,
    string? ShopDetails);

public sealed record CreateSouvenirShopRequest(
    int RegionId,
    Guid? DestinationId,
    Guid? ProviderId,
    string AddressOrArea,
    decimal? Latitude,
    decimal? Longitude,
    string? ContactOrSellerUrl,
    CommercialStatus CommercialStatus,
    string? DisclosureLabel,
    string? SourceUrl,
    SourceType? SourceType,
    IReadOnlyList<SouvenirShopTranslationInput> Translations);

public sealed record UpdateSouvenirShopRequest(
    int RegionId,
    Guid? DestinationId,
    string AddressOrArea,
    decimal? Latitude,
    decimal? Longitude,
    string? ContactOrSellerUrl,
    CommercialStatus CommercialStatus,
    string? DisclosureLabel,
    ListingStatus Status,
    IReadOnlyList<SouvenirShopTranslationInput> Translations);

public sealed record CreateSouvenirProductRequest(
    string NameEn,
    string DescriptionEn,
    string? NameAr,
    string? DescriptionAr,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    string? SellerUrl);

public sealed record ReferralClickResponse(
    string AttributionCode,
    string ShopName,
    string DisclosureLabel,
    string? TargetUrl);

public sealed class CreateSouvenirShopRequestValidator : AbstractValidator<CreateSouvenirShopRequest>
{
    public CreateSouvenirShopRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.AddressOrArea).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Translations).NotEmpty().Must(t => t.Any(tr => tr.Locale == "en"));
    }
}

public sealed class CreateSouvenirProductRequestValidator : AbstractValidator<CreateSouvenirProductRequest>
{
    public CreateSouvenirProductRequestValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DescriptionEn).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).When(x => x.MinPrice.HasValue);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice ?? 0).When(x => x.MaxPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.MinPrice.HasValue || x.MaxPrice.HasValue);
    }
}

public sealed class UpdateSouvenirShopRequestValidator : AbstractValidator<UpdateSouvenirShopRequest>
{
    public UpdateSouvenirShopRequestValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.AddressOrArea).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.ContactOrSellerUrl).MaximumLength(500);
        RuleFor(x => x.DisclosureLabel).MaximumLength(250);
        RuleFor(x => x.CommercialStatus).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(tr => string.Equals(tr.Locale, "en", StringComparison.OrdinalIgnoreCase)))
            .WithMessage("English ('en') translation is required for the MVP.");
        RuleForEach(x => x.Translations).ChildRules(tr =>
        {
            tr.RuleFor(i => i.Locale).NotEmpty().MaximumLength(10);
            tr.RuleFor(i => i.Name).NotEmpty().MaximumLength(200);
            tr.RuleFor(i => i.Description).NotEmpty().MaximumLength(2000);
            tr.RuleFor(i => i.ShopDetails).MaximumLength(1000);
        });
    }
}
