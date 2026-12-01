# ADR 0008: Stock integrity through atomic updates, reservations and a ledger

- Status: Accepted
- Date: 2026-12-01

## Context
Two shoppers can try to buy the last unit at the same moment, a checkout can be abandoned, and merchants must be able to explain every change in quantity. Checking stock in application code and then updating it leaves a window in which both buyers succeed.

## Decision
- Stock per variant lives in `InventoryItems` (`OnHand`, `Reserved`; available = `OnHand - Reserved`), and changes only through single-statement conditional updates such as `UPDATE ... WHERE OnHand - Reserved >= @quantity`. The statement itself decides who wins; no application-level locks.
- The database refuses impossible states with a check constraint: `0 <= Reserved <= OnHand`.
- Checkout holds stock with a `StockReservation` that has an expiry. A reservation is claimed with an atomic status change (`Active` to `Committed`, `Released` or `Expired`) before its quantity moves, so retries and races cannot count it twice. Expiry is applied lazily, per variant, when stock is read or reserved; a scheduled sweeper can be added later.
- Every change of `OnHand` writes an append-only `StockMovement` with a reason (receive, correction, damage, return, sale) and the acting user or order reference. Merchants can only apply manual reasons; sales come from orders.
- A variant that has stock history cannot be deleted; it is deactivated.
- Single location in v1. Multi-location adds a location key to `InventoryItems`, movements and reservations.

## Consequences
Correct under concurrency, proven by a parallel-reservation test against real SQL Server. Reading stock performs a small clean-up write. Transactions are short and always touch rows in the same order (reservation, then item, then ledger) to avoid deadlocks. Reporting needs the ledger, not just the current counts.
