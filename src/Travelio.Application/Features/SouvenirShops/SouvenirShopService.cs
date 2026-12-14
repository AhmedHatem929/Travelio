using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.SouvenirShops;

public interface ISouvenirShopService
{
    Task<PagedResult<SouvenirShopListDto>> SearchShopsAsync(SouvenirShopFilterQuery query, CancellationToken cancellationToken = default);
    Task<SouvenirShopDetailDto> GetShopAsync(Guid id, string locale = "en", CancellationToken cancellationToken = default);
    Task<SouvenirShopDetailDto> CreateShopAsync(CreateSouvenirShopRequest request, CancellationToken cancellationToken = default);
    Task<SouvenirShopDetailDto> UpdateShopAsync(Guid id, UpdateSouvenirShopRequest request, CancellationToken cancellationToken = default);
    Task ArchiveShopAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SouvenirProductDto> AddProductAsync(Guid shopId, CreateSouvenirProductRequest request, CancellationToken cancellationToken = default);
    Task<SouvenirShopDetailDto> CreateProviderShopAsync(Guid userId, CreateSouvenirShopRequest request, CancellationToken cancellationToken = default);
    Task<SouvenirShopDetailDto> UpdateProviderShopAsync(Guid userId, Guid id, UpdateSouvenirShopRequest request, CancellationToken cancellationToken = default);
    Task ArchiveProviderShopAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<SouvenirProductDto> AddProviderProductAsync(Guid userId, Guid shopId, CreateSouvenirProductRequest request, CancellationToken cancellationToken = default);
    Task<SouvenirProductDto> UpdateProviderProductAsync(
        Guid userId,
        Guid shopId,
        Guid productId,
        CreateSouvenirProductRequest request,
        CancellationToken cancellationToken = default);
    Task ArchiveProviderProductAsync(
        Guid userId,
        Guid shopId,
        Guid productId,
        CancellationToken cancellationToken = default);
    Task<PagedResult<SouvenirShopDetailDto>> GetMyProviderShopsAsync(
        Guid userId,
        PaginationParams pagination,
        string locale = "en",
        CancellationToken cancellationToken = default);
    Task<ReferralClickResponse> TrackReferralClickAsync(string attributionCode, string? sessionHash, CancellationToken cancellationToken = default);
}

public sealed class SouvenirShopService : ISouvenirShopService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogger _audit;

    public SouvenirShopService(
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

    public async Task<PagedResult<SouvenirShopListDto>> SearchShopsAsync(
        SouvenirShopFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var locale = NormalizeLocale(query.Locale);
        var now = _clock.UtcNow;
        var baseQuery = _db.SouvenirShops
            .AsNoTracking()
            .Include(s => s.Region)
            .Include(s => s.Provider)
            .Include(s => s.Translations)
            .Include(s => s.PartnerReferral)
            .Where(s => s.Status == ListingStatus.Published &&
                s.Region.IsActiveInMvp &&
                (s.ProviderId == null ||
                 (s.Provider != null &&
                  s.Provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                  s.Provider.VerificationStatus == VerificationStatus.Verified &&
                  (!s.Provider.SubscriptionRequired || s.Provider.Subscriptions.Any(subscription =>
                      subscription.Status == ProviderSubscriptionStatus.Active &&
                      subscription.RenewalAt > now)))));

        if (!string.IsNullOrWhiteSpace(query.RegionCode))
        {
            var code = query.RegionCode.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(s => s.Region.Code.ToLower() == code);
        }

        if (query.DestinationId.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.DestinationId == query.DestinationId.Value);
        }

        if (query.CommercialStatus.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.CommercialStatus == query.CommercialStatus.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(s =>
                s.AddressOrArea.ToLower().Contains(term) ||
                s.Translations.Any(t => t.Name.ToLower().Contains(term) || t.Description.ToLower().Contains(term)));
        }

        var pagination = new PaginationParams { Page = query.Page, PageSize = query.PageSize };
        var total = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderBy(s => s.RegionId)
            .ThenBy(s => s.CommercialStatus)
            .ThenBy(s => s.Id)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(s =>
        {
            var tr = SelectTranslation(s.Translations, locale);
            return new SouvenirShopListDto(
                s.Id,
                s.Region.Code,
                locale == "ar" ? s.Region.NameAr : s.Region.NameEn,
                s.DestinationId,
                tr.Name,
                tr.Description,
                s.AddressOrArea,
                s.CommercialStatus,
                ResolveDisclosureLabel(s),
                s.ContactOrSellerUrl,
                s.PartnerReferral?.IsActive == true ? s.PartnerReferral.AttributionCode : null,
                s.LastReviewedAt);
        }).ToList();

        return new PagedResult<SouvenirShopListDto>(dtos, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<SouvenirShopDetailDto> GetShopAsync(
        Guid id,
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var loc = NormalizeLocale(locale);
        var shop = await _db.SouvenirShops
            .AsNoTracking()
            .Include(s => s.Region)
            .Include(s => s.Translations)
            .Include(s => s.FactSource)
            .Include(s => s.Provider)
            .Include(s => s.PartnerReferral)
            .Include(s => s.Products)
                .ThenInclude(p => p.Translations)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirShop), id);

        if (shop.ProviderId.HasValue &&
            !await IsProviderPubliclyEligibleAsync(shop.ProviderId.Value, cancellationToken) &&
            (!_currentUser.UserId.HasValue || shop.Provider?.UserId != _currentUser.UserId) &&
            !_currentUser.IsInRole("Admin"))
        {
            throw new NotFoundException(nameof(SouvenirShop), id);
        }

        if (shop.Status != ListingStatus.Published &&
            (!_currentUser.UserId.HasValue || shop.Provider?.UserId != _currentUser.UserId) &&
            !_currentUser.IsInRole("Editor") &&
            !_currentUser.IsInRole("Admin"))
        {
            throw new NotFoundException(nameof(SouvenirShop), id);
        }

        var tr = SelectTranslation(shop.Translations, loc);
        var products = shop.Products
            .Where(product => product.IsActive ||
                (_currentUser.UserId.HasValue && shop.Provider?.UserId == _currentUser.UserId))
            .Select(p =>
        {
            var ptr = p.Translations.FirstOrDefault(t => t.Locale == loc)
                ?? p.Translations.FirstOrDefault(t => t.Locale == "en")
                ?? p.Translations.First();
            return new SouvenirProductDto(
                p.Id,
                p.SouvenirShopId,
                ptr.Name,
                ptr.Description,
                p.MinPrice,
                p.MaxPrice,
                p.Currency,
                p.MinPrice is null && p.MaxPrice is null,
                p.PriceUpdatedAt,
                p.SellerUrl ?? shop.ContactOrSellerUrl,
                p.IsActive);
        }).ToList();

        return new SouvenirShopDetailDto(
            shop.Id,
            shop.RegionId,
            shop.Region.Code,
            loc == "ar" ? shop.Region.NameAr : shop.Region.NameEn,
            shop.DestinationId,
            shop.ProviderId,
            tr.Locale,
            tr.Name,
            tr.Description,
            tr.ShopDetails,
            shop.AddressOrArea,
            shop.Latitude,
            shop.Longitude,
            shop.ContactOrSellerUrl,
            shop.CommercialStatus,
            ResolveDisclosureLabel(shop),
            shop.CommercialStatus == CommercialStatus.Sponsored,
            shop.PartnerReferral?.IsActive == true ? shop.PartnerReferral.AttributionCode : null,
            shop.Status,
            shop.FactSource?.SourceUrl,
            shop.LastReviewedAt,
            products);
    }

    public async Task<SouvenirShopDetailDto> CreateShopAsync(
        CreateSouvenirShopRequest request,
        CancellationToken cancellationToken = default)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == request.RegionId && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.RegionId);

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        var shop = new SouvenirShop
        {
            RegionId = region.Id,
            DestinationId = request.DestinationId,
            ProviderId = request.ProviderId,
            AddressOrArea = request.AddressOrArea.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            ContactOrSellerUrl = request.ContactOrSellerUrl?.Trim(),
            CommercialStatus = request.CommercialStatus,
            DisclosureLabel = request.DisclosureLabel?.Trim(),
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorId
        };

        foreach (var t in request.Translations)
        {
            shop.Translations.Add(new SouvenirShopTranslation
            {
                SouvenirShopId = shop.Id,
                Locale = NormalizeLocale(t.Locale),
                Name = t.Name.Trim(),
                Description = t.Description.Trim(),
                ShopDetails = t.ShopDetails?.Trim()
            });
        }

        if (!string.IsNullOrWhiteSpace(request.SourceUrl))
        {
            var fact = new FactSource
            {
                EntityType = TargetEntityType.SouvenirShop,
                EntityId = shop.Id,
                FactCategory = "SouvenirShopListing",
                FactValue = request.Translations.First(t => t.Locale == "en").Name,
                SourceUrl = request.SourceUrl.Trim(),
                SourceType = request.SourceType ?? SourceType.EditorialCuration,
                VerifiedAt = now,
                ReviewDueAt = now.AddDays(90),
                EditorId = editorId,
                CreatedAt = now,
                UpdatedAt = now,
                LastEditedById = editorId
            };
            _db.FactSources.Add(fact);
            shop.FactSourceId = fact.Id;
        }

        if (request.CommercialStatus is CommercialStatus.Partner or CommercialStatus.Sponsored)
        {
            shop.PartnerReferral = new PartnerReferral
            {
                SouvenirShopId = shop.Id,
                PlacementType = request.CommercialStatus,
                DisclosureLabel = ResolveDisclosureLabel(shop),
                AttributionCode = $"shop-{shop.Id.ToString("N")[..10]}",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
                LastEditedById = editorId
            };
        }

        _db.SouvenirShops.Add(shop);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("SouvenirShop.Create", nameof(SouvenirShop), shop.Id.ToString(),
            new { shop.CommercialStatus, shop.RegionId, EditorId = editorId }, cancellationToken);

        return await GetShopAsync(shop.Id, "en", cancellationToken);
    }

    public async Task<SouvenirShopDetailDto> UpdateShopAsync(
        Guid id,
        UpdateSouvenirShopRequest request,
        CancellationToken cancellationToken = default)
    {
        var shop = await _db.SouvenirShops
            .Include(s => s.Translations)
            .Include(s => s.PartnerReferral)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirShop), id);

        var now = _clock.UtcNow;
        var editorId = _currentUser.UserId ?? Guid.Empty;

        shop.RegionId = request.RegionId;
        shop.DestinationId = request.DestinationId;
        shop.AddressOrArea = request.AddressOrArea.Trim();
        shop.Latitude = request.Latitude;
        shop.Longitude = request.Longitude;
        shop.ContactOrSellerUrl = request.ContactOrSellerUrl?.Trim();
        shop.CommercialStatus = request.CommercialStatus;
        shop.DisclosureLabel = request.DisclosureLabel?.Trim();
        shop.Status = request.Status;
        shop.LastReviewedAt = now;
        shop.UpdatedAt = now;
        shop.LastEditedById = editorId;

        foreach (var tInput in request.Translations)
        {
            var loc = NormalizeLocale(tInput.Locale);
            var existing = shop.Translations.FirstOrDefault(t => t.Locale == loc);
            if (existing is null)
            {
                shop.Translations.Add(new SouvenirShopTranslation
                {
                    SouvenirShopId = shop.Id,
                    Locale = loc,
                    Name = tInput.Name.Trim(),
                    Description = tInput.Description.Trim(),
                    ShopDetails = tInput.ShopDetails?.Trim()
                });
            }
            else
            {
                existing.Name = tInput.Name.Trim();
                existing.Description = tInput.Description.Trim();
                existing.ShopDetails = tInput.ShopDetails?.Trim();
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("SouvenirShop.Update", nameof(SouvenirShop), shop.Id.ToString(),
            new { shop.Status, shop.CommercialStatus, EditorId = editorId }, cancellationToken);

        return await GetShopAsync(shop.Id, "en", cancellationToken);
    }

    public async Task ArchiveShopAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var shop = await _db.SouvenirShops.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirShop), id);

        shop.Status = ListingStatus.Archived;
        shop.UpdatedAt = _clock.UtcNow;
        shop.LastEditedById = _currentUser.UserId;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("SouvenirShop.Archive", nameof(SouvenirShop), shop.Id.ToString(),
            new { shop.Id }, cancellationToken);
    }

    public async Task<SouvenirProductDto> AddProductAsync(
        Guid shopId,
        CreateSouvenirProductRequest request,
        CancellationToken cancellationToken = default)
    {
        var shop = await _db.SouvenirShops.FirstOrDefaultAsync(s => s.Id == shopId, cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirShop), shopId);

        var now = _clock.UtcNow;
        var hasPrice = request.MinPrice.HasValue || request.MaxPrice.HasValue;

        var product = new SouvenirProduct
        {
            SouvenirShopId = shop.Id,
            MinPrice = request.MinPrice,
            MaxPrice = request.MaxPrice ?? request.MinPrice,
            Currency = hasPrice ? request.Currency?.ToUpperInvariant() : null,
            PriceUpdatedAt = hasPrice ? now : null,
            SellerUrl = request.SellerUrl?.Trim(),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = _currentUser.UserId
        };

        product.Translations.Add(new SouvenirProductTranslation
        {
            SouvenirProductId = product.Id,
            Locale = "en",
            Name = request.NameEn.Trim(),
            Description = request.DescriptionEn.Trim()
        });

        if (!string.IsNullOrWhiteSpace(request.NameAr))
        {
            product.Translations.Add(new SouvenirProductTranslation
            {
                SouvenirProductId = product.Id,
                Locale = "ar",
                Name = request.NameAr.Trim(),
                Description = request.DescriptionAr?.Trim() ?? request.DescriptionEn.Trim()
            });
        }

        _db.SouvenirProducts.Add(product);
        await _db.SaveChangesAsync(cancellationToken);

        return new SouvenirProductDto(
            product.Id,
            product.SouvenirShopId,
            request.NameEn.Trim(),
            request.DescriptionEn.Trim(),
            product.MinPrice,
            product.MaxPrice,
            product.Currency,
            !hasPrice,
            product.PriceUpdatedAt,
            product.SellerUrl ?? shop.ContactOrSellerUrl,
            product.IsActive);
    }

    public async Task<SouvenirShopDetailDto> CreateProviderShopAsync(
        Guid userId,
        CreateSouvenirShopRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        return await CreateShopAsync(request with
        {
            ProviderId = provider.Id,
            CommercialStatus = CommercialStatus.Editorial,
            DisclosureLabel = null,
            SourceType = SourceType.ProviderSubmitted
        }, cancellationToken);
    }

    public async Task<SouvenirShopDetailDto> UpdateProviderShopAsync(
        Guid userId,
        Guid id,
        UpdateSouvenirShopRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var shop = await _db.SouvenirShops
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.ProviderId == provider.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirShop), id);

        return await UpdateShopAsync(id, request with
        {
            CommercialStatus = shop.CommercialStatus,
            DisclosureLabel = shop.DisclosureLabel,
            Status = ListingStatus.Published
        }, cancellationToken);
    }

    public async Task ArchiveProviderShopAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var ownsShop = await _db.SouvenirShops
            .AnyAsync(item => item.Id == id && item.ProviderId == provider.Id, cancellationToken);
        if (!ownsShop)
        {
            throw new NotFoundException(nameof(SouvenirShop), id);
        }

        await ArchiveShopAsync(id, cancellationToken);
    }

    public async Task<SouvenirProductDto> AddProviderProductAsync(
        Guid userId,
        Guid shopId,
        CreateSouvenirProductRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var ownsShop = await _db.SouvenirShops
            .AnyAsync(item => item.Id == shopId && item.ProviderId == provider.Id, cancellationToken);
        if (!ownsShop)
        {
            throw new NotFoundException(nameof(SouvenirShop), shopId);
        }

        return await AddProductAsync(shopId, request, cancellationToken);
    }

    public async Task<SouvenirProductDto> UpdateProviderProductAsync(
        Guid userId,
        Guid shopId,
        Guid productId,
        CreateSouvenirProductRequest request,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var shopIsOwned = await _db.SouvenirShops
            .AnyAsync(item => item.Id == shopId && item.ProviderId == provider.Id, cancellationToken);
        if (!shopIsOwned)
        {
            throw new NotFoundException(nameof(SouvenirShop), shopId);
        }

        var product = await _db.SouvenirProducts
            .Include(item => item.Translations)
            .FirstOrDefaultAsync(
                item => item.Id == productId && item.SouvenirShopId == shopId,
                cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirProduct), productId);

        var now = _clock.UtcNow;
        var hasPrice = request.MinPrice.HasValue || request.MaxPrice.HasValue;
        var priceChanged = product.MinPrice != request.MinPrice ||
            product.MaxPrice != (request.MaxPrice ?? request.MinPrice) ||
            product.Currency != (hasPrice ? request.Currency?.ToUpperInvariant() : null);
        product.MinPrice = request.MinPrice;
        product.MaxPrice = request.MaxPrice ?? request.MinPrice;
        product.Currency = hasPrice ? request.Currency?.ToUpperInvariant() : null;
        product.PriceUpdatedAt = hasPrice
            ? (priceChanged ? now : product.PriceUpdatedAt)
            : null;
        product.SellerUrl = request.SellerUrl?.Trim();
        product.UpdatedAt = now;
        product.LastEditedById = userId;

        UpdateProductTranslation(product, "en", request.NameEn, request.DescriptionEn);
        if (!string.IsNullOrWhiteSpace(request.NameAr))
        {
            UpdateProductTranslation(
                product,
                "ar",
                request.NameAr,
                request.DescriptionAr?.Trim() ?? request.DescriptionEn.Trim());
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            "SouvenirProduct.Update",
            nameof(SouvenirProduct),
            product.Id.ToString(),
            new { product.SouvenirShopId, product.IsActive, EditorId = userId },
            cancellationToken);

        return new SouvenirProductDto(
            product.Id,
            product.SouvenirShopId,
            request.NameEn.Trim(),
            request.DescriptionEn.Trim(),
            product.MinPrice,
            product.MaxPrice,
            product.Currency,
            !hasPrice,
            product.PriceUpdatedAt,
            product.SellerUrl,
            product.IsActive);
    }

    public async Task ArchiveProviderProductAsync(
        Guid userId,
        Guid shopId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var provider = await GetActiveOwnedProviderAsync(userId, cancellationToken);
        var product = await _db.SouvenirProducts
            .Include(item => item.SouvenirShop)
            .FirstOrDefaultAsync(
                item => item.Id == productId &&
                    item.SouvenirShopId == shopId &&
                    item.SouvenirShop.ProviderId == provider.Id,
                cancellationToken)
            ?? throw new NotFoundException(nameof(SouvenirProduct), productId);

        product.IsActive = false;
        product.UpdatedAt = _clock.UtcNow;
        product.LastEditedById = userId;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            "SouvenirProduct.Archive",
            nameof(SouvenirProduct),
            product.Id.ToString(),
            new { product.SouvenirShopId, EditorId = userId },
            cancellationToken);
    }

    public async Task<PagedResult<SouvenirShopDetailDto>> GetMyProviderShopsAsync(
        Guid userId,
        PaginationParams pagination,
        string locale = "en",
        CancellationToken cancellationToken = default)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Provider", userId);
        if (provider.ProviderType != ProviderType.SouvenirShopOwner)
        {
            throw new ForbiddenException("Only souvenir shop providers can manage shop listings.");
        }

        var query = _db.SouvenirShops
            .AsNoTracking()
            .Where(item => item.ProviderId == provider.Id);
        var total = await query.CountAsync(cancellationToken);
        var ids = await query
            .OrderByDescending(item => item.UpdatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var items = new List<SouvenirShopDetailDto>(ids.Count);
        foreach (var id in ids)
        {
            items.Add(await GetShopAsync(id, locale, cancellationToken));
        }

        return new PagedResult<SouvenirShopDetailDto>(
            items, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ReferralClickResponse> TrackReferralClickAsync(
        string attributionCode,
        string? sessionHash,
        CancellationToken cancellationToken = default)
    {
        var referral = await _db.PartnerReferrals
            .Include(r => r.SouvenirShop)
                .ThenInclude(s => s.Translations)
            .Include(r => r.SouvenirShop)
                .ThenInclude(s => s.Provider)
            .FirstOrDefaultAsync(r => r.AttributionCode == attributionCode && r.IsActive, cancellationToken)
            ?? throw new NotFoundException(nameof(PartnerReferral), attributionCode);

        if (referral.SouvenirShop.ProviderId.HasValue &&
            !await IsProviderPubliclyEligibleAsync(referral.SouvenirShop.ProviderId.Value, cancellationToken))
        {
            throw new NotFoundException(nameof(PartnerReferral), attributionCode);
        }

        _db.ReferralEvents.Add(new ReferralEvent
        {
            PartnerReferralId = referral.Id,
            EventType = ReferralEventType.Click,
            AnonymizedSessionHash = sessionHash,
            OccurredAt = _clock.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        var shopName = referral.SouvenirShop.Translations.FirstOrDefault(t => t.Locale == "en")?.Name
            ?? "Souvenir Shop";

        return new ReferralClickResponse(
            referral.AttributionCode,
            shopName,
            referral.DisclosureLabel,
            referral.SouvenirShop.ContactOrSellerUrl);
    }

    private static string ResolveDisclosureLabel(SouvenirShop shop)
    {
        if (!string.IsNullOrWhiteSpace(shop.DisclosureLabel))
        {
            return shop.DisclosureLabel;
        }

        return shop.CommercialStatus switch
        {
            CommercialStatus.Sponsored => "Sponsored placement — commercial partnership disclosed; does not override budget or safety rules.",
            CommercialStatus.Partner => "Partner listing — disclosed partner referral.",
            _ => "Editorial listing — curated without paid placement."
        };
    }

    private static SouvenirShopTranslation SelectTranslation(ICollection<SouvenirShopTranslation> translations, string locale) =>
        translations.FirstOrDefault(t => t.Locale == locale)
        ?? translations.FirstOrDefault(t => t.Locale == "en")
        ?? translations.First();

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";

    private static void UpdateProductTranslation(
        SouvenirProduct product,
        string locale,
        string name,
        string description)
    {
        var translation = product.Translations.FirstOrDefault(item => item.Locale == locale);
        if (translation is null)
        {
            product.Translations.Add(new SouvenirProductTranslation
            {
                SouvenirProductId = product.Id,
                Locale = locale,
                Name = name.Trim(),
                Description = description.Trim()
            });
        }
        else
        {
            translation.Name = name.Trim();
            translation.Description = description.Trim();
        }
    }

    private async Task<Provider> GetActiveOwnedProviderAsync(Guid userId, CancellationToken cancellationToken)
    {
        var provider = await _db.Providers.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new ForbiddenException("An approved souvenir-shop application is required.");
        var now = _clock.UtcNow;
        var eligible = provider.ProviderType == ProviderType.SouvenirShopOwner &&
            provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
            provider.VerificationStatus == VerificationStatus.Verified &&
            (!provider.SubscriptionRequired || await _db.ProviderSubscriptions.AnyAsync(subscription =>
                subscription.ProviderId == provider.Id &&
                subscription.Status == ProviderSubscriptionStatus.Active &&
                subscription.RenewalAt > now,
                cancellationToken));
        if (!eligible)
        {
            throw new ForbiddenException("An approved souvenir-shop application and active subscription are required.");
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
