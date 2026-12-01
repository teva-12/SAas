# ADR 0001: Modular monolith

- Status: Accepted
- Date: 2026-12-01

## Context
A small team needs fast delivery, simple operations and transactional consistency across catalogue, stock and orders. Microservices would add deployment, networking and data-consistency cost before the product is validated.

## Decision
Build one deployable ASP.NET Core application organised into modules under `Modules/` (Tenancy, Identity, Catalog, later Inventory, Orders, Payments, Shipping, Billing). Modules talk through explicit interfaces and domain events, not by reaching into each other's tables. Extract a module into its own service only when a measured need appears (scale, team ownership, isolation of risky workloads such as AI inference).

## Consequences
Simple local development, one release unit and ACID transactions. The risk is boundary erosion: add architecture tests that forbid cross-module dependencies, and split into separate projects once boundaries stabilise.
