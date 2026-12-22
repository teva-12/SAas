# ADR 0011: Team management and the audit log

- Status: Accepted
- Date: 2026-12-13

## Context
Real stores have staff: someone confirms orders by phone, someone manages stock. Owners need to give and withdraw access quickly, and need a record of who changed what. There is no email delivery yet, so classic invitation links are not possible.

## Decision
- Owners (permission `staff.invite`) add people **by the email of an existing account**, choose one of the code-defined roles, and can change a role, suspend, reactivate or remove a member. Removal is a soft status change so history stays intact; a removed person can be added again.
- **Access changes apply on the next request.** Tokens carry no role; every merchant request re-checks membership (ADR 0004), so suspending someone cannot be defeated by a token they already hold.
- **Safety rules:** nobody can change their own access (no self-promotion, no accidental lock-out), and a store must always keep one active owner. The owner check runs inside a Serializable transaction so two owners removing each other at the same moment cannot leave the store ownerless.
- Memberships are control-plane rows without the automatic tenant filter, so every query filters by the resolved tenant explicitly, and another store's membership id returns 404.
- **Audit log:** an append-only `AuditEvents` table, written in the same transaction as the change it describes. Owners read it newest first with keyset paging. It starts with team changes; sign-ins, order cancellations, refunds, stock corrections and price changes are next.
- **Known trade-off:** adding by email tells an owner whether an account exists for that address. Only owners can ask, and it disappears when invitation emails replace this flow.

## Consequences
Small teams can work safely today. Missing: invitation emails, an owner transfer flow with confirmation, per-user sign-in history and two-factor authentication for owners.
