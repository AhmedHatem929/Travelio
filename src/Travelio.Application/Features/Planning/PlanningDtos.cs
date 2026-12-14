using FluentValidation;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Planning;

public sealed record GeneratePlanRequest(
    string RegionCode,
    string StartArea,
    DateOnly? StartDate,
    int DurationDays,
    int PartySize,
    decimal BudgetAmount,
    string BudgetCurrency,
    IReadOnlyList<string> Interests,
    TripPace Pace,
    bool AccessibilityRequired,
    bool IncludeTourGuide,
    string? PreferredGuideLanguage,
    bool IncludeOptionalSouvenirs,
    bool UseAiWhenAvailable = true,
    string? Title = null);

public sealed record StopEditInput(
    ItineraryStopType StopType,
    Guid EntityId,
    int DayNumber,
    int OrderIndex,
    int? CustomDurationMinutes = null);

public sealed record UpdateItineraryStopsRequest(
    IReadOnlyList<StopEditInput> Stops);

public sealed record RenameItineraryRequest(
    string Title);

public sealed record ItineraryStopDto(
    Guid Id,
    int DayNumber,
    int OrderIndex,
    ItineraryStopType StopType,
    Guid EntityId,
    string DisplayName,
    int EstimatedDurationMinutes,
    CostCategory CostCategory,
    decimal? EstimatedMinCost,
    decimal? EstimatedMaxCost,
    string? Currency,
    PriceBasis? PriceBasis,
    bool IsCostUnknown,
    string? Rationale,
    string? SourceCitation,
    bool IsSponsoredDisclosure);

public sealed record CostCategorySummaryDto(
    CostCategory Category,
    string CategoryLabel,
    decimal KnownMinTotal,
    decimal KnownMaxTotal,
    string Currency,
    int UnknownItemCount);

public sealed record CurrencyTotalDto(
    string Currency,
    decimal KnownMinTotal,
    decimal KnownMaxTotal);

public sealed record BudgetAlternativeDto(
    ItineraryStopType StopType,
    Guid EntityId,
    string Name,
    decimal? MinCost,
    decimal? MaxCost,
    string? Currency,
    string Reason);

public sealed record BudgetBreakdownDto(
    decimal DeclaredBudget,
    string BudgetCurrency,
    decimal PrimaryCurrencyKnownMinTotal,
    decimal PrimaryCurrencyKnownMaxTotal,
    IReadOnlyList<CurrencyTotalDto> AdditionalCurrencyTotals,
    IReadOnlyList<CostCategorySummaryDto> Categories,
    int UnknownCostItemCount,
    bool IsOverBudget,
    string? MixedCurrencyNotice,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Assumptions,
    IReadOnlyList<BudgetAlternativeDto> CheaperAlternatives,
    string EstimateDisclaimer);

public sealed record ItineraryDto(
    Guid Id,
    Guid TripProfileId,
    string Title,
    string RegionCode,
    string RegionName,
    string StartArea,
    int DurationDays,
    int PartySize,
    TripPace Pace,
    bool AccessibilityRequired,
    int Version,
    string? ShareCode,
    bool IsAiAssisted,
    bool AiFallbackUsed,
    string? PlanningNotes,
    BudgetBreakdownDto BudgetBreakdown,
    IReadOnlyList<ItineraryStopDto> Stops,
    DateTimeOffset UpdatedAt);

public sealed record OfflineItineraryExportDto(
    Guid ItineraryId,
    string Title,
    string RegionName,
    int DurationDays,
    int PartySize,
    DateTimeOffset GeneratedAt,
    string EstimateDisclaimer,
    BudgetBreakdownDto BudgetBreakdown,
    IReadOnlyList<ItineraryStopDto> OrderedStops,
    IReadOnlyList<string> SourceLinks);

public sealed class GeneratePlanRequestValidator : AbstractValidator<GeneratePlanRequest>
{
    public GeneratePlanRequestValidator()
    {
        RuleFor(x => x.RegionCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.StartArea).NotEmpty().MaximumLength(150);
        RuleFor(x => x.DurationDays).InclusiveBetween(1, 14);
        RuleFor(x => x.PartySize).InclusiveBetween(1, 30);
        RuleFor(x => x.BudgetAmount).GreaterThan(0);
        RuleFor(x => x.BudgetCurrency).NotEmpty().Length(3).Matches("^[A-Za-z]{3}$");
    }
}

public sealed class UpdateItineraryStopsRequestValidator : AbstractValidator<UpdateItineraryStopsRequest>
{
    public UpdateItineraryStopsRequestValidator()
    {
        RuleFor(x => x.Stops).NotNull();
        RuleForEach(x => x.Stops).ChildRules(s =>
        {
            s.RuleFor(i => i.EntityId).NotEmpty();
            s.RuleFor(i => i.DayNumber).InclusiveBetween(1, 14);
            s.RuleFor(i => i.OrderIndex).GreaterThanOrEqualTo(0);
            s.RuleFor(i => i.CustomDurationMinutes).InclusiveBetween(15, 720).When(i => i.CustomDurationMinutes.HasValue);
        });
    }
}

public sealed class RenameItineraryRequestValidator : AbstractValidator<RenameItineraryRequest>
{
    public RenameItineraryRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}
