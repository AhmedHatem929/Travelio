using Travelio.Domain.Common;
using Travelio.Domain.Enums;

namespace Travelio.Domain.Entities;

public class MediaAsset : BaseEntity
{
    public TargetEntityType EntityType { get; set; }
    public Guid EntityId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string AltTextEn { get; set; } = string.Empty;
    public string? AltTextAr { get; set; }
    public string LicenseType { get; set; } = string.Empty;
    public string? Attribution { get; set; }
    public int DisplayOrder { get; set; }
}

public class FactSource : AuditableEntity
{
    public TargetEntityType EntityType { get; set; }
    public Guid EntityId { get; set; }
    public string FactCategory { get; set; } = string.Empty;
    public string FactValue { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public SourceType SourceType { get; set; }
    public DateTimeOffset VerifiedAt { get; set; }
    public DateTimeOffset ReviewDueAt { get; set; }
    public Guid EditorId { get; set; }
    public string? Notes { get; set; }

    public bool IsStale(DateTimeOffset asOf) => asOf > ReviewDueAt;
}

public class CostEstimate : BaseEntity
{
    public TargetEntityType EntityType { get; set; }
    public Guid EntityId { get; set; }
    public CostCategory CostCategory { get; set; }

    /// <summary>
    /// Null indicates unknown cost. Unknown values MUST NEVER be treated as zero (FR-021).
    /// </summary>
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public string? Currency { get; set; }
    public PriceBasis? PriceBasis { get; set; }
    public string? InclusionsNote { get; set; }
    public PriceConfidence Confidence { get; set; } = PriceConfidence.Unknown;

    public Guid? FactSourceId { get; set; }
    public FactSource? FactSource { get; set; }
    public DateTimeOffset? PriceUpdatedAt { get; set; }

    public bool IsUnknown => MinAmount is null && MaxAmount is null;
}
