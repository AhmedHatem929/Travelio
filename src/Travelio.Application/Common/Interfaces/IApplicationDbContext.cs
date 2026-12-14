using Microsoft.EntityFrameworkCore;
using Travelio.Domain.Entities;

namespace Travelio.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Region> Regions { get; }
    DbSet<Destination> Destinations { get; }
    DbSet<DestinationTranslation> DestinationTranslations { get; }
    DbSet<MediaAsset> MediaAssets { get; }
    DbSet<FactSource> FactSources { get; }
    DbSet<CostEstimate> CostEstimates { get; }
    DbSet<Provider> Providers { get; }
    DbSet<ProviderVerificationRecord> ProviderVerificationRecords { get; }
    DbSet<ProviderSubscriptionPlan> ProviderSubscriptionPlans { get; }
    DbSet<ProviderSubscription> ProviderSubscriptions { get; }
    DbSet<ProviderPaymentAttempt> ProviderPaymentAttempts { get; }
    DbSet<ActivityExperience> ActivitiesExperiences { get; }
    DbSet<ActivityTranslation> ActivityTranslations { get; }
    DbSet<SouvenirShop> SouvenirShops { get; }
    DbSet<SouvenirShopTranslation> SouvenirShopTranslations { get; }
    DbSet<SouvenirProduct> SouvenirProducts { get; }
    DbSet<SouvenirProductTranslation> SouvenirProductTranslations { get; }
    DbSet<PartnerReferral> PartnerReferrals { get; }
    DbSet<ReferralEvent> ReferralEvents { get; }
    DbSet<TripProfile> TripProfiles { get; }
    DbSet<Itinerary> Itineraries { get; }
    DbSet<ItineraryStop> ItineraryStops { get; }
    DbSet<Inquiry> Inquiries { get; }
    DbSet<Review> Reviews { get; }
    DbSet<ReportCase> ReportCases { get; }
    DbSet<DisputeRequest> DisputeRequests { get; }
    DbSet<TrustGuideArticle> TrustGuideArticles { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
