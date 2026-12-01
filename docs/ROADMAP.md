# Roadmap and milestones

Exit criteria mirror the stage gates in the Business Model and SaaS Design document.

| Milestone | Goal | Exit criteria |
| --- | --- | --- |
| M0 Foundation (done) | Safe multi-tenant base | Tenancy, identity, catalogue, CI, isolation tests, try-on prototype |
| M1 Commerce core | A shopper can buy, a merchant can fulfil | Inventory with reservation, cart, checkout with cash on delivery, order lifecycle, merchant dashboard, storefront wired to the API, concurrency tests prove no overselling |
| M2 Pilot readiness | Safe to put real merchants on it | HTTPS hosting, backups and restore drill, error monitoring, legal pages and camera consent, assisted onboarding under 30 minutes, manual billing process, counsel review |
| M3 Pilot | Learn from 5 to 10 stores | 5 stores live, 3 with 20+ orders a month, no isolation incident, willingness to pay evidenced, try-on usage and conversion measured |
| M4 Commercial V1 | Charge and scale | Payment gateway adapter, courier adapter, automated billing and entitlements, measured margin |
| M5 AI pilot | Server-side try-on, only if justified | Evidence try-on drives sales, real GPU quotes, data-transfer path settled |

## M1 backlog (in order)
1. Inventory: stock per variant, append-only movement ledger, adjustments with reason (`inventory.adjust`).
2. Reservation: reserve stock at checkout with expiry; release on cancel or timeout; concurrency test with parallel buyers.
3. Cart: anonymous cart by token, price recalculated server-side, rejects inactive or out-of-stock variants.
4. Checkout (cash on delivery): address, phone, delivery note; creates order and reserves stock atomically.
5. Orders: per-tenant order numbers; status machine Placed, Confirmed, Shipped, Delivered, Failed or Returned; cash collected flag; audit trail.
6. Merchant dashboard (React): products, stock, orders, order detail with actions.
7. Storefront (React) wired to the API, with the try-on button on product pages.
8. Shopper consent and privacy copy for the camera; terms of use.
