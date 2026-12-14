using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class ActivityExperience : AuditableEntity
{
    public int RegionId { get; set; }
    public Region Region { get; set; } = null!;

    public Guid? DestinationId { get; set; }
    public Destination? Destination { get; set; }

    public Guid? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    public string Category { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? DurationMinutes { get; set; }

    public decimal? IndicativeMinPrice { get; set; }
    public decimal? IndicativeMaxPrice { get; set; }
    public string? Currency { get; set; }
    public PriceBasis? PriceBasis { get; set; }

    public ListingStatus Status { get; set; } = ListingStatus.Published;
    public Guid? FactSourceId { get; set; }
    public FactSource? FactSource { get; set; }
    public DateTimeOffset? LastReviewedAt { get; set; }

    public ICollection<ActivityTranslation> Translations { get; set; } = new List<ActivityTranslation>();
}

public class ActivityTranslation
{
    public Guid ActivityExperienceId { get; set; }
    public ActivityExperience ActivityExperience { get; set; } = null!;

    public string Locale { get; set; } = "en";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? PracticalNotes { get; set; }
}
