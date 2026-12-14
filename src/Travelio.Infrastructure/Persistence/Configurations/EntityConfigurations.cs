using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Infrastructure.Identity;

namespace Travelio.Infrastructure.Persistence.Configurations;

public sealed class ApplicationUserConfig : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(u => u.FullName).HasMaxLength(150);
        b.Property(u => u.PreferredLanguage).HasMaxLength(10);
    }
}

public sealed class RegionConfig : IEntityTypeConfiguration<Region>
{
    public void Configure(EntityTypeBuilder<Region> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.Code).HasMaxLength(32).IsRequired();
        b.Property(r => r.NameEn).HasMaxLength(100).IsRequired();
        b.Property(r => r.NameAr).HasMaxLength(100).IsRequired();
        b.Property(r => r.DescriptionEn).HasMaxLength(500);
        b.HasIndex(r => r.Code).IsUnique();
    }
}

public sealed class DestinationConfig : IEntityTypeConfiguration<Destination>
{
    public void Configure(EntityTypeBuilder<Destination> b)
    {
        b.HasKey(d => d.Id);
        b.Property(d => d.Slug).HasMaxLength(150).IsRequired();
        b.Property(d => d.Category).HasMaxLength(50).IsRequired();
        b.Property(d => d.InterestsCsv).HasMaxLength(400);
        b.Property(d => d.AreaName).HasMaxLength(150).IsRequired();
        b.Property(d => d.Latitude).HasPrecision(9, 6);
        b.Property(d => d.Longitude).HasPrecision(9, 6);
        b.Property(d => d.OpeningHoursSummary).HasMaxLength(300);
        b.Property(d => d.SeasonalClosureNotes).HasMaxLength(500);
        b.Property(d => d.OfficialTicketUrl).HasMaxLength(500);
        b.HasIndex(d => d.Slug).IsUnique();
        b.HasIndex(d => new { d.RegionId, d.Category, d.Status });

        b.HasOne(d => d.Region)
            .WithMany(r => r.Destinations)
            .HasForeignKey(d => d.RegionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DestinationTranslationConfig : IEntityTypeConfiguration<DestinationTranslation>
{
    public void Configure(EntityTypeBuilder<DestinationTranslation> b)
    {
        b.HasKey(t => new { t.DestinationId, t.Locale });
        b.Property(t => t.Locale).HasMaxLength(10);
        b.Property(t => t.Name).HasMaxLength(200).IsRequired();
        b.Property(t => t.Summary).HasMaxLength(600).IsRequired();
        b.Property(t => t.PracticalTips).HasMaxLength(2000);
        b.Property(t => t.AccessibilityNotes).HasMaxLength(1000);

        b.HasOne(t => t.Destination)
            .WithMany(d => d.Translations)
            .HasForeignKey(t => t.DestinationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class MediaAssetConfig : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.HasKey(m => m.Id);
        b.Property(m => m.Url).HasMaxLength(500).IsRequired();
        b.Property(m => m.AltTextEn).HasMaxLength(300).IsRequired();
        b.Property(m => m.AltTextAr).HasMaxLength(300);
        b.Property(m => m.LicenseType).HasMaxLength(100).IsRequired();
        b.Property(m => m.Attribution).HasMaxLength(300);
        b.HasIndex(m => new { m.EntityType, m.EntityId });
    }
}

public sealed class FactSourceConfig : IEntityTypeConfiguration<FactSource>
{
    public void Configure(EntityTypeBuilder<FactSource> b)
    {
        b.HasKey(f => f.Id);
        b.Property(f => f.FactCategory).HasMaxLength(60).IsRequired();
        b.Property(f => f.FactValue).HasMaxLength(2000).IsRequired();
        b.Property(f => f.SourceUrl).HasMaxLength(500).IsRequired();
        b.Property(f => f.Notes).HasMaxLength(1000);
        b.HasIndex(f => new { f.EntityType, f.EntityId });
        b.HasIndex(f => f.ReviewDueAt);
    }
}

public sealed class CostEstimateConfig : IEntityTypeConfiguration<CostEstimate>
{
    public void Configure(EntityTypeBuilder<CostEstimate> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.MinAmount).HasPrecision(18, 2);
        b.Property(c => c.MaxAmount).HasPrecision(18, 2);
        b.Property(c => c.Currency).HasMaxLength(3);
        b.Property(c => c.InclusionsNote).HasMaxLength(500);
        b.HasIndex(c => new { c.EntityType, c.EntityId });

        b.HasOne(c => c.FactSource)
            .WithMany()
            .HasForeignKey(c => c.FactSourceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ProviderConfig : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.DisplayName).HasMaxLength(200).IsRequired();
        b.Property(p => p.Bio).HasMaxLength(2000).IsRequired();
        b.Property(p => p.LanguagesCsv).HasMaxLength(300);
        b.Property(p => p.SpecialtiesCsv).HasMaxLength(500);
        b.Property(p => p.ContactEmail).HasMaxLength(256);
        b.Property(p => p.ContactPhone).HasMaxLength(40);
        b.Property(p => p.BusinessAddress).HasMaxLength(300);
        b.Property(p => p.BusinessDetails).HasMaxLength(1500);
        b.Property(p => p.WebsiteUrl).HasMaxLength(500);
        b.Property(p => p.Latitude).HasPrecision(9, 6);
        b.Property(p => p.Longitude).HasPrecision(9, 6);
        b.Property(p => p.IndicativeMinPrice).HasPrecision(18, 2);
        b.Property(p => p.IndicativeMaxPrice).HasPrecision(18, 2);
        b.Property(p => p.Currency).HasMaxLength(3);
        b.Property(p => p.VerificationMethod).HasMaxLength(100);
        b.Property(p => p.AvailabilityNotes).HasMaxLength(500);
        b.Property(p => p.ApplicationStatus).HasDefaultValue(ProviderApplicationStatus.Approved);
        b.Property(p => p.SubscriptionRequired).HasDefaultValue(false);
        b.Property(p => p.RatingAverage).HasPrecision(3, 2);
        b.HasIndex(p => p.UserId).IsUnique();
        b.HasIndex(p => new { p.ProviderType, p.ServiceRegionId, p.VerificationStatus });

        b.HasOne(p => p.ServiceRegion)
            .WithMany(r => r.Providers)
            .HasForeignKey(p => p.ServiceRegionId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Provider>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProviderSubscriptionPlanConfig : IEntityTypeConfiguration<ProviderSubscriptionPlan>
{
    public void Configure(EntityTypeBuilder<ProviderSubscriptionPlan> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.MonthlyPrice).HasPrecision(18, 2);
        b.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        b.HasIndex(p => p.ProviderType).IsUnique();
    }
}

public sealed class ProviderSubscriptionConfig : IEntityTypeConfiguration<ProviderSubscription>
{
    public void Configure(EntityTypeBuilder<ProviderSubscription> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.MonthlyPriceSnapshot).HasPrecision(18, 2);
        b.Property(s => s.Currency).HasMaxLength(3).IsRequired();
        b.HasIndex(s => new { s.ProviderId, s.Status, s.RenewalAt });
        b.HasIndex(s => s.ProviderId)
            .IsUnique()
            .HasFilter("[Status] IN (1, 2)");
        b.HasOne(s => s.Provider)
            .WithMany(p => p.Subscriptions)
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(s => s.Plan)
            .WithMany()
            .HasForeignKey(s => s.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProviderPaymentAttemptConfig : IEntityTypeConfiguration<ProviderPaymentAttempt>
{
    public void Configure(EntityTypeBuilder<ProviderPaymentAttempt> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.GatewayName).HasMaxLength(80).IsRequired();
        b.Property(p => p.ProviderReference).HasMaxLength(200).IsRequired();
        b.Property(p => p.CheckoutUrl).HasMaxLength(1000);
        b.Property(p => p.VerifiedEventId).HasMaxLength(200);
        b.Property(p => p.Amount).HasPrecision(18, 2);
        b.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        b.HasIndex(p => p.ProviderReference).IsUnique();
        b.HasIndex(p => p.VerifiedEventId).IsUnique().HasFilter("[VerifiedEventId] IS NOT NULL");
        b.HasOne(p => p.Subscription)
            .WithMany(s => s.PaymentAttempts)
            .HasForeignKey(p => p.SubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProviderVerificationRecordConfig : IEntityTypeConfiguration<ProviderVerificationRecord>
{
    public void Configure(EntityTypeBuilder<ProviderVerificationRecord> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.Method).HasMaxLength(100).IsRequired();
        b.Property(r => r.EvidenceReferenceKey).HasMaxLength(500).IsRequired();
        b.Property(r => r.OriginalFileName).HasMaxLength(260);
        b.Property(r => r.ContentType).HasMaxLength(100);
        b.Property(r => r.DecisionNotes).HasMaxLength(1000);
        b.HasIndex(r => new { r.ProviderId, r.SubmittedAt });

        b.HasOne(r => r.Provider)
            .WithMany(p => p.VerificationRecords)
            .HasForeignKey(r => r.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ActivityExperienceConfig : IEntityTypeConfiguration<ActivityExperience>
{
    public void Configure(EntityTypeBuilder<ActivityExperience> b)
    {
        b.HasKey(a => a.Id);
        b.Property(a => a.Category).HasMaxLength(60).IsRequired();
        b.Property(a => a.LocationName).HasMaxLength(150).IsRequired();
        b.Property(a => a.Latitude).HasPrecision(9, 6);
        b.Property(a => a.Longitude).HasPrecision(9, 6);
        b.Property(a => a.IndicativeMinPrice).HasPrecision(18, 2);
        b.Property(a => a.IndicativeMaxPrice).HasPrecision(18, 2);
        b.Property(a => a.Currency).HasMaxLength(3);
        b.HasIndex(a => new { a.RegionId, a.DestinationId, a.Category, a.Status });

        b.HasOne(a => a.Region)
            .WithMany(r => r.Activities)
            .HasForeignKey(a => a.RegionId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(a => a.Destination)
            .WithMany(d => d.Activities)
            .HasForeignKey(a => a.DestinationId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(a => a.Provider)
            .WithMany(p => p.Activities)
            .HasForeignKey(a => a.ProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(a => a.FactSource)
            .WithMany()
            .HasForeignKey(a => a.FactSourceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ActivityTranslationConfig : IEntityTypeConfiguration<ActivityTranslation>
{
    public void Configure(EntityTypeBuilder<ActivityTranslation> b)
    {
        b.HasKey(t => new { t.ActivityExperienceId, t.Locale });
        b.Property(t => t.Locale).HasMaxLength(10);
        b.Property(t => t.Name).HasMaxLength(200).IsRequired();
        b.Property(t => t.Description).HasMaxLength(2000).IsRequired();
        b.Property(t => t.PracticalNotes).HasMaxLength(1000);

        b.HasOne(t => t.ActivityExperience)
            .WithMany(a => a.Translations)
            .HasForeignKey(t => t.ActivityExperienceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SouvenirShopConfig : IEntityTypeConfiguration<SouvenirShop>
{
    public void Configure(EntityTypeBuilder<SouvenirShop> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.AddressOrArea).HasMaxLength(250).IsRequired();
        b.Property(s => s.Latitude).HasPrecision(9, 6);
        b.Property(s => s.Longitude).HasPrecision(9, 6);
        b.Property(s => s.ContactOrSellerUrl).HasMaxLength(500);
        b.Property(s => s.DisclosureLabel).HasMaxLength(250);
        b.HasIndex(s => new { s.RegionId, s.CommercialStatus, s.Status });

        b.HasOne(s => s.Region)
            .WithMany(r => r.SouvenirShops)
            .HasForeignKey(s => s.RegionId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(s => s.Destination)
            .WithMany(d => d.NearbySouvenirShops)
            .HasForeignKey(s => s.DestinationId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(s => s.Provider)
            .WithMany(p => p.SouvenirShops)
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(s => s.FactSource)
            .WithMany()
            .HasForeignKey(s => s.FactSourceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class SouvenirShopTranslationConfig : IEntityTypeConfiguration<SouvenirShopTranslation>
{
    public void Configure(EntityTypeBuilder<SouvenirShopTranslation> b)
    {
        b.HasKey(t => new { t.SouvenirShopId, t.Locale });
        b.Property(t => t.Locale).HasMaxLength(10);
        b.Property(t => t.Name).HasMaxLength(200).IsRequired();
        b.Property(t => t.Description).HasMaxLength(2000).IsRequired();
        b.Property(t => t.ShopDetails).HasMaxLength(1000);

        b.HasOne(t => t.SouvenirShop)
            .WithMany(s => s.Translations)
            .HasForeignKey(t => t.SouvenirShopId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SouvenirProductConfig : IEntityTypeConfiguration<SouvenirProduct>
{
    public void Configure(EntityTypeBuilder<SouvenirProduct> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.MinPrice).HasPrecision(18, 2);
        b.Property(p => p.MaxPrice).HasPrecision(18, 2);
        b.Property(p => p.Currency).HasMaxLength(3);
        b.Property(p => p.SellerUrl).HasMaxLength(500);
        b.HasIndex(p => p.SouvenirShopId);

        b.HasOne(p => p.SouvenirShop)
            .WithMany(s => s.Products)
            .HasForeignKey(p => p.SouvenirShopId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SouvenirProductTranslationConfig : IEntityTypeConfiguration<SouvenirProductTranslation>
{
    public void Configure(EntityTypeBuilder<SouvenirProductTranslation> b)
    {
        b.HasKey(t => new { t.SouvenirProductId, t.Locale });
        b.Property(t => t.Locale).HasMaxLength(10);
        b.Property(t => t.Name).HasMaxLength(200).IsRequired();
        b.Property(t => t.Description).HasMaxLength(1000).IsRequired();

        b.HasOne(t => t.SouvenirProduct)
            .WithMany(p => p.Translations)
            .HasForeignKey(t => t.SouvenirProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PartnerReferralConfig : IEntityTypeConfiguration<PartnerReferral>
{
    public void Configure(EntityTypeBuilder<PartnerReferral> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.DisclosureLabel).HasMaxLength(250).IsRequired();
        b.Property(r => r.AttributionCode).HasMaxLength(64).IsRequired();
        b.Property(r => r.CommissionTerms).HasMaxLength(500);
        b.HasIndex(r => r.AttributionCode).IsUnique();

        b.HasOne(r => r.SouvenirShop)
            .WithOne(s => s.PartnerReferral)
            .HasForeignKey<PartnerReferral>(r => r.SouvenirShopId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ReferralEventConfig : IEntityTypeConfiguration<ReferralEvent>
{
    public void Configure(EntityTypeBuilder<ReferralEvent> b)
    {
        b.HasKey(e => e.Id);
        b.Property(e => e.AnonymizedSessionHash).HasMaxLength(128);
        b.HasIndex(e => new { e.PartnerReferralId, e.OccurredAt });

        b.HasOne(e => e.PartnerReferral)
            .WithMany(r => r.Events)
            .HasForeignKey(e => e.PartnerReferralId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TripProfileConfig : IEntityTypeConfiguration<TripProfile>
{
    public void Configure(EntityTypeBuilder<TripProfile> b)
    {
        b.HasKey(tp => tp.Id);
        b.Property(tp => tp.GuestTokenHash).HasMaxLength(128);
        b.Property(tp => tp.StartArea).HasMaxLength(150).IsRequired();
        b.Property(tp => tp.BudgetAmount).HasPrecision(18, 2);
        b.Property(tp => tp.BudgetCurrency).HasMaxLength(3).IsRequired();
        b.Property(tp => tp.InterestsCsv).HasMaxLength(500);
        b.Property(tp => tp.PreferredGuideLanguage).HasMaxLength(50);

        b.HasOne(tp => tp.Region)
            .WithMany()
            .HasForeignKey(tp => tp.RegionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ItineraryConfig : IEntityTypeConfiguration<Itinerary>
{
    public void Configure(EntityTypeBuilder<Itinerary> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.GuestTokenHash).HasMaxLength(128);
        b.Property(i => i.ShareCode).HasMaxLength(32);
        b.Property(i => i.Title).HasMaxLength(200).IsRequired();
        b.Property(i => i.PlanningNotes).HasMaxLength(2000);
        b.Property(i => i.EstimatedKnownMinTotal).HasPrecision(18, 2);
        b.Property(i => i.EstimatedKnownMaxTotal).HasPrecision(18, 2);
        b.Property(i => i.BudgetCurrency).HasMaxLength(3).IsRequired();
        b.Property(i => i.MixedCurrencyNotice).HasMaxLength(1000);
        b.HasIndex(i => i.ShareCode).IsUnique();
        b.HasIndex(i => i.UserId);
        b.HasIndex(i => i.GuestTokenHash);

        b.HasOne(i => i.TripProfile)
            .WithMany()
            .HasForeignKey(i => i.TripProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ItineraryStopConfig : IEntityTypeConfiguration<ItineraryStop>
{
    public void Configure(EntityTypeBuilder<ItineraryStop> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.DisplayName).HasMaxLength(250).IsRequired();
        b.Property(s => s.EstimatedMinCost).HasPrecision(18, 2);
        b.Property(s => s.EstimatedMaxCost).HasPrecision(18, 2);
        b.Property(s => s.Currency).HasMaxLength(3);
        b.Property(s => s.Rationale).HasMaxLength(500);
        b.Property(s => s.SourceCitation).HasMaxLength(500);
        b.HasIndex(s => new { s.ItineraryId, s.DayNumber, s.OrderIndex });

        b.HasOne(s => s.Itinerary)
            .WithMany(i => i.Stops)
            .HasForeignKey(s => s.ItineraryId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(s => s.Destination)
            .WithMany()
            .HasForeignKey(s => s.DestinationId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(s => s.ActivityExperience)
            .WithMany()
            .HasForeignKey(s => s.ActivityExperienceId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(s => s.Provider)
            .WithMany()
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(s => s.SouvenirShop)
            .WithMany()
            .HasForeignKey(s => s.SouvenirShopId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InquiryConfig : IEntityTypeConfiguration<Inquiry>
{
    public void Configure(EntityTypeBuilder<Inquiry> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.PreferredDates).HasMaxLength(200).IsRequired();
        b.Property(i => i.Message).HasMaxLength(2000).IsRequired();
        b.Property(i => i.ResponseExpectationNote).HasMaxLength(500);
        b.Property(i => i.ProviderResponseNotes).HasMaxLength(2000);
        b.HasIndex(i => new { i.ProviderId, i.Status });
        b.HasIndex(i => i.TravelerUserId);

        b.HasOne(i => i.Provider)
            .WithMany(p => p.Inquiries)
            .HasForeignKey(i => i.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReviewConfig : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.Comment).HasMaxLength(2000).IsRequired();
        b.Property(r => r.ModerationNotes).HasMaxLength(1000);
        b.HasIndex(r => new { r.TargetType, r.TargetId, r.ModerationStatus });
    }
}

public sealed class ReportCaseConfig : IEntityTypeConfiguration<ReportCase>
{
    public void Configure(EntityTypeBuilder<ReportCase> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.CaseNumber).HasMaxLength(32).IsRequired();
        b.Property(r => r.ReasonCategory).HasMaxLength(60).IsRequired();
        b.Property(r => r.Description).HasMaxLength(2000).IsRequired();
        b.Property(r => r.EvidenceNotes).HasMaxLength(2000);
        b.Property(r => r.ResolutionNotes).HasMaxLength(2000);
        b.HasIndex(r => r.CaseNumber).IsUnique();
        b.HasIndex(r => new { r.Status, r.CreatedAt });
    }
}

public sealed class DisputeRequestConfig : IEntityTypeConfiguration<DisputeRequest>
{
    public void Configure(EntityTypeBuilder<DisputeRequest> b)
    {
        b.HasKey(d => d.Id);
        b.Property(d => d.Details).HasMaxLength(2000).IsRequired();
        b.Property(d => d.ResolutionNotes).HasMaxLength(2000);
        b.HasIndex(d => d.Status);
    }
}

public sealed class TrustGuideArticleConfig : IEntityTypeConfiguration<TrustGuideArticle>
{
    public void Configure(EntityTypeBuilder<TrustGuideArticle> b)
    {
        b.HasKey(a => a.Id);
        b.Property(a => a.Slug).HasMaxLength(150).IsRequired();
        b.Property(a => a.Category).HasMaxLength(60).IsRequired();
        b.Property(a => a.TitleEn).HasMaxLength(250).IsRequired();
        b.Property(a => a.TitleAr).HasMaxLength(250);
        b.Property(a => a.OfficialReferenceUrl).HasMaxLength(500);
        b.HasIndex(a => a.Slug).IsUnique();
    }
}

public sealed class AuditLogConfig : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.HasKey(a => a.Id);
        b.Property(a => a.ActorRole).HasMaxLength(64).IsRequired();
        b.Property(a => a.Action).HasMaxLength(64).IsRequired();
        b.Property(a => a.EntityType).HasMaxLength(60).IsRequired();
        b.Property(a => a.EntityId).HasMaxLength(64).IsRequired();
        b.HasIndex(a => new { a.EntityType, a.EntityId, a.OccurredAt });
    }
}

public sealed class RefreshTokenConfig : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.TokenHash).HasMaxLength(128).IsRequired();
        b.HasIndex(r => r.TokenHash).IsUnique();
        b.HasIndex(r => r.UserId);
    }
}
