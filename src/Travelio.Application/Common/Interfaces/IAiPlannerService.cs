using Travelio.Domain.Enums;

namespace Travelio.Application.Common.Interfaces;

public sealed record AiPlanningInput(
    string RegionName,
    string StartArea,
    int DurationDays,
    int PartySize,
    decimal BudgetAmount,
    string BudgetCurrency,
    IReadOnlyList<string> Interests,
    TripPace Pace,
    bool AccessibilityRequired,
    IReadOnlyList<GroundedCatalogCandidate> ApprovedCandidates);

public sealed record GroundedCatalogCandidate(
    Guid EntityId,
    ItineraryStopType StopType,
    string Name,
    string Category,
    string AreaName,
    int DurationMinutes,
    decimal? MinCost,
    decimal? MaxCost,
    string? Currency,
    string? OpeningHoursSummary,
    string? SourceCitation,
    bool IsAccessible,
    bool IsSponsored);

public sealed record AiPlannedStopSuggestion(
    Guid EntityId,
    ItineraryStopType StopType,
    int DayNumber,
    int OrderIndex,
    string Rationale);

public sealed record AiPlanningOutput(
    bool Available,
    bool Validated,
    string? ModelName,
    string? PlanningSummary,
    IReadOnlyList<AiPlannedStopSuggestion> SuggestedStops,
    string? FallbackReason);

public interface IAiPlannerService
{
    Task<AiPlanningOutput> SuggestItineraryAsync(
        AiPlanningInput input,
        CancellationToken cancellationToken = default);
}
