using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class TripProfile : BaseEntity
{
    public Guid? UserId { get; set; }
    public string? GuestTokenHash { get; set; }

    public int RegionId { get; set; }
    public Region Region { get; set; } = null!;

    public string StartArea { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public int DurationDays { get; set; }
    public int PartySize { get; set; }

    public decimal BudgetAmount { get; set; }
    public string BudgetCurrency { get; set; } = "EGP";

    public string InterestsCsv { get; set; } = string.Empty;
    public TripPace Pace { get; set; } = TripPace.Moderate;
    public bool AccessibilityRequired { get; set; }
    public bool IncludeOptionalSouvenirs { get; set; }
    public bool IncludeTourGuide { get; set; }
    public string? PreferredGuideLanguage { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Itinerary : AuditableEntity
{
    public Guid TripProfileId { get; set; }
    public TripProfile TripProfile { get; set; } = null!;

    public Guid? UserId { get; set; }
    public string? GuestTokenHash { get; set; }
    public string? ShareCode { get; set; }

    public string Title { get; set; } = string.Empty;
    public int Version { get; set; } = 1;

    public bool IsAiAssisted { get; set; }
    public bool AiFallbackUsed { get; set; }
    public string? PlanningNotes { get; set; }

    public decimal EstimatedKnownMinTotal { get; set; }
    public decimal EstimatedKnownMaxTotal { get; set; }
    public string BudgetCurrency { get; set; } = "EGP";
    public int UnknownCostItemCount { get; set; }
    public bool IsOverBudget { get; set; }
    public string? BudgetWarningsJson { get; set; }
    public string? MixedCurrencyNotice { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public ICollection<ItineraryStop> Stops { get; set; } = new List<ItineraryStop>();
}

public class ItineraryStop : BaseEntity
{
    public Guid ItineraryId { get; set; }
    public Itinerary Itinerary { get; set; } = null!;

    public int DayNumber { get; set; }
    public int OrderIndex { get; set; }
    public ItineraryStopType StopType { get; set; }

    public Guid? DestinationId { get; set; }
    public Destination? Destination { get; set; }

    public Guid? ActivityExperienceId { get; set; }
    public ActivityExperience? ActivityExperience { get; set; }

    public Guid? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    public Guid? SouvenirShopId { get; set; }
    public SouvenirShop? SouvenirShop { get; set; }

    public string DisplayName { get; set; } = string.Empty;
    public int EstimatedDurationMinutes { get; set; }

    public CostCategory CostCategory { get; set; }
    public decimal? EstimatedMinCost { get; set; }
    public decimal? EstimatedMaxCost { get; set; }
    public string? Currency { get; set; }
    public PriceBasis? PriceBasis { get; set; }
    public bool IsCostUnknown { get; set; }

    public string? Rationale { get; set; }
    public string? SourceCitation { get; set; }
    public bool IsSponsoredDisclosure { get; set; }
}
