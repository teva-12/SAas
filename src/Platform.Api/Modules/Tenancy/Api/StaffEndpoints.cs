using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.Authorization;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Audit;
using Platform.Modules.Catalog.Api;
using Platform.Modules.Identity.Application;
using Platform.Modules.Identity.Domain;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Tenancy.Domain;

namespace Platform.Modules.Tenancy.Api;

public sealed record AddStaffRequest(string? Email, string? Role);
public sealed record UpdateStaffRequest(string? Role, string? Status);

/// <summary>
/// Team management (ADR 0011). Memberships are control-plane rows, so every query here filters by the resolved tenant
/// explicitly. Changes take effect immediately because merchant requests re-check membership on every call.
/// </summary>
public static class StaffEndpoints
{
    public static IEndpointRouteBuilder MapStaffEndpoints(this IEndpointRouteBuilder app)
    {
        var m = app.MapGroup("/api/v1/merchant").RequireAuthorization();
        m.MapGet("/roles", () => Results.Ok(Roles.Codes.Select(r => new { Role = r, Permissions = Roles.PermissionsFor(r).Order().ToList() })));
        m.MapGet("/staff", List).RequirePermission(Permissions.StaffInvite);
        m.MapPost("/staff", Add).RequirePermission(Permissions.StaffInvite);
        m.MapPut("/staff/{id:guid}", (Guid id, UpdateStaffRequest req, ClaimsPrincipal u, ITenantContext t, PlatformDbContext db, TimeProvider c, CancellationToken ct) =>
            Change(id, req.Role, req.Status, remove: false, u, t, db, c, ct)).RequirePermission(Permissions.StaffInvite);
        m.MapDelete("/staff/{id:guid}", (Guid id, ClaimsPrincipal u, ITenantContext t, PlatformDbContext db, TimeProvider c, CancellationToken ct) =>
            Change(id, null, null, remove: true, u, t, db, c, ct)).RequirePermission(Permissions.StaffInvite);
        m.MapGet("/audit", AuditList).RequirePermission(Permissions.StaffInvite);
        return app;
    }

    private static Guid TenantOf(ITenantContext t) => t.TenantId ?? throw new TenantNotResolvedException();
    private static IResult Conflict(string title) => Results.Problem(statusCode: 409, title: title);

    private static async Task<IResult> List(ITenantContext tenant, ClaimsPrincipal user, PlatformDbContext db, CancellationToken ct)
    {
        var tid = TenantOf(tenant);
        var me = CurrentUser.GetUserId(user);
        var rows = await db.TenantMemberships.AsNoTracking()
            .Where(m => m.TenantId == tid && m.Status != MembershipStatus.Removed)
            .Join(db.Users, m => m.UserId, u => u.UserId, (m, u) => new { m.TenantMembershipId, m.UserId, u.Email, m.RoleCode, m.Status, m.CreatedAtUtc })
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
        return Results.Ok(rows.Select(r => new { r.TenantMembershipId, r.Email, Role = r.RoleCode, Status = r.Status.ToString(), r.CreatedAtUtc, IsYou = r.UserId == me }));
    }

    private static async Task<IResult> Add(AddStaffRequest req, ITenantContext tenant, ClaimsPrincipal user, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        var email = req.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || email.Length > 254) e["email"] = ["Enter an email address."];
        if (req.Role is null || !Roles.IsValid(req.Role)) e["role"] = ["Choose a valid role."];
        if (e.Count > 0) return Results.ValidationProblem(e);

        // Until invitation emails exist, the person must already have an account. Revealing that is a small, known
        // trade-off that only team owners can trigger (ADR 0011).
        var person = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.NormalizedEmail == email, ct);
        if (person is null || person.Status != UserStatus.Active)
            return Results.Problem(statusCode: 404, title: "No account with this email. Ask them to create an account in the dashboard first, then add them here.");

        var tid = TenantOf(tenant);
        var now = clock.GetUtcNow().UtcDateTime;
        var existing = await db.TenantMemberships.FirstOrDefaultAsync(m => m.TenantId == tid && m.UserId == person.UserId, ct);
        if (existing is { Status: MembershipStatus.Active or MembershipStatus.Suspended }) return Conflict("This person is already on the team.");

        TenantMembership membership;
        if (existing is not null) { membership = existing; membership.Status = MembershipStatus.Active; membership.RoleCode = req.Role!; } // was removed before
        else
        {
            membership = new TenantMembership
            {
                TenantMembershipId = Guid.NewGuid(), TenantId = tid, UserId = person.UserId, RoleCode = req.Role!,
                Status = MembershipStatus.Active, CreatedAtUtc = now
            };
            db.TenantMemberships.Add(membership);
        }
        db.Audit(CurrentUser.GetUserId(user), "staff.added", "user", person.UserId.ToString(), $"{email} as {req.Role}", now);
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { return Conflict("This person is already on the team."); }
        return Results.Created("/api/v1/merchant/staff", new { membership.TenantMembershipId, Email = person.Email, Role = membership.RoleCode, Status = membership.Status.ToString() });
    }

    private static async Task<IResult> Change(Guid id, string? role, string? status, bool remove, ClaimsPrincipal user,
        ITenantContext tenant, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (!remove)
        {
            var e = new Dictionary<string, string[]>();
            if (role is null && status is null) e["role"] = ["Send a role, a status, or both."];
            if (role is not null && !Roles.IsValid(role)) e["role"] = ["Choose a valid role."];
            if (status is not null && status is not ("Active" or "Suspended")) e["status"] = ["Use Active or Suspended."];
            if (e.Count > 0) return Results.ValidationProblem(e);
        }

        var tid = TenantOf(tenant);
        var actor = CurrentUser.GetUserId(user);
        var now = clock.GetUtcNow().UtcDateTime;

        // Serializable: two owners removing each other at the same moment must not leave the store without an owner.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var m = await db.TenantMemberships.FirstOrDefaultAsync(x => x.TenantMembershipId == id && x.TenantId == tid && x.Status != MembershipStatus.Removed, ct);
        if (m is null) return Results.NotFound(); // also what another store's membership id looks like
        if (m.UserId == actor) return Conflict("You cannot change your own access. Ask another owner.");

        var who = await db.Users.AsNoTracking().Where(u => u.UserId == m.UserId).Select(u => u.Email).FirstAsync(ct);
        if (remove) { m.Status = MembershipStatus.Removed; db.Audit(actor, "staff.removed", "user", m.UserId.ToString(), who, now); }
        else
        {
            if (role is not null && role != m.RoleCode) { db.Audit(actor, "staff.role_changed", "user", m.UserId.ToString(), $"{who}: {m.RoleCode} to {role}", now); m.RoleCode = role; }
            if (status is not null && status != m.Status.ToString())
            {
                m.Status = status == "Suspended" ? MembershipStatus.Suspended : MembershipStatus.Active;
                db.Audit(actor, status == "Suspended" ? "staff.suspended" : "staff.reactivated", "user", m.UserId.ToString(), who, now);
            }
        }
        await db.SaveChangesAsync(ct);
        if (!await db.TenantMemberships.AnyAsync(x => x.TenantId == tid && x.Status == MembershipStatus.Active && x.RoleCode == Roles.Owner, ct))
            return Conflict("A store must always keep at least one active owner."); // rolls back
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> AuditList(string? cursor, int? limit, PlatformDbContext db, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? 50, 1, 100);
        var query = db.AuditEvents.AsNoTracking().AsQueryable();
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var at, out var afterId)) return Results.Problem(statusCode: 400, title: "Invalid cursor.");
            query = query.Where(a => a.CreatedAtUtc < at || (a.CreatedAtUtc == at && a.AuditEventId.CompareTo(afterId) < 0));
        }
        var rows = await query.OrderByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.AuditEventId)
            .Select(a => new
            {
                a.AuditEventId, a.Action, a.TargetType, a.TargetId, a.Detail, a.CreatedAtUtc,
                ActorEmail = db.Users.Where(u => u.UserId == a.ActorUserId).Select(u => u.Email).FirstOrDefault()
            })
            .Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].CreatedAtUtc, page[^1].AuditEventId) : null;
        return Results.Ok(new { items = page, nextCursor = next });
    }
}
