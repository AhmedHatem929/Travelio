namespace Travelio.Domain.Enums;

public enum UserRole
{
    Visitor = 0,
    Traveler = 1,
    Provider = 2,
    Editor = 3,
    Moderator = 4,
    Admin = 5
}

public enum ProviderType
{
    TourGuide = 1,
    ActivityProvider = 2,
    SouvenirShopOwner = 3
}

public enum VerificationStatus
{
    Unverified = 0,
    Pending = 1,
    Verified = 2,
    Suspended = 3
}

public enum ProviderApplicationStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Suspended = 4
}

public enum ProviderSubscriptionStatus
{
    PendingPayment = 1,
    Active = 2,
    Expired = 3,
    Cancelled = 4,
    Failed = 5
}

public enum ProviderPaymentStatus
{
    Pending = 1,
    Succeeded = 2,
    Failed = 3
}

public enum CommercialStatus
{
    Editorial = 0,
    Partner = 1,
    Sponsored = 2
}

public enum ListingStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2,
    Restricted = 3
}

/// <summary>
/// Cost categories strictly aligned with revised SRS FR-021.
/// Restaurants/cafes and transportation services are excluded from the MVP.
/// </summary>
public enum CostCategory
{
    Admission = 1,
    ActivityExperience = 2,
    GuideFee = 3,
    SouvenirOptional = 4
}

public enum PriceBasis
{
    PerPerson = 1,
    PerGroup = 2,
    PerDay = 3,
    PerHour = 4,
    PerService = 5,
    Fixed = 6
}

public enum PriceConfidence
{
    Unknown = 0,
    Indicative = 1,
    CuratedEstimate = 2,
    VerifiedOfficial = 3
}

public enum TripPace
{
    Relaxed = 1,
    Moderate = 2,
    Packed = 3
}

public enum ItineraryStopType
{
    Destination = 1,
    ActivityExperience = 2,
    TourGuide = 3,
    SouvenirShop = 4
}

public enum SourceType
{
    OfficialVenue = 1,
    GovernmentMinistry = 2,
    AuthorizedOperator = 3,
    ProviderSubmitted = 4,
    EditorialCuration = 5
}

public enum TargetEntityType
{
    Destination = 1,
    ActivityExperience = 2,
    Provider = 3,
    SouvenirShop = 4,
    SouvenirProduct = 5,
    Review = 6
}

public enum InquiryStatus
{
    Submitted = 1,
    Viewed = 2,
    Responded = 3,
    Closed = 4
}

public enum EmailDeliveryStatus
{
    Sent = 1,
    SkippedNotConfigured = 2,
    FailedFallback = 3
}

public enum ReviewModerationStatus
{
    Pending = 0,
    Approved = 1,
    Hidden = 2,
    Flagged = 3
}

public enum ReportStatus
{
    Open = 1,
    UnderReview = 2,
    ContactedProvider = 3,
    Restricted = 4,
    Resolved = 5,
    Dismissed = 6
}

public enum DisputeStatus
{
    Submitted = 1,
    UnderReview = 2,
    Accepted = 3,
    Rejected = 4
}

public enum ReferralEventType
{
    Click = 1,
    ConfirmedConversion = 2
}
