using FluentValidation;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Moderation;

public sealed record CreateReviewRequest(
    TargetEntityType TargetType,
    Guid TargetId,
    Guid? InquiryId,
    int Rating,
    string Comment);

public sealed record ModerateReviewRequest(
    ReviewModerationStatus ModerationStatus,
    string? ModerationNotes,
    bool ConfirmServiceByAdmin = false);

public sealed record ReviewDto(
    Guid Id,
    Guid AuthorUserId,
    TargetEntityType TargetType,
    Guid TargetId,
    Guid? InquiryId,
    bool IsServiceConfirmed,
    int Rating,
    string Comment,
    ReviewModerationStatus ModerationStatus,
    string? ModerationNotes,
    DateTimeOffset CreatedAt);

public sealed record CreateReportRequest(
    TargetEntityType TargetType,
    Guid TargetId,
    string ReasonCategory,
    string Description);

public sealed record UpdateReportCaseRequest(
    ReportStatus Status,
    string? EvidenceNotes,
    bool MarkProviderContacted,
    bool RestrictTargetListing,
    string? ResolutionNotes);

public sealed record ReportCaseDto(
    Guid Id,
    string CaseNumber,
    Guid? ReporterUserId,
    TargetEntityType TargetType,
    Guid TargetId,
    string ReasonCategory,
    string Description,
    ReportStatus Status,
    Guid? AssignedModeratorId,
    string? EvidenceNotes,
    DateTimeOffset? ProviderContactedAt,
    bool ListingRestricted,
    string? ResolutionNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record CreateDisputeRequest(
    TargetEntityType TargetType,
    Guid TargetId,
    Guid? ReportCaseId,
    string Details);

public sealed record UpdateDisputeRequest(
    DisputeStatus Status,
    string? ResolutionNotes);

public sealed record DisputeRequestDto(
    Guid Id,
    Guid? SubmittedByUserId,
    TargetEntityType TargetType,
    Guid TargetId,
    Guid? ReportCaseId,
    string Details,
    DisputeStatus Status,
    Guid? ReviewedByModeratorId,
    string? ResolutionNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed class CreateReviewRequestValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewRequestValidator()
    {
        RuleFor(x => x.TargetId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).NotEmpty().MaximumLength(2000);
    }
}

public sealed class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(x => x.TargetId).NotEmpty();
        RuleFor(x => x.ReasonCategory).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
    }
}

public sealed class CreateDisputeRequestValidator : AbstractValidator<CreateDisputeRequest>
{
    public CreateDisputeRequestValidator()
    {
        RuleFor(x => x.TargetId).NotEmpty();
        RuleFor(x => x.Details).NotEmpty().MaximumLength(2000);
    }
}

public sealed class ModerateReviewRequestValidator : AbstractValidator<ModerateReviewRequest>
{
    public ModerateReviewRequestValidator()
    {
        RuleFor(x => x.ModerationStatus).IsInEnum();
        RuleFor(x => x.ModerationNotes).MaximumLength(1000);
    }
}

public sealed class UpdateReportCaseRequestValidator : AbstractValidator<UpdateReportCaseRequest>
{
    public UpdateReportCaseRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.EvidenceNotes).MaximumLength(2000);
        RuleFor(x => x.ResolutionNotes).MaximumLength(2000);
    }
}

public sealed class UpdateDisputeRequestValidator : AbstractValidator<UpdateDisputeRequest>
{
    public UpdateDisputeRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ResolutionNotes).MaximumLength(2000);
    }
}
