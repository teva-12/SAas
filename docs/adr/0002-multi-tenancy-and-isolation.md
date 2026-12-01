# ADR 0002: Multi-tenancy with defence in depth

- Status: Accepted
- Date: 2026-12-01

## Context
Merchants must never see each other's data. A single missed filter in a shared database would be a severe incident, so isolation cannot rest on one mechanism.

## Decision
Use a shared database with a `TenantId` on every tenant-owned row. Enforce isolation in four layers: (1) the tenant comes only from trusted context (Host header for storefront, verified membership for merchant admin), never from client-supplied ids; (2) EF Core global query filters that fail closed when no tenant is resolved; (3) write guards in `SaveChanges` that reject cross-tenant inserts, updates and deletes; (4) composite `(TenantId, Id)` foreign keys so the database refuses a child row that points at another tenant's parent. HTTP-level tests run in CI against real SQL Server.

## Consequences
Cross-tenant ids return 404, not 403, so existence is not leaked. New tenant-owned tables carry extra boilerplate (alternate key, composite FK, test), captured in the pull request checklist. Platform-operator access needs a separate, audited privileged context that is not built yet.
