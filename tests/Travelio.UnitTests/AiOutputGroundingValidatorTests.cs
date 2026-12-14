using Travelio.Application.Common.Interfaces;
using Travelio.Application.Features.Planning;
using Travelio.Domain.Enums;

namespace Travelio.UnitTests;

public class AiOutputGroundingValidatorTests
{
    private static readonly Guid ValidDestId = Guid.NewGuid();
    private static readonly List<GroundedCatalogCandidate> Candidates =
    [
        new(ValidDestId, ItineraryStopType.Destination, "Giza Pyramids", "Archaeological Site",
            "Giza", 180, 540m, 540m, "EGP", "07:00-17:00", "https://egymonuments.com/", true, false)
    ];

    [Fact]
    public void Validate_RejectsHallucinatedEntityId()
    {
        var output = new AiPlanningOutput(
            true,
            false,
            "test-model",
            "Summary",
            [new AiPlannedStopSuggestion(Guid.NewGuid(), ItineraryStopType.Destination, 1, 1, "Invented place")],
            null);

        var result = AiOutputGroundingValidator.Validate(output, Candidates, durationDays: 2);

        Assert.False(result.IsValid);
        Assert.Contains("unapproved or non-existent entity", result.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_RejectsOutOfRangeDayNumber()
    {
        var output = new AiPlanningOutput(
            true,
            false,
            "test-model",
            "Summary",
            [new AiPlannedStopSuggestion(ValidDestId, ItineraryStopType.Destination, 5, 1, "Day out of bounds")],
            null);

        var result = AiOutputGroundingValidator.Validate(output, Candidates, durationDays: 2);

        Assert.False(result.IsValid);
        Assert.Contains("out-of-range day number", result.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_AcceptsApprovedCatalogCandidates()
    {
        var output = new AiPlanningOutput(
            true,
            false,
            "test-model",
            "Summary",
            [new AiPlannedStopSuggestion(ValidDestId, ItineraryStopType.Destination, 1, 1, "Matches history interest")],
            null);

        var result = AiOutputGroundingValidator.Validate(output, Candidates, durationDays: 2);

        Assert.True(result.IsValid);
        Assert.Single(result.AcceptedSuggestions);
    }

    [Fact]
    public void Validate_WhenAiUnavailable_ReturnsFallbackFailure()
    {
        var output = new AiPlanningOutput(false, false, null, null, [], "No API key configured");

        var result = AiOutputGroundingValidator.Validate(output, Candidates, durationDays: 2);

        Assert.False(result.IsValid);
        Assert.Equal("No API key configured", result.RejectionReason);
    }
}
