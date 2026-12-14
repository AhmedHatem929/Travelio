using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class Provider : AuditableEntity
{
    public Guid UserId { get; set; }
    public ProviderType ProviderType { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;

    public int ServiceRegionId { get; set; }
    public Region ServiceRegion { get; set; } = null!;

    public string LanguagesCsv { get; set; } = string.Empty;
    public string SpecialtiesCsv { get; set; } = string.Empty;
    public ProviderApplicationStatus ApplicationStatus { get; set; } = ProviderApplicationStatus.Approved;
    public bool SubscriptionRequired { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? BusinessAddress { get; set; }
    public string? BusinessDetails { get; set; }
    public string? WebsiteUrl { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    public PriceBasis? PriceBasis { get; set; }
    public decimal? IndicativeMinPrice { get; set; }
    public decimal? IndicativeMaxPrice { get; set; }
    public string? Currency { get; set; }

    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Unverified;
    public DateTimeOffset? VerifiedAt { get; set; }
    public Guid? VerifiedById { get; set; }
    public string? VerificationMethod { get; set; }

    public bool InquiryAvailable { get; set; } = true;
    public string? AvailabilityNotes { get; set; }
    public bool IsAvailabilityConfirmed { get; set; }

    public decimal RatingAverage { get; set; }
    public int ReviewCount { get; set; }
    public DateTimeOffset? LastReviewedAt { get; set; }

    public ICollection<ProviderVerificationRecord> VerificationRecords { get; set; } = new List<ProviderVerificationRecord>();
    public ICollection<ActivityExperience> Activities { get; set; } = new List<ActivityExperience>();
    public ICollection<SouvenirShop> SouvenirShops { get; set; } = new List<SouvenirShop>();
    public ICollection<Inquiry> Inquiries { get; set; } = new List<Inquiry>();
    public ICollection<ProviderSubscription> Subscriptions { get; set; } = new List<ProviderSubscription>();
}

public class ProviderVerificationRecord : BaseEntity
{
    public Guid ProviderId { get; set; }
    public Provider Provider { get; set; } = null!;

    public VerificationStatus ResultingStatus { get; set; }
    public string Method { get; set; } = string.Empty;
    public string EvidenceReferenceKey { get; set; } = string.Empty;
    public string? OriginalFileName { get; set; }
    public string? ContentType { get; set; }
    public Guid? ReviewerId { get; set; }
    public string? DecisionNotes { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
