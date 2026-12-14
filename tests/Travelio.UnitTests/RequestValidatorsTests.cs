using Travelio.Application.Features.Activities;
using Travelio.Application.Features.Attractions;
using Travelio.Application.Features.Auth;
using Travelio.Application.Features.Guides;
using Travelio.Application.Features.Planning;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Application.Features.Subscriptions;
using Travelio.Domain.Enums;

namespace Travelio.UnitTests;

public class RequestValidatorsTests
{
    [Fact]
    public void RegisterValidator_FailsWhenConsentNotAccepted()
    {
        var validator = new RegisterRequestValidator();
        var req = new RegisterRequest("user@example.com", "StrongPass1", "Test User", "en", false);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(RegisterRequest.ConsentAccepted));
    }

    [Fact]
    public void GeneratePlanValidator_FailsForInvalidCurrencyAndZeroBudget()
    {
        var validator = new GeneratePlanRequestValidator();
        var req = new GeneratePlanRequest(
            "cairo-giza", "Downtown", null, 2, 2, 0m, "INVALID",
            ["history"], TripPace.Moderate, false, false, null, false);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(GeneratePlanRequest.BudgetAmount));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(GeneratePlanRequest.BudgetCurrency));
    }

    [Fact]
    public void CreateDestinationValidator_RequiresEnglishTranslation()
    {
        var validator = new CreateDestinationRequestValidator();
        var req = new CreateDestinationRequest(
            1, "test-site", "Museum", ["history"], "Giza", 30m, 31m, 120, null, null,
            false, null, null, null,
            [new DestinationTranslationInput("ar", "اسم", "ملخص", "وصف", [], "نصائح", null)],
            null, null, null, null, null, "https://egymonuments.com/", SourceType.GovernmentMinistry);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(CreateDestinationRequest.Translations));
    }

    [Fact]
    public void UpdateDestinationValidator_FailsForOutOfRangeCoordinatesAndEmptyTranslations()
    {
        var validator = new UpdateDestinationRequestValidator();
        var req = new UpdateDestinationRequest(
            1, "", [], "", 999m, -999m, 60, null, null, false, null, null,
            ListingStatus.Published, null, []);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateDestinationRequest.Category));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateDestinationRequest.AreaName));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateDestinationRequest.Latitude));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateDestinationRequest.Longitude));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateDestinationRequest.Translations));
    }

    [Fact]
    public void UpdateDestinationValidator_PassesForValidEnglishUpdate()
    {
        var validator = new UpdateDestinationRequestValidator();
        var req = new UpdateDestinationRequest(
            1, "Monument", ["history"], "Giza", 29.9792m, 31.1342m, 120,
            "08:00-17:00", null, true, true, "https://egymonuments.gov.eg/",
            ListingStatus.Published, null,
            [new DestinationTranslationInput("en", "Pyramids", "Summary", "Description", ["Great Pyramid"], "Go early", "Accessible")]);

        var res = validator.Validate(req);

        Assert.True(res.IsValid);
    }

    [Fact]
    public void UpdateActivityValidator_FailsForNegativePriceAndMissingEnglishTranslation()
    {
        var validator = new UpdateActivityRequestValidator();
        var req = new UpdateActivityRequest(
            1, null, null, "Cultural", "Cairo", null, null, 60,
            -10m, -5m, "XX", PriceBasis.PerPerson, ListingStatus.Published,
            [new ActivityTranslationInput("ar", "نشاط", "وصف", null)]);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateActivityRequest.IndicativeMinPrice));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateActivityRequest.Currency));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateActivityRequest.Translations));
    }

    [Fact]
    public void UpdateSouvenirShopValidator_FailsForMissingEnglishTranslationAndEmptyAddress()
    {
        var validator = new UpdateSouvenirShopRequestValidator();
        var req = new UpdateSouvenirShopRequest(
            1, null, "", null, null, null,
            CommercialStatus.Editorial, null, ListingStatus.Published, []);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateSouvenirShopRequest.AddressOrArea));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateSouvenirShopRequest.Translations));
    }

    [Fact]
    public void UpdateProviderProfileValidator_FailsForEmptyDisplayNameAndNegativePrice()
    {
        var validator = new UpdateProviderProfileRequestValidator();
        var req = new UpdateProviderProfileRequest(
            "", "Bio", 1, ["English"], ["History"],
            PriceBasis.PerDay, -100m, null, "XX", true, null);

        var res = validator.Validate(req);

        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateProviderProfileRequest.DisplayName));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateProviderProfileRequest.IndicativeMinPrice));
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(UpdateProviderProfileRequest.Currency));
    }

    [Fact]
    public void ProviderOnboardingValidator_RequiresGuideLanguagesAndBusinessContact()
    {
        var validator = new ProviderOnboardingRequestValidator();
        var request = new ProviderOnboardingRequest(
            ProviderType.TourGuide,
            "Guide Name",
            "Experienced guide for cultural trips.",
            1,
            [],
            ["History"],
            null,
            null,
            null,
            null,
            "License",
            null,
            "",
            "",
            "",
            null,
            null,
            null,
            null,
            []);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ProviderOnboardingRequest.Languages));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ProviderOnboardingRequest.ContactEmail));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ProviderOnboardingRequest.ContactPhone));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ProviderOnboardingRequest.BusinessAddress));
    }

    [Fact]
    public void SubscriptionPlanValidator_AllowsUnpricedPlaceholderButNotEnabledPlan()
    {
        var validator = new UpdateProviderSubscriptionPlanRequestValidator();

        var placeholder = validator.Validate(new UpdateProviderSubscriptionPlanRequest(
            null, "EGP", false, false));
        var enabledWithoutApprovedPrice = validator.Validate(new UpdateProviderSubscriptionPlanRequest(
            null, "EGP", false, true));

        Assert.True(placeholder.IsValid);
        Assert.False(enabledWithoutApprovedPrice.IsValid);
    }

    [Fact]
    public void SubscriptionPlanValidator_RequiresPositivePriceAndValidCurrencyWhenApproving()
    {
        var validator = new UpdateProviderSubscriptionPlanRequestValidator();

        var invalid = validator.Validate(new UpdateProviderSubscriptionPlanRequest(
            0m, "US1", true, true));
        var valid = validator.Validate(new UpdateProviderSubscriptionPlanRequest(
            125m, "EGP", true, true));

        Assert.False(invalid.IsValid);
        Assert.True(valid.IsValid);
    }
}
