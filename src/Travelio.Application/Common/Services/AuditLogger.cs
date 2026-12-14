using Travelio.Application.Common.Interfaces;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;

namespace Travelio.Application.Common.Services;

public interface IAuditLogger
{
    Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object summary,
        CancellationToken cancellationToken = default);
}

public sealed class AuditLogger : IAuditLogger
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;

    public AuditLogger(IApplicationDbContext db, ICurrentUserService currentUser, IDateTimeProvider clock)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object summary,
        CancellationToken cancellationToken = default)
    {
        var role = _currentUser.Roles.Count > 0 ? string.Join(",", _currentUser.Roles) : "System";
        var entry = new AuditLog
        {
            ActorUserId = _currentUser.UserId,
            ActorRole = role,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            SummaryJson = System.Text.Json.JsonSerializer.Serialize(summary),
            OccurredAt = _clock.UtcNow
        };
        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
