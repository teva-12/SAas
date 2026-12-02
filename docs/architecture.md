# Architecture overview

A multi-tenant SaaS for fashion merchants, built as a modular monolith (see ADR 0001).

```mermaid
flowchart LR
  Shopper([Shopper browser]) -->|Host header selects store| SF[Storefront API]
  Merchant([Merchant admin]) -->|JWT + X-Tenant-Id| MA[Merchant API]
  SF --> TR[Tenant resolution]
  MA --> AUTH[Auth + membership + permissions]
  AUTH --> TR
  TR --> MODS
  subgraph MODS[Modules]
    TEN[Tenancy]
    IDN[Identity]
    CAT[Catalog]
    INV[Inventory]
    ORD[Orders and checkout]
    PAY[Payments - planned]
    SHP[Shipping - planned]
    BIL[Billing - planned]
  end
  MODS --> DB[(SQL Server: shared schema, TenantId on every row)]
  Shopper -. camera stays on device .-> TRYON[Browser try-on: MediaPipe]
```

## Request pipeline
1. Rate limiting (auth endpoints), exception handling, authentication.
2. Tenant resolution: storefront from the Host header; merchant from verified membership and the `X-Tenant-Id` header.
3. Authorisation: permission policy evaluated against the caller's role in that tenant.
4. Endpoint runs against `PlatformDbContext`, which applies the tenant filter and guards writes.

## Module status
| Module | State |
| --- | --- |
| Tenancy | Built, tested |
| Identity | Built, tested |
| Catalog (products, variants, categories, images, storefront API) | Built, HTTP-level tests |
| Try-on web prototype (`web/`) | Working prototype |
| Inventory (stock, ledger, atomic reservations) | Built, concurrency-tested |
| Stateless cart quote, cash-on-delivery checkout, orders lifecycle, store settings | Built, concurrency-tested |
| Merchant dashboard UI, storefront wired to the API | Next |
| Payments, shipping, notifications, billing, analytics | Later |

## Data rules
Tenant-owned tables implement `ITenantOwned`, carry a composite foreign key to their parent, and are covered by isolation tests (ADR 0002). Money is integer minor units (ADR 0003).
