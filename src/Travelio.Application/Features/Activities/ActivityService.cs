using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Activities;

public interface IActivityService
{
    Task<PagedResult<ActivityListDto>> SearchActivitiesAsync(ActivityFilterQuery query, CancellationToken cancellationToken = default);
    Task<ActivityDetailDto> GetActivityAsync(Guid id, string locale = "en", CancellationToken cancellationToken = default);
    Task<ActivityDetailDto> CreateActivityAsync(CreateActivityRequest request, CancellationToken cancellationToken = default);
    Task<ActivityDetailDto> UpdateActivityAsync(Guid id, UpdateActivityRequest request, CancellationToken cancellationToken = default);
    Task ArchiveActivityAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ActivityDetailDto> CreateProviderActivityAsync(Guid userId, CreateActivityRequest request, CancellationToken cancellationToken = default);
    Task<ActivityDetailDto> UpdateProviderActivityAsync(Guid userId, Guid id, UpdateActivityRequest request, CancellationToken cancellationToken = default);
    Task ArchiveProviderActivityAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<ActivityDetailDto>> GetMyProviderActivitiesAsync(
        Guid userId,
        PaginationParams pagination,
        string locale = "en",
        CancellationToken cancellationToken = default);
}

public sealed class ActivityService : IActivityService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogger _audit;

    public ActivityService(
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

    public async Task<PagedResult<ActivityListDto>> SearchActivitiesAsync(
        ActivityFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var locale = NormalizeLocale(query.Locale);
        var now = _clock.UtcNow;
        var baseQuery = _db.ActivitiesExperiences
            .AsNoTracking()
            .Include(a => a.Region)
            .Include(a => a.Provider)
            .Include(a => a.Translations)
            .Where(a => a.Status == ListingStatus.Published &&
                a.Region.IsActiveInMvp &&
                (a.ProviderId == null ||
                 (a.Provider != null &&
                  a.Provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                  a.Provider.VerificationStatus == VerificationStatus.Verified &&
                  (!a.Provider.SubscriptionRequired || a.Provider.Subscriptions.Any(subscription =>
                      subscription.Status == ProviderSubscriptionStatus.Active &&
                      subscription.RenewalAt > now)))));

        if (!string.IsNullOrWhiteSpace(query.RegionCode))
        {
            var code = query.RegionCode.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(a => a.Region.Code.ToLower() == code);
        }

        if (query.DestinationId.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.DestinationId == query.DestinationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var cat = query.Category.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(a => a.Category.ToLower() == cat);
        }

        if (query.MaxDurationMinutes.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.DurationMinutes.HasValue && a.DurationMinutes <= query.MaxDurationMinutes.Value);
        }

        if (query.MaxIndicativePrice.HasValue)
        {
            var curr = string.IsNullOrWhiteSpace(query.Currency) ? null : query.Currency.Trim().ToUpperInvariant();
            baseQuery = baseQuery.Where(a =>
                a.IndicativeMinPrice.HasValue &&
                a.IndicativeMinPrice.Value <= query.MaxIndicativePrice.Value &&
                (curr == null || a.Currency == curr));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(a =>
                a.LocationName.ToLower().Contains(term) ||
                a.Category.ToLower().Contains(term) ||
                a.Translations.Any(t => t.Name.ToLower().Contains(term) || t.Description.ToLower().Contains(term)));
        }

        var pagination = new PaginationParams { Page = query.Page, PageSize = query.PageSize };
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderBy(a => a.RegionId)
            .ThenBy(a => a.Category)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(a =>
        {
            var tr = SelectTranslation(a.Translations, locale);
            var isPriceUnknown = a.IndicativeMinPrice is null && a.IndicativeMaxPrice is null;
            return new ActivityListDto(
                a.Id,
                a.Region.Code,
                locale == "ar" ? a.Region.NameAr : a.Region.NameEn,
                a.DestinationId,
                tr.Name,
                tr.Description,
                a.Category,
                a.LocationName,
                a.DurationMinutes,
                a.IndicativeMinPrice,
                a.IndicativeMaxPrice,
                a.Currency,
                a.PriceBasis,
                isPriceUnknown,
                a.ProviderId,
                a.Provider?.DisplayName,
                a.Provider?.VerificationStatus,
                a.LastReviewedAt);
        }).ToList();

        return new PagedResult<ActivityListDto>(dtos, totalCount, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ActivityDetailDto> GetActivityAsync(
        Guid id,
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var loc = NormalizeLocale(locale);
        var activity = await _db.ActivitiesExperiences
            .AsNoTracking()
            .Include(a => a.Region)
            .Include(a => a.Destination)
            .Include(a => a.Provider)
            .Include(a => a.FactSource)
            .Include(a => a.Translations)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ActivityExperience), id);

        if (activity.ProviderId.HasValue &&
            !await IsProviderPubliclyEligibleAsync(activity.ProviderId.Value, cancellationToken) &&
            (!_currentUser.UserId.HasValue || activity.Provider?.UserId != _currentUser.UserId) &&
            !_currentUser.IsInRole("Admin"))
        {
            throw new NotFoundException(nameof(ActivityExperience), id);
        }

        if (activity.Status != ListingStatus.Published &&
            (!_currentUser.UserId.HasValue || activity.Provider?.UserId != _currentUser.UserId) &&
            !_currentUser.IsInRole("Editor") &&
            !_currentUser.IsInRole("Admin"))
        {
            throw new NotFoundException(nameof(ActivityExperience), id);
        }

        return MapDetail(activity, loc);
    }

    public async Task<ActivityDetailDto> CreateActivityAsync(
        CreateActivityRequest request,
        CancellationToken cancellationToken = default)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.RegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.RegionId);

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        Guid? factSourceId = null;
        FactSource? fact = null;
        if (!string.IsNullOrWhiteSpace(request.SourceUrl))
        {
            fact = new FactSource
            {
                EntityType = TargetEntityType.ActivityExperience,
                EntityId = Guid.Empty,
                FactCategory = "ActivityListing",
                FactValue = request.Translations.First(t => t.Locale == "en").Name,
                SourceUrl = request.SourceUrl.Trim(),
                SourceType = request.SourceType ?? SourceType.EditorialCuration,
                VerifiedAt = now,
                ReviewDueAt = now.AddDays(60),
                EditorId = editorId,
                CreatedAt = now,
                UpdatedAt = now,
                LastEditedById = editorId
            };
        }

        var activity = new ActivityExperience
        {
            RegionId = region.Id,
            DestinationId = request.DestinationId,
            ProviderId = request.ProviderId,
            Category = request.Category.Trim(),
            LocationName = request.LocationName.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            DurationMinutes = request.DurationMinutes,
            IndicativeMinPrice = request.IndicativeMinPrice,
            IndicativeMaxPrice = request.IndicativeMaxPrice ?? request.IndicativeMinPrice,
            Currency = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
                ? request.Currency?.ToUpperInvariant()
                : null,
            PriceBasis = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
                ? (request.PriceBasis ?? PriceBasis.PerPerson)
                : null,
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorId
        };

        foreach (var t in request.Translations)
        {
            activity.Translations.Add(new ActivityTranslation
            {
                ActivityExperienceId = activity.Id,
                Locale = NormalizeLocale(t.Locale),
                Name = t.Name.Trim(),
                Description = t.Description.Trim(),
                PracticalNotes = t.PracticalNotes?.Trim()
            });
        }

        if (fact is not null)
        {
            fact.EntityId = activity.Id;
            _db.FactSources.Add(fact);
            factSourceId = fact.Id;
            activity.FactSourceId = factSourceId;
        }

        _db.ActivitiesExperiences.Add(activity);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("Activity.Create", nameof(ActivityExperience), activity.Id.ToString(),
            new { activity.Category, activity.RegionId, EditorId = editorId }, cancellationToken);

        return await GetActivityAsync(activity.Id, "en", cancellationToken);
    }

    public async Task<ActivityDetailDto> CreateProviderActivityAsync(
        Guid userId,
        CreateActivityRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        return await CreateActivityAsync(request with
        {
            ProviderId = provider.Id,
            SourceType = SourceType.ProviderSubmitted
        }, cancellationToken);
    }

    public async Task<ActivityDetailDto> UpdateProviderActivityAsync(
        Guid userId,
        Guid id,
        UpdateActivityRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var ownsActivity = await _db.ActivitiesExperiences
            .AsNoTracking()
            .AnyAsync(item => item.Id == id && item.ProviderId == provider.Id, cancellationToken);
        if (!ownsActivity)
        {
            throw new NotFoundException(nameof(ActivityExperience), id);
        }

        return await UpdateActivityAsync(id, request with
        {
            ProviderId = provider.Id,
            Status = ListingStatus.Published
        }, cancellationToken);
    }

    public async Task ArchiveProviderActivityAsync(
        Guid userId,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var activity = await _db.ActivitiesExperiences
            .FirstOrDefaultAsync(item => item.Id == id && item.ProviderId == provider.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(ActivityExperience), id);
        await ArchiveActivityAsync(activity.Id, cancellationToken);
    }

    public async Task<PagedResult<ActivityDetailDto>> GetMyProviderActivitiesAsync(
        Guid userId,
        PaginationParams pagination,
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Provider", userId);
        if (provider.ProviderType != ProviderType.ActivityProvider)
        {
            throw new ForbiddenException("Only activity providers can manage activity listings.");
        }

        var query = _db.ActivitiesExperiences
            .AsNoTracking()
            .Where(item => item.ProviderId == provider.Id);
        var total = await query.CountAsync(cancellationToken);
        var ids = await query
            .OrderByDescending(item => item.UpdatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var items = new List<ActivityDetailDto>(ids.Count);
        foreach (var id in ids)
        {
            items.Add(await GetActivityAsync(id, locale, cancellationToken));
        }

        return new PagedResult<ActivityDetailDto>(
            items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ActivityDetailDto> UpdateActivityAsync(
        Guid id,
        UpdateActivityRequest request,
        CancellationToken cancellationToken = default)
    {
        var activity = await _db.ActivitiesExperiences
            .Include(a => a.Translations)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ActivityExperience), id);

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        activity.RegionId = request.RegionId;
        activity.DestinationId = request.DestinationId;
        activity.ProviderId = request.ProviderId;
        activity.Category = request.Category.Trim();
        activity.LocationName = request.LocationName.Trim();
        activity.Latitude = request.Latitude;
        activity.Longitude = request.Longitude;
        activity.DurationMinutes = request.DurationMinutes;
        activity.IndicativeMinPrice = request.IndicativeMinPrice;
        activity.IndicativeMaxPrice = request.IndicativeMaxPrice ?? request.IndicativeMinPrice;
        activity.Currency = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
            ? request.Currency?.ToUpperInvariant()
            : null;
        activity.PriceBasis = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
            ? request.PriceBasis
            : null;
        activity.Status = request.Status;
        activity.LastReviewedAt = now;
        activity.UpdatedAt = now;
        activity.LastEditedById = editorId;

        foreach (var tInput in request.Translations)
        {
            var loc = NormalizeLocale(tInput.Locale);
            var existing = activity.Translations.FirstOrDefault(t => t.Locale == loc);
            if (existing is null)
            {
                activity.Translations.Add(new ActivityTranslation
                {
                    ActivityExperienceId = activity.Id,
                    Locale = loc,
                    Name = tInput.Name.Trim(),
                    Description = tInput.Description.Trim(),
                    PracticalNotes = tInput.PracticalNotes?.Trim()
                });
            }
            else
            {
                existing.Name = tInput.Name.Trim();
                existing.Description = tInput.Description.Trim();
                existing.PracticalNotes = tInput.PracticalNotes?.Trim();
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Activity.Update", nameof(ActivityExperience), activity.Id.ToString(),
            new { activity.Status, EditorId = editorId }, cancellationToken);

        return await GetActivityAsync(activity.Id, "en", cancellationToken);
    }

    public async Task ArchiveActivityAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var activity = await _db.ActivitiesExperiences.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ActivityExperience), id);

        activity.Status = ListingStatus.Archived;
        activity.UpdatedAt = _clock.UtcNow;
        activity.LastEditedById = _currentUser.UserId;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("Activity.Archive", nameof(ActivityExperience), activity.Id.ToString(),
            new { activity.Id }, cancellationToken);
    }

    private static ActivityDetailDto MapDetail(ActivityExperience a, string locale)
    {
        var tr = SelectTranslation(a.Translations, locale);
        var isPriceUnknown = a.IndicativeMinPrice is null && a.IndicativeMaxPrice is null;
        return new ActivityDetailDto(
            a.Id,
            a.RegionId,
            a.Region.Code,
            locale == "ar" ? a.Region.NameAr : a.Region.NameEn,
            a.DestinationId,
            a.Destination?.Slug,
            tr.Locale,
            tr.Name,
            tr.Description,
            tr.PracticalNotes,
            a.Category,
            a.LocationName,
            a.Latitude,
            a.Longitude,
            a.DurationMinutes,
            a.IndicativeMinPrice,
            a.IndicativeMaxPrice,
            a.Currency,
            a.PriceBasis,
            isPriceUnknown,
            a.ProviderId,
            a.Provider?.DisplayName,
            a.Provider?.VerificationStatus,
            a.Status,
            a.FactSource?.SourceUrl,
            a.FactSource?.SourceType,
            a.LastReviewedAt);
    }

    private static ActivityTranslation SelectTranslation(ICollection<ActivityTranslation> translations, string locale) =>
        translations.FirstOrDefault(t => t.Locale == locale)
        ?? translations.FirstOrDefault(t => t.Locale == "en")
        ?? translations.First();

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";

    private async Task<Provider> GetActiveOwnedProviderAsync(Guid userId, CancellationToken cancellationToken)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new ForbiddenException("An approved activity-provider application is required.");
        var now = _clock.UtcNow;
        var eligible = provider.ProviderType == ProviderType.ActivityProvider &&
            provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
            provider.VerificationStatus == VerificationStatus.Verified &&
            (!provider.SubscriptionRequired || await _db.ProviderSubscriptions.AnyAsync(subscription =>
                subscription.ProviderId == provider.Id &&
                subscription.Status == ProviderSubscriptionStatus.Active &&
                subscription.RenewalAt > now,
                cancellationToken));
        if (!eligible)
        {
            throw new ForbiddenException("An approved activity-provider application and active subscription are required.");
        }

        return provider;
    }

    private async Task<bool> IsProviderPubliclyEligibleAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        return await _db.Providers
            .AsNoTracking()
            .AnyAsync(provider =>
                provider.Id == providerId &&
                provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                provider.VerificationStatus == VerificationStatus.Verified &&
                (!provider.SubscriptionRequired || provider.Subscriptions.Any(subscription =>
                    subscription.Status == ProviderSubscriptionStatus.Active &&
                    subscription.RenewalAt > now)),
                cancellationToken);
    }
}
