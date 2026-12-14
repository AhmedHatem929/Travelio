using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class Inquiry : BaseEntity
{
    public Guid TravelerUserId { get; set; }
    public Guid ProviderId { get; set; }
    public Provider Provider { get; set; } = null!;

    public Guid? ItineraryId { get; set; }
    public string PreferredDates { get; set; } = string.Empty;
    public int PartySize { get; set; }
    public string Message { get; set; } = string.Empty;

    public InquiryStatus Status { get; set; } = InquiryStatus.Submitted;
    public string ResponseExpectationNote { get; set; } = "Providers typically respond within 24-48 hours. Inquiries are not confirmed bookings or payments.";
    public string? ProviderResponseNotes { get; set; }
    public EmailDeliveryStatus EmailDeliveryStatus { get; set; } = EmailDeliveryStatus.SkippedNotConfigured;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RespondedAt { get; set; }
}

public class Review : BaseEntity
{
    public Guid AuthorUserId { get; set; }
    public TargetEntityType TargetType { get; set; }
    public Guid TargetId { get; set; }

    public Guid? InquiryId { get; set; }
    public Guid? ConfirmedByAdminId { get; set; }

    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;

    public ReviewModerationStatus ModerationStatus { get; set; } = ReviewModerationStatus.Approved;
    public string? ModerationNotes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class ReportCase : BaseEntity
{
    public string CaseNumber { get; set; } = string.Empty;
    public Guid? ReporterUserId { get; set; }

    public TargetEntityType TargetType { get; set; }
    public Guid TargetId { get; set; }

    public string ReasonCategory { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public Guid? AssignedModeratorId { get; set; }
    public string? EvidenceNotes { get; set; }
    public DateTimeOffset? ProviderContactedAt { get; set; }
    public bool ListingRestricted { get; set; }
    public string? ResolutionNotes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }
}

public class DisputeRequest : BaseEntity
{
    public Guid? SubmittedByUserId { get; set; }
    public TargetEntityType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public Guid? ReportCaseId { get; set; }

    public string Details { get; set; } = string.Empty;
    public DisputeStatus Status { get; set; } = DisputeStatus.Submitted;
    public Guid? ReviewedByModeratorId { get; set; }
    public string? ResolutionNotes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }
}

public class TrustGuideArticle : AuditableEntity
{
    public string Slug { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyAr { get; set; } = string.Empty;
    public string? OfficialReferenceUrl { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset LastReviewedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AuditLog
{
    public long Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public string ActorRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string SummaryJson { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RevokedAt { get; set; }
    public bool IsActive => RevokedAt is null && ExpiresAt > DateTimeOffset.UtcNow;
}
