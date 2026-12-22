using Platform.BuildingBlocks.TenantContext;

namespace Platform.Modules.Audit.Domain;

/// <summary>Append-only record of who did something sensitive in a store. Rows are never updated or deleted.</summary>
public sealed class AuditEvent : ITenantOwned
{
    public Guid AuditEventId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ActorUserId { get; set; }
    public required string Action { get; set; }     // e.g. staff.added, staff.role_changed
    public string? TargetType { get; set; }
    public string? TargetId { get; set; }
    public string? Detail { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
