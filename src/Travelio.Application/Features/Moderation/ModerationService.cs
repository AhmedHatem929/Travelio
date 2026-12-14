using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Moderation;

public interface IModerationService
{
    Task<PagedResult<ReviewDto>> GetReviewsAsync(TargetEntityType targetType, Guid targetId, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<ReviewDto> SubmitReviewAsync(Guid authorUserId, CreateReviewRequest request, CancellationToken cancellationToken = default);
    Task<ReviewDto> ModerateReviewAsync(Guid reviewId, ModerateReviewRequest request, CancellationToken cancellationToken = default);
    Task<ReportCaseDto> SubmitReportAsync(CreateReportRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ReportCaseDto>> GetReportsQueueAsync(ReportStatus? status, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<ReportCaseDto> UpdateReportCaseAsync(Guid reportId, UpdateReportCaseRequest request, CancellationToken cancellationToken = default);
    Task<DisputeRequestDto> SubmitDisputeAsync(CreateDisputeRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<DisputeRequestDto>> GetDisputesQueueAsync(DisputeStatus? status, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<DisputeRequestDto> UpdateDisputeAsync(Guid disputeId, UpdateDisputeRequest request, CancellationToken cancellationToken = default);
}

public sealed class ModerationService : IModerationService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogger _audit;

    public ModerationService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IAuditLogger audit)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
    }

    public async Task<PagedResult<ReviewDto>> GetReviewsAsync(
        TargetEntityType targetType,
        Guid targetId,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Reviews
            .AsNoTracking()
            .Where(r => r.TargetType == targetType &&
                        r.TargetId == targetId &&
                        r.ModerationStatus == ReviewModerationStatus.Approved);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(r => MapReview(r))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReviewDto>(items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ReviewDto> SubmitReviewAsync(
        Guid authorUserId,
        CreateReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var isAdmin = _currentUser.IsInRole("Admin");
        var initialStatus = ReviewModerationStatus.Pending;
        Guid? confirmedByAdminId = null;

        if (request.InquiryId.HasValue)
        {
            var inquiry = await _db.Inquiries
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == request.InquiryId.Value && i.TravelerUserId == authorUserId, cancellationToken)
                ?? throw new NotFoundException(nameof(Inquiry), request.InquiryId.Value);

            if (inquiry.Status is not (InquiryStatus.Responded or InquiryStatus.Closed))
            {
                throw new DomainException("Reviews can only be submitted after the provider has responded to or completed the inquiry.");
            }
        }
        else if (!isAdmin)
        {
            // Per FR-033: reviews without a linked inquiry enter Pending until admin confirms service
            initialStatus = ReviewModerationStatus.Pending;
        }
        else
        {
            initialStatus = ReviewModerationStatus.Approved;
            confirmedByAdminId = authorUserId;
        }

        var now = _clock.UtcNow;
        var review = new Review
        {
            AuthorUserId = authorUserId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            InquiryId = request.InquiryId,
            ConfirmedByAdminId = confirmedByAdminId,
            Rating = request.Rating,
            Comment = request.Comment.Trim(),
            ModerationStatus = request.InquiryId.HasValue ? ReviewModerationStatus.Approved : initialStatus,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync(cancellationToken);

        if (review.ModerationStatus == ReviewModerationStatus.Approved && review.TargetType == TargetEntityType.Provider)
        {
            await RecalculateProviderRatingAsync(review.TargetId, cancellationToken);
        }

        return MapReview(review);
    }

    public async Task<ReviewDto> ModerateReviewAsync(
        Guid reviewId,
        ModerateReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new NotFoundException(nameof(Review), reviewId);

        review.ModerationStatus = request.ModerationStatus;
        review.ModerationNotes = request.ModerationNotes?.Trim();
        review.UpdatedAt = _clock.UtcNow;

        if (request.ConfirmServiceByAdmin && _currentUser.IsInRole("Admin"))
        {
            review.ConfirmedByAdminId = _currentUser.UserId;
        }

        await _db.SaveChangesAsync(cancellationToken);

        if (review.TargetType == TargetEntityType.Provider)
        {
            await RecalculateProviderRatingAsync(review.TargetId, cancellationToken);
        }

        await _audit.LogAsync("Review.Moderate", nameof(Review), review.Id.ToString(),
            new { review.ModerationStatus, request.ModerationNotes }, cancellationToken);

        return MapReview(review);
    }

    public async Task<ReportCaseDto> SubmitReportAsync(
        CreateReportRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var caseNumber = $"TRV-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var report = new ReportCase
        {
            CaseNumber = caseNumber,
            ReporterUserId = _currentUser.UserId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            ReasonCategory = request.ReasonCategory.Trim(),
            Description = request.Description.Trim(),
            Status = ReportStatus.Open,
            CreatedAt = now
        };

        _db.ReportCases.Add(report);
        await _db.SaveChangesAsync(cancellationToken);

        return MapReport(report);
    }

    public async Task<PagedResult<ReportCaseDto>> GetReportsQueueAsync(
        ReportStatus? status,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.ReportCases.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(r => MapReport(r))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReportCaseDto>(items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ReportCaseDto> UpdateReportCaseAsync(
        Guid reportId,
        UpdateReportCaseRequest request,
        CancellationToken cancellationToken = default)
    {
        var report = await _db.ReportCases.FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken)
            ?? throw new NotFoundException(nameof(ReportCase), reportId);

        var now = _clock.UtcNow;
        report.Status = request.Status;
        report.AssignedModeratorId = _currentUser.UserId;
        report.EvidenceNotes = request.EvidenceNotes?.Trim() ?? report.EvidenceNotes;
        report.ResolutionNotes = request.ResolutionNotes?.Trim() ?? report.ResolutionNotes;

        if (request.MarkProviderContacted && report.ProviderContactedAt is null)
        {
            report.ProviderContactedAt = now;
        }

        if (request.RestrictTargetListing && !report.ListingRestricted)
        {
            report.ListingRestricted = true;
            await ApplyListingRestrictionAsync(report.TargetType, report.TargetId, cancellationToken);
        }

        if (request.Status is ReportStatus.Resolved or ReportStatus.Dismissed)
        {
            report.ResolvedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("ReportCase.Update", nameof(ReportCase), report.Id.ToString(),
            new
            {
                report.CaseNumber,
                Status = report.Status.ToString(),
                report.ListingRestricted,
                request.MarkProviderContacted
            },
            cancellationToken);

        return MapReport(report);
    }

    public async Task<DisputeRequestDto> SubmitDisputeAsync(
        CreateDisputeRequest request,
        CancellationToken cancellationToken = default)
    {
        var dispute = new DisputeRequest
        {
            SubmittedByUserId = _currentUser.UserId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            ReportCaseId = request.ReportCaseId,
            Details = request.Details.Trim(),
            Status = DisputeStatus.Submitted,
            CreatedAt = _clock.UtcNow
        };

        _db.DisputeRequests.Add(dispute);
        await _db.SaveChangesAsync(cancellationToken);
        return MapDispute(dispute);
    }

    public async Task<PagedResult<DisputeRequestDto>> GetDisputesQueueAsync(
        DisputeStatus? status,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.DisputeRequests.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(d => MapDispute(d))
            .ToListAsync(cancellationToken);

        return new PagedResult<DisputeRequestDto>(items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<DisputeRequestDto> UpdateDisputeAsync(
        Guid disputeId,
        UpdateDisputeRequest request,
        CancellationToken cancellationToken = default)
    {
        var dispute = await _db.DisputeRequests.FirstOrDefaultAsync(d => d.Id == disputeId, cancellationToken)
            ?? throw new NotFoundException(nameof(DisputeRequest), disputeId);

        dispute.Status = request.Status;
        dispute.ReviewedByModeratorId = _currentUser.UserId;
        dispute.ResolutionNotes = request.ResolutionNotes?.Trim();
        if (request.Status is DisputeStatus.Accepted or DisputeStatus.Rejected)
        {
            dispute.ResolvedAt = _clock.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Dispute.Update", nameof(DisputeRequest), dispute.Id.ToString(),
            new { Status = dispute.Status.ToString(), dispute.ResolutionNotes }, cancellationToken);

        return MapDispute(dispute);
    }

    private async Task ApplyListingRestrictionAsync(
        TargetEntityType targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        switch (targetType)
        {
            case TargetEntityType.Destination:
                var dest = await _db.Destinations.FirstOrDefaultAsync(d => d.Id == targetId, cancellationToken);
                if (dest is not null) dest.Status = ListingStatus.Restricted;
                break;
            case TargetEntityType.ActivityExperience:
                var act = await _db.ActivitiesExperiences.FirstOrDefaultAsync(a => a.Id == targetId, cancellationToken);
                if (act is not null) act.Status = ListingStatus.Restricted;
                break;
            case TargetEntityType.SouvenirShop:
                var shop = await _db.SouvenirShops.FirstOrDefaultAsync(s => s.Id == targetId, cancellationToken);
                if (shop is not null) shop.Status = ListingStatus.Restricted;
                break;
            case TargetEntityType.Provider:
                var prov = await _db.Providers.FirstOrDefaultAsync(p => p.Id == targetId, cancellationToken);
                if (prov is not null) prov.VerificationStatus = VerificationStatus.Suspended;
                break;
            case TargetEntityType.Review:
                var rev = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == targetId, cancellationToken);
                if (rev is not null) rev.ModerationStatus = ReviewModerationStatus.Hidden;
                break;
        }
    }

    private async Task RecalculateProviderRatingAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken);
        if (provider is null) return;

        var approvedRatings = await _db.Reviews
            .AsNoTracking()
            .Where(r => r.TargetType == TargetEntityType.Provider &&
                        r.TargetId == providerId &&
                        r.ModerationStatus == ReviewModerationStatus.Approved)
            .Select(r => r.Rating)
            .ToListAsync(cancellationToken);

        provider.ReviewCount = approvedRatings.Count;
        provider.RatingAverage = approvedRatings.Count == 0
            ? 0m
            : decimal.Round((decimal)approvedRatings.Average(), 2);

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static ReviewDto MapReview(Review r) =>
        new(r.Id, r.AuthorUserId, r.TargetType, r.TargetId, r.InquiryId,
            r.InquiryId.HasValue || r.ConfirmedByAdminId.HasValue,
            r.Rating, r.Comment, r.ModerationStatus, r.ModerationNotes, r.CreatedAt);

    private static ReportCaseDto MapReport(ReportCase r) =>
        new(r.Id, r.CaseNumber, r.ReporterUserId, r.TargetType, r.TargetId,
            r.ReasonCategory, r.Description, r.Status, r.AssignedModeratorId,
            r.EvidenceNotes, r.ProviderContactedAt, r.ListingRestricted,
            r.ResolutionNotes, r.CreatedAt, r.ResolvedAt);

    private static DisputeRequestDto MapDispute(DisputeRequest d) =>
        new(d.Id, d.SubmittedByUserId, d.TargetType, d.TargetId, d.ReportCaseId,
            d.Details, d.Status, d.ReviewedByModeratorId, d.ResolutionNotes,
            d.CreatedAt, d.ResolvedAt);
}
