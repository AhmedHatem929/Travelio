using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Features.Attractions;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Admin;

public sealed record StaleContentReportDto(
    IReadOnlyList<FactSourceDto> StaleFactSources,
    IReadOnlyList<Guid> DestinationsMissingSources,
    IReadOnlyList<Guid> DestinationsPastReviewDue);

public sealed record AnalyticsSummaryDto(
    int PublishedDestinations,
    int PublishedActivities,
    int VerifiedGuides,
    int PendingProviders,
    int PublishedSouvenirShops,
    int GeneratedItineraries,
    int OverBudgetItineraries,
    int TotalInquiries,
    int OpenReports,
    int ResolvedReports,
    int TotalReferralClicks,
    DateTimeOffset GeneratedAt);

public sealed record AuditLogDto(
    long Id,
    Guid? ActorUserId,
    string ActorRole,
    string Action,
    string EntityType,
    string EntityId,
    string SummaryJson,
    DateTimeOffset OccurredAt);

public interface IAdminManagementService
{
    Task<StaleContentReportDto> GetStaleContentReportAsync(CancellationToken cancellationToken = default);
    Task<AnalyticsSummaryDto> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(string? entityType, PaginationParams pagination, CancellationToken cancellationToken = default);
}

public sealed class AdminManagementService : IAdminManagementService
{
    private readonly IApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public AdminManagementService(IApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<StaleContentReportDto> GetStaleContentReportAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;

        var staleSources = await _db.FactSources
            .AsNoTracking()
            .Where(f => f.ReviewDueAt <= now)
            .OrderBy(f => f.ReviewDueAt)
            .Take(100)
            .Select(f => new FactSourceDto(
                f.Id, f.EntityType, f.EntityId, f.FactCategory, f.FactValue,
                f.SourceUrl, f.SourceType, f.VerifiedAt, f.ReviewDueAt, true, f.Notes))
            .ToListAsync(cancellationToken);

        var destIdsWithSources = await _db.FactSources
            .AsNoTracking()
            .Where(f => f.EntityType == TargetEntityType.Destination)
            .Select(f => f.EntityId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var missingSources = await _db.Destinations
            .AsNoTracking()
            .Where(d => d.Status == ListingStatus.Published && !destIdsWithSources.Contains(d.Id))
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        var pastReviewDue = await _db.Destinations
            .AsNoTracking()
            .Where(d => d.Status == ListingStatus.Published && (!d.ReviewDueAt.HasValue || d.ReviewDueAt.Value <= now))
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        return new StaleContentReportDto(staleSources, missingSources, pastReviewDue);
    }

    public async Task<AnalyticsSummaryDto> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default)
    {
        return new AnalyticsSummaryDto(
            await _db.Destinations.CountAsync(d => d.Status == ListingStatus.Published, cancellationToken),
            await _db.ActivitiesExperiences.CountAsync(a => a.Status == ListingStatus.Published, cancellationToken),
            await _db.Providers.CountAsync(p => p.ProviderType == ProviderType.TourGuide && p.VerificationStatus == VerificationStatus.Verified, cancellationToken),
            await _db.Providers.CountAsync(p => p.VerificationStatus == VerificationStatus.Pending, cancellationToken),
            await _db.SouvenirShops.CountAsync(s => s.Status == ListingStatus.Published, cancellationToken),
            await _db.Itineraries.CountAsync(cancellationToken),
            await _db.Itineraries.CountAsync(i => i.IsOverBudget, cancellationToken),
            await _db.Inquiries.CountAsync(cancellationToken),
            await _db.ReportCases.CountAsync(r => r.Status == ReportStatus.Open || r.Status == ReportStatus.UnderReview, cancellationToken),
            await _db.ReportCases.CountAsync(r => r.Status == ReportStatus.Resolved, cancellationToken),
            await _db.ReferralEvents.CountAsync(e => e.EventType == ReferralEventType.Click, cancellationToken),
            _clock.UtcNow);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(
        string? entityType,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType))
        {
            var et = entityType.Trim();
            query = query.Where(a => a.EntityType == et);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.OccurredAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(a => new AuditLogDto(
                a.Id, a.ActorUserId, a.ActorRole, a.Action, a.EntityType, a.EntityId, a.SummaryJson, a.OccurredAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogDto>(items, total, pagination.NormalizedPage, pagination.PageSize);
    }
}
