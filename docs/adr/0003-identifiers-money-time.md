# ADR 0003: Identifiers, money and time

- Status: Accepted
- Date: 2026-12-01

## Context
Order totals, refunds and reports must be exact. Identifiers appear in URLs and logs and must not be guessable or collide across tenants.

## Decision
Primary keys are GUIDs. Money is stored as integer minor units (for example piastres) in a `long`, with an ISO 4217 currency code on the variant. Timestamps are UTC `datetime2(3)`. Concurrency uses `rowversion`. Slugs and SKUs are unique per tenant, not globally.

## Consequences
No floating-point rounding errors; clients format amounts using the currency. GUID clustered keys fragment indexes, so list queries use keyset paging on `(CreatedAtUtc, Id)`. Revisit sequential GUIDs if write volume demands it.
