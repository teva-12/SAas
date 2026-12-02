# ADR 0009: Stateless cart and atomic cash-on-delivery checkout

- Status: Accepted
- Date: 2026-12-01

## Context
Most Egyptian orders are paid on delivery. A checkout must never oversell, never trust prices sent by the browser, and must be safe to retry on a flaky mobile connection. Merchants also need to confirm orders by phone before shipping.

## Decision
- **The cart lives in the browser.** The server exposes `POST /storefront/cart/quote`, which prices lines from the catalogue and reports availability and shipping; nothing is stored. This keeps shopper data minimal and avoids abandoned-cart storage until it earns its place.
- **Checkout is one transaction.** `POST /storefront/checkout` creates the order, its lines (a snapshot of name, SKU and price), decrements stock with conditional updates and writes the ledger. If any unit is gone, the whole transaction rolls back and nothing is created. Lines are processed in a fixed order so concurrent checkouts cannot deadlock on stock rows.
- **Retries are safe.** An optional `Idempotency-Key` header, enforced by a unique index per store, returns the original order instead of creating a second one.
- **Order numbers are per store**, starting at 1001: the next number is read inside the transaction and protected by a unique index, with a bounded retry on collision.
- **Lifecycle** is a small state machine: Placed, Confirmed, Shipped, Delivered, with Cancelled, DeliveryFailed and Returned. Cancelling or receiving a return restocks in the same transaction; every transition appends an audit event; concurrent changes are caught by a row version.
- **Cash is tracked separately** from status: a delivered order is marked cash-collected once.
- **Abuse limits:** per-IP rate limit on cart and checkout, quantity and line caps, Egyptian mobile number validation and normalisation.
- Shipping is a per-store flat fee with an optional free-shipping threshold (`StoreSettings`). Zones and courier quotes come with the shipping adapter.

## Consequences
Online payment later reuses the reservation mechanism from ADR 0008 (hold stock while the shopper pays, then commit). Fake or unreachable COD orders are the merchant's main risk, hence the explicit Confirmed step; phone verification and blocklists can build on it. Order-number allocation serialises order creation per store, which is acceptable at this scale.
