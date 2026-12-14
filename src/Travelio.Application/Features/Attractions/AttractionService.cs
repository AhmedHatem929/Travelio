using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Attractions;

public interface IAttractionService
{
    Task<IReadOnlyList<RegionDto>> GetRegionsAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<DestinationListDto>> SearchDestinationsAsync(DestinationFilterQuery query, CancellationToken cancellationToken = default);
    Task<DestinationDetailDto> GetDestinationAsync(string slugOrId, string locale = "en", CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustGuideArticleDto>> GetTrustGuideArticlesAsync(string locale = "en", CancellationToken cancellationToken = default);
    Task<DestinationDetailDto> CreateDestinationAsync(CreateDestinationRequest request, CancellationToken cancellationToken = default);
    Task<DestinationDetailDto> UpdateDestinationAsync(Guid id, UpdateDestinationRequest request, CancellationToken cancellationToken = default);
    Task ArchiveDestinationAsync(Guid id, CancellationToken cancellationToken = default);
    Task<FactSourceDto> AddFactSourceAsync(CreateFactSourceRequest request, CancellationToken cancellationToken = default);
}

public sealed class AttractionService : IAttractionService
{
    private const string ExternalTicketNotice =
        "Official ticket purchase occurs on the external venue or authorized operator website. Travelio does not sell or issue admission tickets.";

    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogger _audit;

    public AttractionService(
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

    public async Task<IReadOnlyList<RegionDto>> GetRegionsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Regions
            .AsNoTracking()
            .Where(r => r.IsActiveInMvp)
            .OrderBy(r => r.Id)
            .Select(r => new RegionDto(r.Id, r.Code, r.NameEn, r.NameAr, r.DescriptionEn, r.IsActiveInMvp))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<DestinationListDto>> SearchDestinationsAsync(
        DestinationFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var locale = NormalizeLocale(query.Locale);
        var now = _clock.UtcNow;

        var baseQuery = _db.Destinations
            .AsNoTracking()
            .Include(d => d.Region)
            .Include(d => d.Translations)
            .Where(d => d.Status == ListingStatus.Published && d.Region.IsActiveInMvp);

        if (!string.IsNullOrWhiteSpace(query.RegionCode))
        {
            var code = query.RegionCode.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(d => d.Region.Code.ToLower() == code);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var cat = query.Category.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(d => d.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(query.Interest))
        {
            var interest = query.Interest.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(d => d.InterestsCsv.ToLower().Contains(interest));
        }

        if (query.MaxVisitMinutes.HasValue)
        {
            baseQuery = baseQuery.Where(d =>
                d.EstimatedVisitMinutes.HasValue && d.EstimatedVisitMinutes.Value <= query.MaxVisitMinutes.Value);
        }

        if (query.WheelchairAccessibleOnly == true)
        {
            baseQuery = baseQuery.Where(d => d.AccessibilityKnown && d.WheelchairAccessible == true);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(d =>
                d.AreaName.ToLower().Contains(term) ||
                d.Category.ToLower().Contains(term) ||
                d.InterestsCsv.ToLower().Contains(term) ||
                d.Translations.Any(t =>
                    t.Name.ToLower().Contains(term) ||
                    t.Summary.ToLower().Contains(term)));
        }

        var pagination = new PaginationParams { Page = query.Page, PageSize = query.PageSize };
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderBy(d => d.RegionId)
            .ThenBy(d => d.Slug)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var ids = items.Select(d => d.Id).ToList();
        var estimates = await _db.CostEstimates
            .AsNoTracking()
            .Where(c => c.EntityType == TargetEntityType.Destination && ids.Contains(c.EntityId))
            .Include(c => c.FactSource)
            .ToListAsync(cancellationToken);

        var estimateByDest = estimates.GroupBy(e => e.EntityId).ToDictionary(g => g.Key, g => g.First());

        var dtos = items.Select(d =>
        {
            var tr = SelectTranslation(d.Translations, locale);
            estimateByDest.TryGetValue(d.Id, out var est);
            return new DestinationListDto(
                d.Id,
                d.Slug,
                d.Region.Code,
                locale == "ar" ? d.Region.NameAr : d.Region.NameEn,
                tr.Name,
                tr.Summary,
                d.Category,
                SplitCsv(d.InterestsCsv),
                d.AreaName,
                d.Latitude,
                d.Longitude,
                d.EstimatedVisitMinutes,
                d.AccessibilityKnown,
                d.WheelchairAccessible,
                d.OfficialTicketUrl,
                !string.IsNullOrWhiteSpace(d.OfficialTicketUrl),
                d.LastReviewedAt,
                d.ReviewDueAt.HasValue && now > d.ReviewDueAt.Value,
                est is null ? null : MapCostEstimate(est));
        }).ToList();

        return new PagedResult<DestinationListDto>(dtos, totalCount, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<DestinationDetailDto> GetDestinationAsync(
        string slugOrId,
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var normalizedLocale = NormalizeLocale(locale);
        var query = _db.Destinations
            .AsNoTracking()
            .Include(d => d.Region)
            .Include(d => d.Translations)
            .AsQueryable();

        Destination? entity = Guid.TryParse(slugOrId, out var id)
            ? await query.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            : await query.FirstOrDefaultAsync(d => d.Slug == slugOrId.Trim().ToLowerInvariant(), cancellationToken);

        if (entity is null || (entity.Status == ListingStatus.Archived && !_currentUser.IsInRole("Editor") && !_currentUser.IsInRole("Admin")))
        {
            throw new NotFoundException(nameof(Destination), slugOrId);
        }

        return await BuildDetailDtoAsync(entity, normalizedLocale, cancellationToken);
    }

    public async Task<IReadOnlyList<TrustGuideArticleDto>> GetTrustGuideArticlesAsync(
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var isAr = NormalizeLocale(locale) == "ar";
        return await _db.TrustGuideArticles
            .AsNoTracking()
            .Where(a => a.IsPublished)
            .OrderBy(a => a.Category)
            .ThenBy(a => a.Slug)
            .Select(a => new TrustGuideArticleDto(
                a.Id,
                a.Slug,
                a.Category,
                isAr && !string.IsNullOrWhiteSpace(a.TitleAr) ? a.TitleAr : a.TitleEn,
                isAr && !string.IsNullOrWhiteSpace(a.BodyAr) ? a.BodyAr : a.BodyEn,
                a.OfficialReferenceUrl,
                a.LastReviewedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<DestinationDetailDto> CreateDestinationAsync(
        CreateDestinationRequest request,
        CancellationToken cancellationToken = default)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.RegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.RegionId);

        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await _db.Destinations.AnyAsync(d => d.Slug == slug, cancellationToken))
        {
            throw new ConflictException($"Destination with slug '{slug}' already exists.");
        }

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        var dest = new Destination
        {
            RegionId = region.Id,
            Slug = slug,
            Category = request.Category.Trim(),
            InterestsCsv = string.Join(",", request.Interests.Select(i => i.Trim()).Where(i => i.Length > 0)),
            AreaName = request.AreaName.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            EstimatedVisitMinutes = request.EstimatedVisitMinutes,
            OpeningHoursSummary = request.OpeningHoursSummary?.Trim(),
            SeasonalClosureNotes = request.SeasonalClosureNotes?.Trim(),
            AccessibilityKnown = request.AccessibilityKnown,
            WheelchairAccessible = request.AccessibilityKnown ? request.WheelchairAccessible : null,
            OfficialTicketUrl = request.OfficialTicketUrl?.Trim(),
            ExternalTicketDisclosureRequired = true,
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            ReviewDueAt = request.ReviewDueAt ?? now.AddDays(90),
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorId
        };

        foreach (var t in request.Translations)
        {
            dest.Translations.Add(new DestinationTranslation
            {
                DestinationId = dest.Id,
                Locale = NormalizeLocale(t.Locale),
                Name = t.Name.Trim(),
                Summary = t.Summary.Trim(),
                Description = t.Description.Trim(),
                HighlightsJson = JsonSerializer.Serialize(t.Highlights),
                PracticalTips = t.PracticalTips.Trim(),
                AccessibilityNotes = t.AccessibilityNotes?.Trim()
            });
        }

        _db.Destinations.Add(dest);

        var fact = new FactSource
        {
            EntityType = TargetEntityType.Destination,
            EntityId = dest.Id,
            FactCategory = "DestinationFactsAndTicketSource",
            FactValue = request.OpeningHoursSummary ?? "Curated destination record",
            SourceUrl = request.SourceUrl.Trim(),
            SourceType = request.SourceType,
            VerifiedAt = now,
            ReviewDueAt = dest.ReviewDueAt.Value,
            EditorId = editorId,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorId
        };
        _db.FactSources.Add(fact);

        var hasPrice = request.AdmissionMinCost.HasValue || request.AdmissionMaxCost.HasValue;
        var cost = new CostEstimate
        {
            EntityType = TargetEntityType.Destination,
            EntityId = dest.Id,
            CostCategory = CostCategory.Admission,
            MinAmount = request.AdmissionMinCost,
            MaxAmount = request.AdmissionMaxCost ?? request.AdmissionMinCost,
            Currency = hasPrice ? request.AdmissionCurrency?.ToUpperInvariant() : null,
            PriceBasis = hasPrice ? (request.AdmissionPriceBasis ?? PriceBasis.PerPerson) : null,
            InclusionsNote = request.AdmissionInclusions?.Trim(),
            Confidence = hasPrice
                ? (request.SourceType == SourceType.OfficialVenue || request.SourceType == SourceType.GovernmentMinistry
                    ? PriceConfidence.VerifiedOfficial
                    : PriceConfidence.CuratedEstimate)
                : PriceConfidence.Unknown,
            FactSourceId = fact.Id,
            PriceUpdatedAt = hasPrice ? now : null
        };
        _db.CostEstimates.Add(cost);

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Destination.Create", nameof(Destination), dest.Id.ToString(),
            new { dest.Slug, dest.RegionId, EditorId = editorId }, cancellationToken);

        dest.Region = region;
        return await BuildDetailDtoAsync(dest, "en", cancellationToken);
    }

    public async Task<DestinationDetailDto> UpdateDestinationAsync(
        Guid id,
        UpdateDestinationRequest request,
        CancellationToken cancellationToken = default)
    {
        var dest = await _db.Destinations
            .Include(d => d.Region)
            .Include(d => d.Translations)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Destination), id);

        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.RegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.RegionId);

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        dest.RegionId = region.Id;
        dest.Region = region;
        dest.Category = request.Category.Trim();
        dest.InterestsCsv = string.Join(",", request.Interests.Select(i => i.Trim()).Where(i => i.Length > 0));
        dest.AreaName = request.AreaName.Trim();
        dest.Latitude = request.Latitude;
        dest.Longitude = request.Longitude;
        dest.EstimatedVisitMinutes = request.EstimatedVisitMinutes;
        dest.OpeningHoursSummary = request.OpeningHoursSummary?.Trim();
        dest.SeasonalClosureNotes = request.SeasonalClosureNotes?.Trim();
        dest.AccessibilityKnown = request.AccessibilityKnown;
        dest.WheelchairAccessible = request.AccessibilityKnown ? request.WheelchairAccessible : null;
        dest.OfficialTicketUrl = request.OfficialTicketUrl?.Trim();
        dest.Status = request.Status;
        dest.LastReviewedAt = now;
        dest.ReviewDueAt = request.ReviewDueAt ?? dest.ReviewDueAt ?? now.AddDays(90);
        dest.UpdatedAt = now;
        dest.LastEditedById = editorId;

        foreach (var tInput in request.Translations)
        {
            var loc = NormalizeLocale(tInput.Locale);
            var existing = dest.Translations.FirstOrDefault(t => t.Locale == loc);
            if (existing is null)
            {
                dest.Translations.Add(new DestinationTranslation
                {
                    DestinationId = dest.Id,
                    Locale = loc,
                    Name = tInput.Name.Trim(),
                    Summary = tInput.Summary.Trim(),
                    Description = tInput.Description.Trim(),
                    HighlightsJson = JsonSerializer.Serialize(tInput.Highlights),
                    PracticalTips = tInput.PracticalTips.Trim(),
                    AccessibilityNotes = tInput.AccessibilityNotes?.Trim()
                });
            }
            else
            {
                existing.Name = tInput.Name.Trim();
                existing.Summary = tInput.Summary.Trim();
                existing.Description = tInput.Description.Trim();
                existing.HighlightsJson = JsonSerializer.Serialize(tInput.Highlights);
                existing.PracticalTips = tInput.PracticalTips.Trim();
                existing.AccessibilityNotes = tInput.AccessibilityNotes?.Trim();
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Destination.Update", nameof(Destination), dest.Id.ToString(),
            new { dest.Slug, dest.Status, EditorId = editorId }, cancellationToken);

        return await BuildDetailDtoAsync(dest, "en", cancellationToken);
    }

    public async Task ArchiveDestinationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var dest = await _db.Destinations.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Destination), id);

        dest.Status = ListingStatus.Archived;
        dest.UpdatedAt = _clock.UtcNow;
        dest.LastEditedById = _currentUser.UserId;

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Destination.Archive", nameof(Destination), dest.Id.ToString(),
            new { dest.Slug }, cancellationToken);
    }

    public async Task<FactSourceDto> AddFactSourceAsync(
        CreateFactSourceRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        var fact = new FactSource
        {
            EntityType = request.EntityType,
            EntityId = request.EntityId,
            FactCategory = request.FactCategory.Trim(),
            FactValue = request.FactValue.Trim(),
            SourceUrl = request.SourceUrl.Trim(),
            SourceType = request.SourceType,
            VerifiedAt = now,
            ReviewDueAt = request.ReviewDueAt,
            EditorId = editorId,
            Notes = request.Notes?.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorId
        };

        _db.FactSources.Add(fact);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("FactSource.Add", nameof(FactSource), fact.Id.ToString(),
            new { fact.EntityType, fact.EntityId, fact.FactCategory }, cancellationToken);

        return new FactSourceDto(
            fact.Id,
            fact.EntityType,
            fact.EntityId,
            fact.FactCategory,
            fact.FactValue,
            fact.SourceUrl,
            fact.SourceType,
            fact.VerifiedAt,
            fact.ReviewDueAt,
            fact.IsStale(now),
            fact.Notes);
    }

    private async Task<DestinationDetailDto> BuildDetailDtoAsync(
        Destination d,
        string locale,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var tr = SelectTranslation(d.Translations, locale);

        var media = await _db.MediaAssets
            .AsNoTracking()
            .Where(m => m.EntityType == TargetEntityType.Destination && m.EntityId == d.Id)
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new MediaAssetDto(
                m.Id,
                m.Url,
                locale == "ar" && !string.IsNullOrWhiteSpace(m.AltTextAr) ? m.AltTextAr : m.AltTextEn,
                m.LicenseType,
                m.Attribution,
                m.DisplayOrder))
            .ToListAsync(cancellationToken);

        var sources = await _db.FactSources
            .AsNoTracking()
            .Where(f => f.EntityType == TargetEntityType.Destination && f.EntityId == d.Id)
            .OrderByDescending(f => f.VerifiedAt)
            .ToListAsync(cancellationToken);

        var estimates = await _db.CostEstimates
            .AsNoTracking()
            .Include(c => c.FactSource)
            .Where(c => c.EntityType == TargetEntityType.Destination && c.EntityId == d.Id)
            .ToListAsync(cancellationToken);

        List<string> highlights;
        try
        {
            highlights = JsonSerializer.Deserialize<List<string>>(tr.HighlightsJson) ?? [];
        }
        catch
        {
            highlights = [];
        }

        return new DestinationDetailDto(
            d.Id,
            d.Slug,
            d.RegionId,
            d.Region.Code,
            locale == "ar" ? d.Region.NameAr : d.Region.NameEn,
            tr.Locale,
            tr.Name,
            tr.Summary,
            tr.Description,
            highlights,
            tr.PracticalTips,
            d.Category,
            SplitCsv(d.InterestsCsv),
            d.AreaName,
            d.Latitude,
            d.Longitude,
            d.EstimatedVisitMinutes,
            d.OpeningHoursSummary,
            d.SeasonalClosureNotes,
            d.AccessibilityKnown,
            d.WheelchairAccessible,
            tr.AccessibilityNotes,
            d.OfficialTicketUrl,
            ExternalTicketNotice,
            d.Status,
            d.LastReviewedAt,
            d.ReviewDueAt,
            (d.ReviewDueAt.HasValue && now > d.ReviewDueAt.Value) || sources.Any(s => s.IsStale(now)),
            media,
            sources.Select(s => new FactSourceDto(
                s.Id, s.EntityType, s.EntityId, s.FactCategory, s.FactValue,
                s.SourceUrl, s.SourceType, s.VerifiedAt, s.ReviewDueAt, s.IsStale(now), s.Notes)).ToList(),
            estimates.Select(MapCostEstimate).ToList());
    }

    private static CostEstimateDto MapCostEstimate(CostEstimate c) =>
        new(c.Id, c.CostCategory, c.MinAmount, c.MaxAmount, c.Currency, c.PriceBasis,
            c.InclusionsNote, c.Confidence, c.IsUnknown, c.PriceUpdatedAt, c.FactSource?.SourceUrl);

    private static DestinationTranslation SelectTranslation(ICollection<DestinationTranslation> translations, string locale) =>
        translations.FirstOrDefault(t => t.Locale == locale)
        ?? translations.FirstOrDefault(t => t.Locale == "en")
        ?? translations.First();

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";

    private static IReadOnlyList<string> SplitCsv(string csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
