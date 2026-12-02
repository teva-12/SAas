# SAas: AI fashion commerce platform

Multi-tenant SaaS that lets fashion merchants run an online store with orders, inventory and an on-device virtual try-on. Egypt first, Arabic-first.

| Area | Status |
| --- | --- |
| Tenancy and isolation | Built, tested |
| Identity and permissions | Built, tested |
| Catalogue and storefront API | Built, HTTP-level tests |
| Try-on web prototype | Working prototype in `web/` |
| Inventory with atomic reservations | Built, concurrency-tested |
| Checkout (cash on delivery) and orders | Built, concurrency-tested |
| Merchant dashboard, storefront wired to the API | Next (see `docs/ROADMAP.md`) |

## Repository layout
- `src/Platform.Api`: ASP.NET Core API, modules under `Modules/`, EF Core migrations
- `tests/IntegrationTests`: unit and HTTP-level integration tests (real SQL Server)
- `web/`: React (Vite) storefront and live try-on
- `docs/`: architecture, roadmap, decisions (`docs/adr`)

## Run it
See `CONTRIBUTING.md` for local setup, the definition of done and the pull-request workflow. Security reports: `SECURITY.md`.

## Principles
Tenant isolation is non-negotiable and enforced in the database, the data layer and CI. Money is integer minor units. Shopper camera video stays on the device.
