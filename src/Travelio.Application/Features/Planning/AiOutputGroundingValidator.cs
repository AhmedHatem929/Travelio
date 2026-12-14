using Travelio.Application.Common.Interfaces;

namespace Travelio.Application.Features.Planning;

public sealed record GroundingValidationResult(
    bool IsValid,
    IReadOnlyList<AiPlannedStopSuggestion> AcceptedSuggestions,
    string? RejectionReason);

/// <summary>
/// Validates AI-generated itinerary outputs against approved database records (SRS FR-025, NFR-013, AC-06).
/// </summary>
public static class AiOutputGroundingValidator
{
    public static GroundingValidationResult Validate(
        AiPlanningOutput aiOutput,
        IReadOnlyList<GroundedCatalogCandidate> approvedCandidates,
        int durationDays)
    {
        if (!aiOutput.Available || aiOutput.SuggestedStops.Count == 0)
        {
            return new GroundingValidationResult(false, [], aiOutput.FallbackReason ?? "AI service unavailable or returned no stops.");
        }

        var candidateMap = approvedCandidates.ToDictionary(c => (c.EntityId, c.StopType));
        var accepted = new List<AiPlannedStopSuggestion>();
        var seenEntities = new HashSet<(Guid, Domain.Enums.ItineraryStopType)>();

        foreach (var suggestion in aiOutput.SuggestedStops)
        {
            var key = (suggestion.EntityId, suggestion.StopType);
            if (!candidateMap.ContainsKey(key))
            {
                return new GroundingValidationResult(
                    false,
                    [],
                    $"AI suggested unapproved or non-existent entity {suggestion.EntityId} ({suggestion.StopType}). Falling back to deterministic planner.");
            }

            if (suggestion.DayNumber < 1 || suggestion.DayNumber > durationDays)
            {
                return new GroundingValidationResult(
                    false,
                    [],
                    $"AI suggested out-of-range day number {suggestion.DayNumber} for {durationDays}-day trip.");
            }

            if (!seenEntities.Add(key))
            {
                continue;
            }

            var safeRationale = string.IsNullOrWhiteSpace(suggestion.Rationale)
                ? "Selected from curated Travelio catalog."
                : suggestion.Rationale.Trim();

            accepted.Add(suggestion with { Rationale = safeRationale });
        }

        if (accepted.Count == 0)
        {
            return new GroundingValidationResult(false, [], "AI produced zero valid catalog stops.");
        }

        return new GroundingValidationResult(true, accepted, null);
    }
}
