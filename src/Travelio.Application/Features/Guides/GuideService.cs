using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Guides;

public interface IGuideAndProviderService
{
    Task<PagedResult<GuideListDto>> SearchGuidesAsync(GuideFilterQuery query, CancellationToken cancellationToken = default);
    Task<GuideDetailDto> GetGuideAsync(Guid id, CancellationToken cancellationToken = default);
    Task<GuideDetailDto> SubmitOnboardingAsync(
        Guid userId,
        ProviderOnboardingRequest request,
        Stream evidenceStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);
    Task<ProviderApplicationDto> GetOwnApplicationAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PagedResult<ProviderApplicationDto>> GetAdminApplicationsAsync(ProviderApplicationStatus? status, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<ProviderApplicationDto> DecideApplicationAsync(Guid providerId, ProviderApplicationDecisionRequest request, CancellationToken cancellationToken = default);
    Task<GuideDetailDto> UpdateOwnProfileAsync(Guid userId, UpdateProviderProfileRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ProviderVerificationDto>> GetAdminProviderQueueAsync(VerificationStatus? status, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<(Stream Content, string ContentType, string FileName)> DownloadEvidenceAsync(Guid providerId, CancellationToken cancellationToken = default);
    Task<GuideDetailDto> DecideVerificationAsync(Guid providerId, VerificationDecisionRequest request, CancellationToken cancellationToken = default);
    Task<InquiryDto> CreateInquiryAsync(Guid travelerUserId, CreateInquiryRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<InquiryDto>> GetMyInquiriesAsync(Guid userId, bool asProvider, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<InquiryDto> UpdateInquiryStatusAsync(Guid providerUserId, Guid inquiryId, UpdateInquiryStatusRequest request, CancellationToken cancellationToken = default);
}

public sealed class GuideAndProviderService : IGuideAndProviderService
{
    private static readonly HashSet<string> AllowedEvidenceExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".png", ".jpg", ".jpeg" };

    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IEvidenceStorageService _storage;
    private readonly IEmailService _email;
    private readonly IAuditLogger _audit;

    public GuideAndProviderService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IEvidenceStorageService storage,
        IEmailService email,
        IAuditLogger audit)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _storage = storage;
        _email = email;
        _audit = audit;
    }

    public async Task<PagedResult<GuideListDto>> SearchGuidesAsync(
        GuideFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var baseQuery = _db.Providers
            .AsNoTracking()
            .Include(p => p.ServiceRegion)
            .Where(p =>
                p.ProviderType == ProviderType.TourGuide &&
                p.ApplicationStatus == ProviderApplicationStatus.Approved &&
                p.VerificationStatus == VerificationStatus.Verified &&
                (!p.SubscriptionRequired || p.Subscriptions.Any(s =>
                    s.Status == ProviderSubscriptionStatus.Active && s.RenewalAt > now)) &&
                p.ServiceRegion.IsActiveInMvp);

        if (!string.IsNullOrWhiteSpace(query.RegionCode))
        {
            var code = query.RegionCode.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(p => p.ServiceRegion.Code.ToLower() == code);
        }

        if (!string.IsNullOrWhiteSpace(query.Language))
        {
            var lang = query.Language.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(p => p.LanguagesCsv.ToLower().Contains(lang));
        }

        if (!string.IsNullOrWhiteSpace(query.Specialty))
        {
            var spec = query.Specialty.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(p => p.SpecialtiesCsv.ToLower().Contains(spec));
        }

        if (query.PriceBasis.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.PriceBasis == query.PriceBasis.Value);
        }

        if (query.MinRating.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.RatingAverage >= query.MinRating.Value);
        }

        if (query.VerifiedOnly == true)
        {
            baseQuery = baseQuery.Where(p => p.VerificationStatus == VerificationStatus.Verified);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(p =>
                p.DisplayName.ToLower().Contains(term) ||
                p.Bio.ToLower().Contains(term) ||
                p.SpecialtiesCsv.ToLower().Contains(term));
        }

        var pagination = new PaginationParams { Page = query.Page, PageSize = query.PageSize };
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(p => p.VerificationStatus == VerificationStatus.Verified)
            .ThenByDescending(p => p.RatingAverage)
            .ThenBy(p => p.DisplayName)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(p => new GuideListDto(
            p.Id,
            p.DisplayName,
            p.Bio,
            p.ServiceRegion.Code,
            p.ServiceRegion.NameEn,
            SplitCsv(p.LanguagesCsv),
            SplitCsv(p.SpecialtiesCsv),
            p.PriceBasis,
            p.IndicativeMinPrice,
            p.IndicativeMaxPrice,
            p.Currency,
            p.IndicativeMinPrice is null && p.IndicativeMaxPrice is null,
            p.VerificationStatus,
            p.InquiryAvailable,
            p.AvailabilityNotes,
            p.IsAvailabilityConfirmed,
            p.RatingAverage,
            p.ReviewCount,
            p.LastReviewedAt)).ToList();

        return new PagedResult<GuideListDto>(dtos, totalCount, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<GuideDetailDto> GetGuideAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var p = await _db.Providers
            .AsNoTracking()
            .Include(x => x.ServiceRegion)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Provider), id);

        var now = _clock.UtcNow;
        var publiclyVisible = p.ApplicationStatus == ProviderApplicationStatus.Approved &&
            p.VerificationStatus == VerificationStatus.Verified &&
            (!p.SubscriptionRequired || await _db.ProviderSubscriptions.AnyAsync(
                s => s.ProviderId == p.Id &&
                    s.Status == ProviderSubscriptionStatus.Active &&
                    s.RenewalAt > now,
                cancellationToken));
        if (!publiclyVisible && !_currentUser.IsInRole("Admin") && p.UserId != _currentUser.UserId)
        {
            throw new NotFoundException(nameof(Provider), id);
        }

        return MapDetail(p);
    }

    public async Task<GuideDetailDto> SubmitOnboardingAsync(
        Guid userId,
        ProviderOnboardingRequest request,
        Stream evidenceStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var ext = Path.GetExtension(Path.GetFileName(fileName));
        if (string.IsNullOrWhiteSpace(ext) || !AllowedEvidenceExtensions.Contains(ext))
        {
            throw new DomainException("Verification evidence must be a PDF, PNG, or JPG file.");
        }

        await using var validatedEvidence = await ValidateEvidenceAsync(evidenceStream, ext, contentType, cancellationToken);
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.ServiceRegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.ServiceRegionId);

        var existingProvider = await _db.Providers.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (existingProvider is not null &&
            existingProvider.ApplicationStatus is not ProviderApplicationStatus.Rejected)
        {
            throw new ConflictException("This account already has an application that cannot be replaced.");
        }

        var stored = await _storage.SaveEncryptedAsync(validatedEvidence, fileName, contentType, cancellationToken);
        var now = _clock.UtcNow;

        var provider = existingProvider;
        if (provider is null)
        {
            provider = new Provider
            {
                UserId = userId,
                ProviderType = request.ProviderType,
                CreatedAt = now
            };
            _db.Providers.Add(provider);
        }

        provider.ProviderType = request.ProviderType;
        provider.DisplayName = request.DisplayName.Trim();
        provider.Bio = request.Bio.Trim();
        provider.ApplicationStatus = ProviderApplicationStatus.Pending;
        provider.SubscriptionRequired = true;
        provider.ContactEmail = request.ContactEmail.Trim().ToLowerInvariant();
        provider.ContactPhone = request.ContactPhone.Trim();
        provider.BusinessAddress = request.BusinessAddress.Trim();
        provider.BusinessDetails = request.BusinessDetails?.Trim();
        provider.WebsiteUrl = request.WebsiteUrl?.Trim();
        provider.Latitude = request.Latitude;
        provider.Longitude = request.Longitude;
        provider.ServiceRegionId = region.Id;
        provider.ServiceRegion = region;
        provider.LanguagesCsv = string.Join(",", request.Languages.Select(x => x.Trim()).Where(x => x.Length > 0));
        provider.SpecialtiesCsv = string.Join(",", request.Specialties.Select(x => x.Trim()).Where(x => x.Length > 0));
        provider.PriceBasis = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue) ? request.PriceBasis : null;
        provider.IndicativeMinPrice = request.IndicativeMinPrice;
        provider.IndicativeMaxPrice = request.IndicativeMaxPrice ?? request.IndicativeMinPrice;
        provider.Currency = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
            ? request.Currency?.ToUpperInvariant()
            : null;
        provider.VerificationStatus = VerificationStatus.Pending;
        provider.VerificationMethod = request.VerificationMethod.Trim();
        provider.AvailabilityNotes = request.AvailabilityNotes?.Trim();
        provider.IsAvailabilityConfirmed = false;
        provider.UpdatedAt = now;
        provider.LastEditedById = userId;

        var record = new ProviderVerificationRecord
        {
            ProviderId = provider.Id,
            ResultingStatus = VerificationStatus.Pending,
            Method = request.VerificationMethod.Trim(),
            EvidenceReferenceKey = stored.StorageKey,
            OriginalFileName = stored.OriginalFileName,
            ContentType = stored.ContentType,
            SubmittedAt = now
        };
        _db.ProviderVerificationRecords.Add(record);

        var existingImageUrls = await _db.MediaAssets
            .Where(image => image.EntityType == TargetEntityType.Provider && image.EntityId == provider.Id)
            .Select(image => image.Url)
            .ToListAsync(cancellationToken);
        var nextImageOrder = existingImageUrls.Count;
        foreach (var image in request.Images)
        {
            if (existingImageUrls.Contains(image.Url, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            _db.MediaAssets.Add(new MediaAsset
            {
                EntityType = TargetEntityType.Provider,
                EntityId = provider.Id,
                Url = image.Url.Trim(),
                AltTextEn = image.AltTextEn.Trim(),
                AltTextAr = image.AltTextAr?.Trim(),
                LicenseType = "Provider attests rights to use",
                Attribution = image.Attribution?.Trim(),
                DisplayOrder = nextImageOrder++,
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Provider.OnboardingSubmitted", nameof(Provider), provider.Id.ToString(),
            new { provider.ProviderType, provider.DisplayName, RecordId = record.Id }, cancellationToken);

        return MapDetail(provider);
    }

    public async Task<ProviderApplicationDto> GetOwnApplicationAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers
            .AsNoTracking()
            .Include(p => p.ServiceRegion)
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("ProviderApplication", userId);

        return await MapApplicationAsync(provider, cancellationToken);
    }

    public async Task<PagedResult<ProviderApplicationDto>> GetAdminApplicationsAsync(
        ProviderApplicationStatus? status,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Providers.AsNoTracking().Include(p => p.ServiceRegion).AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(provider => provider.ApplicationStatus == status.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var providers = await query
            .OrderByDescending(provider => provider.UpdatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var items = new List<ProviderApplicationDto>(providers.Count);
        foreach (var provider in providers)
        {
            items.Add(await MapApplicationAsync(provider, cancellationToken));
        }

        return new PagedResult<ProviderApplicationDto>(
            items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ProviderApplicationDto> DecideApplicationAsync(
        Guid providerId,
        ProviderApplicationDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers
            .Include(p => p.ServiceRegion)
            .FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Provider), providerId);

        if (provider.ApplicationStatus != ProviderApplicationStatus.Pending &&
            !(provider.ApplicationStatus == ProviderApplicationStatus.Suspended &&
              request.Decision == ProviderApplicationStatus.Approved))
        {
            throw new ConflictException("Only pending or suspended provider applications can be decided.");
        }

        var now = _clock.UtcNow;
        var reviewerId = _currentUser.UserId ?? throw new ForbiddenException();
        provider.ApplicationStatus = request.Decision;
        provider.VerificationStatus = request.Decision switch
        {
            ProviderApplicationStatus.Approved => VerificationStatus.Verified,
            ProviderApplicationStatus.Suspended => VerificationStatus.Suspended,
            _ => VerificationStatus.Unverified
        };
        provider.VerifiedAt = request.Decision == ProviderApplicationStatus.Approved ? now : null;
        provider.VerifiedById = request.Decision == ProviderApplicationStatus.Approved ? reviewerId : null;
        provider.LastReviewedAt = now;
        provider.UpdatedAt = now;
        provider.LastEditedById = reviewerId;

        var latestRecord = await _db.ProviderVerificationRecords
            .Where(record => record.ProviderId == providerId)
            .OrderByDescending(record => record.SubmittedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (latestRecord is not null)
        {
            latestRecord.ResultingStatus = provider.VerificationStatus;
            latestRecord.ReviewerId = reviewerId;
            latestRecord.DecisionNotes = request.DecisionNotes?.Trim();
            latestRecord.ReviewedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            "Provider.ApplicationDecision",
            nameof(Provider),
            provider.Id.ToString(),
            new { Decision = request.Decision.ToString(), request.DecisionNotes, ReviewerId = reviewerId },
            cancellationToken);

        return await MapApplicationAsync(provider, cancellationToken);
    }

    public async Task<GuideDetailDto> UpdateOwnProfileAsync(
        Guid userId,
        UpdateProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers
            .Include(p => p.ServiceRegion)
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(Provider), userId);

        if (provider.ProviderType != ProviderType.TourGuide)
        {
            throw new ForbiddenException("Only tour guides can update a guide profile.");
        }

        await EnsureActiveProviderAsync(provider, cancellationToken);

        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.ServiceRegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.ServiceRegionId);

        provider.DisplayName = request.DisplayName.Trim();
        provider.Bio = request.Bio.Trim();
        provider.ServiceRegionId = region.Id;
        provider.ServiceRegion = region;
        provider.LanguagesCsv = string.Join(",", request.Languages.Select(x => x.Trim()).Where(x => x.Length > 0));
        provider.SpecialtiesCsv = string.Join(",", request.Specialties.Select(x => x.Trim()).Where(x => x.Length > 0));
        provider.PriceBasis = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue) ? request.PriceBasis : null;
        provider.IndicativeMinPrice = request.IndicativeMinPrice;
        provider.IndicativeMaxPrice = request.IndicativeMaxPrice ?? request.IndicativeMinPrice;
        provider.Currency = (request.IndicativeMinPrice.HasValue || request.IndicativeMaxPrice.HasValue)
            ? request.Currency?.ToUpperInvariant()
            : null;
        provider.InquiryAvailable = request.InquiryAvailable;
        provider.AvailabilityNotes = request.AvailabilityNotes?.Trim();
        provider.UpdatedAt = _clock.UtcNow;
        provider.LastEditedById = userId;

        await _db.SaveChangesAsync(cancellationToken);
        return MapDetail(provider);
    }

    public async Task<PagedResult<ProviderVerificationDto>> GetAdminProviderQueueAsync(
        VerificationStatus? status,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _db.ProviderVerificationRecords
            .AsNoTracking()
            .Include(r => r.Provider)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(r => r.Provider.VerificationStatus == status.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.SubmittedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(r => new ProviderVerificationDto(
                r.Id,
                r.ProviderId,
                r.Provider.DisplayName,
                r.Provider.ProviderType,
                r.ResultingStatus,
                r.Method,
                r.OriginalFileName,
                r.ReviewerId,
                r.DecisionNotes,
                r.SubmittedAt,
                r.ReviewedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProviderVerificationDto>(items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<(Stream Content, string ContentType, string FileName)> DownloadEvidenceAsync(
        Guid providerId,
        CancellationToken cancellationToken = default)
    {
        var record = await _db.ProviderVerificationRecords
            .AsNoTracking()
            .Where(r => r.ProviderId == providerId)
            .OrderByDescending(r => r.SubmittedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("ProviderVerificationEvidence", providerId);

        await _audit.LogAsync("Provider.EvidenceAccessed", nameof(Provider), providerId.ToString(),
            new { record.Id }, cancellationToken);

        return await _storage.OpenDecryptedAsync(
            record.EvidenceReferenceKey,
            record.OriginalFileName ?? "evidence.bin",
            record.ContentType ?? "application/octet-stream",
            cancellationToken);
    }

    public async Task<GuideDetailDto> DecideVerificationAsync(
        Guid providerId,
        VerificationDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers
            .Include(p => p.ServiceRegion)
            .FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Provider), providerId);

        var now = _clock.UtcNow;
        var adminId = _currentUser.UserId ?? Guid.Empty;

        provider.VerificationStatus = request.Decision;
        provider.LastReviewedAt = now;
        provider.UpdatedAt = now;
        provider.LastEditedById = adminId;

        if (request.Decision == VerificationStatus.Verified)
        {
            provider.VerifiedAt = now;
            provider.VerifiedById = adminId;
            provider.ApplicationStatus = ProviderApplicationStatus.Approved;
        }
        else if (request.Decision == VerificationStatus.Suspended)
        {
            provider.ApplicationStatus = ProviderApplicationStatus.Suspended;
        }
        else if (request.Decision == VerificationStatus.Unverified)
        {
            provider.ApplicationStatus = ProviderApplicationStatus.Rejected;
        }

        var latestRecord = await _db.ProviderVerificationRecords
            .Where(r => r.ProviderId == providerId)
            .OrderByDescending(r => r.SubmittedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestRecord is not null)
        {
            latestRecord.ResultingStatus = request.Decision;
            latestRecord.ReviewerId = adminId;
            latestRecord.DecisionNotes = request.DecisionNotes?.Trim();
            latestRecord.ReviewedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("Provider.VerificationDecision", nameof(Provider), provider.Id.ToString(),
            new { Decision = request.Decision.ToString(), request.DecisionNotes, ReviewerId = adminId }, cancellationToken);

        return MapDetail(provider);
    }

    public async Task<InquiryDto> CreateInquiryAsync(
        Guid travelerUserId,
        CreateInquiryRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Provider), request.ProviderId);

        if (!await IsPubliclyEligibleAsync(provider.Id, cancellationToken) || !provider.InquiryAvailable)
        {
            throw new DomainException("This provider is currently not accepting inquiries.");
        }

        var delivery = await _email.SendAsync(
            new EmailMessage(
                $"provider-{provider.Id}@travelio.invalid",
                $"New Travelio inquiry for {provider.DisplayName}",
                $"Party size: {request.PartySize}, Dates: {request.PreferredDates}\n{request.Message}"),
            cancellationToken);

        var inquiry = new Inquiry
        {
            TravelerUserId = travelerUserId,
            ProviderId = provider.Id,
            ItineraryId = request.ItineraryId,
            PreferredDates = request.PreferredDates.Trim(),
            PartySize = request.PartySize,
            Message = request.Message.Trim(),
            Status = InquiryStatus.Submitted,
            EmailDeliveryStatus = delivery,
            CreatedAt = _clock.UtcNow
        };

        _db.Inquiries.Add(inquiry);
        await _db.SaveChangesAsync(cancellationToken);

        return MapInquiry(inquiry, provider.DisplayName);
    }

    public async Task<PagedResult<InquiryDto>> GetMyInquiriesAsync(
        Guid userId,
        bool asProvider,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Inquiry> query = _db.Inquiries.AsNoTracking().Include(i => i.Provider);
        if (asProvider)
        {
            var provider = await _db.Providers.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
                ?? throw new NotFoundException(nameof(Provider), userId);
            await EnsureActiveProviderAsync(provider, cancellationToken);
            query = query.Where(i => i.Provider.UserId == userId);
        }
        else
        {
            query = query.Where(i => i.TravelerUserId == userId);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<InquiryDto>(
            items.Select(i => MapInquiry(i, i.Provider.DisplayName)).ToList(),
            total,
            pagination.NormalizedPage,
            pagination.PageSize);
    }

    public async Task<InquiryDto> UpdateInquiryStatusAsync(
        Guid providerUserId,
        Guid inquiryId,
        UpdateInquiryStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var inquiry = await _db.Inquiries
            .Include(i => i.Provider)
            .FirstOrDefaultAsync(i => i.Id == inquiryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Inquiry), inquiryId);

        if (inquiry.Provider.UserId != providerUserId && !_currentUser.IsInRole("Admin"))
        {
            throw new ForbiddenException("Only the target provider can respond to this inquiry.");
        }
        if (!_currentUser.IsInRole("Admin"))
        {
            await EnsureActiveProviderAsync(inquiry.Provider, cancellationToken);
        }

        inquiry.Status = request.Status;
        inquiry.ProviderResponseNotes = request.ProviderResponseNotes?.Trim();
        if (request.Status == InquiryStatus.Responded || request.Status == InquiryStatus.Closed)
        {
            inquiry.RespondedAt = _clock.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapInquiry(inquiry, inquiry.Provider.DisplayName);
    }

    private static GuideDetailDto MapDetail(Provider p) =>
        new(
            p.Id,
            p.ProviderType,
            p.DisplayName,
            p.Bio,
            p.ServiceRegionId,
            p.ServiceRegion.Code,
            p.ServiceRegion.NameEn,
            SplitCsv(p.LanguagesCsv),
            SplitCsv(p.SpecialtiesCsv),
            p.PriceBasis,
            p.IndicativeMinPrice,
            p.IndicativeMaxPrice,
            p.Currency,
            p.IndicativeMinPrice is null && p.IndicativeMaxPrice is null,
            p.VerificationStatus,
            p.VerifiedAt,
            p.VerificationMethod,
            p.InquiryAvailable,
            p.AvailabilityNotes,
            p.IsAvailabilityConfirmed,
            p.RatingAverage,
            p.ReviewCount,
            p.LastReviewedAt);

    private static InquiryDto MapInquiry(Inquiry i, string providerName) =>
        new(
            i.Id,
            i.TravelerUserId,
            i.ProviderId,
            providerName,
            i.ItineraryId,
            i.PreferredDates,
            i.PartySize,
            i.Message,
            i.Status,
            i.ResponseExpectationNote,
            i.ProviderResponseNotes,
            i.EmailDeliveryStatus,
            i.CreatedAt,
            i.RespondedAt);

    private static IReadOnlyList<string> SplitCsv(string csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task<bool> IsPubliclyEligibleAsync(Guid providerId, CancellationToken cancellationToken)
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

    private async Task EnsureActiveProviderAsync(Provider provider, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var eligible = provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
            provider.VerificationStatus == VerificationStatus.Verified &&
            (!provider.SubscriptionRequired || await _db.ProviderSubscriptions.AnyAsync(
                subscription => subscription.ProviderId == provider.Id &&
                    subscription.Status == ProviderSubscriptionStatus.Active &&
                    subscription.RenewalAt > now,
                cancellationToken));
        if (!eligible)
        {
            throw new ForbiddenException("An approved provider application and active subscription are required.");
        }
    }

    private async Task<ProviderApplicationDto> MapApplicationAsync(
        Provider provider,
        CancellationToken cancellationToken)
    {
        var images = await _db.MediaAssets
            .AsNoTracking()
            .Where(image => image.EntityType == TargetEntityType.Provider && image.EntityId == provider.Id)
            .OrderBy(image => image.DisplayOrder)
            .Select(image => new ProviderImageDto(image.Url, image.AltTextEn, image.AltTextAr, image.Attribution))
            .ToListAsync(cancellationToken);

        return new ProviderApplicationDto(
            provider.Id,
            provider.UserId,
            provider.ProviderType,
            provider.DisplayName,
            provider.Bio,
            provider.ServiceRegionId,
            provider.ContactEmail ?? string.Empty,
            provider.ContactPhone ?? string.Empty,
            provider.BusinessAddress ?? string.Empty,
            provider.BusinessDetails,
            provider.WebsiteUrl,
            provider.Latitude,
            provider.Longitude,
            SplitCsv(provider.LanguagesCsv),
            SplitCsv(provider.SpecialtiesCsv),
            provider.ApplicationStatus,
            provider.VerificationStatus,
            provider.CreatedAt,
            images);
    }

    private static async Task<MemoryStream> ValidateEvidenceAsync(
        Stream evidence,
        string extension,
        string contentType,
        CancellationToken cancellationToken)
    {
        const int maxBytes = 10 * 1024 * 1024;
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await evidence.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                await buffer.DisposeAsync();
                throw new DomainException("Verification evidence must be 10 MB or smaller.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        buffer.Position = 0;
        var signature = new byte[Math.Min(8, (int)buffer.Length)];
        var signatureLength = await buffer.ReadAsync(signature.AsMemory(), cancellationToken);
        buffer.Position = 0;

        var valid = extension.ToLowerInvariant() switch
        {
            ".pdf" => signatureLength >= 5 &&
                signature.AsSpan(0, 5).SequenceEqual("%PDF-"u8) &&
                contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase),
            ".png" => signatureLength >= 8 &&
                signature.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase),
            ".jpg" or ".jpeg" => signatureLength >= 3 &&
                signature[0] == 0xFF && signature[1] == 0xD8 && signature[2] == 0xFF &&
                (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) ||
                 contentType.Equals("image/jpg", StringComparison.OrdinalIgnoreCase)),
            _ => false
        };
        if (!valid)
        {
            await buffer.DisposeAsync();
            throw new DomainException("Verification file extension, content type, and file signature must match.");
        }

        return buffer;
    }
}
