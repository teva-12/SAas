# ADR 0005: Storefront tenant resolution

- Status: Accepted
- Date: 2026-12-01

## Context
Shoppers are anonymous and reach a store through a platform subdomain or a merchant's own domain.

## Decision
Resolve the tenant from the Host header only: an active, verified custom domain first, then a single-label subdomain of the platform root domain. Unknown hosts get a bare 404. Storefront endpoints are read-only and show only published products that have at least one active variant.

## Consequences
Custom domains need DNS verification and certificate provisioning (not built). Reject custom domains under the platform root. Cache host-to-tenant lookups in Redis with tenant-scoped keys.
