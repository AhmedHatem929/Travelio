using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Application.Features.Planning;

public interface ITripPlanningService
{
    Task<ItineraryDto> GeneratePlanAsync(GeneratePlanRequest request, CancellationToken cancellationToken = default);
    Task<ItineraryDto> GetItineraryAsync(Guid itineraryId, CancellationToken cancellationToken = default);
    Task<ItineraryDto> GetSharedItineraryAsync(string shareCode, CancellationToken cancellationToken = default);
    Task<ItineraryDto> UpdateStopsAsync(Guid itineraryId, UpdateItineraryStopsRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ItineraryDto>> GetMyItinerariesAsync(Guid userId, PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<ItineraryDto> RenameItineraryAsync(Guid itineraryId, Guid userId, RenameItineraryRequest request, CancellationToken cancellationToken = default);
    Task DeleteItineraryAsync(Guid itineraryId, Guid userId, CancellationToken cancellationToken = default);
    Task<OfflineItineraryExportDto> ExportOfflineSummaryAsync(Guid itineraryId, CancellationToken cancellationToken = default);
}

public sealed class TripPlanningService : ITripPlanningService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITokenService _tokenService;
    private readonly IDateTimeProvider _clock;
    private readonly IAiPlannerService _aiPlanner;
    private readonly IMapGeocodingService _mapService;
    private readonly ILogger<TripPlanningService> _logger;

    public TripPlanningService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITokenService tokenService,
        IDateTimeProvider clock,
        IAiPlannerService aiPlanner,
        IMapGeocodingService mapService,
        ILogger<TripPlanningService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _tokenService = tokenService;
        _clock = clock;
        _aiPlanner = aiPlanner;
        _mapService = mapService;
        _logger = logger;
    }

    public async Task<ItineraryDto> GeneratePlanAsync(
        GeneratePlanRequest request,
        CancellationToken cancellationToken = default)
    {
        var (userId, guestTokenHash) = ResolveOwnerOrRequireGuestToken();

        var regionCode = request.RegionCode.Trim().ToLowerInvariant();
        var region = await _db.Regions
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code.ToLower() == regionCode && r.IsActiveInMvp, cancellationToken)
            ?? throw new NotFoundException(nameof(Region), request.RegionCode);

        var now = _clock.UtcNow;
        var profile = new TripProfile
        {
            UserId = userId,
            GuestTokenHash = guestTokenHash,
            RegionId = region.Id,
            StartArea = request.StartArea.Trim(),
            StartDate = request.StartDate,
            DurationDays = request.DurationDays,
            PartySize = request.PartySize,
            BudgetAmount = request.BudgetAmount,
            BudgetCurrency = request.BudgetCurrency.Trim().ToUpperInvariant(),
            InterestsCsv = string.Join(",", request.Interests.Select(i => i.Trim()).Where(i => i.Length > 0)),
            Pace = request.Pace,
            AccessibilityRequired = request.AccessibilityRequired,
            IncludeOptionalSouvenirs = request.IncludeOptionalSouvenirs,
            IncludeTourGuide = request.IncludeTourGuide,
            PreferredGuideLanguage = request.PreferredGuideLanguage?.Trim(),
            CreatedAt = now
        };
        _db.TripProfiles.Add(profile);

        // Load approved curated catalog for this region
        var destinations = await _db.Destinations
            .AsNoTracking()
            .Include(d => d.Translations)
            .Where(d => d.RegionId == region.Id && d.Status == ListingStatus.Published)
            .ToListAsync(cancellationToken);

        var activities = await _db.ActivitiesExperiences
            .AsNoTracking()
            .Include(a => a.Translations)
            .Include(a => a.FactSource)
            .Where(a => a.RegionId == region.Id &&
                a.Status == ListingStatus.Published &&
                (a.ProviderId == null ||
             (a.Provider != null &&
              a.Provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                  a.Provider.VerificationStatus == VerificationStatus.Verified &&
                  (!a.Provider.SubscriptionRequired || a.Provider.Subscriptions.Any(subscription =>
                      subscription.Status == ProviderSubscriptionStatus.Active &&
                      subscription.RenewalAt > now)))))
            .ToListAsync(cancellationToken);

        var guides = request.IncludeTourGuide
            ? await _db.Providers
                .AsNoTracking()
                .Where(p => p.ServiceRegionId == region.Id &&
                            p.ProviderType == ProviderType.TourGuide &&
                            p.ApplicationStatus == ProviderApplicationStatus.Approved &&
                            p.VerificationStatus == VerificationStatus.Verified &&
                            (!p.SubscriptionRequired || p.Subscriptions.Any(subscription =>
                                subscription.Status == ProviderSubscriptionStatus.Active &&
                                subscription.RenewalAt > now)))
                .ToListAsync(cancellationToken)
            : [];

        var shops = request.IncludeOptionalSouvenirs
            ? await _db.SouvenirShops
                .AsNoTracking()
                .Include(s => s.Translations)
                .Include(s => s.FactSource)
                .Where(s => s.RegionId == region.Id &&
                    s.Status == ListingStatus.Published &&
                    (s.ProviderId == null ||
                 (s.Provider != null &&
                  s.Provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                      s.Provider.VerificationStatus == VerificationStatus.Verified &&
                      (!s.Provider.SubscriptionRequired || s.Provider.Subscriptions.Any(subscription =>
                          subscription.Status == ProviderSubscriptionStatus.Active &&
                          subscription.RenewalAt > now)))))
                .ToListAsync(cancellationToken)
            : [];

        var destIds = destinations.Select(d => d.Id).ToList();
        var destCosts = (await _db.CostEstimates
            .AsNoTracking()
            .Include(c => c.FactSource)
            .Where(c => c.EntityType == TargetEntityType.Destination && destIds.Contains(c.EntityId))
            .ToListAsync(cancellationToken))
            .GroupBy(c => c.EntityId)
            .ToDictionary(g => g.Key, g => g.First());

        var destSources = (await _db.FactSources
            .AsNoTracking()
            .Where(f => f.EntityType == TargetEntityType.Destination && destIds.Contains(f.EntityId))
            .ToListAsync(cancellationToken))
            .GroupBy(f => f.EntityId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VerifiedAt).First());

        // Build approved candidate pool (zero PII)
        var candidates = BuildCandidates(destinations, destCosts, destSources, activities, guides, shops, request);

        var itineraryId = Guid.NewGuid();
        var stops = new List<ItineraryStop>();
        var isAiAssisted = false;
        var aiFallbackUsed = false;
        var planningNotes = "Generated using Travelio deterministic itinerary and budget planner.";

        if (request.UseAiWhenAvailable && candidates.Count > 0)
        {
            var aiInput = new AiPlanningInput(
                region.NameEn,
                request.StartArea,
                request.DurationDays,
                request.PartySize,
                request.BudgetAmount,
                profile.BudgetCurrency,
                request.Interests,
                request.Pace,
                request.AccessibilityRequired,
                candidates);

            try
            {
                var aiOutput = await _aiPlanner.SuggestItineraryAsync(aiInput, cancellationToken);
                var validation = AiOutputGroundingValidator.Validate(aiOutput, candidates, request.DurationDays);

                if (validation.IsValid)
                {
                    isAiAssisted = true;
                    planningNotes = aiOutput.PlanningSummary ?? "Generated using grounded AI with curated catalog verification.";
                    stops = MaterializeFromAi(itineraryId, validation.AcceptedSuggestions, destinations, destCosts, destSources, activities, guides, shops, profile);
                }
                else
                {
                    aiFallbackUsed = true;
                    planningNotes = $"Deterministic fallback used: {validation.RejectionReason}";
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AI planner failed; falling back to deterministic itinerary generation.");
                aiFallbackUsed = true;
                planningNotes = "Deterministic fallback used because AI service was unavailable or timed out.";
            }
        }

        if (stops.Count == 0)
        {
            stops = await BuildDeterministicStopsAsync(
                itineraryId,
                profile,
                destinations,
                destCosts,
                destSources,
                activities,
                guides,
                shops,
                cancellationToken);
        }

        var alternatives = BuildCheaperAlternatives(destinations, destCosts, activities, stops, profile.BudgetCurrency);
        var breakdown = BudgetEstimationEngine.Evaluate(profile.BudgetAmount, profile.BudgetCurrency, stops, alternatives);

        var itinerary = new Itinerary
        {
            Id = itineraryId,
            TripProfileId = profile.Id,
            TripProfile = profile,
            UserId = userId,
            GuestTokenHash = guestTokenHash,
            ShareCode = GenerateShareCode(),
            Title = string.IsNullOrWhiteSpace(request.Title)
                ? $"{region.NameEn} {request.DurationDays}-Day Plan"
                : request.Title.Trim(),
            Version = 1,
            IsAiAssisted = isAiAssisted,
            AiFallbackUsed = aiFallbackUsed,
            PlanningNotes = planningNotes,
            EstimatedKnownMinTotal = breakdown.PrimaryCurrencyKnownMinTotal,
            EstimatedKnownMaxTotal = breakdown.PrimaryCurrencyKnownMaxTotal,
            BudgetCurrency = breakdown.BudgetCurrency,
            UnknownCostItemCount = breakdown.UnknownCostItemCount,
            IsOverBudget = breakdown.IsOverBudget,
            BudgetWarningsJson = JsonSerializer.Serialize(breakdown.Warnings),
            MixedCurrencyNotice = breakdown.MixedCurrencyNotice,
            ExpiresAt = userId is null ? now.AddDays(30) : null,
            CreatedAt = now,
            UpdatedAt = now,
            Stops = stops
        };

        _db.Itineraries.Add(itinerary);
        await _db.SaveChangesAsync(cancellationToken);

        return MapItineraryDto(itinerary, region, breakdown);
    }

    public async Task<ItineraryDto> GetItineraryAsync(Guid itineraryId, CancellationToken cancellationToken = default)
    {
        var itinerary = await LoadOwnedItineraryAsync(itineraryId, asNoTracking: true, cancellationToken);
        var breakdown = await RecalculateBreakdownWithAlternativesAsync(itinerary, cancellationToken);
        return MapItineraryDto(itinerary, itinerary.TripProfile.Region, breakdown);
    }

    public async Task<ItineraryDto> GetSharedItineraryAsync(string shareCode, CancellationToken cancellationToken = default)
    {
        var itinerary = await _db.Itineraries
            .AsNoTracking()
            .Include(i => i.TripProfile)
                .ThenInclude(tp => tp.Region)
            .Include(i => i.Stops)
            .FirstOrDefaultAsync(i => i.ShareCode == shareCode, cancellationToken)
            ?? throw new NotFoundException(nameof(Itinerary), shareCode);

        if (IsExpired(itinerary, _clock.UtcNow))
        {
            throw new NotFoundException(nameof(Itinerary), shareCode);
        }

        var breakdown = BudgetEstimationEngine.Evaluate(
            itinerary.TripProfile.BudgetAmount,
            itinerary.BudgetCurrency,
            itinerary.Stops.OrderBy(s => s.DayNumber).ThenBy(s => s.OrderIndex).ToList());

        return MapItineraryDto(itinerary, itinerary.TripProfile.Region, breakdown);
    }

    public async Task<ItineraryDto> UpdateStopsAsync(
        Guid itineraryId,
        UpdateItineraryStopsRequest request,
        CancellationToken cancellationToken = default)
    {
        var itinerary = await LoadOwnedItineraryAsync(itineraryId, asNoTracking: false, cancellationToken);

        foreach (var stop in request.Stops)
        {
            if (stop.DayNumber > itinerary.TripProfile.DurationDays)
            {
                throw new DomainException($"DayNumber {stop.DayNumber} exceeds trip duration of {itinerary.TripProfile.DurationDays} days.");
            }
        }

        var desiredStops = await MaterializeRequestedStopsAsync(itinerary.Id, itinerary.TripProfile, request.Stops, cancellationToken);
        var unmatchedExisting = itinerary.Stops.ToList();

        foreach (var desired in desiredStops)
        {
            var existingIndex = unmatchedExisting.FindIndex(existing => StopsMatchTarget(existing, desired));
            if (existingIndex >= 0)
            {
                var existing = unmatchedExisting[existingIndex];
                unmatchedExisting.RemoveAt(existingIndex);
                ApplyStopValues(existing, desired);
            }
            else
            {
                _db.ItineraryStops.Add(desired);
                if (!itinerary.Stops.Contains(desired))
                {
                    itinerary.Stops.Add(desired);
                }
            }
        }

        foreach (var removed in unmatchedExisting)
        {
            itinerary.Stops.Remove(removed);
            _db.ItineraryStops.Remove(removed);
        }

        var breakdown = await RecalculateBreakdownWithAlternativesAsync(itinerary, cancellationToken);
        itinerary.Version += 1;
        itinerary.UpdatedAt = _clock.UtcNow;
        itinerary.EstimatedKnownMinTotal = breakdown.PrimaryCurrencyKnownMinTotal;
        itinerary.EstimatedKnownMaxTotal = breakdown.PrimaryCurrencyKnownMaxTotal;
        itinerary.UnknownCostItemCount = breakdown.UnknownCostItemCount;
        itinerary.IsOverBudget = breakdown.IsOverBudget;
        itinerary.BudgetWarningsJson = JsonSerializer.Serialize(breakdown.Warnings);
        itinerary.MixedCurrencyNotice = breakdown.MixedCurrencyNotice;

        await _db.SaveChangesAsync(cancellationToken);

        return MapItineraryDto(itinerary, itinerary.TripProfile.Region, breakdown);
    }

    public async Task<PagedResult<ItineraryDto>> GetMyItinerariesAsync(
        Guid userId,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var query = _db.Itineraries
            .AsNoTracking()
            .Include(i => i.TripProfile)
                .ThenInclude(tp => tp.Region)
            .Include(i => i.Stops)
            .Where(i => i.UserId == userId && (!i.ExpiresAt.HasValue || i.ExpiresAt.Value > now));

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(i => i.UpdatedAt)
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(i =>
        {
            var breakdown = BudgetEstimationEngine.Evaluate(
                i.TripProfile.BudgetAmount,
                i.BudgetCurrency,
                i.Stops.OrderBy(s => s.DayNumber).ThenBy(s => s.OrderIndex).ToList());
            return MapItineraryDto(i, i.TripProfile.Region, breakdown);
        }).ToList();

        return new PagedResult<ItineraryDto>(dtos, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<ItineraryDto> RenameItineraryAsync(
        Guid itineraryId,
        Guid userId,
        RenameItineraryRequest request,
        CancellationToken cancellationToken = default)
    {
        var itinerary = await _db.Itineraries
            .Include(i => i.TripProfile)
                .ThenInclude(tp => tp.Region)
            .Include(i => i.Stops)
            .FirstOrDefaultAsync(i => i.Id == itineraryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Itinerary), itineraryId);

        if (itinerary.UserId != userId)
        {
            throw new ForbiddenException();
        }

        if (IsExpired(itinerary, _clock.UtcNow))
        {
            throw new NotFoundException(nameof(Itinerary), itineraryId);
        }

        itinerary.Title = request.Title.Trim();
        itinerary.Version += 1;
        itinerary.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        var breakdown = BudgetEstimationEngine.Evaluate(
            itinerary.TripProfile.BudgetAmount,
            itinerary.BudgetCurrency,
            itinerary.Stops.OrderBy(s => s.DayNumber).ThenBy(s => s.OrderIndex).ToList());

        return MapItineraryDto(itinerary, itinerary.TripProfile.Region, breakdown);
    }

    public async Task DeleteItineraryAsync(Guid itineraryId, Guid userId, CancellationToken cancellationToken = default)
    {
        var itinerary = await _db.Itineraries.FirstOrDefaultAsync(i => i.Id == itineraryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Itinerary), itineraryId);

        if (itinerary.UserId != userId)
        {
            throw new ForbiddenException();
        }

        if (IsExpired(itinerary, _clock.UtcNow))
        {
            throw new NotFoundException(nameof(Itinerary), itineraryId);
        }

        _db.Itineraries.Remove(itinerary);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<OfflineItineraryExportDto> ExportOfflineSummaryAsync(
        Guid itineraryId,
        CancellationToken cancellationToken = default)
    {
        var dto = await GetItineraryAsync(itineraryId, cancellationToken);
        var sources = dto.Stops
            .Where(s => !string.IsNullOrWhiteSpace(s.SourceCitation))
            .Select(s => s.SourceCitation!)
            .Distinct()
            .ToList();

        return new OfflineItineraryExportDto(
            dto.Id,
            dto.Title,
            dto.RegionName,
            dto.DurationDays,
            dto.PartySize,
            _clock.UtcNow,
            dto.BudgetBreakdown.EstimateDisclaimer,
            dto.BudgetBreakdown,
            dto.Stops,
            sources);
    }

    private async Task<List<ItineraryStop>> BuildDeterministicStopsAsync(
        Guid itineraryId,
        TripProfile profile,
        List<Destination> destinations,
        Dictionary<Guid, CostEstimate> destCosts,
        Dictionary<Guid, FactSource> destSources,
        List<ActivityExperience> activities,
        List<Provider> guides,
        List<SouvenirShop> shops,
        CancellationToken cancellationToken)
    {
        var stops = new List<ItineraryStop>();
        var interests = profile.InterestsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToLowerInvariant())
            .ToHashSet();

        int stopsPerDay = profile.Pace switch
        {
            TripPace.Relaxed => 2,
            TripPace.Packed => 4,
            _ => 3
        };

        var rankedDestinations = destinations
            .OrderByDescending(d => profile.AccessibilityRequired ? (d.AccessibilityKnown && d.WheelchairAccessible == true ? 10 : 0) : 0)
            .ThenByDescending(d => ScoreInterests(d.InterestsCsv, d.Category, interests))
            .ThenByDescending(d => d.AreaName.Contains(profile.StartArea, StringComparison.OrdinalIgnoreCase) ? 2 : 0)
            .ThenBy(d => destCosts.TryGetValue(d.Id, out var c) ? (c.MinAmount ?? decimal.MaxValue) : decimal.MaxValue)
            .ToList();

        // Order destinations by proximity chain using IMapGeocodingService (with Haversine fallback on outage)
        var maxDestStops = Math.Min(rankedDestinations.Count, profile.DurationDays * Math.Max(1, stopsPerDay - 1));
        var selectedDests = rankedDestinations.Take(maxDestStops).ToList();
        var orderedDests = await OrderByProximityAsync(selectedDests, cancellationToken);

        var rankedActivities = activities
            .OrderByDescending(a => ScoreInterests(a.Category, a.LocationName, interests))
            .ThenBy(a => a.IndicativeMinPrice ?? decimal.MaxValue)
            .ToList();

        int destIdx = 0;
        int actIdx = 0;

        for (int day = 1; day <= profile.DurationDays; day++)
        {
            int order = 1;
            for (int slot = 0; slot < stopsPerDay; slot++)
            {
                if ((slot % 2 == 0 || actIdx >= rankedActivities.Count) && destIdx < orderedDests.Count)
                {
                    var d = orderedDests[destIdx++];
                    destCosts.TryGetValue(d.Id, out var cost);
                    destSources.TryGetValue(d.Id, out var src);
                    stops.Add(CreateDestinationStop(itineraryId, day, order++, d, cost, src, profile,
                        $"Matched region & interests ({d.Category})"));
                }
                else if (actIdx < rankedActivities.Count)
                {
                    var a = rankedActivities[actIdx++];
                    stops.Add(CreateActivityStop(itineraryId, day, order++, a, profile,
                        $"Curated {a.Category} experience"));
                }
            }
        }

        if (profile.IncludeTourGuide && guides.Count > 0)
        {
            var preferredLang = profile.PreferredGuideLanguage?.Trim().ToLowerInvariant();
            var guide = guides
                .OrderByDescending(g => !string.IsNullOrWhiteSpace(preferredLang) && g.LanguagesCsv.ToLower().Contains(preferredLang))
                .ThenByDescending(g => g.RatingAverage)
                .First();

            var durationMins = profile.DurationDays * 240;
            var (minCost, maxCost) = BudgetEstimationEngine.ScaleByPartyAndBasis(
                guide.IndicativeMinPrice, guide.IndicativeMaxPrice, guide.PriceBasis,
                profile.PartySize, profile.DurationDays, durationMins);

            stops.Add(new ItineraryStop
            {
                ItineraryId = itineraryId,
                DayNumber = 1,
                OrderIndex = 0,
                StopType = ItineraryStopType.TourGuide,
                ProviderId = guide.Id,
                DisplayName = $"Verified Tour Guide: {guide.DisplayName}",
                EstimatedDurationMinutes = durationMins,
                CostCategory = CostCategory.GuideFee,
                EstimatedMinCost = minCost,
                EstimatedMaxCost = maxCost,
                Currency = guide.Currency,
                PriceBasis = guide.PriceBasis,
                IsCostUnknown = minCost is null && maxCost is null,
                Rationale = $"Verified guide ({guide.LanguagesCsv})"
            });
        }

        if (profile.IncludeOptionalSouvenirs && shops.Count > 0)
        {
            // Non-sponsored editorial listings first so sponsored placement never silently overrides selection (SRS 7.1)
            var shop = shops
                .OrderBy(s => s.CommercialStatus == CommercialStatus.Sponsored ? 1 : 0)
                .ThenBy(s => s.Id)
                .First();

            var tr = shop.Translations.FirstOrDefault(t => t.Locale == "en") ?? shop.Translations.First();
            stops.Add(new ItineraryStop
            {
                ItineraryId = itineraryId,
                DayNumber = profile.DurationDays,
                OrderIndex = 99,
                StopType = ItineraryStopType.SouvenirShop,
                SouvenirShopId = shop.Id,
                DisplayName = tr.Name,
                EstimatedDurationMinutes = 60,
                CostCategory = CostCategory.SouvenirOptional,
                EstimatedMinCost = null,
                EstimatedMaxCost = null,
                Currency = null,
                PriceBasis = null,
                IsCostUnknown = true,
                Rationale = "Optional souvenir stop (spending depends on item choice; unknown is not zero).",
                SourceCitation = shop.FactSource?.SourceUrl ?? shop.ContactOrSellerUrl,
                IsSponsoredDisclosure = shop.CommercialStatus == CommercialStatus.Sponsored
            });
        }

        return stops;
    }

    private async Task<List<Destination>> OrderByProximityAsync(
        List<Destination> selected,
        CancellationToken cancellationToken)
    {
        if (selected.Count <= 2)
        {
            return selected;
        }

        var remaining = new List<Destination>(selected);
        var ordered = new List<Destination> { remaining[0] };
        remaining.RemoveAt(0);

        while (remaining.Count > 0)
        {
            var current = ordered[^1];
            Destination best = remaining[0];
            double bestDistance = double.MaxValue;

            foreach (var candidate in remaining)
            {
                var dist = await _mapService.EstimateDistanceAsync(
                    current.Latitude, current.Longitude,
                    candidate.Latitude, candidate.Longitude,
                    cancellationToken);

                if (dist.DistanceKm < bestDistance)
                {
                    bestDistance = dist.DistanceKm;
                    best = candidate;
                }
            }

            ordered.Add(best);
            remaining.Remove(best);
        }

        return ordered;
    }

    private async Task<List<ItineraryStop>> MaterializeRequestedStopsAsync(
        Guid itineraryId,
        TripProfile profile,
        IReadOnlyList<StopEditInput> requestedStops,
        CancellationToken cancellationToken)
    {
        var result = new List<ItineraryStop>();

        foreach (var item in requestedStops.OrderBy(s => s.DayNumber).ThenBy(s => s.OrderIndex))
        {
            switch (item.StopType)
            {
                case ItineraryStopType.Destination:
                {
                    var d = await _db.Destinations
                        .AsNoTracking()
                        .Include(x => x.Translations)
                        .FirstOrDefaultAsync(x => x.Id == item.EntityId && x.Status == ListingStatus.Published, cancellationToken)
                        ?? throw new NotFoundException(nameof(Destination), item.EntityId);

                    var cost = await _db.CostEstimates
                        .AsNoTracking()
                        .Include(c => c.FactSource)
                        .FirstOrDefaultAsync(c => c.EntityType == TargetEntityType.Destination && c.EntityId == d.Id, cancellationToken);

                    var src = await _db.FactSources
                        .AsNoTracking()
                        .Where(f => f.EntityType == TargetEntityType.Destination && f.EntityId == d.Id)
                        .OrderByDescending(f => f.VerifiedAt)
                        .FirstOrDefaultAsync(cancellationToken);

                    var stop = CreateDestinationStop(itineraryId, item.DayNumber, item.OrderIndex, d, cost, src, profile, "Added/edited by traveler");
                    if (item.CustomDurationMinutes.HasValue)
                    {
                        stop.EstimatedDurationMinutes = item.CustomDurationMinutes.Value;
                    }
                    result.Add(stop);
                    break;
                }
                case ItineraryStopType.ActivityExperience:
                {
                    var a = await _db.ActivitiesExperiences
                        .AsNoTracking()
                        .Include(x => x.Translations)
                        .Include(x => x.FactSource)
                        .FirstOrDefaultAsync(x => x.Id == item.EntityId && x.Status == ListingStatus.Published, cancellationToken)
                        ?? throw new NotFoundException(nameof(ActivityExperience), item.EntityId);

                    var stop = CreateActivityStop(itineraryId, item.DayNumber, item.OrderIndex, a, profile, "Added/edited by traveler");
                    if (item.CustomDurationMinutes.HasValue)
                    {
                        stop.EstimatedDurationMinutes = item.CustomDurationMinutes.Value;
                    }
                    result.Add(stop);
                    break;
                }
                case ItineraryStopType.TourGuide:
                {
                    var g = await _db.Providers
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == item.EntityId && x.ProviderType == ProviderType.TourGuide && x.VerificationStatus != VerificationStatus.Suspended, cancellationToken)
                        ?? throw new NotFoundException(nameof(Provider), item.EntityId);

                    var duration = item.CustomDurationMinutes ?? 240;
                    var (minCost, maxCost) = BudgetEstimationEngine.ScaleByPartyAndBasis(
                        g.IndicativeMinPrice, g.IndicativeMaxPrice, g.PriceBasis,
                        profile.PartySize, profile.DurationDays, duration);

                    result.Add(new ItineraryStop
                    {
                        ItineraryId = itineraryId,
                        DayNumber = item.DayNumber,
                        OrderIndex = item.OrderIndex,
                        StopType = ItineraryStopType.TourGuide,
                        ProviderId = g.Id,
                        DisplayName = $"Tour Guide: {g.DisplayName}",
                        EstimatedDurationMinutes = duration,
                        CostCategory = CostCategory.GuideFee,
                        EstimatedMinCost = minCost,
                        EstimatedMaxCost = maxCost,
                        Currency = g.Currency,
                        PriceBasis = g.PriceBasis,
                        IsCostUnknown = minCost is null && maxCost is null,
                        Rationale = $"Guide ({g.VerificationStatus})"
                    });
                    break;
                }
                case ItineraryStopType.SouvenirShop:
                {
                    var s = await _db.SouvenirShops
                        .AsNoTracking()
                        .Include(x => x.Translations)
                        .Include(x => x.FactSource)
                        .FirstOrDefaultAsync(x => x.Id == item.EntityId && x.Status == ListingStatus.Published, cancellationToken)
                        ?? throw new NotFoundException(nameof(SouvenirShop), item.EntityId);

                    var tr = s.Translations.FirstOrDefault(t => t.Locale == "en") ?? s.Translations.First();
                    result.Add(new ItineraryStop
                    {
                        ItineraryId = itineraryId,
                        DayNumber = item.DayNumber,
                        OrderIndex = item.OrderIndex,
                        StopType = ItineraryStopType.SouvenirShop,
                        SouvenirShopId = s.Id,
                        DisplayName = tr.Name,
                        EstimatedDurationMinutes = item.CustomDurationMinutes ?? 60,
                        CostCategory = CostCategory.SouvenirOptional,
                        EstimatedMinCost = null,
                        EstimatedMaxCost = null,
                        Currency = null,
                        PriceBasis = null,
                        IsCostUnknown = true,
                        Rationale = "Optional souvenir stop",
                        SourceCitation = s.FactSource?.SourceUrl ?? s.ContactOrSellerUrl,
                        IsSponsoredDisclosure = s.CommercialStatus == CommercialStatus.Sponsored
                    });
                    break;
                }
            }
        }

        return result;
    }

    private static List<GroundedCatalogCandidate> BuildCandidates(
        List<Destination> destinations,
        Dictionary<Guid, CostEstimate> destCosts,
        Dictionary<Guid, FactSource> destSources,
        List<ActivityExperience> activities,
        List<Provider> guides,
        List<SouvenirShop> shops,
        GeneratePlanRequest request)
    {
        var list = new List<GroundedCatalogCandidate>();

        foreach (var d in destinations)
        {
            var tr = d.Translations.FirstOrDefault(t => t.Locale == "en") ?? d.Translations.First();
            destCosts.TryGetValue(d.Id, out var c);
            destSources.TryGetValue(d.Id, out var s);

            list.Add(new GroundedCatalogCandidate(
                d.Id,
                ItineraryStopType.Destination,
                tr.Name,
                d.Category,
                d.AreaName,
                d.EstimatedVisitMinutes ?? 90,
                c?.MinAmount,
                c?.MaxAmount,
                c?.Currency,
                d.OpeningHoursSummary,
                d.OfficialTicketUrl ?? s?.SourceUrl,
                d.AccessibilityKnown && d.WheelchairAccessible == true,
                false));
        }

        foreach (var a in activities)
        {
            var tr = a.Translations.FirstOrDefault(t => t.Locale == "en") ?? a.Translations.First();
            list.Add(new GroundedCatalogCandidate(
                a.Id,
                ItineraryStopType.ActivityExperience,
                tr.Name,
                a.Category,
                a.LocationName,
                a.DurationMinutes ?? 90,
                a.IndicativeMinPrice,
                a.IndicativeMaxPrice,
                a.Currency,
                null,
                a.FactSource?.SourceUrl,
                false,
                false));
        }

        foreach (var g in guides.Take(5))
        {
            list.Add(new GroundedCatalogCandidate(
                g.Id,
                ItineraryStopType.TourGuide,
                g.DisplayName,
                "TourGuide",
                request.RegionCode,
                request.DurationDays * 240,
                g.IndicativeMinPrice,
                g.IndicativeMaxPrice,
                g.Currency,
                g.AvailabilityNotes,
                null,
                true,
                false));
        }

        foreach (var s in shops.Take(5))
        {
            var tr = s.Translations.FirstOrDefault(t => t.Locale == "en") ?? s.Translations.First();
            list.Add(new GroundedCatalogCandidate(
                s.Id,
                ItineraryStopType.SouvenirShop,
                tr.Name,
                "SouvenirShop",
                s.AddressOrArea,
                60,
                null,
                null,
                null,
                null,
                s.FactSource?.SourceUrl ?? s.ContactOrSellerUrl,
                false,
                s.CommercialStatus == CommercialStatus.Sponsored));
        }

        return list;
    }

    private static List<ItineraryStop> MaterializeFromAi(
        Guid itineraryId,
        IReadOnlyList<AiPlannedStopSuggestion> suggestions,
        List<Destination> destinations,
        Dictionary<Guid, CostEstimate> destCosts,
        Dictionary<Guid, FactSource> destSources,
        List<ActivityExperience> activities,
        List<Provider> guides,
        List<SouvenirShop> shops,
        TripProfile profile)
    {
        var destMap = destinations.ToDictionary(d => d.Id);
        var actMap = activities.ToDictionary(a => a.Id);
        var guideMap = guides.ToDictionary(g => g.Id);
        var shopMap = shops.ToDictionary(s => s.Id);
        var stops = new List<ItineraryStop>();

        foreach (var s in suggestions.OrderBy(x => x.DayNumber).ThenBy(x => x.OrderIndex))
        {
            switch (s.StopType)
            {
                case ItineraryStopType.Destination when destMap.TryGetValue(s.EntityId, out var d):
                    destCosts.TryGetValue(d.Id, out var c);
                    destSources.TryGetValue(d.Id, out var src);
                    stops.Add(CreateDestinationStop(itineraryId, s.DayNumber, s.OrderIndex, d, c, src, profile, s.Rationale));
                    break;
                case ItineraryStopType.ActivityExperience when actMap.TryGetValue(s.EntityId, out var a):
                    stops.Add(CreateActivityStop(itineraryId, s.DayNumber, s.OrderIndex, a, profile, s.Rationale));
                    break;
                case ItineraryStopType.TourGuide when guideMap.TryGetValue(s.EntityId, out var g):
                    var duration = profile.DurationDays * 240;
                    var (minCost, maxCost) = BudgetEstimationEngine.ScaleByPartyAndBasis(
                        g.IndicativeMinPrice, g.IndicativeMaxPrice, g.PriceBasis,
                        profile.PartySize, profile.DurationDays, duration);
                    stops.Add(new ItineraryStop
                    {
                        ItineraryId = itineraryId,
                        DayNumber = s.DayNumber,
                        OrderIndex = s.OrderIndex,
                        StopType = ItineraryStopType.TourGuide,
                        ProviderId = g.Id,
                        DisplayName = $"Verified Tour Guide: {g.DisplayName}",
                        EstimatedDurationMinutes = duration,
                        CostCategory = CostCategory.GuideFee,
                        EstimatedMinCost = minCost,
                        EstimatedMaxCost = maxCost,
                        Currency = g.Currency,
                        PriceBasis = g.PriceBasis,
                        IsCostUnknown = minCost is null && maxCost is null,
                        Rationale = s.Rationale
                    });
                    break;
                case ItineraryStopType.SouvenirShop when shopMap.TryGetValue(s.EntityId, out var shop):
                    var tr = shop.Translations.FirstOrDefault(t => t.Locale == "en") ?? shop.Translations.First();
                    stops.Add(new ItineraryStop
                    {
                        ItineraryId = itineraryId,
                        DayNumber = s.DayNumber,
                        OrderIndex = s.OrderIndex,
                        StopType = ItineraryStopType.SouvenirShop,
                        SouvenirShopId = shop.Id,
                        DisplayName = tr.Name,
                        EstimatedDurationMinutes = 60,
                        CostCategory = CostCategory.SouvenirOptional,
                        EstimatedMinCost = null,
                        EstimatedMaxCost = null,
                        Currency = null,
                        PriceBasis = null,
                        IsCostUnknown = true,
                        Rationale = s.Rationale,
                        SourceCitation = shop.FactSource?.SourceUrl ?? shop.ContactOrSellerUrl,
                        IsSponsoredDisclosure = shop.CommercialStatus == CommercialStatus.Sponsored
                    });
                    break;
            }
        }

        return stops;
    }

    private static ItineraryStop CreateDestinationStop(
        Guid itineraryId,
        int day,
        int order,
        Destination d,
        CostEstimate? cost,
        FactSource? src,
        TripProfile profile,
        string rationale)
    {
        var tr = d.Translations.FirstOrDefault(t => t.Locale == "en") ?? d.Translations.First();
        var duration = d.EstimatedVisitMinutes ?? 90;
        var (minCost, maxCost) = cost is null
            ? (null, null)
            : BudgetEstimationEngine.ScaleByPartyAndBasis(cost.MinAmount, cost.MaxAmount, cost.PriceBasis,
                profile.PartySize, profile.DurationDays, duration);

        return new ItineraryStop
        {
            ItineraryId = itineraryId,
            DayNumber = day,
            OrderIndex = order,
            StopType = ItineraryStopType.Destination,
            DestinationId = d.Id,
            DisplayName = tr.Name,
            EstimatedDurationMinutes = duration,
            CostCategory = CostCategory.Admission,
            EstimatedMinCost = minCost,
            EstimatedMaxCost = maxCost,
            Currency = cost?.Currency,
            PriceBasis = cost?.PriceBasis,
            IsCostUnknown = minCost is null && maxCost is null,
            Rationale = rationale,
            SourceCitation = d.OfficialTicketUrl ?? cost?.FactSource?.SourceUrl ?? src?.SourceUrl
        };
    }

    private static ItineraryStop CreateActivityStop(
        Guid itineraryId,
        int day,
        int order,
        ActivityExperience a,
        TripProfile profile,
        string rationale)
    {
        var tr = a.Translations.FirstOrDefault(t => t.Locale == "en") ?? a.Translations.First();
        var duration = a.DurationMinutes ?? 90;
        var (minCost, maxCost) = BudgetEstimationEngine.ScaleByPartyAndBasis(
            a.IndicativeMinPrice, a.IndicativeMaxPrice, a.PriceBasis,
            profile.PartySize, profile.DurationDays, duration);

        return new ItineraryStop
        {
            ItineraryId = itineraryId,
            DayNumber = day,
            OrderIndex = order,
            StopType = ItineraryStopType.ActivityExperience,
            ActivityExperienceId = a.Id,
            DisplayName = tr.Name,
            EstimatedDurationMinutes = duration,
            CostCategory = CostCategory.ActivityExperience,
            EstimatedMinCost = minCost,
            EstimatedMaxCost = maxCost,
            Currency = a.Currency,
            PriceBasis = a.PriceBasis,
            IsCostUnknown = minCost is null && maxCost is null,
            Rationale = rationale,
            SourceCitation = a.FactSource?.SourceUrl
        };
    }

    private async Task<BudgetBreakdownDto> RecalculateBreakdownWithAlternativesAsync(
        Itinerary itinerary,
        CancellationToken cancellationToken)
    {
        var regionId = itinerary.TripProfile.RegionId;
        var destinations = await _db.Destinations
            .AsNoTracking()
            .Include(d => d.Translations)
            .Where(d => d.RegionId == regionId && d.Status == ListingStatus.Published)
            .ToListAsync(cancellationToken);

        var destIds = destinations.Select(d => d.Id).ToList();
        var destCosts = (await _db.CostEstimates
            .AsNoTracking()
            .Where(c => c.EntityType == TargetEntityType.Destination && destIds.Contains(c.EntityId))
            .ToListAsync(cancellationToken))
            .GroupBy(c => c.EntityId)
            .ToDictionary(g => g.Key, g => g.First());

        var activities = await _db.ActivitiesExperiences
            .AsNoTracking()
            .Include(a => a.Translations)
            .Where(a => a.RegionId == regionId && a.Status == ListingStatus.Published)
            .ToListAsync(cancellationToken);

        var orderedStops = itinerary.Stops.OrderBy(s => s.DayNumber).ThenBy(s => s.OrderIndex).ToList();
        var alternatives = BuildCheaperAlternatives(destinations, destCosts, activities, orderedStops, itinerary.BudgetCurrency);

        return BudgetEstimationEngine.Evaluate(itinerary.TripProfile.BudgetAmount, itinerary.BudgetCurrency, orderedStops, alternatives);
    }

    private static List<BudgetAlternativeDto> BuildCheaperAlternatives(
        List<Destination> destinations,
        Dictionary<Guid, CostEstimate> destCosts,
        List<ActivityExperience> activities,
        List<ItineraryStop> currentStops,
        string budgetCurrency)
    {
        var usedDestIds = currentStops.Where(s => s.DestinationId.HasValue).Select(s => s.DestinationId!.Value).ToHashSet();
        var usedActIds = currentStops.Where(s => s.ActivityExperienceId.HasValue).Select(s => s.ActivityExperienceId!.Value).ToHashSet();

        var alternatives = new List<BudgetAlternativeDto>();

        foreach (var d in destinations.Where(d => !usedDestIds.Contains(d.Id)))
        {
            if (destCosts.TryGetValue(d.Id, out var c) && c.MinAmount.HasValue &&
                string.Equals(c.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase))
            {
                var tr = d.Translations.FirstOrDefault(t => t.Locale == "en") ?? d.Translations.First();
                alternatives.Add(new BudgetAlternativeDto(
                    ItineraryStopType.Destination, d.Id, tr.Name, c.MinAmount, c.MaxAmount, c.Currency,
                    "Lower-cost curated attraction in the same region."));
            }
        }

        foreach (var a in activities.Where(a => !usedActIds.Contains(a.Id) && a.IndicativeMinPrice.HasValue &&
                                                string.Equals(a.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase)))
        {
            var tr = a.Translations.FirstOrDefault(t => t.Locale == "en") ?? a.Translations.First();
            alternatives.Add(new BudgetAlternativeDto(
                ItineraryStopType.ActivityExperience, a.Id, tr.Name, a.IndicativeMinPrice, a.IndicativeMaxPrice, a.Currency,
                "Lower-cost curated activity in the same region."));
        }

        return alternatives
            .OrderBy(x => x.MinCost ?? decimal.MaxValue)
            .Take(3)
            .ToList();
    }

    private async Task<Itinerary> LoadOwnedItineraryAsync(
        Guid itineraryId,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        IQueryable<Itinerary> query = _db.Itineraries
            .Include(i => i.TripProfile)
                .ThenInclude(tp => tp.Region)
            .Include(i => i.Stops);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        var itinerary = await query.FirstOrDefaultAsync(i => i.Id == itineraryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Itinerary), itineraryId);

        var isOwnerUser = _currentUser.UserId.HasValue && itinerary.UserId == _currentUser.UserId.Value;
        var guestHash = string.IsNullOrWhiteSpace(_currentUser.GuestToken)
            ? null
            : _tokenService.HashToken(_currentUser.GuestToken);
        var isOwnerGuest = guestHash is not null && itinerary.GuestTokenHash == guestHash;

        if (!isOwnerUser && !isOwnerGuest && !_currentUser.IsInRole("Admin"))
        {
            throw new ForbiddenException("You do not have access to this itinerary.");
        }

        if (IsExpired(itinerary, _clock.UtcNow))
        {
            throw new NotFoundException(nameof(Itinerary), itineraryId);
        }

        return itinerary;
    }

    private static bool IsExpired(Itinerary itinerary, DateTimeOffset now) =>
        itinerary.ExpiresAt.HasValue && itinerary.ExpiresAt.Value <= now;

    private (Guid? UserId, string? GuestTokenHash) ResolveOwnerOrRequireGuestToken()
    {
        if (_currentUser.IsAuthenticated && _currentUser.UserId.HasValue)
        {
            return (_currentUser.UserId.Value, null);
        }

        if (!string.IsNullOrWhiteSpace(_currentUser.GuestToken))
        {
            return (null, _tokenService.HashToken(_currentUser.GuestToken));
        }

        throw new DomainException("Provide either an authenticated JWT or an X-Guest-Token header (obtain one from POST /api/v1/auth/guest-session).");
    }

    private static int ScoreInterests(string csv, string category, HashSet<string> interests)
    {
        if (interests.Count == 0)
        {
            return 0;
        }

        int score = 0;
        var lowerCsv = csv.ToLowerInvariant();
        var lowerCat = category.ToLowerInvariant();
        foreach (var interest in interests)
        {
            if (lowerCsv.Contains(interest) || lowerCat.Contains(interest))
            {
                score += 3;
            }
        }
        return score;
    }

    private static bool StopsMatchTarget(ItineraryStop existing, ItineraryStop desired) =>
        existing.StopType == desired.StopType &&
        existing.DestinationId == desired.DestinationId &&
        existing.ActivityExperienceId == desired.ActivityExperienceId &&
        existing.ProviderId == desired.ProviderId &&
        existing.SouvenirShopId == desired.SouvenirShopId;

    private static void ApplyStopValues(ItineraryStop target, ItineraryStop source)
    {
        target.DayNumber = source.DayNumber;
        target.OrderIndex = source.OrderIndex;
        target.DisplayName = source.DisplayName;
        target.EstimatedDurationMinutes = source.EstimatedDurationMinutes;
        target.CostCategory = source.CostCategory;
        target.EstimatedMinCost = source.EstimatedMinCost;
        target.EstimatedMaxCost = source.EstimatedMaxCost;
        target.Currency = source.Currency;
        target.PriceBasis = source.PriceBasis;
        target.IsCostUnknown = source.IsCostUnknown;
        target.Rationale = source.Rationale;
        target.SourceCitation = source.SourceCitation;
        target.IsSponsoredDisclosure = source.IsSponsoredDisclosure;
    }

    private static string GenerateShareCode() => Guid.NewGuid().ToString("N")[..12];

    private static ItineraryDto MapItineraryDto(Itinerary i, Region region, BudgetBreakdownDto breakdown) =>
        new(
            i.Id,
            i.TripProfileId,
            i.Title,
            region.Code,
            region.NameEn,
            i.TripProfile.StartArea,
            i.TripProfile.DurationDays,
            i.TripProfile.PartySize,
            i.TripProfile.Pace,
            i.TripProfile.AccessibilityRequired,
            i.Version,
            i.ShareCode,
            i.IsAiAssisted,
            i.AiFallbackUsed,
            i.PlanningNotes,
            breakdown,
            i.Stops
                .OrderBy(s => s.DayNumber)
                .ThenBy(s => s.OrderIndex)
                .Select(s => new ItineraryStopDto(
                    s.Id,
                    s.DayNumber,
                    s.OrderIndex,
                    s.StopType,
                    s.DestinationId ?? s.ActivityExperienceId ?? s.ProviderId ?? s.SouvenirShopId ?? Guid.Empty,
                    s.DisplayName,
                    s.EstimatedDurationMinutes,
                    s.CostCategory,
                    s.EstimatedMinCost,
                    s.EstimatedMaxCost,
                    s.Currency,
                    s.PriceBasis,
                    s.IsCostUnknown,
                    s.Rationale,
                    s.SourceCitation,
                    s.IsSponsoredDisclosure))
                .ToList(),
            i.UpdatedAt);
}
