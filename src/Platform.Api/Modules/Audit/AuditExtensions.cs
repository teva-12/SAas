using Platform.Infrastructure.Persistence;
using Platform.Modules.Audit.Domain;

namespace Platform.Modules.Audit;

public static class AuditExtensions
{
    /// <summary>Queues an audit row in the current unit of work: it is saved (or rolled back) together with the change it describes.</summary>
    public static void Audit(this PlatformDbContext db, Guid? actor, string action, string? targetType, string? targetId, string? detail, DateTime now) =>
        db.AuditEvents.Add(new AuditEvent
        {
            AuditEventId = Guid.NewGuid(), ActorUserId = actor, Action = action, TargetType = targetType,
            TargetId = targetId, Detail = detail, CreatedAtUtc = now
        });
}
