using Microsoft.AspNetCore.Identity;

namespace Travelio.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string PreferredLanguage { get; set; } = "en";
    public bool ConsentAccepted { get; set; }
    public DateTimeOffset? ConsentAcceptedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; set; }
}
