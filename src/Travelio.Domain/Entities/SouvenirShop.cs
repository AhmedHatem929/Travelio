using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class SouvenirShop : AuditableEntity
{
    public int RegionId { get; set; }
    public Region Region { get; set; } = null!;

    public Guid? DestinationId { get; set; }
    public Destination? Destination { get; set; }

    public Guid? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    public string AddressOrArea { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? ContactOrSellerUrl { get; set; }

    public CommercialStatus CommercialStatus { get; set; } = CommercialStatus.Editorial;
    public string? DisclosureLabel { get; set; }

    public ListingStatus Status { get; set; } = ListingStatus.Published;
    public Guid? FactSourceId { get; set; }
    public FactSource? FactSource { get; set; }
    public DateTimeOffset? LastReviewedAt { get; set; }

    public ICollection<SouvenirShopTranslation> Translations { get; set; } = new List<SouvenirShopTranslation>();
    public ICollection<SouvenirProduct> Products { get; set; } = new List<SouvenirProduct>();
    public PartnerReferral? PartnerReferral { get; set; }
}

public class SouvenirShopTranslation
{
    public Guid SouvenirShopId { get; set; }
    public SouvenirShop SouvenirShop { get; set; } = null!;

    public string Locale { get; set; } = "en";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ShopDetails { get; set; }
}

public class SouvenirProduct : AuditableEntity
{
    public Guid SouvenirShopId { get; set; }
    public SouvenirShop SouvenirShop { get; set; } = null!;

    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Currency { get; set; }
    public DateTimeOffset? PriceUpdatedAt { get; set; }
    public string? SellerUrl { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<SouvenirProductTranslation> Translations { get; set; } = new List<SouvenirProductTranslation>();
}

public class SouvenirProductTranslation
{
    public Guid SouvenirProductId { get; set; }
    public SouvenirProduct SouvenirProduct { get; set; } = null!;

    public string Locale { get; set; } = "en";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class PartnerReferral : AuditableEntity
{
    public Guid SouvenirShopId { get; set; }
    public SouvenirShop SouvenirShop { get; set; } = null!;

    public CommercialStatus PlacementType { get; set; }
    public string DisclosureLabel { get; set; } = string.Empty;
    public string AttributionCode { get; set; } = string.Empty;
    public string? CommissionTerms { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ReferralEvent> Events { get; set; } = new List<ReferralEvent>();
}

public class ReferralEvent : BaseEntity
{
    public Guid PartnerReferralId { get; set; }
    public PartnerReferral PartnerReferral { get; set; } = null!;

    public ReferralEventType EventType { get; set; }
    public string? AnonymizedSessionHash { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}
