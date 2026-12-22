# ADR 0010: HTTPS edge with on-demand certificates, explicit migrations and health probes

- Status: Accepted
- Date: 2026-12-11

## Context
Every store needs HTTPS on its own address (`<slug>.<platform domain>`), and merchants will bring their own domains. Buying and renewing a certificate per store by hand does not scale, and a wildcard certificate does not cover custom domains. We also need a safe way to change the database on deploy, and signals that tell a load balancer or an uptime monitor whether the system is healthy.

## Decision
- **Caddy is the public edge.** It terminates TLS, serves the built React app, and proxies `/api` and `/health` to the API, passing the original Host header untouched (the Host selects the store).
- **On-demand TLS guarded by the API.** Before Caddy asks Let's Encrypt for a certificate it calls `GET /internal/tls-allowed`, protected by a shared key. The API answers 200 only for the platform domain, a single-label subdomain of an active store, or an active verified custom domain. Anything else gets no certificate, so strangers cannot burn our issuance limits.
- **The dashboard is served on the platform domain only**; store domains return 404 for `/admin`.
- **Migrations are an explicit step**: `Platform.Api migrate` applies pending migrations and exits. The deployment runs it as a one-shot job before the new API starts. Migrations must stay backward compatible with the previous release (add first, remove later), because rolling back code does not roll back the schema.
- **Health probes**: `/health/live` (process answers) and `/health/ready` (database reachable). Every response carries an `X-Request-Id`, also attached to the logs of that request, so a customer report can be traced.
- **Forwarded headers are trusted only when explicitly enabled** and only when the API is reachable solely through the edge, so rate limits see real client addresses and cannot be spoofed.
- The Content Security Policy ships report-only first and is enforced after checking every page, including try-on (which needs WebAssembly and workers).

## Consequences
One small server can host many stores with automatic HTTPS. The first request to a brand new hostname is slower while its certificate is issued. Domain verification and a merchant-facing domain screen are still to build (domains are activated in the database for now). Scaling out later means moving the database to a managed service and running several API instances behind the same edge.
