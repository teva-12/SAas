# ADR 0004: Authentication and authorisation

- Status: Accepted
- Date: 2026-12-01

## Context
Users can belong to several stores with different roles. Tokens must limit damage if stolen.

## Decision
Short-lived JWT access tokens (15 minutes) carry only the user id. Refresh tokens are random, stored only as SHA-256 hashes, rotate on every use, and reuse of a rotated token revokes the whole token family. Passwords use the framework adaptive hasher with account lockout and uniform login errors. The merchant selects a store with the `X-Tenant-Id` header, which is treated as a request, not proof: the server verifies an active membership and loads the role. Roles map to permissions in code (`catalog.write`, `orders.refund`, ...) and endpoints require permissions, not roles.

## Consequences
One extra membership lookup per merchant request (cache later with short TTL and tenant-scoped keys). Still missing: email verification, password reset, MFA for operators, audit log, staff invitations.
