using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class Destination : AuditableEntity
{
    public int RegionId { get; set; }
    public Region Region { get; set; } = null!;

    public string Slug { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string InterestsCsv { get; set; } = string.Empty;
    public string AreaName { get; set; } = string.Empty;

    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }

    public int? EstimatedVisitMinutes { get; set; }
    public string? OpeningHoursSummary { get; set; }
    public string? SeasonalClosureNotes { get; set; }

    public bool AccessibilityKnown { get; set; }
    public bool? WheelchairAccessible { get; set; }

    public string? OfficialTicketUrl { get; set; }
    public bool ExternalTicketDisclosureRequired { get; set; } = true;

    public ListingStatus Status { get; set; } = ListingStatus.Published;
    public DateTimeOffset? LastReviewedAt { get; set; }
    public DateTimeOffset? ReviewDueAt { get; set; }

    public ICollection<DestinationTranslation> Translations { get; set; } = new List<DestinationTranslation>();
    public ICollection<ActivityExperience> Activities { get; set; } = new List<ActivityExperience>();
    public ICollection<SouvenirShop> NearbySouvenirShops { get; set; } = new List<SouvenirShop>();
}

public class DestinationTranslation
{
    public Guid DestinationId { get; set; }
    public Destination Destination { get; set; } = null!;

    public string Locale { get; set; } = "en";
    public string Name { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string HighlightsJson { get; set; } = "[]";
    public string PracticalTips { get; set; } = string.Empty;
    public string? AccessibilityNotes { get; set; }
}
