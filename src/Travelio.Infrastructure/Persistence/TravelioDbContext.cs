using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Travelio.Application.Common.Interfaces;
using Travelio.Domain.Entities;
using Travelio.Infrastructure.Identity;

namespace Travelio.Infrastructure.Persistence;

public class TravelioDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IApplicationDbContext
{
    public TravelioDbContext(DbContextOptions<TravelioDbContext> options) : base(options) { }

    public DbSet<Region> Regions => Set<Region>();
    public DbSet<Destination> Destinations => Set<Destination>();
    public DbSet<DestinationTranslation> DestinationTranslations => Set<DestinationTranslation>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<FactSource> FactSources => Set<FactSource>();
    public DbSet<CostEstimate> CostEstimates => Set<CostEstimate>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<ProviderVerificationRecord> ProviderVerificationRecords => Set<ProviderVerificationRecord>();
    public DbSet<ProviderSubscriptionPlan> ProviderSubscriptionPlans => Set<ProviderSubscriptionPlan>();
    public DbSet<ProviderSubscription> ProviderSubscriptions => Set<ProviderSubscription>();
    public DbSet<ProviderPaymentAttempt> ProviderPaymentAttempts => Set<ProviderPaymentAttempt>();
    public DbSet<ActivityExperience> ActivitiesExperiences => Set<ActivityExperience>();
    public DbSet<ActivityTranslation> ActivityTranslations => Set<ActivityTranslation>();
    public DbSet<SouvenirShop> SouvenirShops => Set<SouvenirShop>();
    public DbSet<SouvenirShopTranslation> SouvenirShopTranslations => Set<SouvenirShopTranslation>();
    public DbSet<SouvenirProduct> SouvenirProducts => Set<SouvenirProduct>();
    public DbSet<SouvenirProductTranslation> SouvenirProductTranslations => Set<SouvenirProductTranslation>();
    public DbSet<PartnerReferral> PartnerReferrals => Set<PartnerReferral>();
    public DbSet<ReferralEvent> ReferralEvents => Set<ReferralEvent>();
    public DbSet<TripProfile> TripProfiles => Set<TripProfile>();
    public DbSet<Itinerary> Itineraries => Set<Itinerary>();
    public DbSet<ItineraryStop> ItineraryStops => Set<ItineraryStop>();
    public DbSet<Inquiry> Inquiries => Set<Inquiry>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<ReportCase> ReportCases => Set<ReportCase>();
    public DbSet<DisputeRequest> DisputeRequests => Set<DisputeRequest>();
    public DbSet<TrustGuideArticle> TrustGuideArticles => Set<TrustGuideArticle>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(TravelioDbContext).Assembly);

        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.DateTimeOffsetToBinaryConverter();
            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                foreach (var prop in entityType.GetProperties())
                {
                    if (prop.ClrType == typeof(DateTimeOffset) || prop.ClrType == typeof(DateTimeOffset?))
                    {
                        prop.SetValueConverter(converter);
                    }
                }
            }
        }
    }
}
